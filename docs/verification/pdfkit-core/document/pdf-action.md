### PdfAction

#### Verification Approach

The `PdfAction` unit is verified with unit tests in `Document/PdfActionTests.cs`. Actions and destinations are written
as low-level objects into link annotations of a document created with `PdfDocument.Create`, whose page list and catalog
supply the page indexes and named destinations, and are read through `PdfPage.GetAnnotations`; one test uses a page over
the in-memory `TestObjectResolver` to prove the behavior without a document. Nothing is mocked. The destination writer
`PdfDestinationTarget` is verified in `Document/PdfDestinationTargetTests.cs`: destinations of every kind are written as
items of a document's outline and read back with the destination reader of the reopened document.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- URI actions decode ASCII, UTF-8, UTF-16 with a byte order mark, and PDFDocEncoding bytes, with the map flag.
- Every explicit view type reads its parameters by position, with null parameters absent, and resolves its page.
- Named destinations resolve through `/Dests` and through a name tree with kids, as names and as strings, directly
  and through a `/D` dictionary.
- Remote go-to and launch actions are reported as written; named and other actions are read with their type.
- Unresolvable destinations are reported as unresolved or of unknown kind without exceptions.
- The destination writer writes every view kind as an array that the reader reads back with the same values, and refuses
  invalid pages, numbers, and names.

#### Test Scenarios

**PdfAction_Uri_DecodedAndMapFlag**: four byte forms of a URI and the map flag, type, dictionary, and text. This
scenario is tested by `PdfAction_Uri_DecodedAndMapFlag`.

**PdfAction_Uri_IndirectWithoutUri_NullUri** (boundary): an indirect action keeps its identifier and has no URI. This
scenario is tested by `PdfAction_Uri_IndirectWithoutUri_NullUri`.

**PdfAction_GoTo_ExplicitDestinationKinds_ParametersAndPage**: the eight view types, an `XYZ` with null parameters, and
an unknown type. This scenario is tested by `PdfAction_GoTo_ExplicitDestinationKinds_ParametersAndPage`.

**PdfAction_NamedDestination_DestsDictionary_Resolved**: a name and a string found in `/Dests`, one through a `/D`
dictionary. This scenario is tested by `PdfAction_NamedDestination_DestsDictionary_Resolved`.

**PdfAction_NamedDestination_NameTreeWithKids_Resolved**: a string from a go-to action and a name from `/Dest` found in
a two-kid name tree. This scenario is tested by `PdfAction_NamedDestination_NameTreeWithKids_Resolved`.

**PdfAction_Destinations_Unresolvable_ReportedUnresolved** (error path): an unknown name, a page outside the document,
an empty array, a number, and a name whose value is not a destination. This scenario is tested by
`PdfAction_Destinations_Unresolvable_ReportedUnresolved`.

**PdfAction_Destination_IntegerPage_IndexWhenInRange** (boundary): integer pages inside and outside the page range.
This scenario is tested by `PdfAction_Destination_IntegerPage_IndexWhenInRange`.

**PdfAction_RemoteGoTo_ReportedRaw**: a file specification dictionary with `/UF`, a remote destination, and the
new-window flag. This scenario is tested by `PdfAction_RemoteGoTo_ReportedRaw`.

**PdfAction_RemoteGoTo_StringFileNoDestination** (boundary): a string file without destination or flag. This scenario
is tested by `PdfAction_RemoteGoTo_StringFileNoDestination`.

**PdfAction_RemoteGoTo_WinWithoutFile_HasNoFile** (error path): a remote go-to action with `/Win` naming a file but no
`/F` has no file specification or name. This scenario is tested by `PdfAction_RemoteGoTo_WinWithoutFile_HasNoFile`.

**PdfAction_Launch_ReportedRaw**: a launch file in `/F` and one only in `/Win`. This scenario is tested by
`PdfAction_Launch_ReportedRaw`.

**PdfAction_NamedAndOtherTypes_ReadGenerically**: a named action's command, a JavaScript action, and an untyped
action. This scenario is tested by `PdfAction_NamedAndOtherTypes_ReadGenerically`.

**PdfAction_PageWithoutDocument_DestinationsUnresolved** (boundary): a page without a document keeps the page
identifier and the name but resolves neither. This scenario is tested by
`PdfAction_PageWithoutDocument_DestinationsUnresolved`.

**PdfDestinationTarget_Factories_WriteArraysTheReaderReadsBack**: a destination of each of the eight view kinds is
written as an outline item of a one-page document; the destination reader of the reopened document gives the same kinds
and page and the same position values, with a missing coordinate and magnification read as absent. This scenario is
tested by `PdfDestinationTarget_Factories_WriteArraysTheReaderReadsBack` (in `Document/PdfDestinationTargetTests.cs`).

**PdfDestinationTarget_Factories_InvalidArguments_Throw** (error path): a missing page, a coordinate that is not a
number or is infinite, a negative magnification, a missing, empty, or 4,097-character name are refused; a named
destination has its name, no page, and the unknown kind. This scenario is tested by
`PdfDestinationTarget_Factories_InvalidArguments_Throw`.
