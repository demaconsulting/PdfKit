### PdfContentDevice

#### Verification Approach

The `PdfContentDevice` unit is verified with unit tests in `Interpretation/PdfContentDeviceTests.cs`. The base class is
exercised through a subclass that overrides nothing; scopes and marked-content nodes are created through their internal
constructors so their chains are checked without running content. The graphics state, path, decoded font, and object
model types are documented dependencies used as they are; nothing is mocked. The image event tests run a hand-written
page through the interpreter into a collecting device and compare the event's typed image with the one
`PdfImageExtractor` lists (a documented dependency of the event, see the design).

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every device method does nothing by default, the state events included.
- Events carry their payload, location, state, and marked content, and compare by value.
- An image event describes its image on demand as the extractor's typed image model, sharing one description per image
  dictionary, and gives its visible fraction for a crop box.
- A state event is not stored and not applied by default, with the operator as its cause (value 0; the frame end is 1),
  and holds the depth, flags, cause, location, state, and marked content it is given.
- A clip event has no glyphs by default and holds the list it is given.
- Scope chains give their invoking indexes from the root and detect running streams; locations append their index.
- Scopes hold the effective resources of their content (page, operation list, form with and without own resources,
  Type 3 glyph with and without own resources, and a form run on its own) and the resolving document; `GetResource`
  returns the resolved resource, and null without an exception or an issue for a missing, unreadable, or unavailable
  one, and rejects null arguments.
- A scope is not a transparency group by default, with no flags and no group color space, and holds the flags and color
  space it is given; a scope event has no invoking state by default and holds the one it is given.
- Marked-content nodes read their MCID and find the nearest one.
- A device's stop request is noted when the device asks and is cleared by the interpreter when a run begins; the effect
  on a run (it ends without an issue) is verified with the interpreter's unit test
  (`PdfContentInterpreter_Run_DeviceRequestsStop_RunEnds`) and the text extractor's
  (`PdfTextExtractor_Run_TextLengthLimit_StopsRun`).

#### Test Scenarios

**PdfContentDevice_RequestStop_NotedUntilCleared**: a new device has no stop request; after it asks to stop (twice) the
request is noted, and clearing it, as the interpreter does when a run begins, removes it. This scenario is tested by
`PdfContentDevice_RequestStop_NotedUntilCleared`.

**PdfContentDevice_DefaultMethods_DoNothing**: a device without overrides receives one event of each kind and an issue
without an exception. This scenario is tested by `PdfContentDevice_DefaultMethods_DoNothing`.

**PdfContentDevice_DefaultStateEvents_DoNothing**: a device without overrides receives a save and a restore event
without an exception; an event given only a state has depth 0, is not stored or applied, and has the operator as its
cause; an event given a depth of 5, both flags, the frame end, a location, and marked content holds them and the very
state; the operator is value 0 and the frame end value 1. This scenario is tested by
`PdfContentDevice_DefaultStateEvents_DoNothing`.

**PdfContentDevice_ClipEventGlyphs_NullByDefaultHeldAsGiven**: a clip event created without glyphs has none, and one
created with a glyph list holds that very list. This scenario is tested by
`PdfContentDevice_ClipEventGlyphs_NullByDefaultHeldAsGiven`.

**PdfContentDevice_Events_CarryPayloadLocationStateAndMarkedContent**: a glyph event with a two-byte code reports code
length 2, invisibility from mode 3, its marked content, location, and state; two equal path events are equal. This
scenario is tested by `PdfContentDevice_Events_CarryPayloadLocationStateAndMarkedContent`.

**PdfContentDevice_ImageEvent_GetImage_TypedInfoOfPaintedImage**: a page that draws an RGB image with a soft mask that
has a matte (twice), an indexed image with a stencil mask, an image with a color-key mask, and an inline image naming an
indexed color space of the page resources is run into a collecting device; the first event's image has the RGB space,
its size, and the soft mask's matte, no stencil or color-key mask, and is not drawn; the stencil mask, color-key ranges,
and the inline image's indexed space (through the page resources) are found; the two events of the first image return
the same instance; and every image has the same color space family, matte, stencil mask size, and color-key mask as the
extractor lists for the same page. This scenario is tested by
`PdfContentDevice_ImageEvent_GetImage_TypedInfoOfPaintedImage`.

**PdfContentDevice_ImageEvent_DetachedEvent_DescribesDirectEntriesAndVisibleFraction** (boundary): an event built
without an interpreter, with a direct dictionary, describes its size, bits, and device gray space; its visible fraction
with a clip over the left half is 0.5 for a crop box that contains it and 0.25 for one that covers its lower half. This
scenario is tested by `PdfContentDevice_ImageEvent_DetachedEvent_DescribesDirectEntriesAndVisibleFraction`.

**PdfContentScope_GetPath_InvokingIndexesFromRoot** (boundary): a page, a form drawn by its operation 12, and a form
drawn by that form's operation 3 give the paths [], [12], and [12, 3]; a location adds its index, -1 adds none, the
default location gives [0]; the description names the chain; the chain detects running streams by reference and by
object identifier and counts forms. This scenario is tested by `PdfContentScope_GetPath_InvokingIndexesFromRoot`.

**PdfContentScope_Resources_PageFormType3Operations_EffectiveWithInheritance**: an operation list drawing two forms (one
with its own `/Resources`, one without) and showing a glyph of two Type 3 fonts (one with its own `/Resources`, one
without) gives five scopes whose resources are the argument for the root, the form's own and then the root's for the
forms, and the font's own and then the root's for the glyph procedures, all resolving through the document, with no
issue. This scenario is tested by `PdfContentScope_Resources_PageFormType3Operations_EffectiveWithInheritance`.

**PdfContentScope_Resources_PageAndRunFormRoots_PageOrFormResources**: running a page gives a scope whose resources are
the page's `Resources` and whose resolver is the page's; running a form on its own gives its own resources, and none
for a form without `/Resources`. This scenario is tested by
`PdfContentScope_Resources_PageAndRunFormRoots_PageOrFormResources`.

**PdfContentScope_Resources_RunFormInheritedResources_UsedOnlyWhenFormHasNone**: a form without `/Resources` run on its
own with `inheritedResources` has those as its scope resources and finds a color space named by its content, a form with
its own resources keeps them, and the same bare form run without inherited resources has none and reports the missing
resource. This scenario is tested by `PdfContentScope_Resources_RunFormInheritedResources_UsedOnlyWhenFormHasNone`.

**PdfContentScope_GetResource_FoundMissingUnreadable_ReturnsObjectOrNull** (error path): a pattern resource is returned
as the very object; a missing name, a missing category, an entry that is a reference to itself (unreadable), and a
scope created without resources or a document give null, with no exception and no issue. This scenario is tested by
`PdfContentScope_GetResource_FoundMissingUnreadable_ReturnsObjectOrNull`.

**PdfContentScope_GetResource_NullArguments_ThrowsArgumentNullException** (error path): a null category and a null name
are each refused with `ArgumentNullException`. This scenario is tested by
`PdfContentScope_GetResource_NullArguments_ThrowsArgumentNullException`.

**PdfContentScope_GroupProperties_NotAGroupByDefaultInvokingStateHeld**: a plain scope is not a transparency group and
has no isolated or knockout flag and no group color space; a scope given the group properties holds them; a scope event
without an invoking state has none, and one given a state holds that very instance. This scenario is tested by
`PdfContentScope_GroupProperties_NotAGroupByDefaultInvokingStateHeld`.

**PdfMarkedContent_Nesting_NearestMcidAndDepth**: P with MCID 3, Span without one, and Artifact with a name as MCID give
MCIDs 3, none, and none, nearest MCIDs 3, depth 3, the property list name, the location, and the description
`/P /Span /Artifact`. This scenario is tested by `PdfMarkedContent_Nesting_NearestMcidAndDepth`.

**PdfContentDevice_Events_OptionalContentAndClipFlags_DefaultsAndClippedOut**: the optional content flag of every event
kind is false by default; a glyph and an image outside a clipped state are clipped out and not in the unclipped state.
This scenario is tested by `PdfContentDevice_Events_OptionalContentAndClipFlags_DefaultsAndClippedOut`; the flags that
the interpreter sets on sequences, scopes, and events are verified by the optional content tests of the
*PdfContentInterpreter* unit.
