### PdfSoftMaskDefinition

#### Verification Approach

The `PdfSoftMaskDefinition` unit (with `PdfSoftMaskOptions`) is verified with unit tests in
`Content/PdfSoftMaskDefinitionTests.cs`. A soft mask is written when a graphics state that holds it is applied, so each
test applies a state through a `PdfContentBuilder` over a `RecordingContentTarget`, whose resource cache adds its
objects to a `TestImageCollector`, and inspects the group form and the graphics state dictionary through the object
model. `PdfContentBuilder`, `DocumentResourceCache`, `StreamContentTarget`, `PdfExtGState`, `PdfTransparencyGroup`, and
the standard fonts and images are documented dependencies used as they are; nothing is mocked. The test that tags inside
a callback needs the structure builder of a real `PdfDocument`, a documented dependency.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- An alpha mask is a `/Type /Mask /S /Alpha` dictionary and a luminosity mask `/S /Luminosity` with `/BC` when a
  backdrop is set; each refers with `/G` to an isolated transparency group form that has the bounding box, the content
  the callback drew, and resources of its own (empty when nothing is used); `/CS` is written for a luminosity mask only.
- The clearing mask is the name `/None` and adds no object.
- A null callback, an empty bounding box, a backdrop in another color space than the group, and an undefined group color
  space are refused.
- The callback runs once per document however many states use the mask, once for each document that uses it, may finish
  its builder itself, and its builder is finished by PdfKit otherwise.
- A mask that (indirectly) uses itself, a builder left with an open `q`, a callback that throws, and tagging inside the
  callback are refused without leaving an object or content behind (objects and cache entries that the callback added
  before it failed are discarded, nested ones included, except for the unused object numbers), and a failed callback
  does not stop the next use.

#### Test Scenarios

**PdfSoftMaskDefinition_Alpha_WritesAlphaMaskDictionaryAndGroupForm**: an alpha mask whose group paints a red rectangle
writes the group form (object 1) and a state (object 2) whose `/SMask` is `<</Type /Mask /S /Alpha /G 1 0 R>>`; the
form has `/BBox [10 20 110 70]`, an isolated `/Group` without `/CS`, and the content `1 0 0 rg`, `10 20 100 50 re`,
`f`. This scenario is tested by `PdfSoftMaskDefinition_Alpha_WritesAlphaMaskDictionaryAndGroupForm`.

**PdfSoftMaskDefinition_Luminosity_WritesGroupColorSpaceAndBackdrop**: a luminosity mask in DeviceRGB with the backdrop
orange (1, 0.5, 0) writes `/S /Luminosity`, `/BC [1 0.5 0]`, and a group with `/CS /DeviceRGB`. This scenario is tested
by `PdfSoftMaskDefinition_Luminosity_WritesGroupColorSpaceAndBackdrop`.

**PdfSoftMaskDefinition_Luminosity_DefaultOptions_GrayGroupAndNoBackdrop**: with the default options the group has
`/CS /DeviceGray` and `/BC` is left out. This scenario is tested by
`PdfSoftMaskDefinition_Luminosity_DefaultOptions_GrayGroupAndNoBackdrop`.

**PdfSoftMaskDefinition_None_WritesNameNone**: the clearing mask writes one object, the state, whose `/SMask` is the
name `/None`; `IsNone` is true and `Subtype` null. This scenario is tested by
`PdfSoftMaskDefinition_None_WritesNameNone`.

**PdfSoftMaskDefinition_Luminosity_BackdropOfOtherColorSpace_ThrowsArgumentException** (error path): an RGB backdrop
with the default DeviceGray group is refused, naming `options`. This scenario is tested by
`PdfSoftMaskDefinition_Luminosity_BackdropOfOtherColorSpace_ThrowsArgumentException`.

**PdfSoftMaskDefinition_Factories_InvalidArguments_Throw** (error path): a null callback for both factories, a default
box and boxes with no width or no height, and an undefined group color space are refused. This scenario is tested by
`PdfSoftMaskDefinition_Factories_InvalidArguments_Throw`.

**PdfSoftMaskDefinition_DrawCallback_Resources_RegisteredInGroupNotInPage**: a mask that draws nothing has an empty
`/Resources`; a mask that draws an image and text has `/XObject` and `/Font` entries in its group, and the page's own
resources have neither. This scenario is tested by
`PdfSoftMaskDefinition_DrawCallback_Resources_RegisteredInGroupNotInPage`.

**PdfSoftMaskDefinition_DrawCallback_UsedTwiceInDocument_RunsOnce**: three states that use one mask (two of them equal)
call the callback once, add one group form and two states, and both states refer to the same `/G`. This scenario is
tested by `PdfSoftMaskDefinition_DrawCallback_UsedTwiceInDocument_RunsOnce`.

**PdfSoftMaskDefinition_DrawCallback_SameDefinitionInTwoDocuments_DrawnPerDocument**: the same mask applied in two
documents calls the callback twice, and each document has its own group form. This scenario is tested by
`PdfSoftMaskDefinition_DrawCallback_SameDefinitionInTwoDocuments_DrawnPerDocument`.

**PdfSoftMaskDefinition_DrawCallback_UsesOwnMask_ThrowsInvalidOperationException** (error path): a group that applies a
state with its own mask is refused, twice (nothing is cached), with no object and no content written. This scenario is
tested by `PdfSoftMaskDefinition_DrawCallback_UsesOwnMask_ThrowsInvalidOperationException`.

**PdfSoftMaskDefinition_DrawCallback_MasksUseEachOther_ThrowsInvalidOperationException** (error path): two masks whose
groups use each other are refused. This scenario is tested by
`PdfSoftMaskDefinition_DrawCallback_MasksUseEachOther_ThrowsInvalidOperationException`.

**PdfSoftMaskDefinition_DrawCallback_FinishesBuilder_IsAccepted**: a callback that calls `Finish` is accepted and the
group form holds its content. This scenario is tested by
`PdfSoftMaskDefinition_DrawCallback_FinishesBuilder_IsAccepted`.

**PdfSoftMaskDefinition_DrawCallback_LeavesStateOpen_ThrowsInvalidOperationException** (error path): a callback that
saves the state without restoring it leaves a builder that cannot be finished; the call throws and no object or content
is written. This scenario is tested by
`PdfSoftMaskDefinition_DrawCallback_LeavesStateOpen_ThrowsInvalidOperationException`.

**PdfSoftMaskDefinition_DrawCallback_Throws_PropagatesAndWritesNothing** (error path): a callback that throws a
`FormatException` has that exception propagate unchanged from `SetGraphicsState`; nothing is written and the builder
still draws. This scenario is tested by `PdfSoftMaskDefinition_DrawCallback_Throws_PropagatesAndWritesNothing`.

**PdfSoftMaskDefinition_DrawCallback_DrawsThenThrows_DiscardsWhatItAdded** (error path): a callback that draws an image
and a shading and then throws propagates its exception, and every object it added is discarded (the numbers stay
used); the builder still draws. This scenario is tested by
`PdfSoftMaskDefinition_DrawCallback_DrawsThenThrows_DiscardsWhatItAdded`.

**PdfSoftMaskDefinition_DrawCallback_TagInsideCallback_ThrowsInvalidOperationException** (error path): a group that tags
its content with an open structure element is refused, because the group is neither a page nor a form. This scenario is
tested by `PdfSoftMaskDefinition_DrawCallback_TagInsideCallback_ThrowsInvalidOperationException`.
