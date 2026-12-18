### PdfJavaScriptInventory

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfJavaScriptInventory` unit answers one question safely: does this document carry JavaScript, and where? Security
conscious release pipelines assert that a published PDF contains no JavaScript. Before the unit, a consumer could only
find scripts by walking raw objects, and the only signal in the library was the indirect `ForbiddenAction` issue of
`PdfAChecker`, which needs a full conformance check against a standard. The inventory lists each JavaScript action at
each place it can run from, with its location kind, trigger, page index or field name where they apply, and its source
text (bounded), and never runs anything.

The unit is a static read, not a property of the document: the read visits the pages' annotations and the form, so it is
not constant time, and a cached value would go stale after an edit. `PdfFontInventory.Read` and `PdfStructureTree.Read`
are the precedents for the shape (a static `Read` with an options record of `Max*` limits whose `LimitName` equals the
option name, and a cancellation token).

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfJavaScriptInventory.cs` (the snapshot, `IsEmpty`, and
`Read`), `PdfJavaScriptInventory.Reader.cs` (the read), `PdfJavaScript.cs` (the read view of one script),
`PdfJavaScriptLocation.cs` (the location kinds), and `PdfJavaScriptInventoryOptions.cs` (the limits). The issue kind
`JavaScriptDefect`, its code `javascript.defect`, its factory (`IssueFactory.CreateJavaScriptDefect`), and the shared
`IssueLog` belong to the `Foundation` folder and `PdfErrorCodes`.

#### Data Model

- **PdfJavaScriptInventory** (public sealed partial class implementing `IReadOnlyList<PdfJavaScript>`, private
  constructor, created by `Read`): the list, `Count`, `IsEmpty`, the indexer, `IsTruncated`, and `Issues` (a snapshot of
  the log taken when the read ends, so the snapshot never grows). Immutable.
- **PdfJavaScript** (public sealed class, internal init): `Location`, `Trigger` (the `/AA` key without the slash, null
  when the action is not in an additional-actions dictionary), `Name` (the name-tree key), `PageIndex`, `FieldName`
  (fully qualified), `Source`, `IsSourceTruncated`, `IsChained` (reached through `/Next`), and `ObjectId` (the action
  object, null when direct).
- **PdfJavaScriptLocation** (public enum): `DocumentNameTree`, `DocumentOpenAction`, `DocumentAdditionalAction`,
  `PageAdditionalAction`, `AnnotationAction`, `AnnotationAdditionalAction`, and `FormFieldAdditionalAction`.
- **PdfJavaScriptInventoryOptions** (public sealed record): `MaxScripts` (1,000, at least 1), `MaxSourceLength` (32,768
  characters, at least 0), and `MaxNodes` (1,048,576, at least 1), validated in the `init` accessors, and `Default`.
- Private read state (nested in the partial class): the scripts in discovery order, the set of annotation dictionaries
  read (by identity), the node count, and a flag that says the read is over. `Place` is the immutable record of where an
  action was found (location, name, page index, field name, and the annotation dictionary whose widget names the field).

#### Key Methods

**Read(document, options, cancellationToken)**: refuses a null document, takes the default options for null, polls the
token, reads `document.Pages` (which refuses a disposed document), and runs the walker.

**Walker.Run**: reads the catalog, then each page in order (polling the token), then the form fields. The walker stops
as soon as the node budget or the script limit is spent.

**ReadCatalog**: the `/Names` `/JavaScript` name tree is read with `NameTreeReader.ReadAll`, given the caller's token
and a budget of the smaller of the tree reader's own limit and `MaxNodes`, so the tree read is bounded by the same work
bound as the rest of the read and polls the token. A cutoff of entries is the `MaxNodes` limit issue (and ends the read)
when `MaxNodes` set the budget, and otherwise a limit issue named `JavaScriptNameTreeEntries`; a cutoff of depth is a
limit issue named `JavaScriptNameTreeDepth`. Each value is an action and the key is the script's name. The `/OpenAction`
is an action unless it is an array (a destination). The `/AA` of the catalog is read as an additional-actions
dictionary.

**ReadPage**: the page's `/AA`, then each entry of its raw `/Annots` array (the page's own dictionary: annotations are
not inherited). An annotation dictionary is read once however many pages or entries list it; its `/A` is an action and
its `/AA` an additional-actions dictionary. The annotation's subtype does not matter, so link and widget annotations are
covered like any other. An annotation that is a widget of the form gets its field name from
`PdfForm.FindWidgetByDictionary` when a script is listed (the form is read only then, or at the end).

**ReadFormFields**: after the pages, `Form.Fields` are visited; a field whose dictionary was read as an annotation (a
field merged with its widget that a page lists) is skipped, because its scripts were listed with the page index and the
field name. The `/AA` of every other field is listed as `FormFieldAdditionalAction` with the field's full name. A form
whose own read was truncated (`PdfForm.IsTruncated`) makes the inventory truncated: one limit issue is reported with the
form's own limit name and value.

**ReadAdditional**: reads an additional-actions dictionary; each entry (one node of the budget) starts an action chain
and the key, as stored, is the trigger.

**ReadAction**: follows an action along `/Next` with an explicit stack of (value, chained) pairs and a set of the
objects visited in this chain (by identity, for dictionaries and for arrays). `/Next` is one action or an array of
actions at any depth; a nested array is expanded in order. An object met twice ends that branch with one defect that
names the cycle. An action is JavaScript when its `/S` is `/JavaScript` or it has a `/JS` entry (the test
`PdfAObjectScan` uses); other actions are walked through but not listed, so a script behind a harmless action is found.
An array as the open action is a destination and is skipped silently; an array anywhere else that is not a `/Next` value
is a defect.

**Source reading**: a `/JS` text string is decoded with `PdfString.ToText`; a `/JS` stream is decoded with
`PdfStream.GetDecodedData` and a limit of four bytes for each character of `MaxSourceLength` plus three, which covers
the longest encoding of that many characters and a byte order mark, and its bytes are decoded as a text string. A text
longer than the limit is cut (not inside a surrogate pair) and flagged; a stream whose decoded size exceeds the byte
limit (`limit.decoded-size`) is not read at all: the script is listed with an empty, flagged source. Both report one
`LimitReached` issue named `MaxSourceLength`. A decoding failure of another kind (a malformed filter) is a defect and an
empty source.

**Spend**: the node budget. One node is spent for each annotation entry, each action dictionary (each step of a chain),
each entry of an additional-actions dictionary, and each form field. When the budget is spent, the read stops, keeps
what it has, reports one `LimitReached` issue named `MaxNodes`, and the snapshot is truncated. The token is polled every
256 nodes.

**Limit of scripts**: when a script is found after `MaxScripts` scripts are listed, the read ends and one `LimitReached`
issue named `MaxScripts` is reported; a document with exactly `MaxScripts` scripts is complete.

#### Error Handling

Malformed data never throws. `NameTreeReader.TryResolve` turns a `PdfException` while resolving a value into absence. An
action that is not a dictionary, an array where an action is expected, an additional-actions entry that is not a
dictionary, an `/Annots` entry that is not a dictionary, an `/Annots` value that is not an array, a chain that returns
to an action it visited, a JavaScript action without `/JS` or with a `/JS` of the wrong type, a `/JS` stream that cannot
be decoded, a name longer than 1,024 characters, and a catalog that cannot be read are `PdfIssue` values of kind
`JavaScriptDefect` (warnings). A JavaScript action with no readable source is still listed (empty source), because
active content must not disappear from an audit. Each distinct message is recorded once, at most 100 defects are kept
followed by one that says later ones are not recorded, and limit issues are always kept (`IssueLog`). Caller mistakes
throw: `ArgumentNullException` for a null document, `ObjectDisposedException` for a disposed document,
`ArgumentOutOfRangeException` for an option out of range, and `OperationCanceledException` when the token is cancelled
(never swallowed, no partial result).

**Reading `IsEmpty` (the contract).** A listed script is there whatever `IsTruncated` says, so `Count > 0` is
conclusive. An empty inventory is proof of no JavaScript only when it is not truncated: the assertion is
`IsEmpty && !IsTruncated`.

**Approximations (the contract).** The inventory covers the catalog, the pages, the annotations the pages list, and the
form fields the form lists. It does not cover XFA form scripts, JavaScript inside embedded files or rich media, the
`/CO` calculation order, a field no `/Fields` array reaches (the page annotation that holds it is read), the `/A` of an
orphaned merged field widget that no page lists (only its `/AA`, as a field), or objects that nothing reaches.
`PdfAChecker` flags a `/JS` entry in any object it scans and can complement the inventory; the two agree on the
documents that the inventory covers, and a test proves it. The checker is not refactored onto the inventory: its scan
reports kinds of actions beyond JavaScript and has no locations.

#### Dependencies

- **NameTreeReader** — the name tree of scripts (`ReadAll`) and the shared tolerant resolution (`TryResolve`).
- **PdfForm** — the fields, their full names, `FindWidgetByDictionary`, and `IsTruncated` with its issues.
- **PdfPage** and **PdfDocument** — the pages, their raw dictionaries, the catalog, and the resolver.
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfStream` (filter decoding with an output limit), `PdfString`
  (text string decoding), `PdfName`, `PdfReference`, `PdfObjectId`; **PdfException** — the damage it tolerates.
- **PdfIssue**, `PdfIssueKind`, `PdfErrorCodes`, `IssueFactory`, and `IssueLog` (the `Foundation` folder and the root).

#### Callers

- Applications and the FileAssert `javascript` check — assert that a document contains no JavaScript, and list the
  scripts with their locations when it does.
