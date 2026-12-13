### PdfContentDevice

![Interpretation Structure](InterpretationView.svg)

#### Purpose

The `PdfContentDevice` unit is the receiving side of content interpretation. Its single responsibility is the event
contract: an abstract base class whose virtual methods do nothing, the immutable event values the interpreter passes
to them, and the types that tell where an event comes from (scope chain and location) and which marked content
encloses it.

Source files (all in `src/DemaConsulting.PdfKit.Core/Interpretation/`): `PdfContentDevice.cs`, `PdfGlyphEvent.cs`,
`PdfPathEvent.cs`, `PdfClipEvent.cs`, `PdfClipKind.cs`, `PdfImageEvent.cs`, `PdfShadingEvent.cs`,
`PdfMarkedContentEvent.cs`, `PdfOperationEvent.cs`, `PdfStateEvent.cs`, `PdfStateEventCause.cs`,
`PdfContentScopeEvent.cs`, `PdfContentScope.cs`,
`PdfContentScopeKind.cs`, `PdfContentLocation.cs`, `PdfMarkedContent.cs`, and `ResourceLookup.cs` (internal static: the
one implementation of reading a named resource from a resource dictionary, returning the value or the reason it is
missing; shared by `PdfContentScope.GetResource` and the interpreter).

#### Data Model

`PdfContentDevice` (public abstract class) holds only a stop request: the internal `IsStopRequested`, set by the
protected `RequestStop` and cleared by the internal `ClearStopRequest` when a run begins. Its methods `BeginContent`,
`EndContent`, `ShowGlyph`, `PaintPath`, `Clip`, `PaintImage`, `PaintShading`, `BeginMarkedContent`, `EndMarkedContent`,
`MarkPoint`, `Operation`, `OperationExecuted`, `SaveState`, and `RestoreState` take their events by `in` reference;
`ReportIssue` takes a `PdfContentIssue`. The two state methods and `OperationExecuted`, like every method, do nothing
by default; they were added after 0.1.0-beta.1
as virtual methods, so existing devices keep compiling and linking (a derived class that already declared members of
these exact names would hide them, which no device in this repository does). The interpreter calls `OperationExecuted`
only for a device that overrides it: `ObservesExecutedOperations` (internal) looks the override up once per device
(`GetType().GetMethod`, compared with the declaring type) and caches the answer, so a device without the override costs
one flag test per operation and no event is built.

The events are `readonly record struct`s with `init` properties (value equality; required reference members marked
`required`). Each has `Location` (`PdfContentLocation`), `State` (`PdfGraphicsState`), and `MarkedContent`
(`PdfMarkedContent?`), and:

- `PdfContentScopeEvent`: `Scope`, `Matrix`, `BoundingBox` (`PdfRectangle?`), `Group` (`PdfDictionary?`), and
  `InvokingState` (`PdfGraphicsState?`: the state at the invoking operator before the form or glyph matrix and before
  a transparency group's reset; null for the content a run starts with; the same value in the begin and end events).
- `PdfGlyphEvent`: `Font`, `Bytes`, `Code`, `CodeLength` (derived), `Unicode`, `Cid`, `GlyphId`, `GlyphName`,
  `FontSize`, `Width`, `TextRenderingMatrix`, `Origin` and `Advance` (`(double X, double Y)`), `Quad`
  (`PdfQuadrilateral`), `Bounds`, `RenderingMode`, `IsInvisible` (derived: mode 3), `IsVertical`, `IsType3`,
  `IndexInOperation`.
- `PdfPathEvent`: `Path`, `Fill`, `FillRule`, `Stroke`, `Close`.
- `PdfClipEvent`: `Path`, `FillRule`, `Kind` (`PdfClipKind`: `Path`, `FormBoundingBox`, `Text`), and `Glyphs`
  (`IReadOnlyList<PdfGlyphEvent>?`: the glyph events of a text clip in the order shown, null for the other kinds).
- `PdfImageEvent`: `Stream`, `Operation`, `Dictionary`, `ResourceName`, `ObjectId`, `EncodedData`, `Placement`,
  `Quad`, `IsImageMask`, and the lazy `GetImage()` and `GetVisibleFraction(cropBox)` (see *Image information*). The
  event also holds two internal references (the interpreter's `ImageInfoSource` and the painting content's
  resources), set by the interpreter, which cost nothing per event.
- `PdfShadingEvent`: `Shading`, `ResourceName`.
- `PdfMarkedContentEvent`: `Tag`, `Properties`, `PropertiesName`, `Mcid`.
- `PdfOperationEvent`: `Operation`, `IsKnown`, `IsExecuted` (true only in `OperationExecuted`, when the operation ran);
  `State` and `MarkedContent` are those before the operation in `Operation` and after it in `OperationExecuted`.
- `PdfStateEvent`: `State` (the state in effect after the event), `Depth` (the number of stored states after the event),
  `Stored` (a save pushed its state), `Applied` (a restore popped a stored state), and `Cause` (`PdfStateEventCause`:
  `Operator` = 0, `FrameEnd` = 1). `Stored` is false for restores and `Applied` is false for saves, so a device mirrors
  the stack with one rule: push when a save is stored, pop when a restore is applied.

`PdfContentScope` (public sealed class, internal constructor): `Kind` (`PdfContentScopeKind`: `Page`, `Form`,
`Type3Glyph`, `Operations`), `Parent`, `InvokingOperationIndex` (-1 for the root), `Depth` (0 for the root),
`ResourceName`, `ObjectId`, `Stream`, the init-only `Page` and `Font`, the transparency group properties
`IsTransparencyGroup` (the page's or form's `/Group` has the subtype `/Transparency`), `IsIsolated` (`/I`),
`IsKnockout` (`/K`), and `GroupColorSpace` (the resolved `/CS`; false and null when the scope is not a group or the
entry is absent), set by the interpreter with internal `init` accessors, and the content's resources: `Resources` (the
effective `PdfDictionary?` with inheritance applied, set by the constructor) and `Resolver` (the `IPdfObjectResolver` of
the document; a scope created without one, as tests do, uses a private resolver of direct objects only, `NoReferences`).
`GetResource(category, name)` reads one named resource through `ResourceLookup.Read` (internal static: finds `name` in
the `category` subdictionary of a resource dictionary, resolves the top-level reference, and returns an entry of the
value, the object identifier of a reference, or the reason it is missing). `PdfContentLocation` (public readonly record
struct): `Scope` and `OperationIndex` (-1 for events of the scope as a whole). `PdfMarkedContent` (public sealed class,
internal constructor): `Tag`, `Properties`, `PropertiesName`, `Mcid` (the integer `/MCID` of the property list),
`NearestMcid` (its own or the parent's nearest), `Parent`, `Depth` (1 for the outermost), and `Location`.

Invariants: scopes and marked-content nodes never change after creation, so devices may keep and compare them by
reference; a scope's depth is its parent's plus one.

#### Key Methods

**RequestStop()** (protected): asks the interpreter to stop the current run; the interpreter checks the request
whenever it counts an operation, a glyph, or any other run limit, then ends every open content run with its end events
and returns without an issue. A device that has all it needs (the text extractor at its text length limit) calls it, so
the rest of a hostile fan-out is not executed for nothing.

**PdfContentScope.GetPath()**: walks the chain to the root, writing each scope's invoking index at its depth − 1; the
root gives an empty array. **GetResource(category, name)**: throws `ArgumentNullException` for a null argument, then
looks `name` up in the `category` subdictionary of `Resources` and returns the object with its top-level reference
resolved; a missing category or name, an unreadable entry (a `PdfException` from the resolver), and a scope without
resources all give null, and no issue is reported (the interpreter reports the missing resources the content names; a
device probing for one must not add issues). **IsRunning(stream, objectId)** (internal): whether a stream is on the
chain, by reference
or by object identifier (a document may load the same object twice), used for cycle detection. **Count(kind)**
(internal): the scopes of a kind on the chain, used for depth limits. **ToString()**: the chain, for example
`Page > Form /Fm1 @12`.

**PdfContentLocation.GetPath()**: the scope's path followed by the operation index (unless it is -1).

**PdfMarkedContent constructor**: reads `/MCID` when it is an integer in range and computes `NearestMcid` and `Depth`
from the parent. **ToString()**: the tags from the outermost sequence.

**Optional content and clip flags.** `PdfGlyphEvent`, `PdfImageEvent`, `PdfPathEvent`, `PdfShadingEvent`, and
`PdfClipEvent` have `IsOptionalContentHidden` (false unless the interpreter sets it); `PdfMarkedContent` and
`PdfContentScope` have the same flag (a sequence inherits it from its parent and a scope from its invoking scope, both
in the constructor); `PdfGlyphEvent` and `PdfImageEvent` have `IsClippedOut`, computed from the event's state and
bounds (`PdfGraphicsState.IsOutsideClip`). All additions are optional members: no existing member changes.

**Image information.** A renderer driven by events needs the interpreted image parameters (typed color space, soft
mask with its matte, stencil mask, color-key mask) at paint time. `PdfImageEvent.GetImage()` returns the
`PdfPageImage` that `PdfImageExtractor` lists for the image, read on demand: the event stores only an `ImageInfoSource`
reference (one per run and document, created when the first image is painted) and the resources of the painting content,
and the source reads each image dictionary once through the same `ImageDescriber` the extractor uses, so the two
readings cannot differ. An image never asked about costs the two references; an image painted many times, and by
many forms, is read once, and every call for the same image dictionary returns the same instance (so the typed color
space is read once). The returned image describes the image only (`IsDrawn` is false): where and how it is painted
stays on the event, and `GetVisibleFraction(cropBox)` gives `PdfPageImage.VisibleFraction` for the event's bounds and
clip (the caller supplies the crop box, which the interpreter does not know). A method rather than properties keeps
the generated `ToString` of the event from reading the document. An event that no interpreter made resolves only the
direct objects of its dictionary. Defects of image entries are tolerated as in the extractor and not reported.

#### Error Handling

The device methods do nothing and throw nothing. Event values and scopes are not validated (the interpreter builds
them); `PdfContentScope` and `PdfMarkedContent` cannot be created outside the library. A `/MCID` that is not an
integer in the range of `int` is treated as absent. Scopes and marked-content nodes never change after creation, but
the stop request does: a device belongs to one run at a time.

`PdfContentScope.GetResource` throws `ObjectDisposedException` when the document has been disposed (not a content
defect).

#### Dependencies

- **PdfGraphicsState** and **PdfPath** — the state and paths the events carry.
- **PdfContentOperation** and **PdfContentIssue** (PdfContentParser unit, Content subsystem) — the operation of
  operation and inline image events, and the issues devices receive; **PdfMatrix** (Content subsystem) — matrices.
- **PdfDocumentFont** (Fonts subsystem) — the font of glyph events and Type 3 scopes.
- **PdfPage**, **PdfRectangle**, and **PdfQuadrilateral** (PdfPage unit, Document subsystem) — page scopes, bounds,
  and outlines.
- **PdfName**, **PdfDictionary**, **PdfStream**, **PdfObject**, and `PdfObjectId` (Objects subsystem) — event payloads,
  resources, and the resolver interface.
- **PdfException** — the resolving failures `ResourceLookup` catches.
- **PdfImageExtractor** (Extraction subsystem) — `PdfImageEvent.GetImage` returns the `PdfPageImage` of that unit,
  read by its `ImageDescriber` through the `ImageInfoSource` the interpreter creates, and
  `GetVisibleFraction` uses its `ExtractionVisibility.ComputeVisibleFraction` (so the Interpretation and Extraction
  subsystems refer to each other: the extractor is a device, and the event describes images in the extractor's model).

#### Callers

- **PdfContentInterpreter** — creates the scopes (with their resources), locations, marked-content nodes, and events,
  calls the device, and reads resources with `ResourceLookup`.
- **PdfContentIssue** (Content subsystem) — carries a `PdfContentLocation` when the interpreter reports it.
- **PdfTextExtractor** and **PdfImageExtractor** (Extraction subsystem) — derive from the device and read the glyph,
  image, marked-content, and scope events.
- Applications — derive devices and read the events.
