### PdfImageExtractor

![Extraction Structure](ExtractionView.svg)

#### Purpose

The `PdfImageExtractor` unit lists the images of a page: every image XObject and inline image the page and the form
XObjects it draws paint, once per draw, with the image's parameters, masks, data, and placement, and optionally the
image resources that are never drawn. It is a content device run by the content interpreter. It also reports the content
defects of the run as `PdfExtractionIssue` values and honors a cancellation token.

Source files: `src/DemaConsulting.PdfKit.Core/Extraction/PdfImageExtractor.cs`, `PdfPageImage.cs`,
`PdfPageImageSource.cs`, and `PdfImageExtractionOptions.cs`; the issue types and `ExtractionIssueMapper.cs` belong to
the *PdfTextExtractor* unit.

#### Data Model

`PdfImageExtractor` (public sealed class, a `PdfContentDevice`): the page, the options, the page's display
transformation (captured at construction), the drawn images in content order, the stack of the running contents'
resource dictionaries, the image XObject streams (by identity) and object identifiers drawn, and the own resource
dictionaries of the forms drawn, in the order first drawn (with a reference set of the same dictionaries, so checking
whether a form's resources are known costs constant time however many form runs a fan-out of forms begins), and the
descriptions of the image dictionaries read so far, keyed by `DescriptionKey` (the dictionary and, for an inline image,
the drawing resources, both by identity) to an `ImageDescription` (private record of the parameters below), so every
draw of an image shares one description, its filter list included. The number of drawn images is bounded by the
interpreter's `MaxImages` (100,000 by default); each `PdfPageImage` has a fixed size apart from the shared description
and references to the event's data.

`PdfPageImage` (public sealed class with an internal constructor taking the document's resolver and internal `init`
accessors): `Source` (`PdfPageImageSource.XObject` or `Inline`), `ResourceName`, `ObjectId`, `Stream` (XObjects),
`Dictionary` (expanded for inline images), `Resources` (the resources of the content stream the image came from; null
when it has none), `Width` and `Height` (0 unless a positive integer), `BitsPerComponent` (1
for a stencil mask without it, else null when absent), `ColorSpace` (resolved; null when absent or an undefined inline
resource name), `ColorSpaceName` (the family: the name, or the array's first element; the undefined inline name as
written), `Filters`, `DecodeParms`, `IsImageMask`, `SoftMask`, `Mask`, `Interpolate`, `DecodeArray`, `ComponentCount`,
`Intent`, `EncodedData`, `IsDrawn`,
`Placement`, `Quad`, `Bounds`, `DisplayBounds`, `Location`, `MarkedContent`, and the derived `Mcid`; the placement
values are null for undrawn images.

`PdfImageExtractionOptions` (public sealed record): `IncludeUndrawnImages` (false) and `Default`.

`PdfImageExtractor` also holds the list of issues found while the content ran, read through `Issues`
(`IReadOnlyList<PdfExtractionIssue>`, in the order found). It holds the content defects the interpreter reports,
mapped with the table of the *PdfTextExtractor* unit (`ExtractionIssueMapper.FromContent`, page index of the page),
limits such as `MaxImages` as `LimitReached` issues included; every font error of the interpreter is dropped (the
summary and a font that cannot be found or loaded alike), since the image pass does not read text. The list is bounded
by the interpreter's `MaxIssues` (10,000 by default); the image
extractor has no issue budget of its own. Image data is never decoded, so an undecodable image is not an issue
(`PdfPageImage.Decode` throws when asked): that is the documented boundary of the list. An image dictionary whose
`/Decode` array is not usable adds one `ImageDefect` warning (with the page index and the image object) when its
description is first read, so one per image dictionary however often it is drawn; these issues are not counted by the
interpreter's budget and are bounded by the number of distinct image dictionaries drawn.

#### Key Methods

**Extract(page, options)**: runs `Extract(page, options, CancellationToken.None)`. **Extract(page, cancellationToken)**:
the same with null options. **Extract(page, options, cancellationToken)**: creates an extractor, runs the page with a
new `PdfContentInterpreter` and the token (`Run(page, PdfMatrix.Identity, cancellationToken)`), and returns
`GetResult()`; a cancelled listing throws `OperationCanceledException` and returns no partial list. The static methods
return only the images; a caller that wants the issues creates the extractor, runs the page itself, and reads `Issues`.

**ReportIssue(issue)**: maps the interpreter's issue with `ExtractionIssueMapper.FromContent` and adds it to `Issues`
unless the mapper returns null (the font summary).

**BeginContent(e)** / **EndContent(e)**: push and pop the resources of the content that runs: the page's for a page
scope; for a form, its own `/Resources` (remembered for the undrawn listing) or else the invoking content's; for a
Type 3 glyph, the font's `Type3Resources` or else the invoking content's; for an operation list, the invoking (or the
page's) resources.

**PaintImage(e)**: creates the page image from the event (`CreateImage`) with the resources on top of the stack, which
become `PdfPageImage.Resources` (inline-image `/CS` names resolve through them, and a consumer that decodes the image
reads the same dictionary), and remembers an XObject's stream and object identifier.

**CreateImage(dictionary, stream, data, resources, name, objectId, drawn)**: gets the image's description from the
cache, or reads it once with `Describe`, passes `resources` through as `Resources` (for an undrawn image, the resource
dictionary it was listed from), and adds, for a drawn image, the placement, outline, bounds, display bounds
(through `PdfDisplayRectangle.TryCreate`, null when out of range), location, and marked content. **Describe(dictionary,
resources, name, objectId)** reads the parameters, resolving references without throwing (an unreadable entry is
absent); the color space through `ReadColorSpace`, its component count, the decode array, and the intent; and the
filters as names (a name or the names of an array, as written, even beyond the
decoding limit of 16 filters, which `Decode` refuses). The dictionary of an inline image is already expanded by the
interpreter (`PdfContentOperation.GetExpandedInlineImageParameters`: every Table 91 key, and the Table 92 color space
and filter names, also inside arrays), so `Describe` only reads full keys and names.

**GetComponentCount(colorSpace, isMask)**: 1 for a stencil mask; by the color space family 1 for `DeviceGray`,
`CalGray`, `Indexed`, and `Separation`, 3 for `DeviceRGB`, `CalRGB`, and `Lab`, 4 for `DeviceCMYK`, the `/N` of the
profile stream (`[/ICCBased ref]`) when it is 1, 3, or 4, and the number of names of the colorants array of `DeviceN`;
null for no color space, a pattern, an undefined resource name, or a damaged entry.

**ReadDecodeArray(dictionary, components, name, objectId)**: null when `/Decode` is absent. Otherwise the array is
checked before its elements are read: it must be an array; with a known component count it must have exactly twice as
many values, and with an unknown one an even number from 2 to 64 (`MaxUnknownDecodeValues`); each element, resolved,
must be a finite number. A usable array is returned as a read-only list of the numbers as stored (so a CMYK JPEG's
`[1 0 1 0 1 0 1 0]` is not normalized). An unusable one is null and one `ImageDefect` warning is added to `Issues` that
names the image (`image /Im0` or `the inline image`) and the problem. `Intent` is the resolved `/Intent` when it is a
name.

**ReadColorSpace(dictionary, resources)**: for an inline image whose `/ColorSpace` is a name other than a device space
or `/Pattern`, the entry of the resources' `/ColorSpace` dictionary (absent: null with the name kept); otherwise the
resolved value. The family is the name or the array's first element.

**GetResult()**: a new list of the drawn images, followed, with `IncludeUndrawnImages`, by the image streams of the
page's `/XObject` resources and then of each drawn form's, skipping non-images, drawn ones (by stream or object
identifier), and repeats.

**PdfPageImage.Decode()**: `PdfStream.Decode` of the XObject, or of a stream made of the inline image's expanded
dictionary and data, with the document as resolver: general-purpose filters are applied and decoding stops before
`DCTDecode`, `JPXDecode`, `CCITTFaxDecode`, or `JBIG2Decode`, which remain in the result.

**Hidden images.** `CreateImage` classifies a drawn image with `ExtractionVisibility.Classify(state, bounds of the
quad, the event's IsOptionalContentHidden, page crop box, no rendering mode, degenerate quad)` and stores the reasons in
`PdfPageImage.HiddenReasons`; undrawn images have none. The listing is not filtered: images are always listed with their
flags. The static `Extract` passes `options.OptionalContent` to the interpreter it creates.

#### Error Handling

The constructor throws `ArgumentNullException` for a null page. Image dictionaries with missing, malformed, or
unreadable entries give images with the corresponding values absent; nothing is thrown for them. `Decode` throws
`PdfFormatException` for malformed filter entries or data and `PdfUnsupportedFeatureException` for an unknown filter,
and `ObjectDisposedException` when the document is disposed. Content defects are the interpreter's: they are recorded in
`Issues` instead of failing. Cancellation is not an issue: `OperationCanceledException` propagates. An image extractor
is not thread-safe (one per page and run); a `CancellationToken` is.

#### Dependencies

- **PdfContentDevice** and **PdfContentInterpreter** (Interpretation subsystem) — the image and scope events, scopes,
  locations, and marked content; the interpreter that runs the page.
- **PdfContentIssue** (Content subsystem) and **PdfTextExtractor** (this subsystem) — the issues the interpreter
  reports, and the mapping to `PdfExtractionIssue`.
- **PdfDocumentFont** (Fonts subsystem) — the resources of Type 3 glyph procedures.
- **PdfPage** (Document subsystem) — the resources, the resolver, the display transformation, `PdfQuadrilateral`,
  `PdfRectangle`, and `PdfDisplayRectangle`.
- **PdfMatrix** (Content subsystem) — placements and the display transformation.
- **PdfObject**, **PdfName**, **PdfDictionary**, and **PdfStream** (Objects subsystem) — image dictionaries,
  resources, and `PdfStream.Decode`, which applies the Filters subsystem's pipeline.

#### Callers

- Applications — list and read the images of pages.
- **PdfStructureContent** (Structure subsystem) — runs the image pass of a page with a token and reads its issues.
