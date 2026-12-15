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

- **PdfContentInterpreter** — the public interpreter (`PdfContentInterpreter` in seven partial files), its options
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

**Boundary.** Colors are passed through as the content states them, without conversion; shadings and functions are not
evaluated; image data is not decoded; glyph outlines are not read (glyph boxes come from the font's metrics); glyphs are
reported one at a time, without grouping into words or lines; the clipping region is not computed as a path (clips are
reported as events, and the page-space bounds of their intersection are tracked in the graphics state); optional content
is evaluated against the document the run's resolver is, and what it hides is flagged (and skipped when asked), not
removed from the default events. Page space is the space the initial transformation maps into: for a page run with the
identity, the page's default user space (y up, crop box and rotation not applied).

### Interfaces

**PdfContentInterpreter**: the public interpreter.

- *Type*: Public sealed partial class with a public constructor taking a device, optional options, and an optional
  shared `PdfInterpreterCache`.
- *Role*: Provider, consumed by applications and by the devices of the Extraction subsystem.
- *Contract*: `Run(PdfPage, PdfMatrix? = null, CancellationToken = default)`,
  `RunForm(PdfStream, IPdfObjectResolver, PdfMatrix? = null, PdfDictionary? inheritedResources = null, CancellationToken = default)`,
  `Run(IReadOnlyList<PdfContentOperation>, PdfDictionary?, IPdfObjectResolver, PdfMatrix? = null, CancellationToken = default)`,
  and `Options`; a null transformation is the identity. Issues the interpreter creates carry context for consumers: a
  limit issue names its limit (`PdfContentIssue.LimitName` and `LimitValue`), and a font issue carries the font and its
  resource name (`Font`, `FontResourceName`). `PdfInterpreterOptions.OptionalContent` (a `PdfOptionalContentContext`,
  the default context when null) and `SkipHiddenOptionalContent` (false by default, which keeps the events of
  `0.1.0-beta.1`) control the evaluation of `/OC`; events, marked-content nodes, and scopes carry
  `IsOptionalContentHidden`, glyph and image events `IsClippedOut`, and `PdfGraphicsState` the `ClipBounds` and
  `IsClipEmpty` of the clip.
- *Constraints*: Not thread-safe; one run at a time (a run started from a device on the same instance throws
  `InvalidOperationException`; a device that needs a nested run creates a second interpreter that shares a
  `PdfInterpreterCache`). Throws only for null or invalid arguments, a disposed document (`ObjectDisposedException`),
  exceptions of the device, and `OperationCanceledException` when the token of the run is cancelled (never an issue; the
  runs still open are ended first, innermost first, as for a requested stop); malformed and hostile content, fonts
  included, is reported as issues. A token is thread-safe, the interpreter is not. Decoded fonts and the font streams
  they read are cached per interpreter, or per `PdfInterpreterCache` when interpreters share one, so one interpreter (or
  one cache) should run the pages of one document.

**PdfInterpreterBudget** and **PdfRunStatistics**: the render-wide budget and the per-run consumption.

- *Type*: `PdfInterpreterBudget` is a public sealed class created from a `PdfInterpreterOptions` (its limits are the
  totals) or from explicit totals (each defaults to unlimited); `PdfRunStatistics` is a public readonly record struct of
  eight `long` counts (content bytes, content values, font bytes, operations, glyphs, images, shadings, path segments).
- *Role*: Provider. `PdfInterpreterOptions.SharedBudget` (null by default) names the budget every interpreter of a
  render draws on; `PdfContentInterpreter.Statistics` reports what the latest run charged; the budget reports `Limits`,
  `Consumed`, and `Remaining` as `PdfRunStatistics`.
- *Contract*: Every interpreter configured with a budget charges it for everything it charges its own run limits for.
  The effective limit is the smaller of the run limit and what is left of the budget, so the run limits still apply. A
  spent budget behaves as a spent run limit (the same issue kinds, codes, and `LimitName`), with the budget's total as
  `LimitValue`.
- *Constraints*: Thread-safe: each counter is a `long` that is reserved with a compare-and-swap loop, never below zero,
  so interpreters on several threads never consume more than the totals; work that is refused is not charged. The three
  reads are consistent per counter, not across counters while runs are in progress. A font is charged once, to the run
  that loads it into a `PdfInterpreterCache`, so interpreters that share a budget must share the cache for that to hold.

**PdfInterpreterCache**: the public cache of decoded fonts that interpreters share.

- *Type*: Public sealed class with a parameterless constructor; its storage is internal.
- *Role*: Provider of shared decoded fonts, passed to the constructor `PdfContentInterpreter(device, options, cache)`
  (added after 0.1.0-beta.1; its `cache` parameter has no default, so `new PdfContentInterpreter(device)` and
  `new PdfContentInterpreter(device, null)` keep selecting the constructor with a private cache).
- *Constraints*: Not thread-safe: one cache per thread; interpreters that share it run nested (inside a device
  callback) or one after another, never at the same time on different threads. It belongs to the documents whose fonts
  it holds.

**PdfInterpreterOptions**: an immutable record of `SkipInvisibleText` (default false), `InterpretType3Glyphs` (true),
`ReportOperations` (true), `MaxStateDepth` (256), `MaxFormDepth` (32), `MaxType3Depth` (4), `MaxOperations`
(50,000,000), `MaxGlyphs` (1,000,000), `MaxImages` (100,000), `MaxShadings` (100,000), `MaxPathSegments` (10,000,000),
`MaxIssues` (10,000), `MaxContentBytes` (64 MiB; 256 MiB in 0.1.0-beta.1), `MaxContentValues` (8,388,608 value units),
and `MaxFontBytes` (256 MiB), with `Default`. `ResetGroupTransparency` (default true) selects whether transparency group
forms start with the transparency of the invoking content reset (added after 0.1.0-beta.1).

**PdfContentDevice**: the public device base class; a device calls the protected `RequestStop` to end the current run.

- *Type*: Public abstract class with virtual methods that do nothing by default.
- *Role*: Consumer interface implemented by applications: `BeginContent`, `EndContent`, `ShowGlyph`, `PaintPath`,
  `Clip`, `PaintImage`, `PaintShading`, `BeginMarkedContent`, `EndMarkedContent`, `MarkPoint`, `BeforeOperation`,
  `AfterOperation`, `SaveState`, and `RestoreState`, each taking its event by `in` reference, and `ReportIssue` taking a
  `PdfContentIssue` whose `Location` is set.
- *Constraints*: Called on the running thread in content order; an exception from a device method ends the run.

**Event values and their types**: `PdfGlyphEvent`, `PdfPathEvent`, `PdfClipEvent`, `PdfImageEvent`, `PdfShadingEvent`,
`PdfMarkedContentEvent`, `PdfOperationEvent`, `PdfStateEvent`, and `PdfContentScopeEvent` are readonly record structs
(`PdfStateEventCause` is an enumeration); `PdfContentScope`, `PdfMarkedContent`, `PdfGraphicsState`, `PdfColorState`,
`PdfDashPattern`, and `PdfPath` are immutable classes and records; `PdfContentLocation` and `PdfPathSegment` are
readonly record structs. All are safe to keep after the run.

**Consumed interfaces**:

- `PdfContentParser` and `PdfContentOperation` (Content subsystem) — the operations of pages
  (`PdfPage.GetContentOperations`), form XObjects, and Type 3 glyph procedures, and the parser's issues;
  `PdfContentIssue` and `PdfContentIssueKind` for reporting.
- `PdfMatrix` (Content subsystem) and the enumerations `PdfLineCap`, `PdfLineJoin`, `PdfFillRule`, and
  `PdfTextRenderingMode` — matrices and state values.
- `PdfDocumentFont` (Fonts subsystem) — code splitting, Unicode text, CIDs, glyph IDs, glyph names, widths, vertical
  metrics, descriptor metrics, the Type 3 font matrix, glyph procedures, resources, and bounding box, loaded through
  the internal `PdfDocumentFont.StreamCache` with a font budget; `PdfStandardFont` metrics for glyph boxes of standard
  fonts without descriptors.
- `PdfPage` (Document subsystem) — operations, resources, crop box, object identifier, and resolver of a page;
  `PdfRectangle` and `PdfQuadrilateral` for bounds and outlines.
- The object model (Objects subsystem) and `IPdfObjectResolver` — resources, dictionaries, streams, and references;
  `PdfStream.DecodeCompletely` decodes form and glyph procedure streams.

### Design

**Run.** Each `Run` resets the per-run state (graphics state stack, parsed-stream cache and the other per-run caches,
counters, content budgets, limit flags, and the device's stop request), reports `BeginContent` for the root scope (a
`Page` scope with the page and its crop box and `/Group`, a `Form` scope, or an `Operations` scope), runs the
operations, and reports `EndContent`. The page's content is decoded and parsed as `PdfPage.GetContentOperations` does
(so a page-level operation index is an index into that list), but charged to the run's content limits; content that
cannot be decoded or parsed runs as empty content with an `UnreadableContent` issue.

**Execution.** One `ExecutionFrame` per running content stream holds what is not graphics state: its scope, operations,
resources, resolver, path builder, text positioner, text object flag, pending clip, glyph boxes for text clips,
marked-content stack and its base, compatibility depth, and the counters of saves and sequences beyond the limits. For
each operation the interpreter counts it against `MaxOperations`, reports it to `BeforeOperation`, looks it up in
`OperatorTable`, applies the operand rules (extra leading operands ignored, missing or mistyped ones skip the
operation), and dispatches by operator family to the partial file of that family. Unknown operators are passed through
and reported outside `BX`/`EX`.

**Graphics state.** `PdfGraphicsState` is immutable; every change creates a new record with `with`, and `q` pushes the
current instance on a stack shared by all frames. A frame records the stack depth at its start, so a `Q` cannot
restore below it (reported as `UnbalancedRestore`) and the frame's leftovers are popped when it ends. Saves beyond
`MaxStateDepth` are counted per frame, so their `Q` stays balanced. `gs` applies the tracked entries of the parameter
dictionary, read once per dictionary in a run, and keeps the dictionary.

**State events.** Every `q` and `Q`, and the unwinding of a frame, is reported to the device as `SaveState` or
`RestoreState` with a `PdfStateEvent` (also when `ReportOperations` is off), after the interpreter acted, so the event
tells what it did. `Depth` is the size of the stored stack after the event (shared by all frames, so a form's depth
includes the invoking content's saved states); `State` is the state in effect after the event (for a restore that popped
a state, the restored one; for a frame-end restore, the saved state popped, which the interpreter also makes the current
state, so after the unwinding of a run's root content the state of its `EndContent` is the state before the first
unbalanced `q`; otherwise the unchanged state). The mirroring rule for a device: push when a save is `IsStored`, pop
when a restore is `IsApplied`, ignore the rest.

| Case | Event | `IsStored` | `IsApplied` | `Depth` |
| --- | --- | --- | --- | --- |
| `q` within `MaxStateDepth` | `SaveState` | true | false | grows by 1 |
| `q` beyond `MaxStateDepth` (counted in `Frame.ExcessSaves`) | `SaveState` | false | false | unchanged |
| `Q` matching a stored `q` | `RestoreState` | false | true | shrinks by 1 |
| `Q` canceling a save that was not stored | `RestoreState` | false | false | unchanged |
| `Q` without a `q` in the same content (`UnbalancedRestore`) | `RestoreState` | false | false | unchanged |
| End of a frame with states left saved | `RestoreState` per state, `FrameEnd` | false | true | shrinks by 1 each |

The frame-end restores come innermost first, at operation index -1 of the frame's content, after the marked content the
frame left open is closed and before `EndContent` of the run.
Forms and Type 3 glyph procedures are not state events: the interpreter restores the invoking state after the nested
content, which a device sees as `EndContent`.

**Text.** `TextPositioner` keeps Tm and Tlm per frame. Each string of `Tj`, `TJ`, `'`, and `"` is split into codes by
the current font; for each code the interpreter computes the text rendering matrix, the glyph box (horizontally 0 to
w0, vertically the font's descent to ascent, moved by the position vector for vertical writing), and the advance
(word spacing only for the single-byte code 32), reports the glyph, interprets a Type 3 glyph procedure, and moves Tm.
Fonts are decoded with `PdfDocumentFont.Load` once per cache, keyed by document and object identifier (or by
dictionary instance for direct fonts), through the cache's `StreamCache`, so a font stream several fonts share is
decoded and read once per cache. The cache is the interpreter's own unless the interpreter was created with a shared
`PdfInterpreterCache`. The budget of the run (`MaxFontBytes`, kept by the interpreter, not by the cache) is set on the
cache's stream cache only while this interpreter loads a font, and the previous budget is restored afterwards, so a
second interpreter that runs from a device callback with the same cache has its own budget and cannot reset the budget
of the run it was started from; the font streams first decoded in a run are charged to it, and to the shared
`PdfInterpreterBudget` when the options name one. A font loaded without a
stream the budget refused is reported once (`FontError`, naming `MaxFontBytes`) and removed from the font cache when the
next run of any interpreter that uses the cache begins, so it loads again with that run's budget. A missing font is
replaced by `PdfDocumentFont.Fallback`.

**Text clip.** Glyphs shown in rendering modes 4 to 7 are collected per text object as their glyph events; at `ET` they
are reported as one `Clip` event of kind `Text` whose `Path` holds one rectangle per glyph (the glyph quad, an estimate
from the font's metrics) and whose `Glyphs` list holds the events themselves, in order, for a renderer that has the
glyph outlines. Clips of other kinds have no `Glyphs`.

**Nested content.** A form XObject drawn by `Do` or a Type 3 glyph procedure runs in a new frame with its own scope
(linked to the invoking scope and operation index), CTM, and resources, after a cycle check against the active scope
chain and a depth check against `MaxFormDepth` or `MaxType3Depth`. Its operations are parsed once per run. The
invoking graphics state is restored afterwards, and marked content it left open is ended.

**Resources.** Every scope holds the resources its content runs with (`PdfContentScope.Resources`, with inheritance
applied: a form's own `/Resources` else the invoking content's, a Type 3 font's else the invoking content's; a root
started from an operation list holds the `resources` argument) and the document that resolves them (`Resolver`), so a
device reads a named resource with `GetResource` instead of replicating which dictionary is active. The interpreter
decides the effective resources when it creates the scope, and builds the execution frame from the scope, so both hold
the same dictionary. A pattern named by `scn` or `SCN` is looked up in the `/Pattern` resources at that moment and
kept in `PdfColorState.Pattern`.

**Clip tracking.** The page-space bounds of the intersection of all clips applied so far live in the graphics state
(`PdfGraphicsState.ClipBounds`, and `IsClipEmpty` when the intersection has no area), so that `q`, `Q`, the end of a
form (the state is restored after nested content), and frame-end restores give the right clip to every event without
separate bookkeeping. `ReportClip` — used by `W` and `W*` at the painting operator that ends the path, by a form's
bounding box, and by the text clip at `ET` — first intersects the bounds of its path (control points of curves included,
so the box only over-covers) with the state, whether or not the clip is inside hidden optional content and before the
path segment limit is checked, then reports the event with the state after the intersection. A path without points
(`W n` with nothing built) leaves the clip unchanged; a clip with no area, or that does not overlap the current clip,
makes it empty, and an empty clip stays empty until the state is restored. `PdfGraphicsState.IsOutsideClip` tells
whether a box is entirely outside (touching or overlapping is inside), and `PdfGlyphEvent.IsClippedOut` and
`PdfImageEvent.IsClippedOut` apply it to the bounds of the glyph and the image. **Approximation:** the clip is its
axis-aligned bounds, not its exact path, so a rotated or non-rectangular clip can leave a glyph in the corner of the box
"inside"; text clips contribute the union of the glyph boxes.

**Optional content.** At the start of a run the interpreter takes the optional content of the document its resolver is
(`resolver as PdfDocument`, which covers pages, forms run directly, and operation lists run with the document; any other
resolver has none, so nothing is hidden) and the context of `PdfInterpreterOptions.OptionalContent` (the default context
when null). A `BDC` with the tag `/OC` evaluates its property list (a group or a membership dictionary, named or inline)
and gives the new `PdfMarkedContent` node `IsOptionalContentHidden`, inherited from the enclosing node. A form XObject's
`/OC` entry is evaluated when the form is drawn (or run directly) and gives its `PdfContentScope`
`IsOptionalContentHidden`, which a form drawn in hidden content also has (and child scopes inherit); an image XObject's
own `/OC` is evaluated when it is painted. Every glyph, path, clip, image, and shading event carries
`IsOptionalContentHidden` (the scope or the innermost marked-content node is hidden, or the image's own `/OC`). A group
or membership dictionary is evaluated once per run (a cache keyed by the dictionary's identity). **Skipping.** With
`SkipHiddenOptionalContent` the glyph (and its Type 3 procedure), path painting, image, and shading events of hidden
content are not delivered and a hidden form is not run; operations, marked-content events, clip events and their effect
on the state, the glyphs a text clip collects, and the text advance are always delivered, so the state stays exact.
Approximations: marked content nested deeper than `MaxStateDepth` is not tracked, so its optional content is not
evaluated; the optional content of annotation appearance streams is not run by the interpreter.

**Soft masks and transparency groups.** A soft mask set by `gs` is a `PdfSoftMask` (`PdfGraphicsState.SoftMask`)
with the CTM of the `gs` operator, because the mask is evaluated in the coordinate system current when it was set and
later `cm` operators change `PdfGraphicsState.Transform`; the raw dictionary is `PdfGraphicsState.RawSoftMask`.
A form whose `/Group` has the subtype `/Transparency` starts with fill and stroke alpha 1, blend mode
`/Normal`, and no soft mask (ISO 32000-2 §11.6.6), because a renderer composites the group as a whole with the
invoking values; the scope event of every nested content run carries the invoking state, and the scope the group's
flags and color space. `PdfInterpreterOptions.ResetGroupTransparency` turns the reset off.

**Uncolored content.** The color operators of a Type 3 glyph procedure after `d1` and of the root form run of an
uncolored tiling pattern cell (`/PaintType 2`) are ignored without an issue, as the standard defines for content that
takes the color of its use.

**Limits.** Saves and marked-content sequences beyond `MaxStateDepth`, forms beyond `MaxFormDepth`, Type 3 glyphs beyond
`MaxType3Depth`, cycles, and runs beyond `MaxOperations`, `MaxGlyphs`, `MaxImages`, `MaxShadings`, or `MaxPathSegments`
are reported once each (the five run limits stop the run with one `OperationLimitReached` naming the limit, and every
open content run still ends); streams beyond `MaxContentBytes` or `MaxContentValues` are skipped as unreadable, and font
streams beyond `MaxFontBytes` are not read. Matrix products and transformed points that are not finite are refused and
reported, so hostile numbers never throw. An issue about a limit that has an option (`MaxOperations`, `MaxGlyphs`,
`MaxImages`, `MaxShadings`, `MaxPathSegments`, `MaxIssues`, `MaxFontBytes`) carries the option's name and value as
`PdfContentIssue.LimitName` and `LimitValue`, and the issue about a font with defects carries the font and its resource
name, so consumers do not parse messages.

**Cancellation.** The run methods that take a `CancellationToken` poll it where the interpreter does work that can be
large: when the run begins (a token already cancelled throws before any event, leaving the interpreter idle), at the
start of every content stream (page, form, and Type 3 glyph procedure, so fan-outs of cheap forms are covered), every
64 units of work (each operation, each element counted with `TryCountWork`, and each shown glyph), and before a font
load. A single filter decode and a single font parse cannot be interrupted. Cancellation throws
`OperationCanceledException`;
it is not an issue and is not swallowed, events already delivered stay delivered, and the end events of the open runs
are not delivered. The run's `finally` resets the token and the interpreter can run again.

**Work bound.** A fan-out of forms (each form drawing the next many times) multiplies every execution of its leaf
exponentially from a file of a few kilobytes. The interpreter therefore bounds three things: how many times anything
happens in a run (the run limits), the work and payload of each execution (done once per object and shared, or bounded
per item), and what a run decodes and keeps across all its streams (the content and font limits). The limits bound
counts, not bytes; the memory of a run follows from the counts and the payload of each counted item.

- `MaxOperations` (50,000,000) counts every operation executed, every `TJ` element, and, when first read in the run,
  the elements of a dash array and the entries of an inline image's parameters. It bounds every event not counted
  below.
- `MaxGlyphs` (1,000,000) counts every glyph, also skipped invisible ones, and with it the Type 3 glyph procedure runs.
- `MaxImages` (100,000) and `MaxShadings` (100,000) count the images (XObject and inline) and shadings painted; an
  image is counted before anything else is done for it.
- `MaxPathSegments` (10,000,000) counts the segments of every path reported: painted paths, path clips, form bounding
  boxes, and text clips.
- `MaxIssues` (10,000) counts the issues; then one `IssueLimitReached` (the stop of a run is always reported).
- `MaxContentBytes` (64 MiB, lowered from 256 MiB in 0.1.0-beta.1, defined as `PdfStream.DefaultMaxDecodedBytes`, the
  value `PdfPage.GetContentData()` and `PdfStream.GetDecodedData()` also default to; it matches the 8 Mi value budget,
  which cannot hold more ordinary content than that) counts the bytes decoded from content streams: the output of every
  filter, intermediate filters of a chain included, of the page's content and of each form XObject and glyph procedure,
  each decoded once per run (`FilterPipeline.DecodeBudget`). A Flate, LZW, or run-length filter that fails spends what
  is left, since it fails only when its output does not fit (or its predictor parameters are malformed); a chain longer
  than 16 filters is refused.
- `MaxContentValues` (8,388,608 units of about 50 bytes) counts the parsed operations and operands of all those
  streams, which the run keeps so that a form drawn many times is parsed once; the per-stream parser budget is what is
  left of it.
- `MaxFontBytes` (256 MiB) counts the bytes decoded from the streams of the fonts the run loads (embedded programs,
  ToUnicode and encoding CMaps with the CMaps they use, CIDToGIDMaps), every filter's output counted. Each stream is
  also limited on its own (64 MiB for a program, 16 MiB for a CMap, 1 MiB for a CIDToGIDMap), a stream that fails
  spends the smaller of its limit and what is left, and a program, CIDToGIDMap, or ToUnicode or encoding CMap that
  several fonts share is decoded and read once per cache. A stream that does not fit is not read; the font loads
  without it (its codes fall back to its encoding, widths, and defaults) and is reported naming the limit. The CMap
  parser keeps one entry's operands at a time, so a parsed CMap is bounded by its mapping limit, not by its data.

A stream beyond a content limit, or one that cannot be read, is skipped as `UnreadableContent`; the failure is kept, so
the stream is not decoded again on later executions, and a stream that exceeds a limit spends what is left of it, so
later streams do not decode or parse up to the limit again. The five counting limits stop the run with one
`OperationLimitReached`. A device can also stop the run (`PdfContentDevice.RequestStop`).

Every place where an execution does work or allocates was audited; the table lists each, with how it is kept bounded.
"Once" means once per object (operation, array, dictionary, or stream) in a run, the result shared by every execution.

| Work per execution | Mitigation | Bounded by |
| --- | --- | --- |
| Dispatch and operand check | Signature of at most 33 operands | `MaxOperations` |
| Name operands | More than 255 characters: the operation is skipped | Constant per execution |
| Resource lookup (`Tf Do gs cs sh BDC DP`) | Once per resources, category, and name | Once |
| `cm`, `w`, `J`, `j`, `M`, `ri`, `i`, `q`, `Q` | Fixed work | `MaxOperations` |
| Color operands (`sc scn G RG K`) | Copied, at most 33 operands | `MaxOperations` |
| `cs` initial color | At most 32 components | `MaxOperations` |
| `d` dash array | Once; elements counted; over 1,024 elements skipped | `MaxOperations` |
| `gs` parameters (`/D /Font /SMask`) | Once per dictionary; `/D` over 1,024 elements ignored | Once |
| `Tf` and `gs /Font` font | Loaded once per font object; reloaded next run if the limit cut it | Once per cache |
| Font streams of a font load | Each within its size limit; a shared one read once per cache | `MaxFontBytes` |
| CMap blocks at font load | Read entry by entry; the rest of a block dropped at the mapping limit | Per stream |
| `TJ` array | Every element counted | `MaxOperations` |
| Shown strings | Every glyph counted before it is shown | `MaxGlyphs` |
| Glyph text and name | Unicode cut to 256 units, glyph names over 255 ignored | At font load |
| Path construction | One segment per operation | `MaxOperations` |
| Path painting and clipping | Segments counted before the event | `MaxPathSegments` |
| Text clip at `ET` | One quadrilateral and one glyph event per clipping glyph | `MaxGlyphs` |
| Inline image (`BI`) | Counted first; parameters expanded once, entries counted | `MaxImages` |
| Image XObject (`Do`) | Counted; the event refers to the stream | `MaxImages` |
| Shading (`sh`) | Counted; the event refers to the shading | `MaxShadings` |
| Form XObject (`Do`) | Parameters read once; content decoded and parsed once | Content limits |
| Type 3 glyph procedure | Content decoded and parsed once; run counted per glyph | `MaxGlyphs` |
| Unreadable content stream | Failure kept, not decoded again | Once |
| Marked content (`BMC BDC EMC MP DP`) | Fixed-size node; the property list is referenced | `MaxOperations` |
| Issues | Counted; a stream's parser issues reported once | `MaxIssues` |

The payload of every event is of fixed size or refers to data the run already holds (parsed operations, the
document's objects, image data, which is not copied), except the segments of a path, which are counted. The per-run
caches (inline image parameters, dash patterns, graphics state parameters, resource lookups, form parameters, parsed
streams) hold one entry per object read, so they are bounded by the parsed content and the document. The path under
construction holds at most one segment per operation of its own content stream. Fonts are loaded once per cache
and hold what their streams gave, within the font limit of the run that loaded them; the font and
font-stream caches hold one entry per font object and stream, so they are bounded by the document and the font limit.
The glyph limit stays far above real
pages (a dense page shows tens of thousands of glyphs, a large drawing or map a few hundred thousand), as do the image
limit (a page of a bitmap font paints a few thousand images) and the path segment limit (a detailed map has a few
million). The text a device keeps is bounded by the text extractor (`PdfTextExtractionOptions.MaxTextLength`).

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
