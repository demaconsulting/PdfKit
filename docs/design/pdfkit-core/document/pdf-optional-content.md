### PdfOptionalContent

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfOptionalContent` unit reads the optional content (layers, ISO 32000-2 §8.11) of a document from the catalog's
`/OCProperties` into a snapshot, and evaluates whether content that names optional content is visible. Optional content
decides what a reader sees: a drawing with its construction layers off, a form with a watermark that only prints, text
kept in a layer that is off until someone turns it on. Applications that draw, extract, or review pages must honor it,
and a text extractor that does not returns text a reader never sees. The unit exists so that the interpreter, the
extractors, and annotations share one reading of the layers and one set of rules, and so that damaged or hostile layer
structures are bounded and reported instead of trusted.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfOptionalContent.cs` (the snapshot, the evaluation, and
the issue list), `PdfOptionalContent.Reader.cs` (the tolerant reader and the shared value readers),
`PdfOptionalContentGroup.cs`, `PdfOptionalContentUsage.cs`, `PdfOptionalContentConfiguration.cs`,
`PdfOptionalContentContext.cs`, `PdfOptionalContentOrderItem.cs`, `PdfOptionalContentAutoState.cs`,
`PdfOptionalContentEvent.cs`, and `PdfOptionalContentBaseState.cs`. `PdfDocument.OptionalContent.cs` (the lazy property)
belongs to the `PdfDocument` unit, and the `OptionalContent` and `IsOptionalContentVisible` members of `PdfAnnotation`
to the `PdfAnnotation` unit.

#### Data Model

- **PdfOptionalContent** (public sealed class, private constructor, created by `Read` or `CreateAbsent`):
  `IsPresent` (false for the optional content of a document without `/OCProperties`, which has no groups, an
  all-on default configuration, no issues, and shows everything), `Groups` (the `/OCGs` in
  order), `DefaultConfiguration` (`/D`, synthesized with every group on when absent), `AlternateConfigurations`
  (`/Configs`), `Issues` (a snapshot of a lock-guarded list), `FindGroup`, `IsOn`, and `IsVisible`. Private state: the
  resolver, the groups by object identifier (those listed by reference) and by dictionary identity, and the issue list
  with a message set so that a defect met again is recorded once.
- **PdfOptionalContentGroup**: `Name`, `Intents` (`View` when absent), `Usage`, `Dictionary`, `ObjectId`,
  `IsOnByDefault` (set once after the configurations are read), and `HasIntent` (the intent or `All`).
- **PdfOptionalContentUsage**: `Raw` (the usage dictionary, empty when absent) and the typed `ViewState`, `PrintState`,
  `PrintSubtype`, `ExportState`, `ZoomMin`, `ZoomMax`, `LanguageCode`, `LanguagePreferred`, `CreatorInfoCreator`,
  `CreatorInfoSubtype`, `UserType`, `UserNames`, and `PageElementSubtype`; a missing or wrongly typed entry is null.
- **PdfOptionalContentConfiguration**: `Name`, `Creator`, `BaseState`, `Intents`, `OnGroups`, `OffGroups`,
  `LockedGroups`, `RadioButtonGroups`, `Order`, `ListMode`, and `AutoStates`, with internal identity sets of the on and
  off lists and of the groups of each automatic state, for constant-time lookups.
- **PdfOptionalContentContext** (record): `Configuration` (null for the default), `Intent` (`View`), `Event`
  (`PdfOptionalContentEvent.View`), and `ApplyAutoStates` (true), with the static `Default` and `ForPrint`.
- **PdfOptionalContentOrderItem** (record): `Group`, `Label`, `Children`. **PdfOptionalContentAutoState** (record):
  `Event` (null for an unknown event name), `Groups`, `Categories`. **PdfOptionalContentEvent**: `View`, `Print`,
  `Export`. **PdfOptionalContentBaseState**: `On`, `Off`, `Unchanged`.
- Bounds (internal constants): 100,000 groups and group list entries, 10,000 configurations, a display order depth of 32
  and 100,000 entries, a visibility expression depth of 16 and 1,024 nodes, 1,024 groups in a membership dictionary's
  `/OCGs` array, and 100 issues.

Invariants: a group appears once; every group in a list of a configuration is one of `Groups`; `IsOnByDefault` equals
the state of the group in `DefaultConfiguration` without automatic states.

#### Key Methods

**Read(catalog, resolver)** (internal): resolves `/OCProperties` tolerantly; a dictionary gives a new
`PdfOptionalContent`, anything else the absent snapshot of **CreateAbsent(resolver)** (internal; `IsPresent` false,
nothing read, so `IsVisible` returns true for any content). The constructor reads, in order, the groups, the default
configuration, the
alternate configurations, and sets `IsOnByDefault`.

**Reading the groups.** `/OCGs` must be an array; each entry must resolve to a dictionary and be new (by identity and by
object identifier), or it is skipped with an issue; the bound of 100,000 groups cuts the read with an issue that names
`MaxGroups`. Lists of groups (`/ON`, `/OFF`, `/Locked`, each of `/RBGroups`, and the groups of `/AS`) keep the entries
that `FindGroup` finds and report the others.

**ResolveState(group, configuration)**: base state `On` — on unless in `/OFF`; `Off` — on only if in `/ON`;
`Unchanged` — start from the state in the default configuration (on for the default configuration itself), then on if
in `/ON`, then off if in `/OFF`. A group that `/OCGs` does not list follows the base state, because it is in neither
list.

**ApplyAutoStates(group, configuration, context, state)**: for each automatic state entry whose event is the context's
event and whose groups include the group, the state is the conjunction of the usage states (`ViewState`, `PrintState`,
`ExportState`) of the entry's categories that state something; categories without a state, and the categories `Zoom`,
`Language`, and `User`, leave the state as it is.

**IsOn(group, context)**: `ResolveState` in the context's configuration (the default one when null), then
`ApplyAutoStates` when the context asks.

**IsVisible(oc, context)**: resolves `oc`; anything but a dictionary is visible. A dictionary of type `/OCMD` is a
membership dictionary; otherwise a group the document lists is evaluated, and a dictionary without a type that has an
`/OCGs` or `/VE` entry is a membership dictionary; anything else is visible. A group is visible when its intents contain
neither the context's intent nor `All` (it is ignored), or when it is on.

**EvaluateMembership**: when `/VE` is present it decides (and `/OCGs` and `/P` are ignored), through
`EvaluateExpression`; otherwise the states of the listed groups (one group or an array; elements that are not
dictionaries are skipped; a group the document does not list, or whose intent does not apply, counts as on) are
combined by `/P`: `AllOn`, `AnyOff`, `AllOff`, or, by default and for an unknown name, `AnyOn`. No groups means visible.
An `/OCGs` array of more than 1,024 elements (`MaxMembershipGroups`) is not evaluated: the content is visible and one
issue names the limit, so a hostile array cannot cost more than the bound on every evaluation.

**EvaluateExpression(node, depth, walk, context)**: a group operand is its visibility state (a dictionary that is not a
listed group is accepted only when it says `/Type /OCG`, which counts as on); an array whose first element is a name is
an operator node: `Not` with exactly one operand, `And` and `Or` with at least one (both stop at the first operand that
decides). Each call counts a node against 1,024 and a depth against 16 before it looks at the node; anything malformed
or over a bound returns "unknown", which the caller turns into **visible plus an issue** that names the first problem
(for a bound, the issue's `LimitName` is `MaxExpressionDepth` or `MaxExpressionNodes` and its `LimitValue` the bound).
The recursion depth is bounded by 16, so a hostile expression cannot overflow the stack, and the node budget bounds the
time.

**Display order.** `/Order` is read recursively to a depth of 32 and 100,000 entries: a group or a text string is an
entry; an array after an entry nests under it; an array that starts with a text string is one labeled entry holding the
entries after the label. The order is for display only and never changes a state.

#### Error Handling

Malformed data never throws: entries that cannot be used are skipped and reported as `PdfIssue` values of kind
`OptionalContent`, a missing or unusable `/D` becomes a configuration in which every group is on, and evaluation treats
damaged, unknown, and over-bound optional content as visible, so a defect never hides content.
`NameTreeReader.TryResolve` turns `PdfException` into absence; `ObjectDisposedException` propagates (the document's
`OptionalContent` and the evaluation methods throw it once the document is disposed). The issue list is bounded to 100
entries, each distinct message once, followed by one entry that says later ones are not recorded; it is guarded by a
lock, because evaluations append to it. The snapshot is otherwise fixed once it is read, so it is snapshot-safe and not
immutable: every member may be used from several threads, and `Issues` may grow after the first read;
`RadioButtonGroups` and
`LockedGroups` are reported and **not enforced** (a conforming file's `/D` is already consistent).

**Approximations (the contract).** The `Zoom`, `Language`, and `User` usage categories depend on the viewer's state and
are exposed but never applied; groups the intent does not apply to are ignored (visible) rather than removed from
membership lists; the base state `Unchanged` is resolved as above; the snapshot does not follow later edits of the
catalog.

#### Dependencies

- **NameTreeReader** — the shared tolerant resolution.
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfNumber`, `PdfReference`,
  `PdfObjectId`, `IPdfObjectResolver`; **PdfException** — the damage it tolerates.
- **PdfIssue** and `PdfIssueKind` (Extraction subsystem, which owns the issue type, a deliberate
  exception to the usual direction of dependencies, as for `PdfDocument.Issues`).

#### Callers

- **PdfDocument** — `OptionalContent` reads it on first access.
- **PdfAnnotation** — `IsOptionalContentVisible` evaluates the annotation's `/OC`.
- **PdfContentInterpreter** — evaluates `/OC` of marked content, forms, and images.
- Applications — list the layers and evaluate visibility.
