### PdfImageExtractor

![Extraction Structure](ExtractionView.svg)

#### Purpose

The `PdfImageExtractor` unit lists the images of a page: every image XObject and inline image the page and the form
XObjects it draws paint, once per draw, with the image's parameters, masks, data, and placement, and optionally the
image resources that are never drawn. It is a content device run by the content interpreter. It also reports the content
defects of the run as `PdfIssue` values and honors a cancellation token.

Source files: `src/DemaConsulting.PdfKit.Core/Extraction/PdfImageExtractor.cs`, `PdfPageImage.cs`,
`PdfPageImageSource.cs`, and `PdfImageExtractionOptions.cs`, `ImageDescriber.cs` (the reading of image dictionaries,
shared with the interpreter's image events), `ImageInfoSource.cs` (the per-run source of the descriptions that
`PdfImageEvent.GetImage` returns), and for the typed color space model
`PdfColorSpaceFamily.cs`, `PdfColorSpace.cs`, `PdfIndexedColorSpace.cs`, `PdfIccBasedColorSpace.cs`,
`PdfSeparationColorSpace.cs`, `PdfCalibratedColorSpace.cs`, and `ColorSpaceReader.cs`; the issue types and
`ExtractionIssueMapper.cs` belong to the *PdfTextExtractor* unit.

#### Data Model

`PdfImageExtractor` (public sealed class, a `PdfContentDevice`): the page, the options, the page's display
transformation (captured at construction), the drawn images in content order, the stack of the running contents'
resource dictionaries, the image XObject streams (by identity) and object identifiers drawn, and the own resource
dictionaries of the forms drawn, in the order first drawn (with a reference set of the same dictionaries, so checking
whether a form's resources are known costs constant time however many form runs a fan-out of forms begins), and the
descriptions of the image dictionaries read so far, which the `ImageDescriber` the extractor owns keeps, keyed by
`DescriptionKey` (the dictionary and, for an inline image, the drawing resources, both by identity) to an
`ImageDescription` (internal record of the parameters below), so every
draw of an image shares one description, its filter list included. The number of drawn images is bounded by the
interpreter's `MaxImages` (100,000 by default); each `PdfPageImage` has a fixed size apart from the shared description
and references to the event's data.

`PdfPageImage` (public sealed class with an internal constructor taking the document's resolver and internal `init`
accessors): `Source` (`PdfPageImageSource.XObject` or `Inline`), `ResourceName`, `ObjectId`, `Stream` (XObjects),
`Dictionary` (expanded for inline images), `Resources` (the resources of the content stream the image came from; null
when it has none), `Width` and `Height` (0 unless a positive integer), `BitsPerComponent` (1 for a stencil mask without
it, else null when absent), `RawColorSpace` (resolved; null when absent or an undefined inline resource name),
`ColorSpaceName` (the family: the name, or the array's first element; the undefined inline name as written), `Filters`,
`DecodeParms`, `IsImageMask`, `SoftMask`, `Mask`, `IsInterpolated`, `DecodeArray`, `ComponentCount`, `Intent`,
`EncodedData`, `IsDrawn`, `Placement`, `Quad`, `Bounds`, `DisplayBounds`, `Location`, `MarkedContent`, and the derived
`Mcid`; the placement values are null for undrawn images. The typed members are additive to the raw ones: `ColorSpace`
(the typed model, read from `RawColorSpace` and `Resources` on first use and kept), `SoftMaskImage` and
`StencilMaskImage` (page images of the mask streams), `ColorKeyMask` (the integers of a `/Mask` array), and `Matte` (the
numbers of `/Matte`), and the inputs of the image decoders: `SMaskInData` (an `int`: 1 or 2 as stored, otherwise 0),
`JBIG2Globals` (the stream named by the `/JBIG2Globals` entry of the parameters of the `JBIG2Decode` filter, or null),
and `GetJbig2GlobalsBytes(long? maxBytes = null)` (the globals decoded through their own filters, default limit 64 MiB).
The first two are read on first use under a lock and kept (the document's object store is not thread-safe, so the lock
also serializes the decoding of the globals of one image); a read that fails for a disposed document keeps nothing.
**FindJbig2Parameters** takes the filters as stored (one resolved object each, so that positions match the parameters)
and the parameter dictionary at the position of the first `JBIG2Decode` filter: the `/DecodeParms` dictionary for one
filter, or the array entry at that position (resolved), else null.

`PdfColorSpace` (public class with an internal constructor): `Family` (`PdfColorSpaceFamily`: `Unknown`,
`DeviceGray`, `DeviceRgb`, `DeviceCmyk`, `CalGray`, `CalRgb`, `Lab`, `IccBased`, `Indexed`, `Separation`, `DeviceN`,
`Pattern`), `ComponentCount` (null for a pattern and an unknown or damaged space), and `Definition` (the resolved
object). Its sealed subclasses carry the parameters: `PdfIndexedColorSpace` (`Base`, `HighValue` 0 to 255, `Lookup`
bytes), `PdfIccBasedColorSpace` (`N`, `Profile`, `Alternate`, `Range`, and `GetProfileBytes()`, which decodes the
profile stream on each call with a limit of 64 MiB), `PdfSeparationColorSpace` for both separation and DeviceN
(`Colorants`, `Alternate`, `RawTintTransform`, the function object as stored, and `TintTransform`, the same
function as a typed `PdfFunction` of the *Functions* subsystem, loaded on first use under a lock
(`System.Threading.Lock`) from the document the color space was read with, kept, and null when it
cannot be loaded), and `PdfCalibratedColorSpace` for CalGray, CalRGB, and Lab (`WhitePoint`, `BlackPoint`, `Gamma`,
`Matrix`, `Range`, with the defaults of ISO 32000-2 applied and members that the family lacks null). `ColorSpaceReader`
(internal) builds them.

`PdfColorSpace` also has `AlternateComponentCount` (`int?`) and
`bool TryToAlternate(ReadOnlySpan<double> components, Span<double> alternate)`, which converts the components of one
sample to the components of its alternate space, component values only. It is a bool (not a void method that throws) so
that a decoder calling it per sample can tell a damaged color space from a color without exception handling in its loop.
Each subclass overrides two internal virtual members: `PdfSeparationColorSpace` requires a tint transform function with
one input for each colorant and as many outputs as the alternate space has components, room in both spans, and a
successful `PdfFunction.Evaluate`; `PdfIndexedColorSpace` rounds the index (away from zero), clips it to `0..HighValue`,
requires the palette to hold the whole entry (`(index + 1) ×` base components bytes), and scales each byte `b` to
`min + b / 255 × (max − min)` of its component's range (`0..1`; `0..100` for the `L` and `/Range` for the `a` and `b` of
a Lab base; the `/Range` of an ICC base that has one), and false for a NaN index; `PdfIccBasedColorSpace` copies its `N`
components. Every other family has no alternate: `AlternateComponentCount` is null and the conversion is false. None
throws for the contents of the document; the first use of a separation space can pass on an `ObjectDisposedException`
from loading its function.

`PdfImageExtractionOptions` (public sealed record): `IncludeUndrawnImages` (false) and `Default`.

`PdfImageExtractor` also holds the list of issues found while the content ran, read through `Issues`
(`IReadOnlyList<PdfIssue>`, in the order found). It holds the content defects the interpreter reports,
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

**Extract(page, options = null, cancellationToken = default)**: null options mean the defaults; creates an extractor,
runs the page with a new `PdfContentInterpreter` and the token (`Run(page, null, cancellationToken)`), and returns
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

**CreateImage(origin, drawn)**: for a drawn image it computes, in a `DrawnPart` (internal record struct), the placement,
outline, bounds, display bounds (through `PdfDisplayRectangle.TryCreate`, null when out of range), location, marked
content, and hidden reasons, then hands the origin and the part to the `ImageDescriber`. The describer takes an
`ImageOrigin` (internal record struct: dictionary, stream, data, resources, resource name, object identifier), gets its
description from the cache, or reads it once with `Describe`, and builds the page image with `CreatePageImage`, which
passes the origin's resources through as `Resources` (for an undrawn image, the resource dictionary it was listed from).
The `ImageDescriber` is separate from the extractor so that the interpreter's image events (`PdfImageEvent.GetImage`,
through `ImageInfoSource`, which keeps one undrawn page image per image dictionary and gives no defect sink) read an
image dictionary with the same code. **Describe(origin, nameResources, label, readMasks, isStencilMask)** reads the
parameters, resolving references without throwing (an unreadable entry is absent); the color space through
`ReadColorSpace`, its component count, the decode array, the intent, the masks (below), and the matte; and the filters
as names (a name or the names of an array, as written, even beyond the decoding limit of 16 filters, which `Decode`
refuses). The dictionary of an inline image is already expanded by the interpreter
(`PdfContentOperation.GetExpandedInlineImageParameters`: every Table 91 key, and the Table 92 color space and filter
names, also inside arrays), so `Describe` only reads full keys and names.

**GetComponentCount(colorSpace, isMask)**: 1 for a stencil mask; by the color space family 1 for `DeviceGray`,
`CalGray`, `Indexed`, and `Separation`, 3 for `DeviceRGB`, `CalRGB`, and `Lab`, 4 for `DeviceCMYK`, the `/N` of the
profile stream (`[/ICCBased ref]`) when it is 1, 3, or 4, and the number of names of the colorants array of `DeviceN`;
null for no color space, a pattern, an undefined resource name, or a damaged entry.

**ReadDecodeArray(dictionary, components, image, objectId)**: null when `/Decode` is absent. Otherwise the array is
checked before its elements are read: it must be an array; with a known component count it must have exactly twice as
many values, and with an unknown one an even number from 2 to 64 (`MaxUnknownDecodeValues`); each element, resolved,
must be a finite number. A usable array is returned as a read-only list of the numbers as stored (so a CMYK JPEG's
`[1 0 1 0 1 0 1 0]` is not normalized). An unusable one is null and one `ImageDefect` warning is added to `Issues` that
names the image (`image /Im0` or `the inline image`) and the problem. `Intent` is the resolved `/Intent` when it is a
name.

**ReadColorSpace(dictionary, resources)**: for an inline image whose `/ColorSpace` is a name other than a device space
or `/Pattern`, the entry of the resources' `/ColorSpace` dictionary (absent: null with the name kept); otherwise the
resolved value. The family is the name or the array's first element.

**ReadMaskImage(entry, parent, label, isStencilMask)**: when the `/SMask` or `/Mask` entry resolves to a stream, the
stream's own page image: an undrawn XObject (the reference's object identifier) that shares the parent's resources,
described with `Describe(origin, null, label, readMasks: false, isStencilMask)`, so a mask's own masks are never read (a
mask that refers to itself cannot recurse) and a stencil mask is an image mask with 1 bit and one component whether or
not it says `/ImageMask`. The mask image is part of the cached description, so every draw of the image shares it; its
`/Decode` problems are reported with the label `the soft mask of image /Im0` (or `the stencil mask of …`).
**ReadColorKeyMask(mask, components, label, objectId)**: the integers of a `/Mask` array when it has an even, non-zero
number of integers (exactly two for each component when the component count is known); otherwise null and one
`ImageDefect` warning. **ReadMatte(dictionary, components, label, objectId)**: read only for a soft mask image; the
finite numbers of a `/Matte` array with one number for each color component of the parent image (any non-empty array
when that count is unknown), else null with an `ImageDefect` warning.

**ColorSpaceReader.Read(colorSpace)** (`PdfPageImage.ColorSpace` creates a reader with the document and the image's
resources): the device names, `/Pattern`, and any other name looked up in the resources' `/ColorSpace` dictionary
(undefined: unknown); arrays by their first name: `Indexed` (needs the base, a highest index from 0 to 255, and a string
or stream palette; a stream is decoded with a limit of 1 MiB and an undecodable one is an empty palette), `ICCBased`
(needs the profile stream and an `/N` of 1, 3, or 4; the `/Alternate` and a `/Range` of exactly 2 × `/N` numbers are
optional), `Separation` and `DeviceN` (need the colorant name or names, the alternate space, and a dictionary or stream
as tint transform), and `CalGray`, `CalRGB`, and `Lab` (need a dictionary with a `/WhitePoint` of three numbers; the
other entries take the specification's defaults when absent or unusable). A damaged definition is
`PdfColorSpaceFamily.Unknown` with its object as `Definition`. Nesting is limited to `MaxDepth` (8) levels counted for
every base, alternate, and resource name, and an array being read is remembered by identity, so a space that contains
itself, directly or through its alternates, ends in an unknown space; nothing is thrown for damage, only
`ObjectDisposedException` for a disposed document. The abbreviations of an inline image's color spaces (`I`, `G`, `RGB`,
`CMYK`) are already expanded in the inline image's dictionary, nested ones included, so the reader sees full names.

**GetResult()**: a new list of the drawn images, followed, with `IncludeUndrawnImages`, by the image streams of the
page's `/XObject` resources and then of each drawn form's, skipping non-images, drawn ones (by stream or object
identifier), and repeats.

**PdfPageImage.Decode()**: `PdfStream.Decode` of the XObject, or of a stream made of the inline image's expanded
dictionary and data, with the document as resolver: general-purpose filters are applied and decoding stops before
`DCTDecode`, `JPXDecode`, `CCITTFaxDecode`, or `JBIG2Decode`, which remain in the result.

`PdfImageExtractor` also stores `PdfPageImage.VisibleFraction`, computed by
`ExtractionVisibility.ComputeVisibleFraction(state, bounds of the quad, page crop box)` (the function the text extractor
uses for letters, so the approximation is the same: the area of the image's axis-aligned bounds inside the crop box and
the clip bounds over the area of the bounds, 1 for zero-area bounds inside both regions); an undrawn image has no
geometry and a fraction of 1. The fraction never sets a hidden reason by itself; a fraction of 0 coincides with
`ClippedOut` or `OutsideCropBox` (or an empty clip), or with full coverage by later paint (`Occluded`). The extractor
keeps, for each drawn image, its geometry (`_imageGeometry`: the bounds, the visible region from
`ExtractionVisibility.GetVisibleRegion`, that base fraction, and whether the outline is an axis-aligned rectangle), and
`GetResult` sets the fraction to the base fraction times the uncovered fraction of the visible part
(`PaintTracker.GetUncoveredFraction`, the exact union area of the later opaque rectangles and images; see the
*Extraction* subsystem design for its bounds), recomputing it from the geometry each time so that reads agree. A rotated
or skewed image keeps its base fraction under a partial cover, and is 0 (and `Occluded`) only when one cover contains
its bounds.

**Hidden images.** `CreateImage` classifies a drawn image with `ExtractionVisibility.Classify(state, bounds of the
quad, the event's IsOptionalContentHidden, page crop box, no rendering mode, degenerate quad)` and stores the reasons in
`PdfPageImage.HiddenReasons`; undrawn images have none. The listing is not filtered: images are always listed with their
flags. The static `Extract` passes `options.OptionalContent` to the interpreter it creates. The extractor also feeds
the shared `PaintTracker` (see the *Extraction* subsystem design) with the paths, images, shadings, clips, and state
events of the content, and remembers the tracker's record count after each drawn image's own paint
(`_imagePaintCount`). `GetResult` calls `MarkOccludedImages`, which adds `PdfHiddenReasons.Occluded` to each drawn image
whose bounds a later opaque rectangle or image contains (`PaintTracker.IsCoveredAfter`); the reason is set in place (the
property has an internal setter), is never removed, and so is stable across repeated reads. The other heuristic reasons
apply to text only.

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
  reports, and the mapping to `PdfIssue`.
- **PdfDocumentFont** (Fonts subsystem) — the resources of Type 3 glyph procedures.
- **PdfPage** (Document subsystem) — the resources, the resolver, the display transformation, `PdfQuadrilateral`,
  `PdfRectangle`, and `PdfDisplayRectangle`.
- **PdfMatrix** (Content subsystem) — placements and the display transformation.
- **PdfObject**, **PdfName**, **PdfDictionary**, and **PdfStream** (Objects subsystem) — image dictionaries,
  resources, and `PdfStream.Decode`, which applies the Filters subsystem's pipeline.
- **PdfFunction** (Functions subsystem) — the typed tint transform of a separation or DeviceN color space.

#### Callers

- Applications — list and read the images of pages.
- **PdfStructureContent** (Structure subsystem) — runs the image pass of a page with a token and reads its issues.
