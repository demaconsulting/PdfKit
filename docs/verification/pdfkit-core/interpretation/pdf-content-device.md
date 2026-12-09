### PdfContentDevice

#### Verification Approach

The `PdfContentDevice` unit is verified with unit tests in `Interpretation/PdfContentDeviceTests.cs`. The base class is
exercised through a subclass that overrides nothing; scopes and marked-content nodes are created through their internal
constructors so their chains are checked without running content. The graphics state, path, decoded font, and object
model types are documented dependencies used as they are; nothing is mocked.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every device method does nothing by default.
- Events carry their payload, location, state, and marked content, and compare by value.
- Scope chains give their invoking indexes from the root and detect running streams; locations append their index.
- Marked-content nodes read their MCID and find the nearest one.
- A device's stop request ends the current run without an issue and is cleared when the next run begins; this needs
  an interpreter, so it is verified with the interpreter's unit tests
  (`PdfContentInterpreter_Run_DeviceRequestsStop_RunEnds`) and the text extractor's
  (`PdfTextExtractor_Run_TextLengthLimit_StopsRun`).

#### Test Scenarios

**PdfContentDevice_DefaultMethods_DoNothing**: a device without overrides receives one event of each kind and an issue
without an exception. This scenario is tested by `PdfContentDevice_DefaultMethods_DoNothing`.

**PdfContentDevice_Events_CarryPayloadLocationStateAndMarkedContent**: a glyph event with a two-byte code reports code
length 2, invisibility from mode 3, its marked content, location, and state; two equal path events are equal. This
scenario is tested by `PdfContentDevice_Events_CarryPayloadLocationStateAndMarkedContent`.

**PdfContentScope_GetPath_InvokingIndexesFromRoot** (boundary): a page, a form drawn by its operation 12, and a form
drawn by that form's operation 3 give the paths [], [12], and [12, 3]; a location adds its index, -1 adds none, the
default location gives [0]; the description names the chain; the chain detects running streams by reference and by
object identifier and counts forms. This scenario is tested by `PdfContentScope_GetPath_InvokingIndexesFromRoot`.

**PdfMarkedContent_Nesting_NearestMcidAndDepth**: P with MCID 3, Span without one, and Artifact with a name as MCID give
MCIDs 3, none, and none, nearest MCIDs 3, depth 3, the property list name, the location, and the description
`/P /Span /Artifact`. This scenario is tested by `PdfMarkedContent_Nesting_NearestMcidAndDepth`.
