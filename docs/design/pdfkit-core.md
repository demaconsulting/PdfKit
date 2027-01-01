# System Design

This document provides the system-level design for PdfKitCore, the `DemaConsulting.PdfKit.Core` library.

![PdfKitCore Structure](PdfKitCoreView.svg)

## Architecture

PdfKitCore is the foundational PdfKit library for reading, building, modifying, extracting content from, and digitally
signing PDF files. Today it reads PDF documents at the structure level, creates and edits documents through the object
model, edits, reorders, and merges pages, reads and writes XMP metadata, reads annotations and links, and saves
documents in full or as incremental updates, and writes tagged PDF (the structure elements a caller describes, tagged
page and form content, artifacts, links, and the bookkeeping of a valid Tagged PDF); layout analysis (words, lines,
blocks, columns, and reading order) is provided by the PdfKitLayout system, and digital signatures (signing, timestamps,
and verification) by the PdfKitSigning system, both on top of this library's public API. It also provides the 14
standard fonts with their Adobe metrics and embeds TrueType and OpenType fonts (subset to the glyphs shown, with
TrueType or CFF outlines) for encoding and measuring text, creates images from JPEG, JPEG 2000, single-page CCITT TIFF,
PNG, and pixel data, builds the content of pages and form XObjects with a checked content builder, parses existing
content into editable content operations that it writes back in the builder's syntax, interprets content, reporting what
it draws to application-provided devices, extracts the text and images of pages with devices of its own, and reads and
writes the logical structure of tagged documents. The system consists of fourteen subsystems and one unit:

- **Document Subsystem**: Opens or creates a document and presents its version, trailer, catalog, objects, revisions,
  pages, and document information; its internal object store loads, decrypts, and caches objects and repairs damaged
  files, its change tracker records added and replaced objects and finds edited ones for saving, its page editor
  inserts, removes, and moves pages, and its object importer copies pages from other documents, with the outline
  items, form fields, and structure of the pages that `PdfImportOptions` selects, brought by its page feature editor;
  it reads and writes the
  XMP metadata stream and lists each page's annotations with their links resolved to pages and named destinations
- **Objects Subsystem**: The public PDF object model (null, boolean, numbers, strings, names, arrays, dictionaries,
  streams, references) through which all other parts exchange values
- **Parsing Subsystem**: Reads PDF syntax, cross-reference tables and streams, incremental updates, and object
  streams, records revisions, and rebuilds damaged cross-reference data by scanning
- **Filters Subsystem**: Decodes stream data through the standard non-image filters and predictors, stopping before
  image compression filters, and encodes stream data with the Flate, ASCIIHex, and ASCII85 filters
- **Security Subsystem**: Authenticates passwords against the Standard security handler and decrypts strings and
  streams
- **Functions Subsystem**: Reads PDF functions (sampled, exponential interpolation, stitching, and PostScript
  calculator) into a typed model and evaluates them with domain and range clipping, bounded loading, and run-time
  failures reported without exceptions; component values only
- **Writing Subsystem**: Writes the object model as PDF syntax and performs the two save operations: a full save with
  dense renumbering and an incremental update appended to the original bytes
- **Fonts Subsystem**: Provides the 14 standard fonts with Adobe's metrics and loads TrueType and OpenType fonts for
  embedding, honoring their embedding permissions; encodes text with WinAnsiEncoding, the built-in Symbol and
  ZapfDingbats encodings, or an embedded font's character map, measures text with or without kerning, and creates the
  font dictionaries documents refer to, completing an embedded font's subset, widths, and ToUnicode map when the
  document is saved; decodes the fonts of existing documents tolerantly into character codes, Unicode text (ToUnicode
  CMaps, encodings, and glyph names), CIDs, glyph IDs, widths, descriptors, Type 3 entries, and embedded program
  streams, consulting the embedded Type 1, CFF, TrueType, and OpenType programs for their built-in encodings,
  charsets, and character maps
- **Images Subsystem**: Creates images from JPEG data and JPEG 2000 files and codestreams (embedded unchanged),
  single-page TIFF files with CCITT Group 3 or Group 4 compression (the compressed strips embedded unchanged), gray,
  RGB, and palette PNG data that is not interlaced (its compressed image data embedded unchanged), and raw pixel buffers
  with optional separate alpha, maps their transparency to color key masks and soft masks, and adds the image XObjects
  documents refer to; its container mapping is the one place that relates image file containers (JPEG, JPEG 2000, PNG,
  and TIFF) to PDF image dictionaries, shared by image import and the lossless export of the Extraction subsystem. It
  embeds images and decodes no pixels: pictures that need decoding are decoded by an imaging library such as CanvasNet
  and passed as raw pixels
- **Content Subsystem**: Builds the content streams of pages and form XObjects with checked graphics state, color, path,
  text, image, form, transparency, shading, pattern, and marked-content operators, names their resources uniquely per
  page or form, and adds each font, image, graphics state, shading, and tiling pattern to a document once, completing
  the document's fonts on
  request; parses existing content tolerantly into content operations (inline images included) and serializes edited
  operations
- **Interpretation Subsystem**: Executes the content operations of a page, a form XObject, or an operation list with a
  device-independent graphics state (transformation, line style, colors as stated, text state and matrices,
  transparency parameters), runs form XObjects and Type 3 glyph procedures, and reports glyphs (with decoded text,
  codes, and page-space positions and boxes), paths, clips, images, shadings, marked content, and every raw operation
  to a device, each with its location; malformed content is reported, never thrown, and hostile content is bounded
- **Extraction Subsystem**: Extracts the text of a page as positioned letters (decoded text, codes, font, sizes,
  page-space and display-space geometry, rendering mode, colors, marked content, replacement text, and location) and as
  plain text in content order with `/ActualText` applied once per span, and lists the images the page draws (image
  XObjects and inline images, once per draw, with placement, parameters, masks, and data decoded through the
  general-purpose filters only), optionally with the image resources never drawn; it decodes no pixels, converts no
  colors, and does not group letters into words or lines; it reports what it could not read or had to cut short as
  extraction issues (content and font defects, glyphs without Unicode text, limits) instead of hiding it, and honors a
  cancellation token
- **Structure Subsystem**: Reads the logical structure of tagged documents: the mark information, the structure tree
  of elements in logical order with standard types resolved through the role maps, properties, inherited languages and
  pages, and attributes; links the tree to each page's extracted letters, images, and annotations in both directions,
  with artifacts, unreferenced content, and coverage; gives the logical reading order with element text; and judges
  per page whether the structure is usable; bounded and cycle-safe against hostile trees, and read only
- **StructureWriting Subsystem**: Writes the logical structure of tagged documents as the caller describes it: the
  structure elements (standard types, or types of the caller's own mapped by the role map) with their properties,
  attributes, classes, and identifiers; the tagging of page and form content with marked-content identifiers kept per
  page and form; annotations as object references; and, at every save, the parent tree, the catalog's mark information,
  language, and display of the title, the tab order, and the ID tree, appended to an existing tree for incremental
  saves; identifies a document as PDF/UA and checks it for common problems; lays out nothing and infers no structure
- **PdfException Unit**: The exception types that report malformed input, wrong passwords, unsupported features, and
  fonts whose license forbids embedding

The subsystems collaborate in layers. Applications call the `Document` subsystem. Its `ObjectStore` drives the `Parsing`
subsystem to locate and parse objects and the `Security` subsystem to decrypt them; streams are decoded and encoded by
the `Filters` subsystem through `PdfStream`. To save, the `Document` subsystem assembles the save input (the objects
through itself as resolver, the trailer and version, or the original bytes and the changed objects) and calls the
`Writing` subsystem, which depends only on `Objects`, `Filters`, and the cross-reference entry type of `Parsing`, never
on `Document`. The `Fonts` subsystem stands beside them: applications use its fonts directly to encode and measure text,
and it depends only on `Objects` (and the `PdfRectangle` type of `Document`) to build font dictionaries and report
metrics; to decode the fonts of existing documents it reads their objects through a resolver (the document), decodes
their streams through `PdfStream`, reads CMap programs with the `Lexer` of `Parsing`, and reports the Type 3 font matrix
as the `PdfMatrix` type of `Content`. The `Images` subsystem stands beside them too: applications create images
directly, and it depends on `Objects` to build image XObjects and on `Filters` only to compress pixel samples; PNG image
data is embedded as it is, and readers reverse its row filters themselves. The `Content` subsystem sits between the
`Document` subsystem and these two: `PdfPage.BeginContent` and `PdfDocument.CreateFormXObject` hand applications content
builders, which encode text with the `Fonts` subsystem, add fonts and images through their per-document hooks, and write
operands with the serializer of the `Writing` subsystem. `PdfPage.GetContentOperations` parses a page's joined content
with the `Content` subsystem's parser, which reads tokens and operands with the `Parsing` subsystem's lexer and object
parser, and `PdfPage.SetContent` stores an edited operation list serialized by the same writer the builder uses. Before
every save, and before its pages are imported elsewhere, the `Document` subsystem asks the `Content` subsystem's
per-document cache to complete the document's fonts, so that embedded fonts write their font programs for the glyphs
shown so far. The `Content` subsystem never depends on `Document`, which it reaches only through an internal content
target interface (and the `PdfRectangle` type). The `Interpretation` subsystem sits on top: applications hand a
`PdfContentInterpreter` a page (`Document`), a form XObject stream, or an operation list, and a device of their own; the
interpreter reads the operations with the `Content` subsystem's parser (the page's through
`PdfPage.GetContentOperations`), decodes fonts with the `Fonts` subsystem's `PdfDocumentFont`, resolves resources
through the document, and computes positions with the `Content` subsystem's `PdfMatrix` and the `Document` subsystem's
`PdfRectangle` and `PdfQuadrilateral`. No other subsystem depends on `Interpretation`; the only reference back is the
optional location that `PdfContentIssue` (a `Content` type) carries when the interpreter reports it. The `Extraction`
subsystem sits on top of `Interpretation`: its `PdfTextExtractor` and `PdfImageExtractor` are devices that an
application runs on a page (`Document`) through a `PdfContentInterpreter`; they map page-space geometry to display space
with `PdfPage.DisplayTransform`, read `/ActualText` strings and image dictionaries through the document, and decode
image data through `PdfStream` (`Objects`, which uses `Filters`). No subsystem depends on `Extraction`, and `Document`
offers no extraction shortcuts, so there is no cycle. The `Functions` subsystem depends only on `Objects` (and, through
`PdfStream`, `Filters`): applications load functions from any object (shadings, transfer functions), and the
`Extraction` subsystem's `PdfSeparationColorSpace` loads its tint transform with it, so a decoder converts samples of a
separation or DeviceN image to their alternate space without an evaluator of its own. No other subsystem depends on
`Functions`. The `Structure` subsystem sits on top of `Extraction`: `PdfStructureTree` reads the structure tree through
the document's objects (with the `Document` subsystem's name and number tree readers and its page lookup), and
`PdfStructureContent` runs the extractors on a page and matches their letters and images, by the marked content and
content scopes the `Interpretation` subsystem reports, with the tree's references and the page's annotations.
`PdfLogicalStructure` builds the reading order from both. No subsystem depends on `Structure`. The `StructureWriting`
subsystem is the writing counterpart and works with the `Document` and `Content` subsystems:
`PdfDocument.StructureBuilder` hands applications the builder of the document (created on first use and completed by
every save), `PdfContentBuilder.Tag` and `Artifact` of the `Content` subsystem ask it for marked-content identifiers
through the content target's owner and the per-document cache, `PdfPage.AddLinkAnnotation` makes the annotations that
elements refer to, and at save the builder writes its parent tree and ID tree with the `Document` subsystem's
`TreeWriter`. `Document` and `Content` therefore refer to its builder types while it works on their documents, pages,
and form XObjects; the references are among types of one assembly, and the builder reaches pages and forms only through
their public members and the content target interface. Writing never needs the `Structure` reader, which only the tests
use to read the output back. Every subsystem produces and consumes `Objects` types and reports failures with
`PdfException` types.

```mermaid
flowchart TD
    App[Application] --> Document
    Document --> Parsing
    Document --> Security
    Document --> Writing
    Document --> Objects
    Writing --> Objects
    Writing --> Filters
    Writing --> Parsing
    Parsing --> Filters
    Parsing --> Objects
    Security --> Objects
    Objects --> Filters
    App --> Fonts
    Fonts --> Objects
    Fonts --> Parsing
    App --> Images
    Images --> Objects
    Images --> Filters
    Document --> Content
    App --> Content
    Content --> Fonts
    Content --> Images
    Content --> Writing
    Content --> Parsing
    Content --> Objects
    App --> Interpretation
    Interpretation --> Content
    Interpretation --> Fonts
    Interpretation --> Document
    Interpretation --> Objects
    App --> Extraction
    Extraction --> Interpretation
    Extraction --> Document
    Extraction --> Objects
    Extraction --> Functions
    Functions --> Objects
    App --> Functions
    App --> Structure
    Structure --> Extraction
    Structure --> Interpretation
    Structure --> Document
    Structure --> Objects
    App --> StructureWriting
    StructureWriting --> Document
    StructureWriting --> Content
    StructureWriting --> Objects
    Document --> StructureWriting
    Content --> StructureWriting
```

Namespaces: the consumer-facing types (`PdfDocument`, `PdfPage`, `PdfRectangle`, `PdfDocumentInfo`, `PdfDate`,
`PdfRevision`, the save types `PdfSaveOptions`, `PdfSaveMode`, `PdfCrossReferenceFormat`, `PdfSaveResult`, and
`PdfByteRange`, the font types `PdfFont`, `PdfStandardFont`, `PdfStandardFontName`, `PdfEmbeddedFont`,
`PdfFontOutlineFormat`, `PdfFontMetrics`, `PdfUnmappableCharacterHandling`, `PdfDocumentFont`, `PdfDocumentFontKind`,
`PdfFontDescriptor`, `PdfFontProgram`, `PdfFontProgramKind`, and `PdfCharacterCode`, the image types `PdfImage`,
`PdfPixelFormat`, and `PdfImageColorSpace`, the content types `PdfContentBuilder`, `PdfMatrix`, `PdfColor`,
`PdfDeviceColorSpace`, `PdfLineCap`, `PdfLineJoin`, `PdfFillRule`, `PdfTextRenderingMode`, `PdfTextItem`,
`PdfContentPlacement`, `PdfExtGState`, `PdfBlendMode`, `PdfSoftMaskDefinition`, `PdfSoftMaskOptions`, `PdfShading`,
`PdfGradientStop`, `PdfShadingKind`, `PdfShadingOptions`, `PdfTilingPattern`, `PdfTilingPatternOptions`,
`PdfFormXObject`, `PdfTransparencyGroup`, `PdfGlyphRun`, `PdfPoint`, `PdfContentOperation`, `PdfContentParser`,
`PdfContentIssue`, and `PdfContentIssueKind`, the interpretation types `PdfContentInterpreter`, `PdfInterpreterOptions`,
`PdfContentDevice`, the events `PdfContentScopeEvent`, `PdfGlyphEvent`, `PdfPathEvent`, `PdfClipEvent`, `PdfImageEvent`,
`PdfShadingEvent`, `PdfMarkedContentEvent`, and `PdfOperationEvent`, `PdfClipKind`, `PdfContentScope`,
`PdfContentScopeKind`, `PdfContentLocation`, `PdfMarkedContent`, `PdfGraphicsState`, `PdfColorState`, `PdfDashPattern`,
`PdfPath`, `PdfPathSegment`, and `PdfPathSegmentKind`, `PdfQuadrilateral`, `PdfDisplayRectangle`, the extraction types
`PdfTextExtractor`, `PdfLetter`, `PdfPageText`, `PdfTextStatistics`, `PdfTextExtractionOptions`, `PdfIssue`,
`PdfIssueKind`, `PdfIssueSeverity`, `PdfImageExtractor`, `PdfPageImage`, `PdfPageImageSource`, and
`PdfImageExtractionOptions`, the structure types `PdfStructureTree`, `PdfMarkInfo`, `PdfStructureReadOptions`,
`PdfStructureNode`, `PdfStructureElement`, `PdfMarkedContentReference`, `PdfObjectReference`, `PdfStructureAttribute`,
`PdfStructureNamespace`, `PdfStructureContent`, `PdfStructureContentOptions`, `PdfArtifact`, `PdfStructureCoverage`,
`PdfLogicalStructure`, `PdfLogicalElement`, `PdfLogicalContent`, `PdfLogicalContentKind`, `PdfLogicalPage`, and
`PdfLogicalReadingOptions`, the structure writing types `PdfStructureBuilder`, `PdfStructureElementBuilder`,
`PdfStandardStructureType`, `PdfStructurePlacement`, `PdfStructureTableScope`, `PdfStructureListNumbering`,
`PdfUntaggedContentHandling`, `PdfMarkedContentScope`, `PdfArtifactType`, `PdfArtifactSubtype`, `PdfArtifactEdges`,
`PdfUaChecker`, `PdfUaIssue`, and `PdfUaIssueKind`, the annotation types `PdfAnnotation`, `PdfLinkAnnotation`,
`PdfTextMarkupAnnotation`, `PdfPopupAnnotation`, `PdfTextAnnotation`, `PdfFreeTextAnnotation`, `PdfTextJustification`,
`PdfAnnotationReviewState`, `PdfAnnotationFlags`, the appearance types `PdfAppearance` and `PdfAppearanceKind`, the
annotation text types `PdfAnnotationAppearanceKinds`, `PdfAnnotationText`, and `PdfAnnotationTextSource`, the optional
content types `PdfOptionalContent`, `PdfOptionalContentGroup`, `PdfOptionalContentUsage`,
`PdfOptionalContentConfiguration`, `PdfOptionalContentContext`, `PdfOptionalContentOrderItem`,
`PdfOptionalContentAutoState`, `PdfOptionalContentEvent`, and `PdfOptionalContentBaseState`, the hidden content types
`PdfHiddenReasons` and `PdfHiddenTextHandling`, the form types `PdfForm`, `PdfFormField`, `PdfFormWidget`,
`PdfFormChoiceOption`, `PdfFormFieldType`, and `PdfFormFieldFlags`, the embedded file types `PdfEmbeddedFiles`,
`PdfEmbeddedFile`, `PdfEmbeddedFileSources`, `PdfPortfolio`, and `PdfPortfolioField`, `PdfEmbeddedFileBuilder`,
`PdfEmbeddedFileOptions`, `PdfAssociatedFileRelationship`, the metadata types `PdfPageLabels`, `PdfPageLabelRange`,
`PdfPageLabelStyle`, `PdfOutline`, `PdfOutlineItem`, `PdfOutlineItemStyles`, `PdfXmpInfo`, and `PdfAIdentification`, the
PDF/A types `PdfAConformance`, `PdfIccProfiles`, `PdfAChecker`, `PdfAIssue`, and `PdfAIssueKind`, `PdfAction`,
`PdfUriAction`, `PdfGoToAction`, `PdfRemoteGoToAction`, `PdfLaunchAction`, `PdfNamedAction`, `PdfDestination`, and
`PdfDestinationKind`, `PdfDestinationTarget`, `PdfOutlineBuilder`, `PdfOutlineItemBuilder`, `PdfFontInventory`,
`PdfFontInventoryItem`, `PdfFontInventoryOptions`, `PdfJavaScriptInventory`, `PdfJavaScript`, `PdfJavaScriptLocation`,
`PdfJavaScriptInventoryOptions`, `PdfLinearization`, `PdfViewerPreferences`, `PdfPageLayout`, `PdfPageMode`,
`PdfNonFullScreenPageMode`, `PdfReadingDirection`, `PdfPageBox`, `PdfPrintScaling`, `PdfDuplexMode`, `PdfPageRange`, and
the exceptions) are in the root namespace `DemaConsulting.PdfKit`; the object model is in
`DemaConsulting.PdfKit.Objects`; the Parsing, Filters, Security, Writing, Fonts, Images, Content, Interpretation,
Structure, and StructureWriting internals are in `DemaConsulting.PdfKit.Parsing`, `.Filters`, `.Security`, `.Writing`,
`.Fonts`, `.Images`, `.Content`, `.Interpretation`, `.Structure`, and `.StructureWriting`, so they can change without
breaking consumers.

### Internal Layering

The source folders of the library form layers, and a folder depends only on its own layer or a lower one:

- layer 0, the foundation: the files at the root of the project, `Foundation`, `Objects`, and `Filters`;
- layer 1: `Parsing`, `Security`, `Functions`, `Images`, `Writing`, and `Fonts`;
- layer 2: `Content`, `Document`, `StructureWriting`, and `Interpretation`;
- layer 3: `Extraction` and `Structure`.

The `Foundation` folder holds the small types that every layer shares and that have no dependency on the readers:
`PdfPoint`, `PdfRectangle`, `PdfDisplayRectangle`, `PdfQuadrilateral`, `PdfMatrix`, `PdfColor` and
`PdfDeviceColorSpace`, `PdfIssue` with `PdfIssueKind` and `PdfIssueSeverity`, the internal `IssueFactory` and
`IssueLog`, and the internal `BudgetCounter` (shared by the filter pipeline and the interpreter). The public namespaces
stay flat, so the folder is not visible to consumers.

Five upward dependencies are accepted: `Document` uses `Extraction` (the text of annotations) and `Structure` (the PDF/A
checker and the role map); `Foundation` uses `Interpretation` (`PdfIssue.Location` is a `PdfContentLocation`);
`Interpretation` uses `Extraction` (`PdfImageEvent.GetImage` returns a `PdfPageImage`); and `StructureWriting` uses
`Structure` (the PDF/UA checker). Two cycles inside a layer are accepted: the root files, `Filters`, `Foundation`, and
`Objects`; and `Content`, `Document`, `Interpretation`, and `StructureWriting`. The system tests
`PdfKitCore_Architecture_SourceFolders_DependOnLowerLayersOnly` (a scan of the sources that reports every dependency of
a folder on a higher layer that is not listed above, and every other cycle) and
`PdfKitCore_Architecture_Checker_ReportsBackEdgeAndCycle` (which shows that the scan finds a back edge and a cycle)
enforce the rule. The public namespaces are enforced too: the namespaces of the folders (`DemaConsulting.PdfKit.Parsing`
and the others) contain only internal types (`PdfKitCore_PublicNamespaces_FolderNamespaces_ContainOnlyInternalTypes`),
and no public member carries an experimental or obsolete mark
(`PdfKitCore_PublicApi_NoExperimentalOrObsoleteTier_Found`).

### Low-Level Object Access

A public type or member is stable API with a downstream use case and a written contract in the XML documentation and the
user guide; anything else is internal. There is no experimental or preview tier. The members that expose the objects,
revisions, and saved bytes of a document are public on that basis: the types `PdfByteRange`, `PdfRevision`, and
`PdfSaveResult`, and the members `PdfDocument.Catalog`, `Trailer`, `GetObject` (the `IPdfObjectResolver` member),
`SetObject`, and `AddObject`, `PdfSaveOptions.TrackedObjects`, and `PdfContentOperation.Serialize`. They are what
signing, renderers, and tools that edit what the library does not type yet need. The contract (identity, edits saved in
place, immutable streams, what a save persists, and what the caller owns) is stated in the user guide chapter *Working
with the Raw Object Graph* and in the remarks of `PdfDocument`; the other libraries of the repository use the same
public API as any consumer.

### Optional Feature Models

`PdfDocument.Form`, `PdfDocument.PageLabels`, and `PdfDocument.OptionalContent` are never null. Each of `PdfForm`,
`PdfPageLabels`, and `PdfOptionalContent` has an `IsPresent` property that is false when the catalog has no
`/AcroForm`, `/PageLabels`, or `/OCProperties` entry. The absent snapshot has no fields, ranges, or groups and no
issues, and an absent optional content shows everything (`IsVisible` returns true), so callers need no null check.
`PdfDocument.Encryption` and `PdfDocument.GetXmpInfo()` stay nullable, because their absence is a fact about the file
that no empty value can express.

## External Interfaces

The system exposes the following public API to external consumers:

- **PdfDocument.Open**: Opens a document from a `Stream`, a file path, a `byte[]`, or `ReadOnlyMemory<byte>`, with an
  optional password
- **PdfDocument.Create**: Creates an empty document
- **PdfImportOptions**: `Default`, `ImportOutlines`, `OutlineTitle`, `ImportFormFields`, `ImportStructure`,
  `StructureWrapper`, `CopyDocumentInfo` (which features travel with imported pages)
- **PdfDocument**: `HeaderVersion`, `Version` (settable), `Info`, `Pages`, `PageCount`, `Revisions`, `IsEncrypted`,
  `IsRepaired`, `Resolve`, `Resolve<T>`, `AddPage`, `InsertPage`, `RemovePage`, `MovePage`, `ImportPages` (with optional
  `PdfImportOptions`, whose `InsertIndex` chooses the position), `AppendDocument` (with optional options),
  `CreateFormXObject`, `Save(Stream)`, `Save(string)`, `ToArray`, `GetXmpMetadata`, `GetXmpMetadataDocument`,
  `SetXmpMetadata` (text or `XDocument`), `RemoveXmpMetadata`, `FindXmpProperty`, `GetXmpProperties`, `SetXmpProperty`
  (custom XMP properties), and `Dispose`; the low-level access members `Trailer`, `Catalog`, `GetObject`, `AddObject`,
  and `SetObject` give documented access to the object graph (see *Low-Level Object Access* below)
- **Saving**: `PdfSaveOptions` (`Mode`, `CrossReferenceFormat`, `UseObjectStreams`, `CompressStreams`,
  `RemoveEncryption`, `Encryption` (a `PdfEncryptionOptions`), and `TrackedObjects`) and `PdfSaveResult` (`Length`,
  `StartOffset`, `CrossReferenceOffset`, `HasNewRevision`, `GetPositions`)
- **PdfPage**: `Index`, `ObjectId`, `Dictionary`, `MediaBox`, `CropBox`, `Rotation` (the three settable), `Resources`,
  `GetContentStreams()`, `GetContentData(long? maxBytes = null)`, `GetContentOperations(long? maxBytes = null)` and
  `ReadContentOperations(long? maxBytes = null)` (both returning an `IReadOnlyList<PdfContentOperation>`), `SetContent`
  (bytes or operations), `AppendContent`, `BeginContent`,
  `DisplayTransform`, `DisplayWidth`, `DisplayHeight`, `ToDisplay` (a `PdfPoint`, a rectangle, or a quadrilateral), and
  `GetAnnotations` (two overloads)
- **PdfPageSize**: the `Letter`, `Legal`, `A3`, `A4`, and `A5` media boxes
- **PdfDocumentInfo**, **PdfDate**, **PdfPoint**, **PdfRectangle**, **PdfQuadrilateral**, **PdfDisplayRectangle**, and
  **PdfRevision**: document information (settable, with the `PdfTrapped` state), date parsing and formatting, points
  (which convert implicitly from and to the tuple `(double X, double Y)`), rectangles (`PdfRectangle.FromSize` builds
  one from a corner and a size), transformed rectangles (the constructor and the four corners use `PdfPoint`),
  display-space rectangles, and revisions
- **Object model**: `PdfObject` and its derived types, `PdfObjectId`, `IPdfObjectResolver`, `PdfStream.Decode`,
  `PdfStream.Create`, `PdfString.FromText`, `PdfName.Of` (creates any name and shares the common ones), and
  `PdfStreamDecodeResult`; the predefined names of the standard (`/Type`, `/Kids`, and the others) are internal
  (`PdfNames`)
- **Fonts**: `PdfFont` (`BaseFontName`, `Metrics`, `CanEncode`, `Encode`, `MeasureWidth`, `GetKerning`, `GetAdvances`,
  `GetLineHeight`),
  `PdfStandardFont` (the 14 font properties, `Get`, and `Name`), `PdfStandardFontName`, `PdfEmbeddedFont` (`Load` from
  bytes, a span, a stream, or a path with a face index, `GetFaceCount`, `OutlineFormat`, `GlyphCount`, `UnitsPerEm`,
  `Weight`, `IsSubsettable`, `TryGetGlyphId`, `GetAdvanceWidth`, `GetGlyphKerning`), `PdfFontOutlineFormat`,
  `PdfFontMetrics`, and
  `PdfUnmappableCharacterHandling`; `PdfStandardFont.TryGetByName`; `PdfDocumentFont` (`Load`, `Fallback`, `Kind`,
  `IsComposite`, `BaseFontName`, `StandardFont`, `Dictionary`, `Descriptor`, `FontMatrix`, `IsVertical`,
  `IsSymbolic`, `Program`, `Type3CharProcs`, `Type3Resources`, `Type3BoundingBox`, `Warnings`, `ReadCode`,
  `ReadCodes`, `GetUnicode`, `GetCid`, `GetGlyphId`, `GetGlyphName`, `GetWidth`, `GetVerticalMetrics`,
  `GetType3CharProc`), `PdfDocumentFontKind`, `PdfFontDescriptor`, `PdfFontProgram` (`Kind`, `Stream`, `GetData`),
  `PdfFontProgramKind`, and `PdfCharacterCode`
- **Images**: `PdfImage` (`FromJpeg`, `FromJpeg2000`, `FromTiff`, `FromPng`, `FromPixels` with or without a separate
  alpha buffer, `Width`, `Height`, `BitsPerComponent`, `ColorSpace`, `HasAlpha`, `HasColorKeyMask`), `PdfPixelFormat`,
  and `PdfImageColorSpace`
- **Content**: `PdfContentBuilder` (graphics state, color, path, shape, text (`ShowText` takes its items as a
  `ReadOnlySpan<PdfTextItem>` `params` array), glyph run, image, form, graphics state, shading (`PaintShading`,
  `SetFillShading`, `SetStrokeShading`, `SetFillPattern`, `SetStrokePattern`),
  and marked content methods, `Finish`, `IsFinished`, `StateDepth`, `InTextObject`, `UnmappableCharacters`),
  `PdfMatrix`, `PdfColor`, `PdfTextItem`, `PdfExtGState` (with `SoftMask`), `PdfSoftMaskDefinition` (`None`, `Alpha`,
  `Luminosity`, `IsNone`, `Subtype`, `BoundingBox`, `Options`), `PdfSoftMaskOptions` (`ColorSpace`, `Backdrop`),
  `PdfShading` (`Axial`, `Radial`, `Kind`, `Start`, `End`, `StartRadius`, `EndRadius`, `Stops`, `ColorSpace`,
  `Options`, `HasTransparency`), `PdfGradientStop` (`Offset`, `Color`, `Opacity`), `PdfShadingOptions` (`ExtendStart`,
  `ExtendEnd`), `PdfShadingKind`, `PdfTilingPattern` (`Colored`, `BoundingBox`, `XStep`, `YStep`, `Matrix`),
  `PdfTilingPatternOptions` (`XStep`, `YStep`, `Matrix`),
  `PdfFormXObject` (`BoundingBox`, `Matrix`, `Group`,
  `IsFinished`, `Reference`, `BeginContent`), `PdfTransparencyGroup`, `PdfGlyphRun` (shaped glyph
  runs in glyph space units, with its offsets as `PdfPoint` values), and the enumerations `PdfDeviceColorSpace`,
  `PdfLineCap`, `PdfLineJoin`, `PdfFillRule`,
  `PdfTextRenderingMode`, `PdfContentPlacement`, and `PdfBlendMode`; `PdfContentParser` (`ReadOperations`, `Issues`,
  and the static `Parse` overloads, which return an `IReadOnlyList<PdfContentOperation>`), `PdfContentOperation`
  (`Operator`, `Operands`, `IsInlineImage`,
  `InlineImageParameters`, `InlineImageData`, `GetExpandedInlineImageParameters`, `Offset`, `CreateInlineImage`,
  and `Serialize`), `PdfContentIssue` (with `Location`, and the font and limit context `Font`,
  `FontResourceName`,
  `LimitName`, and `LimitValue` that the interpreter sets), and `PdfContentIssueKind`
- **Interpretation**: `PdfContentInterpreter` (`Run` for a page, with or without an initial transformation, `RunForm`,
  `Run` for an operation list, each also with a trailing `CancellationToken`, and `Options`), `PdfInterpreterOptions`
  (`SkipInvisibleText`, `InterpretType3Glyphs`, `OptionalContent`, `SkipHiddenOptionalContent`, `ReportOperations`,
  `MaxStateDepth`, `MaxFormDepth`, `MaxType3Depth`, `MaxOperations`, `MaxGlyphs`, `MaxImages`, `MaxShadings`,
  `MaxPathSegments`, `MaxIssues`, `MaxContentBytes`, `MaxContentValues`, `MaxFontBytes`), `PdfContentDevice`
  (`BeginContent`, `EndContent`, `ShowGlyph`, `PaintPath`, `Clip`, `PaintImage`, `PaintShading`, `BeginMarkedContent`,
  `EndMarkedContent`, `MarkPoint`, `BeforeOperation`, `AfterOperation`, `ReportIssue`, and the protected `RequestStop`),
  the event values, scopes, locations, marked content, `PdfGraphicsState`, `PdfColorState`, `PdfDashPattern`, `PdfPath`,
  `PdfPathSegment`, and `PdfPathSegmentKind`
- **Extraction**: `PdfTextExtractor` (`Extract`, also with a `CancellationToken`, `GetResult`, a content device,
  `ExtractAnnotationAppearances` for annotation text), the text-under-region helpers (`PdfPageText.GetLettersIn` and
  `GetTextIn`, `PdfLetter.IsIn`, `PdfOverlapRule`), `PdfTextExtractionOptions` (`IncludeInvisibleText`,
  `UnmappedCharacter`, `ApplyActualText`, `MaxTextLength`, `MaxIssues`, `HiddenText`, `MinimumVisibleFontSize`,
  `MinimumContrast`,
  `OptionalContent`, `AnnotationAppearances`), `PdfPageText` (`Letters`, `Text`, `IsTruncated`, `Issues`, `Statistics`,
  `AnnotationTexts`), `PdfTextStatistics` (`UnmappedGlyphCount`, `PrivateUseCount`, `HiddenGlyphCount`,
  `HiddenGlyphReasonCounts`, `UndeterminedGlyphCount`, `UndeterminedGlyphReasonCounts`, and `Empty`), `PdfLetter` (text,
  `HasUnicode`, `CharacterCode`, font, sizes, page-space and
  display-space geometry, rendering mode, colors, marked content, replacement text, location, `HiddenReasons` with
  `IsHidden` (a definite reason), `IsVisibilityUndetermined` (undetermined reasons only), `IsClippedOut`,
  `IsOutsideCropBox`, and `IsOptionalContentHidden`, `VisibleFraction`, and
  `SourceAnnotation`, `SourceAnnotationIndex`, and `SourceFieldName`), `PdfAnnotationText` (annotation, index, field
  name and field, text, source, rectangles) with `PdfAnnotationAppearanceKinds` and `PdfAnnotationTextSource`,
  `PdfIssue` (`Kind`, `Severity`, `Message`, and optional page, location, font, object, limit, count, and `Context`)
  with `PdfIssueKind` and `PdfIssueSeverity`, `PdfImageExtractor` (`Extract`, also with a `CancellationToken`,
  `GetResult`, `Issues`, a content device), `PdfImageExtractionOptions` (`IncludeUndrawnImages`, `OptionalContent`),
  `PdfPageImage` (source, names, parameters, masks, `DecodeArray`, `ComponentCount`, `Intent`, data, `Decode`,
  placement, bounds, location, and the hidden members of the letter; the typed `ColorSpace` of `PdfColorSpace` and its
  subclasses with `PdfColorSpaceFamily`, `SoftMaskImage`, `StencilMaskImage`, `ColorKeyMask`, and `Matte`;
  `PdfSeparationColorSpace` also gives its `TintTransform` and `PdfColorSpace` its `AlternateComponentCount` and
  `TryToAlternate`), and `PdfPageImageSource`
- **Functions**: `PdfFunction` (`Load`, `LoadAll`, `TryLoad`, `TryLoadAll`, `FunctionType`, `Domain`, `Range`,
  `InputCount`, `OutputCount`, and `Evaluate`; the sampled, exponential, stitching, and PostScript calculator functions
  are internal)
- **Structure**: `PdfStructureTree` (`Read`, also with a `CancellationToken`, `MarkInfo`, `IsPresent`, `IsTagged`,
  `Children`, `RoleMap`, `Namespaces`, counts, `IsTruncated`, `Issues`, `IsUsable`, `EnumerateElements`,
  `GetStandardType`, `GetClassAttributes`, `FindById`, `FindElement`), `PdfStructureReadOptions` (`MaxDepth`,
  `MaxNodes`), `PdfStructureElement` (types, kids, properties, inherited values, attributes and typed standard
  attributes, and `EnumerateElements`), `PdfMarkedContentReference`, `PdfObjectReference`, `PdfStructureAttribute`,
  `PdfStructureNamespace`, `PdfStructureContent` (`Link`, also with a `CancellationToken`, content of references and
  elements, text, reverse lookups, `Artifacts`, unreferenced content, `EmptyReferences`, `Coverage`, `Issues`),
  `PdfArtifact`, `PdfStructureCoverage`, `PdfLogicalStructure` (`Read`, `ReadPage`, also with a `CancellationToken`,
  `Elements`, `Pages`, `Coverage`, `IsTagged`, `IsUsable`, `IsTruncated`), `PdfLogicalElement` (types, `Children`,
  `Content`, `GetText`), `PdfLogicalContent`, `PdfLogicalPage` (with `Issues` and `Statistics`), and
  `PdfLogicalReadingOptions` (`MaxTextLength`, `MinimumCoverage`, `IncludeArtifacts`)
- **Structure writing**: `PdfDocument.StructureBuilder`, `PdfStructureBuilder` (`BeginElement` of a standard or a custom
  type, `DefineClass`, `DisplayDocumentTitle`, `TabOrderFollowsStructure`, `UntaggedContent`, `UntaggedContentIssues`,
  `EnablePdfUa`, `IsStarted`, `OpenElementCount`), `PdfStructureElementBuilder` (`BeginChild`, `End`, `Title`,
  `Language`, `AlternateDescription`, `ActualText`, `Expansion`, `Id`, `AddClass`, `SetAttribute`, the typed attribute
  properties `BoundingBox`, `Placement`, `TableScope`, `TableSummary`, and `ListNumbering`, `SetCellSpan`,
  `SetTableHeaders`, and `AddAnnotation`), `PdfContentBuilder.Tag` and `Artifact` (with `PdfMarkedContentScope`),
  `PdfPage.AddLinkAnnotation` (a URI or a destination), `PdfUaChecker.Check`, and the enumerations of the types,
  placements, table scopes, list numbering, artifacts, and untagged content handling
- **Annotations and links**: `PdfAnnotation` (`Subtype`, `Dictionary`, `ObjectId`, `Index`, `Rectangle`,
  `DisplayRectangle`, `Contents`, `Name`, `RawModificationDate`, `ModificationDate`, `Flags`, `IsMarkup`, `Title`,
  `Subject`, `PopupId`, `Popup`, `InReplyToId`, `InReplyTo`, `ReplyType`, `OptionalContent`, `IsOptionalContentVisible`,
  `GetAppearance`), `PdfAppearance` (stream, kind, state, box, matrix, rectangle, `FitMatrix`, `FormToPageMatrix`,
  `TransformedBox`) with `PdfAppearanceKind`, `PdfLinkAnnotation` (`Action`, `Destination`, `QuadPoints`),
  `PdfTextMarkupAnnotation` (`QuadPoints`), `PdfPopupAnnotation` (`ParentId`, `Parent`, `IsOpen`), `PdfTextAnnotation`
  (`IsOpen`, `Icon`, `State`, `StateModel`), `PdfFreeTextAnnotation` (`DefaultAppearance`, `RichText`, `Intent`,
  `Justification`), `PdfAnnotationReviewState` (from `PdfAnnotation.GetReviewState`), `PdfAnnotationFlags`, `PdfAction`
  (`Type`, `Dictionary`, `ObjectId`), `PdfUriAction` (`Uri`, `IsMap`), `PdfGoToAction` (`Destination`),
  `PdfRemoteGoToAction` and `PdfLaunchAction` (`FileSpecification`, `FileName`, `NewWindow`; remote `Destination`),
  `PdfNamedAction` (`Name`), `PdfDestination` (`Name`, `Kind`, `PageIndex`, `PageObjectId`, `Left`, `Top`, `Right`,
  `Bottom`, `Zoom`, `ExplicitDestination`, `IsResolved`), and `PdfDestinationKind`
- **Optional content**: `PdfDocument.OptionalContent` (never null; `IsPresent` is false without `/OCProperties`, and
  then there are no groups or issues and everything is visible), `PdfOptionalContent` (`IsPresent`, `Groups`,
  `DefaultConfiguration`,
  `AlternateConfigurations`, `Issues`, `FindGroup`, `IsOn`, `IsVisible`), `PdfOptionalContentGroup` (name, intents,
  usage, dictionary, object identifier, `IsOnByDefault`, `HasIntent`), `PdfOptionalContentUsage` (typed and raw),
  `PdfOptionalContentConfiguration` (base state, on, off, and locked lists, order, radio button groups, automatic
  states), `PdfOptionalContentContext` (`Default`, `ForPrint`, configuration, intent, event, automatic states), the
  records `PdfOptionalContentOrderItem` and `PdfOptionalContentAutoState`, and the enumerations
  `PdfOptionalContentEvent` and `PdfOptionalContentBaseState`; `PdfHiddenReasons` (every reason is definite or
  undetermined, the masks `Definite` and `Undetermined`) and `PdfHiddenTextHandling` of
  extraction
- **Forms**: `PdfDocument.Form` (never null; `IsPresent` is false without `/AcroForm`, and then there are no fields and
  no issues), `PdfForm` (`IsPresent`, `Fields`, `RootFields`, `TerminalFields`,
  `NeedAppearances`, `DefaultAppearance`, `Quadding`, `DefaultResources`, `SignatureFlags`, `FilledFieldCount`,
  `SignedFieldCount`, `IsTruncated`, `Issues`, `FindField`, `FindWidget`), `PdfFormField` (full and partial name, type,
  flags, parent, children, raw and text value, selected export and display values, options, checked state, export
  value, default value, tooltip, maximum length, default appearance, quadding, widgets), `PdfFormWidget` (field,
  page index, rectangle and display rectangle, flags, appearance and on-state, checked state, export value, captions,
  `GetAnnotation`), the record struct `PdfFormChoiceOption`, and the enumerations `PdfFormFieldType` and
  `PdfFormFieldFlags`; the issue kinds `FormDefect` and `AnnotationAppearance` of extraction
- **Embedded files**: `PdfDocument.EmbeddedFiles` (never null), `PdfEmbeddedFiles` (a read-only list of files with
  `Portfolio`, `IsTruncated`, `Issues`, and `Find`), `PdfEmbeddedFile` (source flags, name, tree name, page index,
  annotation, object identifier, file specification, stream, description, media type, relationship, stated and stored
  size, dates, checksum, collection item, `GetBytes(long? maxBytes = null)`, `OpenRead`, and `VerifyCheckSum`),
  `PdfPortfolio` (initial document, view, schema, and sort keys) with the record `PdfPortfolioField`, and the flags
  enumeration `PdfEmbeddedFileSources`; `PdfDocument.EmbeddedFileBuilder` with `PdfEmbeddedFileBuilder` (`Count`,
  `Names`, `Contains`, and `Add(fileName, data, options)`), `PdfEmbeddedFileOptions` (`MediaType`, `Description`,
  `CreationDate`, `ModificationDate`, `Relationship`, and `AssociatedPage`), and the enumeration
  `PdfAssociatedFileRelationship`; the issue kinds `EmbeddedFileDefect`, `MetadataDefect`, and `ImageDefect` of
  extraction
- **PDF/A output and checking**: `PdfDocument.EnablePdfA(PdfAConformance)` and `PdfDocument.PdfA` (PDF/A-3 levels only),
  the enumeration `PdfAConformance` (`A3a`, `A3b`, `A3u`, and `A1a`, `A1b`, `A2a`, `A2b`, `A2u`, `A4`, `A4e`, `A4f`,
  which are checked, not written), `PdfIccProfiles` (`SRgb`, the generated sRGB ICC profile, and `SRgbName`), and
  `PdfAChecker.Check(document, conformance)` with the record `PdfAIssue`, the enumeration `PdfAIssueKind`, and
  `PdfAIdentification.TryGetConformance`
- **Page labels and metadata**: `PdfDocument.PageLabels` (never null; `IsPresent` is false without labels, and then
  there are no ranges and no issues), `GetPageLabel`, `TryGetPageIndex`, and
  `PdfPage.Label`; `PdfDocument.SetPageLabels(IEnumerable<PdfPageLabelRange>)` and `RemovePageLabels()`; `PdfPageLabels`
  (a read-only list of `PdfPageLabelRange` records with `IsPresent`, `GetLabel`, `TryGetPageIndex`, `IsTruncated`, and
  `Issues`) and
  the enumeration `PdfPageLabelStyle`; `PdfDocument.Outline` (never null) with `PdfOutline` (a read-only list of
  top-level `PdfOutlineItem` objects with `TotalCount`, `Descendants()`, `IsTruncated`, and `Issues`; an item has
  `Title`, `Level`, `Children`, `Destination`, `Action`, `IsOpen`, `Color`, `Style`, `IsBold`, `IsItalic`, `PageIndex`,
  `Dictionary`, and `Descendants()`) and the enumeration `PdfOutlineItemStyles`; `PdfDocument.OutlineBuilder` with
  `PdfOutlineBuilder` (`Items`, `Count`, `ReplacesExisting`, `Replace()`, and `Add`) and `PdfOutlineItemBuilder`
  (`Title`, `Destination`, `Level`, `Children`, `IsOpen`, `Style`, `Color`, and `Add`), and `PdfDestinationTarget`
  (factories `Fit`, `FitBoundingBox`, `Position`, `FitWidth`, `FitHeight`, `FitBoundingBoxWidth`,
  `FitBoundingBoxHeight`, `FitRectangle`, and `Named`); `PdfDocument.Language`; `PdfDocument.GetXmpInfo` and
  `PdfXmpInfo` (Dublin Core, XMP Basic, and PDF schema properties, `PdfA` of type `PdfAIdentification`, `PdfUaPart`,
  `PdfUaRevision`, `IsWellFormed`, `IsTruncated`, and `Issues`); the issue kinds `MetadataDefect` and `ImageDefect` of
  extraction
- **Font inventory**: `PdfFontInventory.Read(PdfDocument, PdfFontInventoryOptions?, CancellationToken)` (static; a
  fresh, immutable snapshot, not cached) with `PdfFontInventory` (a read-only list of `PdfFontInventoryItem` objects
  with `AllEmbedded`, `IsTruncated`, and `Issues`), `PdfFontInventoryItem` (`Name`, `Kind` of the existing enumeration
  `PdfDocumentFontKind`, `IsEmbedded`, `IsSubset`, `IsStandard14`, `ObjectId`, `Dictionary`, and `PageIndexes`), and the
  record `PdfFontInventoryOptions` (`MaxFonts` and `MaxNodes`); the issue kind `FontDefect` and the limits
  `MaxFonts` and `MaxNodes` of `LimitReached`
- **JavaScript inventory**:
  `PdfJavaScriptInventory.Read(PdfDocument, PdfJavaScriptInventoryOptions?, CancellationToken)` (static; a fresh,
  immutable snapshot, not cached) with `PdfJavaScriptInventory` (a read-only list of `PdfJavaScript` objects with
  `Count`, `IsEmpty`, `IsTruncated`, and `Issues`; the assertion "no JavaScript" is `IsEmpty && !IsTruncated`),
  `PdfJavaScript` (`Location` of the enumeration `PdfJavaScriptLocation`, `Trigger`, `Name`, `PageIndex`, `FieldName`,
  `Source`, `IsSourceTruncated`, `IsChained`, and `ObjectId`), and the record `PdfJavaScriptInventoryOptions`
  (`MaxScripts`, `MaxSourceLength`, and `MaxNodes`); the issue kind `JavaScriptDefect` (value 27, code
  `javascript.defect`) and the limits `MaxScripts`, `MaxSourceLength`, and `MaxNodes` of `LimitReached`
- **Linearization**: `PdfDocument.Linearization` (`PdfLinearization?`: null when the file is not linearized; read on
  first access and cached; describes the file as it was opened) and the record `PdfLinearization` (`Version`,
  `FileLength`, `FirstPageObjectNumber`, `FirstPageIndex`, `PageCount`, `HasHintStream`, `HasMatchingFileLength`,
  `HasLaterRevisions`, and `IsValid`, which is true when the document was not repaired, the recorded length matches the
  file, and the file has exactly the two cross-reference sections of a linearized file in order; the library never
  writes a linearized file, so an incremental save of a linearized document makes it not valid and a full save drops it)
- **Viewer settings**: `PdfDocument.ViewerPreferences` (`PdfViewerPreferences`, never null, `IsPresent`; a live view of
  the catalog's `/ViewerPreferences` dictionary, not a snapshot) with nullable typed properties `HideToolbar`,
  `HideMenubar`, `HideWindowUI`, `FitWindow`, `CenterWindow`, `DisplayDocTitle`, `NonFullScreenPageMode`, `Direction`,
  `ViewArea`, `ViewClip`, `PrintArea`, `PrintClip`, `PrintScaling`, `Duplex`, `PickTrayByPdfSize`, `NumCopies`, and
  `EnforcePrintScaling` (null when the file does not say: missing, the wrong type, or an unknown value, which also gives
  a `MetadataDefect` warning in `Issues`), `GetPrintPageRanges()` and `SetPrintPageRanges(...)` (zero-based inclusive
  `PdfPageRange` values), `Dictionary` (the live dictionary), and setters that write the entry (null removes it);
  `PdfDocument.PageLayout` (`PdfPageLayout`) and `PdfDocument.PageMode` (`PdfPageMode`), not nullable, reading the
  specification's defaults (a single page, no panel) for a missing or unusable entry and writing the explicit name; the
  enumerations `PdfPageLayout`, `PdfPageMode`, `PdfNonFullScreenPageMode`, `PdfReadingDirection`, `PdfPageBox`,
  `PdfPrintScaling`, and `PdfDuplexMode`, and the record `PdfPageRange`
- **Exceptions**: `PdfException`, `PdfFormatException`, `PdfPasswordException`, and `PdfUnsupportedFeatureException`

| Interface | Direction | Format | Constraints |
| --- | --- | --- | --- |
| `PdfDocument.Open(Stream, ...)` | Inbound | PDF bytes from the stream's position | Readable stream; left open |
| `PdfDocument.Open(string, ...)` | Inbound | PDF file on disk | Non-empty path; file closed on return |
| `PdfDocument.Open(ReadOnlyMemory<byte>, ...)` | Inbound | PDF file bytes | Not copied; must not change |
| `PdfDocument` members | Outbound | Object model, pages, information, revisions | Not thread-safe; disposable |
| `PdfDocument.Save`, `ToArray` | Outbound | PDF file bytes; `PdfSaveResult` | Writable stream; left open |
| `PdfPage.GetContentData()` | Outbound | Decoded content bytes | Document not disposed |
| `PdfPage.GetContentOperations()` | Outbound | Editable operation list and issues | Never throws for syntax |
| `PdfPage.SetContent(operations)` | Inbound | Edited content operations | Page in a document |
| `PdfContentParser` | Inbound | Content bytes or a content stream | Read once; bounded |
| `PdfFont.Encode`, `MeasureWidth` | Outbound | Font codes; widths in points | Thread-safe; font data loaded once |
| `PdfEmbeddedFont.Load` | Inbound | TrueType or OpenType font or collection bytes, stream, or file | Copied; checked |
| `PdfDocumentFont.Load` | Inbound | A font dictionary of a document and its resolver | Never throws for font data |
| `PdfDocumentFont` lookups | Outbound | Codes, text, CIDs, glyph IDs, widths, descriptor, program | Thread-safe |
| `PdfContentInterpreter` runs | Inbound | A page, a form XObject, or operations | Not thread-safe; bounded |
| `PdfContentDevice` events | Outbound | Located drawing events and issues | In content order |
| `PdfTextExtractor.Extract` | Outbound | Letters, content-order text, and issues of a page | Never throws for content |
| `PdfImageExtractor.Extract` | Outbound | Images drawn by a page, data decoded on request | Never throws for content |
| `PdfDocument.GetXmpMetadata` | Outbound | XMP metadata as text or `XDocument` | DTDs refused; no resolver |
| `PdfDocument.SetXmpMetadata` | Inbound | Well-formed XML text or `XDocument` | Stored uncompressed UTF-8 |
| `PdfPage.GetAnnotations` | Outbound | Typed annotations, link targets, and issues | Never throws for annotation data |
| `PdfStructureBuilder`, `Tag` | Inbound | Elements, attributes, tagged content | Checked per call; all ended to save |
| `PdfPage.AddLinkAnnotation` | Inbound | A rectangle and a URI or a page | Checked per call |
| `PdfUaChecker.Check` | Outbound | PDF/UA problems of a document, by kind | Never throws for document data |
| `PdfImage` file factories | Inbound | JPEG, JPEG 2000, TIFF, or PNG bytes | Checked on creation |
| `PdfImage.FromPixels` | Inbound | Gray, RGB, or RGBA pixels; optional alpha buffer | Lengths must match size |
| `PdfContentBuilder` methods | Inbound | Drawing calls with fonts, images, forms | Checked per call; not thread-safe |
| `PdfContentBuilder.Finish` | Outbound | Content stream and resources of the page or form | Once; content complete |
| Exceptions | Outbound | `PdfException` hierarchy | Documented per member |

## Dependencies

PdfKitCore has no runtime OTS items and no Shared Packages: it is implemented exclusively against the .NET Base Class
Library (including `System.Security.Cryptography` for MD5, SHA-2, and AES), and its package references (analyzers,
including the public-API analyzer, SourceLink, SBOM generation, and API documentation) are private build-time assets
that do not flow to consumers. RC4 and
the Flate decoder are implemented in the library because the BCL either lacks them or does not report partial output of
damaged data. Writing uses the BCL's `ZLibStream` to compress and `SHA256` to derive file identifiers. The OTS tools
that build, test, and document the library never ship; they are the parts of the `Toolchain` described in *OTS
Integration Design* (`docs/design/ots.md`).

The library embeds third-party data, not code: Adobe's Core14 AFM files with Adobe's notice, and the Adobe Glyph List
and ITC Zapf Dingbats Glyph List (BSD-3-Clause), imported unmodified under `Fonts/thirdparty/` with a provenance
README. The build embeds gzip-compressed copies (about 153 KB instead of 706 KB per target framework) that decompress to
the identical bytes. The notice, the glyph lists, and the README are also packed into the package under
`licenses/thirdparty/` (see *Font Data Storage* in *Fonts*).

## Risk Control Measures

N/A - PdfKitCore is a general-purpose library with no safety-critical behavior requiring segregation for risk control
(IEC 62304 §5.3.3). Its security-relevant behavior is defensive reading of untrusted input: resource limits (nesting
depth 64, page tree depth 64, object load depth 32, a stack check at every level of every recursive walk, decoded output
512 MiB per filter (64 MiB for the public `GetDecodedData` and content methods unless the caller gives a limit) and at
most 16 filters per stream, joined page content 64 MiB by default, cached object streams 512 MiB, object stream decoding
4 GiB per document, parsed values 16 Mi units per document and per parsed content, name tree lookups 32 levels deep and
1,048,576 tree entries, XML parsing without DTDs or external resources, 4,096 operands per content operation, 64-byte
content operators, 1,000 recorded content issues, 8,388,608 entries per cross-reference section, the image data a PNG
header implies 512 MiB per image, interpretation limits of 256 saved graphics states and marked-content sequences, 32
nested form XObjects, 4 nested Type 3 glyphs, 50,000,000 operations, 1,000,000 glyphs, 100,000 images and shadings,
10,000,000 path segments, 10,000 issues, 64 MiB of decoded content, 8 Mi parsed content units, and 256 MiB of decoded
font streams per run, with work proportional to an operand done once per run and a font stream several fonts share
decoded once, font streams of 64 MiB per program, 16 MiB per CMap, and 1 MiB per CIDToGIDMap, and CMap blocks read entry
by entry), visited sets for every chain, a loading guard against self-referencing objects, and the rule that only
documented exception types escape. On output, the library never silently loses protection or data: encrypted documents
are saved only as an explicitly requested decrypted copy or protected anew, an incremental update writes the original
bytes unchanged, and objects that cannot be written or read are reported rather than dropped. These are design measures
within the library, not segregated items.

## Data Flow

**Opening path:**

1. **Input**: PDF file bytes from a stream, file, or memory, and an optional password
2. **Header**: the `%PDF-` header and version are found in the first 1024 bytes
3. **Cross-reference**: the sections are read from `startxref` back through `/Prev`; on failure, or when they lead to
   no catalog, the table is rebuilt by scanning the file
4. **Security**: an encryption dictionary named by the trailer is read and the password authenticated
5. **Output**: a `PdfDocument` with its versions, trailer, catalog, and revisions

**Object path:**

1. **Input**: an object identifier or a reference
2. **Lookup**: the cache, then the cross-reference table (free, missing, or stale entries give the null object)
3. **Parsing**: at the entry's offset (or where a scan finds it), or from the decoded object stream
4. **Decryption**: strings and streams of objects from the file body, with the object's key
5. **Output**: the cached object instance

**Page path:**

1. **Input**: the catalog's `/Pages` tree
2. **Walk**: kids in order, with inherited resources, media box, crop box, and rotation
3. **Output**: `PdfPage` instances; `GetContentData` loads, decodes, and joins the content streams on request

**Content operation path:**

1. **Input**: a page's joined content (`GetContentData`), a content stream, or content bytes
2. **Parse**: tokens become operands and operators; arrays and dictionaries are parsed as objects; inline images are
   delimited by a declared or computed length or by a scan for `EI`; defects are skipped and recorded as issues
3. **Edit**: the application changes the list of operations
4. **Output**: `PdfContentOperation.Serialize` writes the operations in the builder's syntax, and
   `PdfPage.SetContent(operations)` stores them as the page's one new content stream

**Interpretation path:**

1. **Input**: a page, a form XObject, or an operation list with resources, an initial transformation, and a device
2. **Read**: the page's or form's operations are parsed (the parser's issues are reported with their locations); fonts
   are decoded once per interpreter
3. **Execute**: each operation is passed to the device, its operands checked, and its operator executed against the
   graphics state, text matrices, current path, and marked-content stack; forms and Type 3 glyph procedures run nested
   with their own scope, resources, and transformation, within the depth and operation limits
4. **Output**: device events in content order — glyphs with code, text, CID, glyph ID, text rendering matrix, and
   page-space origin, advance, and box; painted and clipping paths in page space; images with still-encoded data and
   placement; shadings; marked content; and located issues

**Extraction path:**

1. **Input**: a page and the extraction options
2. **Interpret**: the page runs through a `PdfContentInterpreter` into the text or image extractor, a device
3. **Collect**: each glyph (outside Type 3 glyph procedures) becomes a letter with its geometry mapped to display space
   by `PdfPage.DisplayTransform`, and its text (or the outermost `/ActualText` span's replacement, once) is appended to
   the plain text; each image painted becomes a page image with its parameters and placement, inline color space
   names resolved through the resources of the drawing content
4. **Output**: `PdfPageText` (letters, text, and the extraction issues with the statistics of its unmapped glyphs) or
   the list of `PdfPageImage` (then the undrawn image resources when asked; the issues are read from the image
   extractor); `PdfPageImage.Decode` undoes the general-purpose filters on request. With a cancellation token the
   interpreter polls it while it runs, and a cancelled extraction throws `OperationCanceledException` instead of
   returning a result

**Structure path:**

1. **Input**: a document (or one page) and the reading options
2. **Read the tree**: `PdfStructureTree.Read` reads `/MarkInfo` and walks `/StructTreeRoot` within the depth and node
   limits, building elements with their roles, properties, and attributes and indexing the content references by page
3. **Link**: `PdfStructureContent.Link` extracts each page once (extraction path) and matches the letters and images,
   by their innermost artifact or MCID sequence, and the annotations with the page's references
4. **Order**: `PdfLogicalStructure` mirrors the tree, giving each element its content in kid order across pages
5. **Output**: logical elements with types, content, and text by the substitution rules; per-page coverage,
   artifacts, and unreferenced content; and the usability verdicts

**Tagged writing path:**

1. **Input**: the caller's elements (`BeginElement`, with explicit parents), the tagged drawing (`Tag` scopes in the
   content builders of pages and forms), artifacts, and annotations added to elements
2. **Number**: each tag takes the next marked-content identifier of its page or form and gives its element a kid (an
   identifier on the element's own page, otherwise a marked-content reference with its page and, for a form, its stream)
3. **Guard**: drawing outside any tag or artifact is allowed, recorded, or refused, as chosen
4. **Complete**: every save writes the parent tree (through the tree writer, reusing its objects), the ID tree, the
   role and class maps, the `/StructParents` keys, and the catalog and page entries of a tagged document; saving is
   refused while an element is open; for a document opened from a file the existing tree is appended to
5. **Output**: a document that the structure reader reads back as written, and that the PDF/UA checker can examine

**Metadata and annotation path:**

1. **Input**: the catalog's `/Metadata` stream, or a page's `/Annots` array
2. **Read**: the metadata is decoded through its filters and its text encoding, and parsed safely on request; each
   annotation entry is checked (dictionary, rectangle), typed by subtype, and placed in display space by
   `PdfPage.DisplayTransform`; link actions and destinations are resolved to page indexes through the page list, the
   `/Dests` dictionary, and the `/Names /Dests` name tree
3. **Output**: XMP text or an `XDocument`; the page's annotations with their relationships, and the skipped entries as
   issues
4. **Write**: new metadata becomes an uncompressed `/Type /Metadata /Subtype /XML` stream named by the catalog, saved by
   the editing path

**Editing path:**

1. **Input**: edits made in place to loaded objects, and objects added with `AddObject` or replaced with
   `SetObject`
2. **Tracking**: loading clears the modification flags of each object's containers; every container mutator sets its
   flag; added and replaced objects are kept in the change tracker's overlay, which `GetObject` consults first

**Page editing path:**

1. **Input**: a page operation (add, insert, remove, move) or an import of pages from another document
2. **Edit**: the page tree is changed in place; moved and imported pages receive their inherited attributes as their
   own entries; imported pages are deep-copied with shared objects copied once per source document, and the outline
   items, form fields, and structure that belong to imported pages are brought into the target's (a removed page takes
   them with it), as the import options choose
3. **Output**: the page tree with updated counts and a rebuilt page list

**Font path:**

1. **Input**: a standard font, or a TrueType or OpenType font loaded by the application, and a text, with a font size
   for measurement
2. **Load**: a standard font's embedded AFM file is parsed on its first use and its encoding, widths, and kerning
   tables are built; an embedded font is validated completely and licensed by its embedding permissions when loaded
3. **Output**: the font codes of the text (one byte per character, or two-byte glyph IDs for embedded fonts), its
   width or the line height in points, or the font objects added to a document; an embedded font's subset, widths,
   and ToUnicode map are completed when the document is saved

**Font decoding path:**

1. **Input**: a font dictionary of an existing document (for example from a page's `/Resources`) and the document
2. **Load**: the type, name, ToUnicode CMap, encoding or encoding CMap, descendant CIDFont, glyph map, widths,
   descriptor, and program stream are read, and the program's built-in encoding, charset, or character map; each
   defect becomes a warning and its default applies
3. **Output**: for each shown string, its character codes, and for each code its Unicode text, CID, glyph ID, glyph
   name, and widths; the font's descriptor, Type 3 entries, and program bytes on request

**Image path:**

1. **Input**: JPEG data, JPEG 2000 data, TIFF data, PNG data, or a pixel buffer
2. **Check**: JPEG markers are read up to the first scan; JPEG 2000 header boxes and the SIZ segment, and the first
   TIFF directory with its strips, are read without decoding; PNG chunks and the zlib header of the image data are
   checked, and the image data is joined without being inflated; pixel buffers are checked, alpha is separated, and
   samples and alpha are compressed. No pixel is decoded
3. **Output**: an immutable `PdfImage`, which adds its image XObject (and soft mask) to a document on request

**Content building path:**

1. **Input**: drawing calls on a `PdfContentBuilder` from `PdfPage.BeginContent` or `PdfFormXObject.BeginContent`
2. **Check and write**: each call is checked against the graphics object the content is in and against its operands,
   then written as content-stream syntax; text is encoded with the font in effect, and glyph runs are written as their
   glyph IDs with position adjustments and text rises, their cluster texts recorded for the font's ToUnicode map
3. **Resources**: the first use of a font, image, or graphics state adds its object to the document through the
   document's resource cache (once per document); every use names it in the page's or form's resources (once per
   page or form, never overwriting an existing name); a page that inherits its resources first gets a copy of its own
4. **Output**: on `Finish`, the page's content is replaced, or appended in its own `q` and `Q` with the existing
   content wrapped in `q` and `Q` (once, however often a session appends), or the form XObject stream is added to the
   document

**Full save path:**

1. **Input**: the document (as the resolver of its objects), its trailer and version, and the save options
2. **Plan**: the objects reachable from `/Root` and `/Info`, in breadth-first order, renumbered from 1
3. **Output**: header, objects (optionally packed into object streams), a classic table or a cross-reference
   stream, a trailer with a file identifier, and the end-of-file lines; a `PdfSaveResult` describing them

**Incremental save path:**

1. **Input**: the original file bytes, the newest section's offset and kind, the offset correction, the trailer, and
   the changes (added, replaced, and edited objects)
2. **Output**: the original bytes, the changed objects with their own numbers, a section of the original's kind with
   `/Prev` to the newest section, and the end-of-file lines; a `PdfSaveResult` describing them

## Design Constraints

- **Robustness**: Untrusted input must never hang, exhaust memory or the stack, or raise undocumented exceptions
- **Tolerance**: Damage is recovered where the intent is clear; otherwise `PdfFormatException` is thrown
- **Compliance**: All functionality must be traceable to requirements
- **Quality**: Zero warnings, full test coverage, complete documentation
- **Public API governance**: Every public change is recorded in `PublicAPI.Unshipped.txt` (analyzer errors enforce it),
  so the public surface cannot change unintentionally
- **Portability**: Compatible across supported .NET platforms
- **Forward compatibility**: Object instances are stable and mutable, revisions are recorded, and saves report the
  positions of written values, so that the signing step can build on the reader and writer
- **Output fidelity**: Saved files are read back by the library's own reader as a check; output is deterministic for
  the same document on the same runtime (only the platform compressor may differ between .NET versions)
- **Diagnostics and cancellation**: Extraction never fails for malformed content, so it reports what it could not read
  or had to cut short as `PdfIssue` values (bounded by an issue limit, with limits always reported); the methods that
  take a trailing optional `CancellationToken` (interpreter runs, extraction, structure reading and linking) end a long
  run with `OperationCanceledException` and no partial result, and cancellation is never reported as an issue

### Platform Support

The library targets the following frameworks, covering the supported modern .NET runtimes:

| Target Framework | Runtime / Environment |
| --- | --- |
| `net10.0` | .NET 10 LTS |
| `net11.0` | .NET 11 |

The library is supported on the following operating systems:

- **Windows** — primary developer and CI platform
- **Linux** — CI/CD and containerized environments
- **macOS** — developer workstations using Apple platforms

Portability is achieved by restricting the implementation exclusively to Base Class Library (BCL)
APIs available across all target frameworks. No platform-specific native interop, OS-specific
APIs, or framework-version-specific features are used.

### Integration Patterns

- **NuGet Packaging**: Standard .NET library packaging and distribution
- **CI/CD Integration**: Automated build, test, and quality validation
- **Requirements Traceability**: All features linked to passing tests
- **Review Management**: Systematic file review using ReviewMark patterns
