## Content

![Content Structure](ContentView.svg)

### Overview

The `Content` subsystem builds the content streams of pages and form XObjects (ISO 32000-2 §7.8 and §8). It gives
applications a checked, fluent builder that writes graphics state, color, path, shape, text, image, form, transparency,
shading, and marked-content operators, refuses operators that are out of place or have invalid operands before anything
is written, and registers every font, image, form, graphics state, pattern, and shading that the content uses: each is
added to the document once and named in the resources of each page or form that uses it. Form XObjects, reusable content
painted on any number of pages, are built with the same builder. Shaped glyph runs, produced by the caller's own shaping
engine, are shown with embedded fonts at the positions the caller computed. Existing content is read the other way: a
tolerant parser turns content-stream bytes into content operations (an operator with its operands, or an inline image),
which applications edit as a list and write back in the builder's syntax. For Tagged PDF the builder also tags content
as content of structure elements, marks artifacts, and guards against content that is neither; the structure itself is
written by the StructureWriting subsystem.

The subsystem lives in the `Content/` source folder. Its consumer-facing types are in the root namespace
`DemaConsulting.PdfKit`; its internals are in `DemaConsulting.PdfKit.Content`. It contains twelve units:

- **PdfContentBuilder** — the public builder (`PdfContentBuilder` in seven partial files, one for tagging and one for
  shadings), with the
  value types it uses (`PdfColor`, `PdfDeviceColorSpace`, `PdfLineCap`, `PdfLineJoin`, `PdfFillRule`,
  `PdfTextRenderingMode`, `PdfTextItem`, and `PdfContentPlacement`), the tagging types `PdfMarkedContentScope`,
  `PdfArtifactType`, `PdfArtifactSubtype`, and `PdfArtifactEdges`, and the internal `IContentTarget` contract with the
  page or form it writes to.
- **PdfMatrix** — the public transformation matrix.
- **ContentWriter** — the internal syntax of content-stream operands and operators.
- **ResourceRegistry** — the internal naming of resources in one resource dictionary (`ResourceRegistry`), the
  internal per-document cache of resource objects (`DocumentResourceCache`), and the internal content target of
  streams that are neither pages nor forms of the caller (`StreamContentTarget`).
- **PdfExtGState** — the public graphics state parameter set for opacity, blend mode, and soft mask, with
  `PdfBlendMode`.
- **PdfSoftMaskDefinition** — the public soft mask (alpha, luminosity, or the mask that clears), drawn by a content
  callback, with `PdfSoftMaskOptions`.
- **PdfShading** — the public axial or radial gradient, with `PdfGradientStop`, `PdfShadingKind`, and
  `PdfShadingOptions`.
- **PdfTilingPattern** — the public colored tiling pattern, drawn by a content callback, with
  `PdfTilingPatternOptions`.
- **PdfFormXObject** — the public form XObject, with `PdfTransparencyGroup`.
- **PdfGlyphRun** — the public shaped glyph run, with its offsets as `PdfPoint` values and the internal layout segments.
- **PdfContentOperation** — the public content operation (operator and operands, or an inline image) and the
  serializer of operation lists.
- **PdfContentParser** — the public tolerant parser of content-stream bytes into operations, with the issues it
  records (`PdfContentIssue`, `PdfContentIssueKind`).

The subsystem does not know pages or documents: a page target (`PageContentTarget`, a part of the PdfPage unit of the
Document subsystem) and the form's own target implement `IContentTarget`, and the per-document cache receives the
document's "add object" callback and, once it exists, the document's structure builder. It tags content for the
structure elements the caller names, but builds no structure (the StructureWriting subsystem does) and infers none:
what each piece of content belongs to is the caller's to say. It parses existing content into operations but does not
interpret them (the Interpretation subsystem executes them with their graphics state, fonts, and positions), shape text
(glyph substitution, glyph positioning, and bidirectional reordering are the caller's), build font programs (the Fonts
subsystem does, when the cache completes the document's fonts), or raise the document version for features that need a
later one (transparency needs PDF 1.4, embedded OpenType font programs PDF 1.6; tagged content needs PDF 1.4 too).

### Interfaces

**PdfContentBuilder**: the public builder.

- *Type*: Public sealed partial class with an internal constructor taking an `IContentTarget`.
- *Role*: Provider, consumed by applications through `PdfPage.BeginContent` and `PdfFormXObject.BeginContent`.
- *Contract*: Fluent methods returning the builder for `q`/`Q` (`SaveState`, `RestoreState`), `cm` (`Transform`,
  `Translate`, `Scale`, `Rotate`), `w`, `J`, `j`, `M`, `d`, `gs`, `g`/`rg`/`k` and `G`/`RG`/`K` (`SetFillColor`,
  `SetStrokeColor`), `sh` (`PaintShading`), `cs`/`scn` and `CS`/`SCN` with the pattern color space (`SetFillShading`,
  `SetStrokeShading`), `cs`/`scn` and `CS`/`SCN` with a tiling pattern (`SetFillPattern`, `SetStrokePattern`), `m`, `l`,
  `c`, `v`, `y`, `h`, `re`, the shape helpers `RoundedRectangle`, `Ellipse`, and
  `Circle`, `S`, `s`, `f`, `f*`, `B`, `B*`, `b`, `b*`, `n`, `W`, `W*`, `BT`, `ET`, `Tf`, `Tc`, `Tw`, `Tz`, `TL`, `Tr`,
  `Ts`, `Td`, `TD`, `Tm`, `T*`, `Tj`/`TJ` (`ShowText` with optional kerning, or explicit `PdfTextItem` arrays, and
  `ShowGlyphs` for glyph runs), `'`, `"`, `Do` (`DrawImage`, `DrawForm`, in place or placed), `BMC`, `BDC` (property
  list or MCID), and `EMC`; `Tag(element)` and `Artifact(type, subtype, boundingBox, attached)`, which tag content for a
  structure element or mark an artifact and return a `PdfMarkedContentScope` that ends the sequence when disposed;
  `Finish()` stores the content once; `IsFinished`, `StateDepth`, `InTextObject`, and `UnmappableCharacters` report and
  configure state.
- *Constraints*: Not thread-safe. Misuse throws `InvalidOperationException` (state, and drawing outside any tag or
  artifact when the document's untagged-content handling is `Throw`), `ArgumentOutOfRangeException`,
  `ArgumentException` (also an element of another document), or `ArgumentNullException` (operands) before anything is
  written; registration and `Finish` throw `ObjectDisposedException` once the document is disposed.

**PdfFormXObject**: the public form XObject.

- *Type*: Public sealed class with an internal constructor; created by `PdfDocument.CreateFormXObject`.
- *Role*: Provider, consumed by applications and drawn by `PdfContentBuilder.DrawForm`.
- *Contract*: `BoundingBox`, `Matrix`, `Group`, `IsFinished`, `Reference`, and `BeginContent()` (once); the builder it
  returns can tag content with `Tag`, which gives the form marked-content references for the structure tree.
- *Constraints*: Belongs to one document; must be finished before it is drawn; a form with tagged content must be
  painted exactly once, directly on a page.

**PdfGlyphRun**: the public shaped glyph run.

- *Type*: Public sealed class with a public constructor taking the glyph IDs and the optional text, clusters,
  advances, and offsets (`PdfPoint`), all in glyph space units (1/1000 em).
- *Role*: Provider, consumed by applications that shape text and by `PdfContentBuilder.ShowGlyphs`.
- *Contract*: `GlyphIds`, `Text`, `Clusters`, `Advances`, `Offsets`, `Count`, and `MaxClusterTextLength`; internally
  `GetGlyphTexts()` and `Layout(fontWidths)`.
- *Constraints*: Checked completely when created (argument exceptions); immutable and thread-safe.

**PdfMatrix**, **PdfColor**, **PdfTextItem**, **PdfExtGState**, **PdfTransparencyGroup**, **PdfSoftMaskOptions**, and
the enumerations: immutable public values with value equality, checked when they are created.

**PdfSoftMaskDefinition**: the public soft mask.

- *Type*: Public sealed class with a private constructor; the static `None` and the factories `Alpha(boundingBox,
  draw)` and `Luminosity(boundingBox, draw, options)`.
- *Role*: Provider, consumed by applications through `PdfExtGState.SoftMask` and `PdfContentBuilder.SetGraphicsState`.
- *Contract*: `IsNone`, `Subtype`, `BoundingBox`, and `Options`; the callback runs at most once per document (again
  after a failure, which is rolled back), on the
  calling thread, when a graphics state with the mask is first applied and before anything is written, on a builder
  that PdfKit finishes when the callback does not; its group is a separate content stream with its own resources.
- *Constraints*: Immutable and thread-safe as far as the callback is; the callback must not tag content, use the mask it
  draws, or use objects of another document (`InvalidOperationException`).

**PdfShading**: the public gradient.

- *Type*: Public sealed class with a private constructor; the static factories `Axial(start, end, stops, options)` and
  `Radial(startCenter, startRadius, endCenter, endRadius, stops, options)`.
- *Role*: Provider, consumed by applications through `PdfContentBuilder.PaintShading`, `SetFillShading`, and
  `SetStrokeShading`.
- *Contract*: `Kind`, `Start`, `End`, `StartRadius`, `EndRadius`, `Stops` (`PdfGradientStop`: `Offset`, `Color`,
  `Opacity`), `ColorSpace`, `Options` (`PdfShadingOptions`: `ExtendStart`, `ExtendEnd`), and `HasTransparency`;
  internally the shading dictionary with its color function and the luminosity soft mask of the stop opacities.
- *Constraints*: Validated completely when created (argument exceptions); immutable and thread-safe; a shading with
  stop opacity cannot be a fill or stroke color.

**PdfTilingPattern**: the public tiling pattern.

- *Type*: Public sealed class with a private constructor; the static factory `Colored(boundingBox, draw, options)`.
- *Role*: Provider, consumed by applications through `PdfContentBuilder.SetFillPattern` and `SetStrokePattern`.
- *Contract*: `BoundingBox`, `XStep`, `YStep`, and `Matrix`, with `PdfTilingPatternOptions` (`XStep`, `YStep`,
  `Matrix`); the callback draws the cell at most once per document (again after a failure, which is rolled back), on the
  calling thread, when the pattern is first
  used and before anything is written, on a builder that PdfKit finishes when the callback does not; the cell is a
  separate content stream with its own resources, so it can use paths, text, images, forms, gradients, soft masks, and
  other patterns. Internally the pattern stream (`/PatternType 1`, `/PaintType 1`, `/TilingType 1`).
- *Constraints*: Immutable and thread-safe as far as the callback is; the callback must not tag content, use the
  pattern it draws, or use objects of another document (`InvalidOperationException`); uncolored patterns are not
  supported.

**PdfContentParser**: the public parser of existing content.

- *Type*: Public sealed class with a public constructor taking the decoded content (`ReadOnlyMemory<byte>`).
- *Role*: Provider, consumed by applications, by `PdfPage.GetContentOperations` (Document subsystem), and by later
  steps that interpret content.
- *Contract*: `ReadOperations()` (lazy, single pass, once), `Issues` (grows while reading, at most 1,000), and the
  static `Parse(ReadOnlyMemory<byte>)` and `Parse(PdfStream, IPdfObjectResolver?)`, which return a new
  `IReadOnlyList<PdfContentOperation>` (a caller that edits copies it into a list), and
  `ParseWithIssues(ReadOnlyMemory<byte>)`, which returns the list and the issues as a
  `PdfReadResult<IReadOnlyList<PdfContentOperation>, PdfContentIssue>`.
- *Constraints*: Never throws for malformed content; throws `PdfFormatException` only when the value budget is
  exceeded (or the stack runs low); not thread-safe.

**PdfContentOperation**: the public content operation.

- *Type*: Public sealed class with a public constructor `(string operator, params ReadOnlySpan<PdfObject> operands)`
  and the factory `CreateInlineImage(PdfDictionary, ReadOnlyMemory<byte>)`.
- *Role*: Provider, consumed by applications and by `PdfPage.SetContent(IEnumerable<PdfContentOperation>)`.
- *Contract*: `Operator`, `Operands`, `IsInlineImage`, `InlineImageParameters` (as written), `InlineImageData`,
  `GetExpandedInlineImageParameters()`, `Offset` (-1 when created), the static `Serialize(IEnumerable<…>)`, and
  `ToString()`.
- *Constraints*: Immutable (operand objects are shared, not copied); the constructor refuses operators and operands
  that would not read back the same (`ArgumentException`).

**PdfContentIssue** and **PdfContentIssueKind**: an immutable record of one defect (`Kind`, `Message`, `Offset`,
`OperationIndex`) and the enumeration of defect kinds, of which the parser reports `SyntaxError`, `UnexpectedToken`,
`OperandsWithoutOperator`, `TooManyOperands`, `OperatorTooLong`, and `InlineImageEndNotFound`; the other kinds
describe defects found when content is interpreted.

**IContentTarget**: the internal contract between the builder and the page or form it writes to.

- *Type*: Internal interface with `ResourceCache`, `Owner` (the `PdfPage` or `PdfFormXObject` the content is for, which
  tagging numbers marked content by and tells apart), `GetResources()` (the target's `ResourceRegistry`, created on
  first use), and `WriteContent(byte[])`.
- *Role*: Consumed by `PdfContentBuilder`; implemented by `PageContentTarget` (Document subsystem), by the form's
  nested target, and by `StreamContentTarget` (the group of a soft mask and the cell of a tiling pattern, with an owner
  that is neither a page nor a form).

**DocumentResourceCache**: the internal per-document cache, created lazily by `PdfDocument` with its `AddObject`
callback and handed to its pages and forms. Its `Structure` property (`PdfStructureBuilder?`) is set when the document
creates its structure builder and gives content builders access to it. `CompleteFonts(Action<PdfObjectId, PdfObject>
setObject)` completes every font the document has used, in first-use order; `PdfDocument` calls it before saving and
before its pages are imported.

**Consumed**: `PdfFont` (`MapText`, `GetKerning`, `GetCodeBytes`, `CreateResource`), `PdfFontResource` (`Reference`,
`RecordUse`, `Complete`), and `PdfEmbeddedFont` (`GlyphCount` and `GetGlyph`, for glyph runs) from the *Fonts*
subsystem; `PdfImage.AddTo` from the *Images* subsystem;
`PdfStructureBuilder` and `PdfStructureElementBuilder` (marked-content identifiers, the untagged-content handling, and
tagged forms) from the *StructureWriting* subsystem;
`ObjectSerializer.FormatReal` and `ObjectSerializer.ToBytes` from the *Writing* subsystem; `Lexer`, `Token`, and
`ObjectParser` (`ParseObject`, `CostOf`, `ValueBudget`, `MaxNestingDepth`) from the *Parsing* subsystem; the object
model and `PdfStream` decoding from the *Objects* subsystem; `PdfRectangle` from the PdfPage unit of the *Document*
subsystem.

### Design

**Validation state machine.** The builder tracks the graphics object of ISO 32000-2 §8.2 Figure 9 it is in:

```mermaid
stateDiagram-v2
    [*] --> PageLevel
    PageLevel --> Path: m, re, shape helpers
    Path --> Path: m, l, c, v, y, h, re
    Path --> ClipPending: W, W*
    Path --> PageLevel: S, s, f, f*, B, B*, b, b*, n
    ClipPending --> PageLevel: painting operator
    PageLevel --> Text: BT
    Text --> PageLevel: ET
```

Special graphics state (`q`, `Q`, `cm`) and XObjects (`Do`) are allowed at page level only; general graphics state,
colors, text state, `gs`, and marked content at page level and in a text object; text positioning and showing only in a
text object. Every method checks the state and its operands first and writes afterwards, so a refused call leaves the
content unchanged. The builder also keeps a stack of the tracked graphics state at each open `q` (the font in effect and
the text rise, both part of the graphics state), so text can be shown only when `Tf` has set a font that `Q` has not
undone and glyph runs know the rise to return to, and a stack of open
marked-content sequences, each marked with whether it was begun inside the current text object. `Finish` refuses an
open path, a pending clip, an open text object, an open `q`, or an open sequence, and then hands the bytes to the
target once.

**Syntax.** `ContentWriter` writes one operator per line with operands separated by single spaces. Numbers use
`ObjectSerializer.FormatReal` (invariant, plain decimal, ten decimal places) with a trailing `.0` removed; names,
strings, and property lists are serialized by `ObjectSerializer.ToBytes`, so escaping is identical to object syntax.

**Text.** `ShowText` maps the text to glyphs with the font in effect (`PdfFont.MapText`, substituting or rejecting
characters the font cannot encode), records the glyphs with the font's resource, and writes the glyph codes. With
kerning, the text is split wherever `PdfFont.GetKerning` is non-zero and written as `TJ` with the negated kerning value
between the runs (`[(A) 70 (V)] TJ` for Helvetica), so the drawn width equals `MeasureWidth` with kerning. Embedded
fonts are encoded and written the same way with two-byte glyph ID codes; only the replacement-text decision depends on
the font. With an embedded font, whose ToUnicode map holds one text per glyph (the first recorded in the document), the
operator is wrapped in `/Span <</ActualText (text)>> BDC … EMC` when the recorded texts of the glyphs, in the order
shown, do not give the shown text back: a glyph shared by two characters (a space and a no-break space), a glyph
mapped earlier to another text (for example by a glyph run), or a `.notdef` substitute for a character the font lacks,
whose original character stays extractable this way. The rule is the one glyph runs use, applied by the same helper.
Standard fonts are read back through their encoding and never get a span. Word spacing (`Tw`) applies only to the
one-byte code 32 (ISO 32000-2 §9.3.3) and so does not affect text in embedded fonts.

**Glyph runs.** `ShowGlyphs` shows a `PdfGlyphRun` with the embedded font in effect, whose two-byte codes are glyph
IDs; with a standard font it is refused. The builder checks every glyph ID against the font's glyph count, makes each
glyph with `PdfEmbeddedFont.GetGlyph` carrying the text the run gives it (the cluster text on the first glyph of each
cluster), lays the run out with the glyphs' widths (`PdfGlyphRun.Layout`), records the glyphs with the font's
resource, and writes each segment as `Tj` or as `TJ` with the layout's adjustments. The other glyphs of a multi-glyph
cluster carry no text; the font's ToUnicode map maps them to no text unless they received a text elsewhere in the
document. When the run has a text that the ToUnicode map would not give back (the recorded texts of its glyphs, in the
order shown, differ from it: a glyph without text, a right-to-left run in visual order, or a glyph mapped earlier to
another text), the run is also wrapped in a `/Span` marked-content sequence whose `/ActualText` is the run's whole
text, which readers that support replacement text extract instead. Vertical offsets use the text rise:
a segment with offset *y* is preceded by `Ts` at the tracked rise plus *y* × font size / 1000, and the tracked rise is
written again after the run. The rise starts at 0, which is right for page content (isolated from earlier content);
in a form XObject the rise of the drawing content is unknown and also taken as 0, a documented limitation.

```mermaid
flowchart LR
    Run[PdfGlyphRun] -->|glyph texts| Glyphs[PdfEmbeddedFont.GetGlyph]
    Glyphs -->|widths| Layout[PdfGlyphRun.Layout]
    Glyphs -->|RecordUse| Resource[font resource: subset and ToUnicode]
    Layout -->|segments| Writer[Ts, Tj or TJ]
```

**Font completion.** Every page and form of a document records the glyphs it shows in the one font resource the cache
holds for each font, so an embedded font's resource knows every glyph of the document. `CompleteFonts` asks each
resource, in the order the fonts were first used, to write its final objects through the callback.

**Resources.** A resource is first made an object of the document by `DocumentResourceCache`: fonts through
`PdfFont.CreateResource` and images through `PdfImage.AddTo`, keyed by instance, and graphics states through
`PdfExtGState.ToDictionary`, keyed by value, and shadings through `PdfShading.ToDictionary`, keyed by instance (a
shading pattern by instance and matrix); forms are already objects of their document. `ResourceRegistry` then names the
reference in the target's category dictionary (`/Font`, `/XObject`, `/ExtGState`, `/Pattern`, and `/Shading`) with the
prefix `F`, `Im`, `Fm`, `GS`, `P`, or `Sh`: a reference the category already holds keeps its name, and a new one gets
the first `{prefix}{n}` the category does not hold. A page target first makes sure the page has a resource dictionary of
its own (copying inherited resources), so registering never changes other pages.

**Soft masks.** A `PdfSoftMaskDefinition` is a drawing independent of any document, so the cache draws it when a
document first uses it: `GetGraphicsState` of a state with a mask calls `GetSoftMaskGroup`, which runs the mask's
callback with a `PdfContentBuilder` over a `StreamContentTarget`, adds the group form (`/Subtype /Form`, the mask's
`/BBox`, always its own `/Resources`, and an isolated transparency group, with `/CS` for a luminosity mask) through
the document's callback, and returns its reference; the graphics state dictionary then holds `/SMask <</Type /Mask /S
… /G group [/BC …]>>`, or `/SMask /None` for the clearing mask. The group is cached per mask instance, so every state,
page, and form of the document shares it, and an in-progress set refuses a mask that uses itself. Because the stream
target's owner is neither a page nor a form, the builder in the callback can neither tag nor trigger the untagged
guard: the group is part of the graphics state, not of the page's content. The mask is evaluated in the user space in
effect when `gs` is applied, so a soft mask follows the current transformation matrix of the state that applies it.

**Shadings.** A `PdfShading` is also a document-independent value, added to a document by the cache on first use:
`GetShading` adds the shading dictionary (`/ShadingType 2` or `3`, the device `/ColorSpace`, `/Coords`, a direct
`/Function`, and `/Extend`) once per shading instance, and `GetShadingPattern` adds
`<</Type /Pattern /PatternType 2 /Shading … [/Matrix …]>>` once per shading instance and matrix. The color function
comes from the stops: pieces for the parts before the first stop, between stops, and after the last stop, each an
exponential function with exponent 1, joined by a stitching function with strictly increasing bounds when there are
several (a hard edge leaves no piece of zero length). `PaintShading` checks the state, notes the drawing for the
untagged-content guard, adds the shading (and, for stop opacity, the graphics state), names them in `/Shading` and
`/ExtGState`, and writes `/Sh1 sh`, or `q /GS1 gs /Sh1 sh Q` for stop opacity: a shading has no alpha, so the opacities
become a luminosity soft mask whose group paints a DeviceGray shading with the same geometry and the opacities as gray
levels over the bounding box `[-32767 -32767 32767 32767]`, which the shading creates once and which the cache draws
once per document like any other mask. `SetFillShading` and `SetStrokeShading` write `/Pattern cs /P1 scn` (uppercase
for the stroke); a pattern's matrix maps pattern space to the default coordinate system of the page or form, not to the
current transformation matrix, which the builder does not track, so the matrix parameter says it explicitly. A shading
with stop opacity is refused as a color, because the mask would apply to every later object and is in the coordinate
system of the `gs` operator, not of the pattern. Setting a color is not drawing for the guard; the painting that uses
it is.

**Tiling patterns.** A `PdfTilingPattern` is a drawing independent of any document, so the cache draws its cell when a
document first uses it: `GetTilingPattern` runs the callback with a `PdfContentBuilder` over a `StreamContentTarget`
(finishing the builder when the callback did not), keeps the drawn resources and content once per pattern instance, and
adds one pattern stream per instance and matrix (`/PatternType 1 /PaintType 1 /TilingType 1 /BBox /XStep /YStep
/Resources`, and `/Matrix` as the pattern's own matrix followed by the matrix of the use, left out for the identity),
which share the drawn cell and its resource dictionary. The cell always has a resource dictionary of its own, so what it
uses (also gradients, soft masks, and nested patterns) is registered there and not in the page's. An in-progress set
refuses a cell that uses its own pattern, directly or through another one; like a mask group the cell can neither tag
nor trigger the untagged-content guard. `SetFillPattern` and `SetStrokePattern` write `/Pattern cs /P1 scn` (uppercase
for the stroke) with the same pattern-space rule as shading patterns: the matrix maps pattern space to the default
coordinate system of the page or form. Filling or stroking with the pattern is the drawing the guard sees.

**Forms.** A `PdfFormXObject` owns its resource dictionary and its target. `Finish` adds the stream
`<</Type /XObject /Subtype /Form /BBox … /Matrix … /Resources … /Group …>>` through the document's cache callback; the
form then has a reference and can be drawn by any builder of the same document (identified by the cache instance),
including other forms. The stream is stored unfiltered and compressed by the save.

**Placement.** `DrawImage(image, x, y, width, height)` and `DrawForm(form, x, y)` write `q`, the placing `cm`, `Do`,
and `Q`, so the placement does not leak into later content.

**Tagging.** `Tag(element)` asks the document's structure builder (`DocumentResourceCache.Structure`) for the next
marked-content identifier of the target's `Owner`, the page or form, and writes the element's structure type with it as
`/P <</MCID 0>> BDC … EMC`; the structure builder records the kid in the element in call order, so one element can be
tagged on several pages and in forms. A form's builder does the same: the element gets a marked-content reference that
is completed with the form's stream and page when the document is saved, so a tagged form must be finished, painted
exactly once, and directly on a page (`DrawForm` tells the structure builder where it is painted). `Artifact` writes
`/Artifact BMC` or `/Artifact <<…>> BDC` with the type, subtype, bounding box, and attached edges. Both return a
`PdfMarkedContentScope`, whose disposal ends the sequence and which must be disposed in the reverse order of beginning.
A sequence that is an artifact or has an `/MCID` is covering; the builder counts the covering sequences that are open.

```mermaid
flowchart LR
    Tag[Tag element] -->|next MCID of page or form| Structure[PdfStructureBuilder]
    Structure -->|kid: MCID or MCR| Element[structure element]
    Tag -->|BDC with MCID| Writer[ContentWriter]
    Artifact -->|BMC or BDC| Writer
    Draw[painting, text, image, form] -->|no covering sequence| Guard[untagged-content guard]
    Guard -->|Report or Throw| Structure
```

**Untagged-content guard.** Every painting operator except `n`, `PaintShading`, every text-showing call, `DrawImage`,
and `DrawForm` of a form without tagged content notes the drawing before it is written. When no covering sequence is
open and the document's untagged-content handling is not `Allow`, the structure builder records one issue for the page's
content builder (`Report`) or the builder throws before anything is written (`Throw`). Content builders of forms are
exempt; a form with tagged content is its own tag. Tagging is the caller's statement of what content belongs to: the
subsystem checks that such statements are consistent, not that they are right.

**Parsing existing content.** `PdfContentParser` reads tokens with the Parsing subsystem's `Lexer`: numbers,
strings, names, and `true`/`false`/`null` become operands directly, arrays and dictionaries are read by `ObjectParser`
from their opening delimiter, and every other keyword ends an operation. Every value is charged to an
`ObjectParser.ValueBudget`, so the memory of parsed operations is bounded like that of a document's objects. Lexical
defects are recorded as `PdfContentIssue`s and skipped (see *PdfContentParser*), so a damaged page still yields its
readable operations. An inline image (`BI … ID … EI`) is one operation; the end of its data is found by a declared
length, a computed length, or a scan for an `EI` that is followed by content.

```mermaid
flowchart LR
    Bytes[content bytes] -->|tokens| Lexer
    Lexer -->|scalars, keywords| Parser[PdfContentParser]
    Parser -->|arrays, dictionaries| ObjectParser
    Parser -->|defects| Issues[PdfContentIssue list]
    Parser -->|operations| List[List of PdfContentOperation]
    List -->|edit| List
    List -->|Serialize| Writer[ContentWriter]
    Writer -->|bytes| Page[PdfPage.SetContent]
```

**Writing operations back.** `PdfContentOperation.Serialize` writes each operation through `ContentWriter.Operation`,
the same writer the builder uses, so edited content has the builder's syntax: one operation per line, integers as
written, reals in plain decimal with their decimal point, and object syntax for names, strings, arrays, and
dictionaries. Inline images are written as `BI`, one parameter per line, `ID`, a space, the data, and `EI` on a line
of its own. Parsing the written bytes gives the same operations again; comments and white space are not kept, and
content written by the builder parses and re-serializes to the identical bytes.
