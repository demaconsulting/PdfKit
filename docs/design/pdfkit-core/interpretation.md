## Interpretation

![Interpretation Structure](InterpretationView.svg)

### Overview

The `Interpretation` subsystem executes content-stream operations (ISO 32000-2 §8 and §9) and reports what the content
draws. It is the common engine of text extraction, image listing, rendering, and content analysis: an application runs
a page (all its content streams), a form XObject, or any operation list with its resources through a
`PdfContentInterpreter`, and receives events on a `PdfContentDevice` of its own — glyphs with their decoded text,
codes, and page-space positions and boxes; painted and clipping paths in page space; images with their still-encoded
data and placement; shadings; the beginning and end of marked content, form XObjects, and Type 3 glyph procedures; and
every raw operation. Each event carries the graphics state in effect, the innermost open marked content, and the
location of its operation.

The subsystem lives in the `Interpretation/` source folder. Its consumer-facing types are in the root namespace
`DemaConsulting.PdfKit`; its internals are in `DemaConsulting.PdfKit.Interpretation`. It contains five units:

- **PdfContentInterpreter** — the public interpreter (`PdfContentInterpreter` in six partial files), its options
  (`PdfInterpreterOptions`), and the internal operator table (`OperatorTable` with its family, operand, and check
  types).
- **PdfContentDevice** — the public device base class and the event values it receives (`PdfContentScopeEvent`,
  `PdfGlyphEvent`, `PdfPathEvent`, `PdfClipEvent` with `PdfClipKind`, `PdfImageEvent`, `PdfShadingEvent`,
  `PdfMarkedContentEvent`, `PdfOperationEvent`), and the types the events carry (`PdfContentScope`,
  `PdfContentScopeKind`, `PdfContentLocation`, `PdfMarkedContent`).
- **PdfGraphicsState** — the public immutable graphics state, with `PdfColorState` and `PdfDashPattern`.
- **PdfPath** — the public path in page space (`PdfPath`, `PdfPathSegment`, `PdfPathSegmentKind`) and the internal
  `PathBuilder`.
- **TextPositioner** — the internal text matrices and the text arithmetic of ISO 32000-2 §9.4.

**Boundary.** Colors are passed through as the content states them, without conversion; shadings and functions are
not evaluated; image data is not decoded; glyph outlines are not read (glyph boxes come from the font's metrics);
glyphs are reported one at a time, without grouping into words or lines; the clipping region is not computed (clips
are reported as events). Page space is the space the initial transformation maps into: for a page run with the
identity, the page's default user space (y up, crop box and rotation not applied).

### Interfaces

**PdfContentInterpreter**: the public interpreter.

- *Type*: Public sealed partial class with a public constructor taking a device and optional options.
- *Role*: Provider, consumed by applications and by the devices of the Extraction subsystem.
- *Contract*: `Run(PdfPage)`, `Run(PdfPage, PdfMatrix)`, `RunForm(PdfStream, IPdfObjectResolver, PdfMatrix)`,
  `Run(IReadOnlyList<PdfContentOperation>, PdfDictionary?, IPdfObjectResolver, PdfMatrix)`, and `Options`.
- *Constraints*: Not thread-safe; one run at a time (a run started from a device throws
  `InvalidOperationException`). Throws only for null or invalid arguments, a disposed document
  (`ObjectDisposedException`), and exceptions of the device; malformed content is reported as issues. Decoded fonts
  are cached per interpreter, so one interpreter should run the pages of one document.

**PdfInterpreterOptions**: an immutable record of `SkipInvisibleText` (default false), `InterpretType3Glyphs` (true),
`ReportOperations` (true), `MaxStateDepth` (256), `MaxFormDepth` (32), `MaxType3Depth` (4), `MaxOperations`
(50,000,000), `MaxGlyphs` (1,000,000), `MaxImages` (100,000), `MaxShadings` (100,000), `MaxPathSegments`
(10,000,000), and `MaxIssues` (10,000), with `Default`.

**PdfContentDevice**: the public device base class.

- *Type*: Public abstract class with virtual methods that do nothing by default.
- *Role*: Consumer interface implemented by applications: `BeginContent`, `EndContent`, `ShowGlyph`, `PaintPath`,
  `Clip`, `PaintImage`, `PaintShading`, `BeginMarkedContent`, `EndMarkedContent`, `MarkPoint`, and `Operation`, each
  taking its event by `in` reference, and `ReportIssue` taking a `PdfContentIssue` whose `Location` is set.
- *Constraints*: Called on the running thread in content order; an exception from a device method ends the run.

**Event values and their types**: `PdfGlyphEvent`, `PdfPathEvent`, `PdfClipEvent`, `PdfImageEvent`,
`PdfShadingEvent`, `PdfMarkedContentEvent`, `PdfOperationEvent`, and `PdfContentScopeEvent` are readonly record
structs; `PdfContentScope`, `PdfMarkedContent`, `PdfGraphicsState`, `PdfColorState`, `PdfDashPattern`, and `PdfPath`
are immutable classes and records; `PdfContentLocation` and `PdfPathSegment` are readonly record structs. All are safe
to keep after the run.

**Consumed interfaces**:

- `PdfContentParser` and `PdfContentOperation` (Content subsystem) — the operations of pages
  (`PdfPage.GetContentOperations`), form XObjects, and Type 3 glyph procedures, and the parser's issues;
  `PdfContentIssue` and `PdfContentIssueKind` for reporting.
- `PdfMatrix` (Content subsystem) and the enumerations `PdfLineCap`, `PdfLineJoin`, `PdfFillRule`, and
  `PdfTextRenderingMode` — matrices and state values.
- `PdfDocumentFont` (Fonts subsystem) — code splitting, Unicode text, CIDs, glyph IDs, glyph names, widths, vertical
  metrics, descriptor metrics, the Type 3 font matrix, glyph procedures, resources, and bounding box;
  `PdfStandardFont` metrics for glyph boxes of standard fonts without descriptors.
- `PdfPage` (Document subsystem) — operations, resources, crop box, object identifier, and resolver of a page;
  `PdfRectangle` and `PdfQuadrilateral` for bounds and outlines.
- The object model (Objects subsystem) and `IPdfObjectResolver` — resources, dictionaries, streams, and references;
  `PdfStream.DecodeCompletely` decodes form and glyph procedure streams.

### Design

**Run.** Each `Run` resets the per-run state (graphics state stack, parsed-stream cache, operation counter, limit
flags), reports `BeginContent` for the root scope (a `Page` scope with the page and its crop box and `/Group`, a
`Form` scope, or an `Operations` scope), runs the operations, and reports `EndContent`. The page's operations are read
with `PdfPage.GetContentOperations`, so a page-level operation index is an index into that list; content that cannot
be decoded runs as empty content with an `UnreadableContent` issue.

**Execution.** One `ExecutionFrame` per running content stream holds what is not graphics state: its scope,
operations, resources, resolver, path builder, text positioner, text object flag, pending clip, glyph boxes for text
clips, marked-content stack and its base, compatibility depth, and the counters of saves and sequences beyond the
limits. For each operation the interpreter counts it against `MaxOperations`, reports it to `Operation`, looks it up in
`OperatorTable`, applies the operand rules (extra leading operands ignored, missing or mistyped ones skip the
operation), and dispatches by operator family to the partial file of that family. Unknown operators are passed through
and reported outside `BX`/`EX`.

**Graphics state.** `PdfGraphicsState` is immutable; every change creates a new record with `with`, and `q` pushes the
current instance on a stack shared by all frames. A frame records the stack depth at its start, so a `Q` cannot
restore below it (reported as `UnbalancedRestore`) and the frame's leftovers are popped when it ends. Saves beyond
`MaxStateDepth` are counted per frame, so their `Q` stays balanced. `gs` applies the tracked entries of the parameter
dictionary and keeps the dictionary.

**Text.** `TextPositioner` keeps Tm and Tlm per frame. Each string of `Tj`, `TJ`, `'`, and `"` is split into codes by
the current font; for each code the interpreter computes the text rendering matrix, the glyph box (horizontally 0 to
w0, vertically the font's descent to ascent, moved by the position vector for vertical writing), and the advance
(word spacing only for the single-byte code 32), reports the glyph, interprets a Type 3 glyph procedure, and moves Tm.
Fonts are decoded with `PdfDocumentFont.Load` once per interpreter, keyed by document and object identifier (or by
dictionary instance for direct fonts); a missing font is replaced by `PdfDocumentFont.Fallback`.

**Nested content.** A form XObject drawn by `Do` or a Type 3 glyph procedure runs in a new frame with its own scope
(linked to the invoking scope and operation index), CTM, and resources, after a cycle check against the active scope
chain and a depth check against `MaxFormDepth` or `MaxType3Depth`. Its operations are parsed once per run. The
invoking graphics state is restored afterwards, and marked content it left open is ended.

**Limits.** Saves and marked-content sequences beyond `MaxStateDepth`, forms beyond `MaxFormDepth`, Type 3 glyphs
beyond `MaxType3Depth`, cycles, and runs beyond `MaxOperations`, `MaxGlyphs`, `MaxImages`, `MaxShadings`, or
`MaxPathSegments` are reported once each (the five run limits stop the run with one `OperationLimitReached` naming the
limit, and every open content run still ends). Matrix products and transformed points that are not finite are refused
and reported, so hostile numbers never throw.

**Work bound.** The time and the memory of a run are bounded by counters that every execution of nested content
charges, because a fan-out of forms (each form drawing the next many times) multiplies the work of its leaf
exponentially from a file of a few kilobytes. Every device event type is covered:

- `Operation`: counted by `MaxOperations` (every operation and `TJ` element); the payload is one operation, shared with
  the parsed content.
- `ShowGlyph` and the Type 3 glyph procedure runs: counted by `MaxGlyphs` (every glyph, also skipped invisible ones);
  the payload has a fixed size, and its Unicode text is at most 256 code units (`CMap.MaxUnicodeLength`).
- `PaintPath` and `Clip`: counted by `MaxOperations`; their payloads together by `MaxPathSegments`, the segments of
  every path reported (painted paths, path clips, form bounding boxes, and text clips).
- `PaintImage`: counted by `MaxImages` (image XObjects and inline images); the payload refers to the image data, which
  is not copied.
- `PaintShading`: counted by `MaxShadings`; the payload refers to the shading object.
- `BeginContent` and `EndContent`: counted by `MaxOperations` (forms) and `MaxGlyphs` (glyph procedures); fixed size.
- `BeginMarkedContent`, `EndMarkedContent`, and `MarkPoint`: counted by `MaxOperations`; the payload refers to the
  property list.
- `ReportIssue`: counted by `MaxIssues`, then one `IssueLimitReached` (the stop of a run is always reported); one
  message each.

The glyph limit is needed because one operation can show a long string: a fan-out of forms whose leaf shows 2,000
glyphs gives 2,000,000 glyph events from about 5,000 operations. The default of 1,000,000 glyphs bounds the letters of a
text extractor (about 0.3 KB each) at roughly 0.3 GB, while staying far above real pages (a dense page shows tens of
thousands of glyphs, a large drawing or map a few hundred thousand). The image limit bounds the image list of an image
extractor (about 0.4 KB a record, 1.5 KB for an inline image, whose parameters are expanded per paint) at roughly
40 MB to 150 MB; a page of a bitmap (Type 3) font paints one image per glyph, a few thousand. The path segment limit
bounds what a device that keeps every path holds (a segment is about 72 bytes) at roughly 0.7 GB, above a detailed map
of a few million segments. The shading limit is set like the image limit, and the issue limit keeps a device that
records issues small; the parser's issues of a content stream are reported on its first execution in a run only, so a
form drawn many times reports them once. The path under construction is not counted until it is painted or clipped: it
holds at most one segment per operation of its own content stream, so it is bounded by the size of that stream.
The total text a device keeps is bounded by the text extractor (`PdfTextExtractionOptions.MaxTextLength`).

```mermaid
flowchart LR
    App[Application] --> Interpreter[PdfContentInterpreter]
    Interpreter --> Parser[PdfContentParser]
    Interpreter --> Font[PdfDocumentFont]
    Interpreter --> Positioner[TextPositioner]
    Interpreter --> Builder[PathBuilder]
    Interpreter --> State[PdfGraphicsState]
    Interpreter -->|events| Device[PdfContentDevice]
    Device --> App
```
