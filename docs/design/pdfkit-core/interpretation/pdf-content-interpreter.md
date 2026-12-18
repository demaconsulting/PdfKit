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
(marked content and compatibility sections), `PdfInterpreterOptions.cs`, `PdfInterpreterCache.cs` (the shared font
cache), `PdfInterpreterBudget.cs` (the render-wide budget), `PdfRunStatistics.cs` (the per-run consumption), and
`OperatorTable.cs`, and `Foundation/BudgetCounter.cs` (the all-or-nothing counter that the budget and the filter
pipeline share). The interpreter reads
resources with `ResourceLookup` (owned by the **PdfContentDevice** unit, which shares it with
`PdfContentScope.GetResource`).

#### Data Model

`PdfContentInterpreter` (public sealed partial class) holds:

- `_device` and `_options`: the device and the options, fixed at construction.
- `_cache` (`PdfInterpreterCache`): the decoded fonts and font streams, the interpreter's own (created by the
  constructor without a cache) or shared with other interpreters (the constructor with a third `cache` parameter). The
  cache holds `FontsById` (`Dictionary<(IPdfObjectResolver, PdfObjectId), PdfDocumentFont>`) and `FontsByDictionary`
  (`Dictionary<PdfDictionary, PdfDocumentFont>` by reference), kept across runs, except the fonts listed in
  `LimitedFontsById` and `LimitedFontsByDictionary` (loaded without a stream a font limit refused), removed by
  `RemoveLimitedFonts` when the next run of an interpreter that uses the cache begins; and `FontStreams`
  (`PdfDocumentFont.StreamCache`), the font streams the fonts read, so a stream several fonts share is decoded once
  per cache.
- `_fontBytes` (`FilterPipeline.DecodeBudget`): the font budget of the interpreter's current run (`MaxFontBytes`, new
  for each run). It is assigned to `FontStreams.Budget` only for the duration of one font load (and the previous value
  restored in `finally`), so interpreters that share a cache never see each other's budget.
- Per run: `_savedStates` (`Stack<PdfGraphicsState>`), `_state` (the current state), `_frame` (the running
  `ExecutionFrame`), `_parsedStreams` (parsed operations and issues of forms and glyph procedures by stream
  reference), the run counters `_operationCount`, `_glyphCount`, `_imageCount`, `_shadingCount`,
  `_pathSegmentCount`, and `_issueCount`, `_issueLimitReported`, `_stopped`, `_stateDepthReported`,
  `_markedContentDepthReported`, and `_running`. For cancellation, `_cancellationToken` (the token of the run, kept
  only while it runs) and `_workSinceCancellationCheck` (the work counted since the token was last polled), with the
  internal constant `CancellationCheckInterval` (64 units of work).

`ExecutionFrame` (private sealed class), one per running content stream: `Scope`, `Operations`, `Resources`, `Resolver`,
`StateBaseDepth`, `MarkedContentBase`, `MarkedContent`, `Path` (`PathBuilder`), `Text` (`TextPositioner`),
`OperationIndex`, `InText`, `PendingClip` (`PdfFillRule?`), `TextClip` (the glyph events of text in a clipping mode),
`ExcessSaves`,
`ColorsLocked` (the color operators are ignored), `ExcessMarkedContent`, and `CompatibilityDepth`. `Operands` (private
readonly struct) is the operand list after the operand rules with typed accessors; `ParsedContent` and `NestedContent`
(private records) carry parsed operations (with an `IssuesReported` flag, so the parser's issues of a stream are
reported once per run, and the `Failure` of a stream that cannot be read, so it is not decoded again) and the parameters
of a nested run; `GlyphCode` (private record struct) one code being shown. The per-run caches, all keyed by object
identity and cleared when a run begins and ends, are `_parsedStreams` (stream → `ParsedContent`),
`_inlineImageParameters` (inline image operation → expanded dictionary), `_dashPatterns` (dash array →
`PdfDashPattern`), `_extGStates` (parameter dictionary → `ExtGStateEffect`, a private record of the tracked entries it
holds, applied with one `with`; its `SoftMaskParts` record holds the typed entries of the soft mask), `_resources`
(`ResourceKey` of resources, category, and name → `ResourceLookup.Entry` of the value or the reason it is missing), and
`_forms` (form stream → `FormSetup` of matrix, bounding box, own resources, group dictionary, and `GroupInfo` of the
transparency group). `_contentBytes` (`FilterPipeline.DecodeBudget`) and `_contentValues` hold the run's content
budgets. `MaxNameLength` (255) and `MaxDashLength` (1,024) are internal constants.

`PdfInterpreterOptions` (public sealed record): `SkipInvisibleText`, `InterpretType3Glyphs`, `ReportOperations`,
`MaxStateDepth`, `MaxFormDepth`, `MaxType3Depth`, `MaxOperations`, `MaxGlyphs`, `MaxImages`, `MaxShadings`,
`MaxPathSegments`, `MaxIssues`, `MaxContentBytes`, `MaxContentValues`, `MaxFontBytes`, `ResetGroupTransparency` (default
true), `SharedBudget` (a `PdfInterpreterBudget`, null by default), and the static `Default`.

`PdfInterpreterBudget` (public sealed class) holds eight `BudgetCounter` objects (internal, in the `Foundation` folder),
one per limit, each a total and a
`long` remaining that `TryTake` (all or nothing) and `TakeUpTo` (what is left) reduce with a compare-and-swap loop; its
`Limits`, `Consumed`, and `Remaining` read them as a `PdfRunStatistics` (public readonly record struct). The
interpreter's counts are charged through `TryCount`, which checks the run limit first and takes from the shared counter
only work the run limit allows, and counts only work that was done; the content and font byte budgets are `DecodeBudget`
objects with the shared counter as a second limit (`Remaining` is the smaller of the two, `Charge` takes from both and
reports whether all of it fit, `Exhaust` charges what is left of the binding limit); the parsed value units are taken
with `TakeUpTo` in `ParseCharged`. When a charge finds less left than the limit it read (another thread spent it), the
decode or parse fails as an exceeded limit. `Statistics` is read from the run's counters: `_contentBytes.Used`,
`_contentValues`, `_fontBytes.Used`, `_operationCount`, `_glyphCount`, `_imageCount`, `_shadingCount`, and
`_pathSegmentCount`, which a run resets when it begins, so the statistics are those of the latest run.

`OperatorTable` (internal static class) maps each of the 71 operators of ISO 32000-2 Table 50 (its 73 less `ID` and
`EI`, with `BI` standing for a whole inline image) to an `OperatorInfo` record: its `OperatorFamily` and operand
signature (`OperandKind`: number, name, string, array, property list), or the color component form (`sc`/`SC`: as many
numbers as the current color space has components, which `Step` computes with `GetColorOperandLimit` and passes to
`Check` as `componentLimit` (1 or more; unlimited when the space is a pattern or not known, 32 at most when it is a
DeviceN space); `scn`/`SCN`: up to 32 numbers and an optional pattern name). `Check` returns an `OperandCheck` (valid,
too many, invalid) with the index of the first operand used.

Invariants: the frame's operation index is -1 outside an operation; `_savedStates.Count` never drops below the running
frame's base depth; the marked-content stack never ends a node below the frame's base; every `BeginContent` and
`BeginMarkedContent` has its end event, even when the run stops at a run limit or is cancelled (a cancelled run catches
the `OperationCanceledException` in `RunFrame`, `RunNested`, and `RunRoot`, in turn from the innermost, closes what the
frame left open as a stop does, raises `EndContent` with the state restored, and rethrows); the run counters only
grow during a run and are reset when a run begins; at most one `OperationLimitReached` and one `IssueLimitReached` are
reported per run.

#### Key Methods

**Run(page, initialTransform, cancellationToken)** (the transformation and the token are optional): creates a `Page`
scope (with `Page` set, and the page's resources and resolver as the scope's `Resources` and `Resolver`), decodes the
page's content with `PdfPage.GetContentData(budget, problems)` (charged to `_contentBytes`; content held in one stream
is not copied) and parses it with `ParseCharged` (a `PdfException` becomes one `UnreadableContent` issue and empty
content). The page's `/Contents` entries that are a dangling reference or not a stream are recorded in `problems` and
each becomes one `UnreadableContent` issue (operation index and offset -1) placed before the parser's issues;
`ExtractionIssueMapper` maps them to `UnreadableStream`. The rest of the content runs. Then it runs the root with the
page's resources, resolver (`PdfPage.Resolver`), crop box, and `/Group`. The token defaults to `CancellationToken.None`
and a null transformation is the identity.

**RunForm(form, resolver, initialTransform = null, inheritedResources = null, cancellationToken = default)**: reads the
form's `FormSetup` (`GetFormSetup`, which needs only the resolver), creates a root `Form` scope whose `Resources` are
the form's own `/Resources`, else `inheritedResources` (none when both are absent), and a placeholder frame (no
operations) holding the resolver, then `RunFormContent`. The inherited resources are what a form drawn by `Do` takes
from its invoking content, so a caller that runs a form on its own passes the page's resources instead of copying the
stream. It is the entry used to run annotation appearance streams (see *PdfAnnotation*, *PdfTextExtractor*):
the form's `/Matrix` is applied after the caller's initial transformation, which is the fit matrix of the standard's
appearance algorithm. The form `/Matrix` reader (`ReadMatrixEntry`) is internal so that `PdfAnnotation.GetAppearance`
reads the matrix as the interpreter does.

**Run(operations, resources, resolver, initialTransform = null, cancellationToken = default)**: refuses a list holding
null, creates an `Operations` scope whose `Resources` and `Resolver` are the arguments, and runs the root.

**Cancellation.** `BeginRun(cancellationToken)` polls the token (`ThrowIfCancellationRequested`) before it touches any
state, so a token that is already cancelled throws before any event is delivered and leaves the interpreter idle; it
then stores the token and clears the work counter. The token is polled again at these sites:

- the start of every `RunFrame` (the page, every form, and every Type 3 glyph procedure), so a fan-out of forms that
  does little work in each is still cancelled promptly;
- every 64 units of work: `TryCountWork` (every operation and every counted element of a `TJ` array, dash array, or
  inline image's parameters) and `TryCountGlyph` (every shown glyph) call `PollCancellation`, which adds the amount to
  `_workSinceCancellationCheck` and polls when it reaches `CancellationCheckInterval`;
- before a font load in `GetFont`, since loading parses font streams.

A single filter decode and a single font parse cannot be interrupted; the polls bound the work between them. A
cancelled run throws `OperationCanceledException` (never an issue and never swallowed: the interpreter catches only
`PdfException` failures, and `ObjectStore.IsUnexpectedFailure` does not match it). Events already delivered stay
delivered. Before the exception leaves the run it passes through `RunFrame`, `RunNested`, and `RunRoot`, each of which
catches `OperationCanceledException` when the token of the run is cancelled, does what a requested stop does in the
normal flow (`RunFrame` closes the marked content and the saved states its stream left open through `CloseFrame`,
reporting each; `RunNested` and `RunRoot` restore the invoking state and report `EndContent`), and rethrows, so the end
of every open run is delivered innermost first and the device's begin and end events stay paired. A token that is
cancelled before the run starts delivers no event at all. `EndRun` runs in a `finally` and
resets the token to `CancellationToken.None` and the running flag, so the interpreter can be used again afterwards.
Tokens are thread-safe, but the interpreter is not (see *Error Handling*).

**RunRoot / RunFrame / Step / Execute**: `RunRoot` sets the initial state (`Transform` = the initial transformation),
reports `BeginContent`, runs the frame, and reports `EndContent`. `RunFrame` (through `ExecuteFrame` and `CloseFrame`)
reports the parser's issues with their location on the content's first execution in the run, executes the operations
until the end or the stop, ends marked content left open (reporting it unless the run stopped), and restores the frame's
leftover saves one by one, innermost first, reporting each as a `RestoreState` event of cause `FrameEnd`
(`RaiseStateEvent`). `Step` counts the operation with `TryCountOperation`, reports it to `BeforeOperation`, reports
unknown operators outside compatibility sections, applies `OperatorTable.Check`, skips with `OperandMismatch` an
operation whose used name operand is longer than `MaxNameLength`, and calls `Execute`, which dispatches by family
(`TryExecute` holds the checks and the dispatch and returns whether the operation ran); then, for a device that
overrides `AfterOperation` and when `ReportOperations` is set, it reports the operation again with the resulting state
and `IsExecuted`, also for skipped operations and after the nested content run of `Do`; an operation that throws, or
that the operation limit refuses, is not reported. `TryCountOperation` and `TryCountWork` (the elements of a dash array
and the entries of inline image parameters when first read), `TryCountGlyph`, `TryCountImage`, `TryCountShading`, and
`TryCountPathSegments` charge the run's counter of their limit through `TryCount`; beyond `MaxOperations`, `MaxGlyphs`,
`MaxImages`, `MaxShadings`, or `MaxPathSegments` it reports `OperationLimitReached` (naming the limit, and carrying it
as `LimitName` with the configured `LimitValue`), sets the stopped flag that ends every loop of the run, and returns
false; once stopped, or when the device has asked to stop (`PdfContentDevice.IsStopRequested`, which sets the stopped
flag without an issue), it returns false without reporting. Every issue goes through `DeliverIssue`, which counts it
against `MaxIssues`; beyond the limit it reports one `IssueLimitReached` (with the location of the first issue dropped,
and `LimitName` `MaxIssues` with the limit as `LimitValue`) and drops the rest, except the stop of the run, which is
always reported.

**Content**: `TryGetContent` returns a stream's cached `ParsedContent`, reports the kept `Failure` of a stream that
could not be read, or decodes the stream with `PdfStream.DecodeCompletely(resolver, _contentBytes)` and parses it with
`ParseCharged`, caching the result or the failure (a `ContentFailure` with the message, which ends with the spent limit
if one is spent, and the code and limit: `DescribeFailure` gives an exception with `limit.decoded-size` the code
`limit.decoded-size` and `LimitName` `MaxContentBytes`, and a spent `MaxContentValues` budget the code `limit.exceeded`
and `LimitName` `MaxContentValues`; any other failure keeps `content.unreadable`). `ApplyFailure` sets these, and the
`ResourceCategory` `XObject` for a form, on the `UnreadableContent` issue of a page, form, or glyph procedure that
cannot be read. `ParseCharged` parses with a `PdfContentParser` whose value budget is what is left of
`MaxContentValues`, adds the parser's `ValuesUsed` on success, and on `IsValueLimitExceeded` spends the rest and throws
a `PdfFormatException` naming the limit.

**Resources**: every scope holds its effective resources (`PdfContentScope.Resources`) and resolver, decided when the
scope is created, before its frame: the page's resources (page), the `resources` argument (operation list), the form's
own `/Resources` else the invoking frame's resources (form drawn by `Do`; the form's own only for `RunForm`), and the
Type 3 font's `/Resources` else the invoking frame's (glyph). `NestedContent` no longer carries resources: `RunNested`
builds the frame from `content.Scope.Resources`, so the scope and the frame always hold the same dictionary.
`LookupResource` returns the cached `ResourceLookup.Entry` for the frame's resources, the category, and the name, or
reads it once with `ResourceLookup.Read`; a missing or unreadable resource is reported on each execution with the
message formatted when it was read, through `ReportResource`, which sets the issue's `ResourceCategory` and
`ResourceName` and its code (the entry's `Code`: `resource.missing`, or `resource.unreadable` for an object that cannot
be read; a defined resource of the wrong type is reported with `resource.invalid`). `Report(kind, message, code)` sets a
code finer than the kind (`text.no-font`, `content.no-current-point`). `PdfContentScope.GetResource` uses the same
`ResourceLookup.Read` without the cache and without reporting.

**Graphics state**: `q` pushes (beyond `MaxStateDepth` it counts `ExcessSaves` and reports `StateDepthExceeded` once);
`Q` decrements the excess count, or reports `UnbalancedRestore` at the frame's base, or pops. The depth issues
(`StateDepthExceeded` for `MaxStateDepth`, `RecursionDepthExceeded` for `MaxFormDepth` and `MaxType3Depth`) carry the
option's name as `LimitName` and its configured value as `LimitValue`. Each of them then calls
`RaiseStateEvent`, which builds the `PdfStateEvent` (`State`, `Depth` = `_savedStates.Count`, `IsStored`, `IsApplied`,
`Cause`, the current location, and the frame's marked content) and calls `SaveState` or `RestoreState` on the device,
also when `ReportOperations` is off (see the state event table of the subsystem design). `cm` multiplies M × CTM
with `TextPositioner.TryMultiply`. `J` and `j` accept 0, 1, and 2; `d` needs an array of at most `MaxDashLength`
numbers, read once per array in a run (`TryReadDash` counts the elements with `TryCountWork` and caches the pattern).
`gs` looks up `/ExtGState` and applies its `ExtGStateEffect`, read once per dictionary in a run (`ReadExtGState`): the
line entries (a `/D` array of more than `MaxDashLength` elements is reported and ignored), the transparency entries
(`/CA` and `/ca` are clamped to 0 to 1 by `GetAlpha`, with an `OperandMismatch` issue when out of range; `/SMask /None`
clears the soft mask), the overprint entries (`/OP` also sets the fill flag when `/op` is absent), and
`/Font` (a font dictionary and size, with no resource name); the dictionary is kept as `LastExtGState`.

**Soft masks**: a `/SMask` dictionary is read once per dictionary in a run (`ReadSoftMask`), into the cached
`SoftMaskParts`: `/S` (`Alpha`, `Luminosity`, else `Unknown`), `/G` (resolved; a value that is not a stream is null and
reported once as `MissingResource`, since the cache makes the report once per dictionary), `/BC` (an array of at most 32
numbers, else null), and `/TR` (resolved and kept as written, `/Identity` included). The `PdfSoftMask` itself is
created each time `gs` applies the dictionary (`ExtGStateEffect.Apply` → `CreateSoftMask`), because it carries
`_state.Transform`, the CTM at the `gs` operator; the cached parts are shared. `RawSoftMask` (the raw dictionary) and
`SoftMask` are always set together (`RawSoftMask` is the instance `SoftMask.Dictionary` holds) and cleared
together by `/SMask /None`; both are saved and restored with the state. The matrix is that of the content that ran
`gs`, in the coordinate system of the run (the initial transformation included), so a consumer maps the mask group with
`RunForm(mask.Group, resolver, mask.Transform)`.

**Colors**: `CS`/`cs` resolve the space (device spaces and `Pattern` by name, others through `/ColorSpace`) and set
its initial color (0 per component of gray, RGB, Lab, indexed, and ICC-based spaces with `/N` from the profile;
0 0 0 1 for CMYK; 1 per colorant of Separation and DeviceN; none for patterns and unknown spaces); `SC`/`sc`/`SCN`/`scn`
replace the components of the current space (`sc` and `SC` with a Separation, DeviceN, ICC-based, or Pattern space, for
which ISO 32000-2 defines only `scn` and `SCN`, are used anyway and reported once per run as `OperatorOutOfContext`:
`NoteSimpleColorOperator`) and, when the last operand is a name, look it up in the `/Pattern`
resources with `LookupResource` and set `PdfColorState.Pattern` to the resolved object (a missing pattern is reported
as `MissingResource` and leaves `Pattern` null, `PatternName` still naming it); the other color operators build a new
color state, so they drop the pattern; `G`/`g`/`RG`/`rg`/`K`/`k` set a device space and its components. When the
running frame has `ColorsLocked`, `Execute` skips the whole color family without an issue (the operands were already
checked; the ignoring is the standard's rule for uncolored content, not a defect): the lock is set by `d1` in a
`Type3Glyph` scope (`ExecuteGlyphMetrics`) and, for a root `RunForm`, initially when the form's dictionary has
`/PatternType 1` and `/PaintType 2` (an uncolored tiling pattern cell). It belongs to one frame: a form drawn by the
content starts unlocked, a documented limit.

**Paths**: `m`, `re`, and lines and curves go to the frame's `PathBuilder` under the CTM; a line or curve without a
current point begins a subpath at its end point (`OperatorOutOfContext`); `h` closes the subpath, or, when there is no
subpath to close, is skipped with an `OperatorOutOfContext` issue. A painting operator
builds the path (closing it for `s`, `b`, `b*`), reports `PaintPath` when the path is not empty and the operator
fills or strokes, reports a pending `W`/`W*` as a `Path` clip, and clears the path. The segments of every painted path
and every clip (`ReportClip`: path clips, form bounding boxes, and text clips) are charged to `TryCountPathSegments`
before the event.

**Text**: `BT` resets the text matrices (a nested `BT` is reported); `ET` reports a `Text` clip of the glyphs
shown in clipping modes, with a path of their estimated boxes and the glyph events themselves in `Glyphs` (`ET` without
`BT` is reported). `Tf` selects a font through `GetFont` (the fallback for a
missing or non-dictionary resource); `Tr` accepts 0 to 7. Positioning and showing operators outside a text object are
reported and executed. `ShowArray` charges every element of a `TJ` array to `TryCountOperation` before showing a
string or applying an adjustment. `ShowString` charges every code to `TryCountGlyph`, then splits it from the string
with `PdfDocumentFont.ReadCode` and calls `ShowGlyph`, which
computes the displacement, reports the glyph unless it is invisible and skipped, keeps its event for text clips, runs a
Type 3 glyph procedure, and advances Tm. `TryCreateGlyphEvent` computes the box with `GetVerticalExtent` (Type 3:
`/FontBBox` × font matrix; else descriptor descent and ascent, else descriptor font bounding box, else standard font
metrics, else −0.2 to 0.8), moves it by (−vx, −vy) for vertical writing, maps it by the text rendering matrix, and
computes the page-space advance through the linear part of Tm × CTM. `GetFont` looks the font up in the cache and
otherwise loads it with `PdfDocumentFont.Load(dictionary, resolver, cache.FontStreams)` with `_fontBytes` as the stream
cache's budget for the load only (restored in a `finally`), caches it, and reports its first warning (with the count of
the others) as a `FontError` when it is loaded, the issue carrying the `Font` (whose `Warnings` list every defect) and
its `FontResourceName`, so a consumer can report each warning itself; when `BudgetRefusals` of the stream cache grew
during the load, it also
reports a `FontError` naming `MaxFontBytes` (with `FontResourceName`, `LimitName` `MaxFontBytes`, and the limit as
`LimitValue`) and lists the font in the cache to be loaded again when the next run begins. It polls the cancellation
token before a load.

**Type 3 glyphs** (`RunType3Glyph`): only for Type 3 fonts, with `InterpretType3Glyphs` set, and in modes other than
3 and 7. A missing procedure is a `FontError`; a procedure on the active scope chain is a `RecursiveForm`; nesting at
`MaxType3Depth` is a `RecursionDepthExceeded`. The procedure runs as a `Type3Glyph` scope (resource name = glyph name,
`Font` set) with CTM = font matrix × text rendering matrix and the font's `/Resources` (else the showing content's),
which the scope holds as its `Resources`. The scope event carries the invoking state; a glyph procedure never resets
transparency.

**XObjects**: `Do` looks up `/XObject`; images are charged to `TryCountImage` and reported by `PaintImage` (dictionary,
data, placement = CTM, outline of the unit square and its axis-aligned bounds, `/ImageMask`, and — as two references
that cost nothing per image — the run's `ImageInfoSource` (`GetImageInfo`, created on the first image and replaced when
the content's resolver changes; reset when a run begins and ends) and the painting content's resources, from which
`PdfImageEvent.GetImage` reads the typed image on demand); forms go to `DrawForm` (cycle and depth checks, then the
form's `FormSetup` is read once per run with `GetFormSetup`/`ReadFormSetup` — `/Matrix` (identity when malformed),
`/BBox`, `/Group`, and `/Resources`, all read through the document that owns the form — the form's scope is created with
its effective resources and its transparency group properties, and `RunFormContent` computes /Matrix × CTM and runs the
form); PostScript XObjects are ignored; other values are reported as `MissingResource`. `RunNested` gets the stream's
content once per run (`TryGetContent`), saves the invoking state, sets the new CTM, resets the transparency of a
transparency group (below), reports `BeginContent` with the invoking state, reports the bounding box clip of forms, runs
a frame whose base is the current stack depth and marked content, restores the invoking state, and reports `EndContent`.
An inline image is charged to `TryCountImage` first; its parameters are then expanded once per operation in a run (the
entries charged to `TryCountWork`) with `PdfContentOperation.GetExpandedInlineImageParameters` — every Table 91 key
(`BPC`, `CS`, `D`, `DP`, `F`, `H`, `IM`, `I`, `W`, `L`), Table 92 color space name (`G`, `RGB`, `CMYK`, `I`, also inside
arrays) and filter name (`AHx`, `A85`, `LZW`, `Fl`, `RL`, `CCF`, `DCT`, also inside arrays) is expanded, other entries
are untouched — and the same dictionary reported for every execution. `sh` reports the shading resource, charged to
`TryCountShading`.

**Transparency groups**: `ReadFormSetup` reads the `/Group` dictionary once per form and run (`ReadTransparencyGroup`,
also used for the page): a dictionary whose `/S` is `/Transparency` is a group, with `/I` and `/K` (false unless the
boolean true) and the resolved `/CS`; any other subtype, or no `/Group`, is not a group. The scope holds the result
(`IsTransparencyGroup`, `IsIsolated`, `IsKnockout`, `RawGroupColorSpace`). When `RunNested` starts a scope that is a
group and `ResetGroupTransparency` is set, the state the content starts from has `FillAlpha` and `StrokeAlpha` 1,
`RawBlendMode` `/Normal`, and no `RawSoftMask` or `SoftMask` (ISO 32000-2 §11.6.6); the state before the reset is the
`InvokingState` of the scope event (set for every nested run, null for the run's root scope, whose state starts from the
initial one anyway) and is what is restored when the content ends. The alpha source flag (`/AIS`) and text knockout
(`/TK`) are not reset: §11.6.6 lists only the blend mode, the alpha constants, and the soft mask as initialized at the
start of a group, and `/AIS` only qualifies how those constants are read. With the option off the content starts from
the invoking state unchanged, as `0.1.0-beta.1` did, and the scope still identifies the group.

**Marked content**: `BMC`/`BDC` push a `PdfMarkedContent` node (property lists named by `BDC` resolved through
`/Properties`; beyond `MaxStateDepth` counted and reported once); `EMC` ends the innermost node of the frame or
reports `UnbalancedMarkedContent`; `MP`/`DP` report points. `BX`/`EX` count the compatibility depth (`EX` without `BX`
is reported). `d0` and `d1` are reported outside Type 3 glyph procedures.

**Optional content and clip tracking** (`PdfContentInterpreter.OptionalContent.cs` and the hook points in the other
parts): `SelectOptionalContent(resolver)` runs first in every run method (`resolver as PdfDocument` gives the document's
optional content; the options give the context) and `ReleaseOptionalContent` in `EndRun`.
`IsHiddenByOptionalContent(oc, resolver)` resolves the value, evaluates it once per dictionary identity per run, and
returns whether it is hidden. `ExecuteMarkedContent`/`BeginMarkedContent` pass the result for a `BDC` tagged `/OC` to
the new `PdfMarkedContent`, which inherits the flag from its parent. `DrawForm` (and `RunForm`) evaluate the form's
`/OC` (read with the form's other parameters into `FormSetup`) and give the form scope `IsOptionalContentHidden` (also
when the form is drawn in hidden content); `PaintImage` evaluates an image XObject's own `/OC`;
`InHiddenOptionalContent` is the scope's flag or the innermost marked-content node's. Glyph, path, image, shading, and
clip events carry the flag. With `SkipHiddenOptionalContent`, `ShowGlyph` skips `_device.ShowGlyph` and the Type 3
procedure but still adds the glyph to the text clip and advances the text matrix, `ExecutePathPainting` skips
`PaintPath` but still applies the pending clip, `PaintImage`, `ExecuteShading`, and `DrawForm` return before the event
or the run, and `ReportClip` always runs. Clip tracking is `ReportClip`'s first step:
`_state = _state.WithClip(path.GetBounds())`, so a clip is part of the state that `q`, `Q`, `RunNested`, and the
frame-end restores already save and restore.

#### Error Handling

The constructors throw `ArgumentNullException` for a null device (and, for the constructor that takes one, a null
cache) and `ArgumentOutOfRangeException` for negative
limits; the run methods throw `ArgumentNullException` for null arguments, `ArgumentException` for an operation list
holding null, `InvalidOperationException` when a run is in progress (the message points to a second interpreter that
shares a `PdfInterpreterCache` for nested runs), and `ObjectDisposedException` when the document
is disposed. Exceptions of the device propagate unchanged; the `finally` of each run resets the running flag and the
cancellation token, so the interpreter stays usable. Cancellation is not a content defect: a cancelled token makes the
run throw `OperationCanceledException` (see *Cancellation* under *Key Methods*), which is never reported as an issue.
The interpreter is not thread-safe (one run at a time, one interpreter per thread; interpreters that share a cache
must not run concurrently either); only the token may be cancelled from
another thread. Every content defect is handled locally and reported to `ReportIssue` as a
`PdfContentIssue` with `Location`: operand mismatches, unknown operators, operators out of context, unbalanced
restores and marked content, missing resources (`PdfException` from the resolver included), font defects,
unreadable content streams (`PdfException` from decoding, streams beyond the content limits, and filter chains beyond
16 filters), font streams beyond their limits or the font limit, cycles, depth limits, the run limits, and the issue
limit.
Matrix products, transformed points, and glyph outlines that are not finite are refused with an `OperandMismatch` issue
rather than thrown.

#### Dependencies

- **PdfContentDevice**, **PdfGraphicsState**, **PdfPath**, **TextPositioner** — the units of the subsystem: events
  (including the state events), state, paths, and text arithmetic.
- **PdfContentParser** and **PdfContentOperation** (Content subsystem) — operations of form XObjects and glyph
  procedures, issues, and inline image parameters; **PdfMatrix** and the graphics enumerations of
  **PdfContentBuilder** (Content subsystem) — matrices and state values.
- **PdfDocumentFont** and **PdfStandardFont** (Fonts subsystem) — decoded fonts (loaded through
  `PdfDocumentFont.StreamCache`) and standard font metrics.
- **PdfPage** (Document subsystem) — page content decoded with a budget, resources, crop box, and resolver;
  `PdfRectangle` and `PdfQuadrilateral`.
- **FilterPipeline** (Filters subsystem) — the `DecodeBudget`s that bound the bytes a run decodes from content streams
  and from font streams.
- **PdfObject**, **PdfName**, **PdfString**, **PdfArray**, **PdfDictionary**, and **PdfStream** (Objects subsystem) —
  operands, resources, and content streams.
- **PdfException** — the exceptions of resolving and decoding, caught and reported.

#### Callers

- Applications — run pages, forms, and operation lists with their own devices.
- **PdfTextExtractor** and **PdfImageExtractor** (Extraction subsystem) — run pages through the interpreter in their
  `Extract` methods (passing their cancellation token) and map the issues it reports, with their font and limit
  context, to extraction issues; the text extractor also runs annotation appearance forms with `RunForm`.
- **PdfAnnotation** (Document subsystem) — reads the form `/Matrix` with the interpreter's reader.
