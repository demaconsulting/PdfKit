### PdfContentInterpreter

![Interpretation Structure](InterpretationView.svg)

#### Purpose

The `PdfContentInterpreter` unit executes content operations and reports what they draw. Its single responsibility is
the execution model of ISO 32000-2 §8 and §9: it tracks the graphics state, text matrices, current path, marked
content, and nested content runs, applies the operand rules to malformed content, and turns each operation into device
events with locations.

Source files: `src/DemaConsulting.PdfKit.Core/Interpretation/PdfContentInterpreter.cs` (runs, dispatch, issues,
resources, and the execution frame), `.GraphicsState.cs` (graphics state, `gs`, and color operators), `.Paths.cs`
(path construction, painting, and clipping), `.Text.cs` (text operators, glyph events, font cache, and Type 3 glyph
procedures), `.XObjects.cs` (`Do`, forms, images, inline images, shadings, and nested runs), `.MarkedContent.cs`
(marked content and compatibility sections), `PdfInterpreterOptions.cs`, and `OperatorTable.cs`.

#### Data Model

`PdfContentInterpreter` (public sealed partial class) holds:

- `_device` and `_options`: the device and the options, fixed at construction.
- `_fontsById` (`Dictionary<(IPdfObjectResolver, PdfObjectId), PdfDocumentFont>`) and `_fontsByDictionary`
  (`Dictionary<PdfDictionary, PdfDocumentFont>` by reference): the font cache, kept across runs.
- Per run: `_savedStates` (`Stack<PdfGraphicsState>`), `_state` (the current state), `_frame` (the running
  `ExecutionFrame`), `_parsedStreams` (parsed operations and issues of forms and glyph procedures by stream
  reference), the run counters `_operationCount`, `_glyphCount`, `_imageCount`, `_shadingCount`,
  `_pathSegmentCount`, and `_issueCount`, `_issueLimitReported`, `_stopped`, `_stateDepthReported`,
  `_markedContentDepthReported`, and `_running`.

`ExecutionFrame` (private sealed class), one per running content stream: `Scope`, `Operations`, `Resources`,
`Resolver`, `StateBaseDepth`, `MarkedContentBase`, `MarkedContent`, `Path` (`PathBuilder`), `Text` (`TextPositioner`),
`OperationIndex`, `InText`, `PendingClip` (`PdfFillRule?`), `TextClip` (glyph quadrilaterals), `ExcessSaves`,
`ExcessMarkedContent`, and `CompatibilityDepth`. `Operands` (private readonly struct) is the operand list after the
operand rules with typed accessors; `ParsedContent` and `NestedContent` (private records) carry parsed operations (with
an `IssuesReported` flag, so the parser's issues of a stream are reported once per run) and the parameters of a nested
run; `GlyphCode` (private record struct) one code being shown.

`PdfInterpreterOptions` (public sealed record): `SkipInvisibleText`, `InterpretType3Glyphs`, `ReportOperations`,
`MaxStateDepth`, `MaxFormDepth`, `MaxType3Depth`, `MaxOperations`, `MaxGlyphs`, `MaxImages`, `MaxShadings`,
`MaxPathSegments`, `MaxIssues`, and the static `Default`.

`OperatorTable` (internal static class) maps each of the 71 operators of ISO 32000-2 Table 50 (its 73 less `ID` and
`EI`, with `BI` standing for a whole inline image) to an `OperatorInfo` record: its `OperatorFamily` and operand
signature (`OperandKind`: number, name, string, array, property list), or the color component form (`sc`/`SC`: 1 to 4
numbers; `scn`/`SCN`: up to 32 numbers and an optional pattern name). `Check` returns an `OperandCheck` (valid, too
many, invalid) with the index of the first operand used.

Invariants: the frame's operation index is -1 outside an operation; `_savedStates.Count` never drops below the running
frame's base depth; the marked-content stack never ends a node below the frame's base; every `BeginContent` and
`BeginMarkedContent` has its end event, even when the run stops at a run limit; the run counters only grow during a
run and are reset when a run begins; at most one `OperationLimitReached` and one `IssueLimitReached` are reported per
run.

#### Key Methods

**Run(page[, initialTransform])**: creates a `Page` scope (with `Page` set), reads `page.GetContentOperations(out
issues)` (a `PdfException` becomes one `UnreadableContent` issue and empty content), and runs the root with the page's
resources, resolver (`PdfPage.Resolver`), crop box, and `/Group`.

**RunForm(form, resolver, initialTransform)**: creates a root `Form` scope and a placeholder frame (no operations)
holding the resolver, then `RunFormContent`.

**Run(operations, resources, resolver, initialTransform)**: refuses a list holding null, creates an `Operations` scope,
and runs the root.

**RunRoot / RunFrame / Step / Execute**: `RunRoot` sets the initial state (`Transform` = the initial transformation),
reports `BeginContent`, runs the frame, and reports `EndContent`. `RunFrame` reports the parser's issues with their
location on the content's first execution in the run, executes the operations until the end or the stop, ends marked
content left open (reporting it unless the run stopped), and pops the frame's leftover saves. `Step` counts the
operation with `TryCountOperation`, reports it to `Operation`, reports unknown operators outside compatibility sections,
applies `OperatorTable.Check`, and calls `Execute`, which dispatches by family. `TryCountOperation`, `TryCountGlyph`,
`TryCountImage`, `TryCountShading`, and `TryCountPathSegments` charge the run's counter of their limit through
`TryCount`; beyond `MaxOperations`, `MaxGlyphs`, `MaxImages`, `MaxShadings`, or `MaxPathSegments` it reports
`OperationLimitReached` (naming the limit), sets the stopped flag that ends every loop of the run, and returns false;
once stopped, it returns false without reporting. Every issue goes through `DeliverIssue`, which counts it against
`MaxIssues`; beyond the limit it reports one `IssueLimitReached` (with the location of the first issue dropped) and
drops the rest, except the stop of the run, which is always reported.

**Graphics state**: `q` pushes (beyond `MaxStateDepth` it counts `ExcessSaves` and reports `StateDepthExceeded` once);
`Q` decrements the excess count, or reports `UnbalancedRestore` at the frame's base, or pops. `cm` multiplies M × CTM
with `TextPositioner.TryMultiply`. `J` and `j` accept 0, 1, and 2; `d` needs an array of numbers. `gs` looks up
`/ExtGState` and applies the line entries, the transparency entries (`/SMask /None` clears the soft mask), the
overprint entries (`/OP` also sets the fill flag when `/op` is absent), and `/Font` (a font dictionary and size, with
no resource name), then keeps the dictionary as `LastExtGState`.

**Colors**: `CS`/`cs` resolve the space (device spaces and `Pattern` by name, others through `/ColorSpace`) and set
its initial color (0 per component of gray, RGB, Lab, indexed, and ICC-based spaces with `/N` from the profile;
0 0 0 1 for CMYK; 1 per colorant of Separation and DeviceN; none for patterns and unknown spaces); `SC`/`sc`/`SCN`/`scn`
replace the components of the current space; `G`/`g`/`RG`/`rg`/`K`/`k` set a device space and its components.

**Paths**: `m`, `re`, and lines and curves go to the frame's `PathBuilder` under the CTM; a line or curve without a
current point begins a subpath at its end point (`OperatorOutOfContext`); `h` closes the subpath. A painting operator
builds the path (closing it for `s`, `b`, `b*`), reports `PaintPath` when the path is not empty and the operator
fills or strokes, reports a pending `W`/`W*` as a `Path` clip, and clears the path. The segments of every painted path
and every clip (`ReportClip`: path clips, form bounding boxes, and text clips) are charged to `TryCountPathSegments`
before the event.

**Text**: `BT` resets the text matrices (a nested `BT` is reported); `ET` reports a `Text` clip of the glyph boxes
shown in clipping modes (`ET` without `BT` is reported). `Tf` selects a font through `GetFont` (the fallback for a
missing or non-dictionary resource); `Tr` accepts 0 to 7. Positioning and showing operators outside a text object are
reported and executed. `ShowArray` charges every element of a `TJ` array to `TryCountOperation` before showing a
string or applying an adjustment. `ShowString` charges every code to `TryCountGlyph`, then splits it from the string
with `PdfDocumentFont.ReadCode` and calls `ShowGlyph`, which
computes the displacement, reports the glyph unless it is invisible and skipped, records its box for text clips, runs a
Type 3 glyph procedure, and advances Tm. `TryCreateGlyphEvent` computes the box with `GetVerticalExtent` (Type 3:
`/FontBBox` × font matrix; else descriptor descent and ascent, else descriptor font bounding box, else standard font
metrics, else −0.2 to 0.8), moves it by (−vx, −vy) for vertical writing, maps it by the text rendering matrix, and
computes the page-space advance through the linear part of Tm × CTM. `GetFont` caches decoded fonts and reports a
font's first warning (with the count of the others) as a `FontError` when it is loaded.

**Type 3 glyphs** (`RunType3Glyph`): only for Type 3 fonts, with `InterpretType3Glyphs` set, and in modes other than
3 and 7. A missing procedure is a `FontError`; a procedure on the active scope chain is a `RecursiveForm`; nesting at
`MaxType3Depth` is a `RecursionDepthExceeded`. The procedure runs as a `Type3Glyph` scope (resource name = glyph name,
`Font` set) with CTM = font matrix × text rendering matrix and the font's `/Resources` (else the showing content's).

**XObjects**: `Do` looks up `/XObject`; images are reported by `PaintImage` (dictionary, data, placement = CTM, outline
of the unit square, `/ImageMask`); forms go to `DrawForm` (cycle and depth checks, then `RunFormContent`, which reads
`/Matrix` (identity when malformed), `/BBox`, `/Group`, and `/Resources`, computes /Matrix × CTM, and runs the form);
PostScript XObjects are ignored; other values are reported as `MissingResource`. `RunNested` parses the stream once
per run (`TryGetContent`), saves the invoking state, reports `BeginContent`, reports the bounding box clip of forms,
runs a frame whose base is the current stack depth and marked content, restores the invoking state, and reports
`EndContent`. Inline images are reported with their expanded parameters; `sh` reports the shading resource. Every
painted image (XObject or inline) is charged to `TryCountImage` before its event, and every shading found to
`TryCountShading`.

**Marked content**: `BMC`/`BDC` push a `PdfMarkedContent` node (property lists named by `BDC` resolved through
`/Properties`; beyond `MaxStateDepth` counted and reported once); `EMC` ends the innermost node of the frame or
reports `UnbalancedMarkedContent`; `MP`/`DP` report points. `BX`/`EX` count the compatibility depth (`EX` without `BX`
is reported). `d0` and `d1` are reported outside Type 3 glyph procedures.

#### Error Handling

The constructor throws `ArgumentNullException` for a null device and `ArgumentOutOfRangeException` for negative
limits; the run methods throw `ArgumentNullException` for null arguments, `ArgumentException` for an operation list
holding null, `InvalidOperationException` when a run is in progress, and `ObjectDisposedException` when the document
is disposed. Exceptions of the device propagate unchanged; the `finally` of each run resets the running flag, so the
interpreter stays usable. Every content defect is handled locally and reported to `ReportIssue` as a
`PdfContentIssue` with `Location`: operand mismatches, unknown operators, operators out of context, unbalanced
restores and marked content, missing resources (`PdfException` from the resolver included), font defects,
unreadable content streams (`PdfException` from decoding), cycles, depth limits, the run limits, and the issue limit.
Matrix products, transformed points, and glyph outlines that are not finite are refused with an `OperandMismatch` issue
rather than thrown.

#### Dependencies

- **PdfContentDevice**, **PdfGraphicsState**, **PdfPath**, **TextPositioner** — the units of the subsystem: events,
  state, paths, and text arithmetic.
- **PdfContentParser** and **PdfContentOperation** (Content subsystem) — operations of form XObjects and glyph
  procedures, issues, and inline image parameters; **PdfMatrix** and the graphics enumerations of
  **PdfContentBuilder** (Content subsystem) — matrices and state values.
- **PdfDocumentFont** and **PdfStandardFont** (Fonts subsystem) — decoded fonts and standard font metrics.
- **PdfPage** (Document subsystem) — page operations, resources, crop box, and resolver; `PdfRectangle` and
  `PdfQuadrilateral`.
- **PdfObject**, **PdfName**, **PdfString**, **PdfArray**, **PdfDictionary**, and **PdfStream** (Objects subsystem) —
  operands, resources, and content streams.
- **PdfException** — the exceptions of resolving and decoding, caught and reported.

#### Callers

- Applications — run pages, forms, and operation lists with their own devices.
- **PdfTextExtractor** and **PdfImageExtractor** (Extraction subsystem) — run pages through the interpreter in their
  `Extract` methods.
