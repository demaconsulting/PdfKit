### PdfGraphicsState

#### Verification Approach

The `PdfGraphicsState` unit is verified with unit tests in `Interpretation/PdfGraphicsStateTests.cs`. The records are
created and changed directly; the expected initial values are those of ISO 32000-2 Tables 51 and 52. The matrix,
enumeration, and object model types are documented dependencies used as they are; nothing is mocked.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The initial state has the standard initial values.
- A change creates a new state and shares unchanged values.
- The transparency and overprint parameters and the last parameter dictionary are held as given.
- Colors give their pattern name, resolved pattern object, and numeric values; dash patterns copy their lengths and
  compare by value.
- The typed soft mask holds its dictionary, transformation, subtype, group, backdrop, and transfer function as given,
  next to the raw soft mask, with none by default.

#### Test Scenarios

**PdfGraphicsState_Initial_StandardInitialValues**: every property of the initial state has its standard initial
value. This scenario is tested by `PdfGraphicsState_Initial_StandardInitialValues`.

**PdfGraphicsState_With_CopyOnWrite_OriginalUnchanged**: changing the rendering mode and transformation creates a new
instance, keeps the original's values, and shares the fill color. This scenario is tested by
`PdfGraphicsState_With_CopyOnWrite_OriginalUnchanged`.

**PdfGraphicsState_ExtGStateFields_HeldAsGiven**: every transparency and overprint parameter and the parameter
dictionary are held, dictionaries by identity. This scenario is tested by
`PdfGraphicsState_ExtGStateFields_HeldAsGiven`.

**PdfColorState_Components_PatternNameAndValues**: a pattern color gives its trailing name and numbers; an RGB color
gives no name, its values, and `/DeviceRGB 1 0 0`; the initial color is 0. This scenario is tested by
`PdfColorState_Components_PatternNameAndValues`.

**PdfColorState_Initial_Components_CannotBeMutated** (error path): a write through the initial color's component list,
seen as a mutable list, throws `NotSupportedException` and the initial color keeps its value 0. This scenario is tested
by `PdfColorState_Initial_Components_CannotBeMutated`.

**PdfColorState_Pattern_HeldAsGivenNullByDefault**: a color given a shading pattern dictionary holds that very object
next to its pattern name; the initial color has none; a copy with other components carries the pattern until it is
replaced, and replacing it with null clears it. This scenario is tested by
`PdfColorState_Pattern_HeldAsGivenNullByDefault`.

**PdfGraphicsState_SoftMaskInfo_HeldAsGiven**: a state given a soft-mask dictionary and a typed `PdfSoftMask` holds both
as given, a copy with another line width carries the typed mask, the initial state has none, and the typed mask keeps
its transformation, subtype, group form, backdrop, and transfer function, with `Unknown` as the default subtype. This
scenario is tested by `PdfGraphicsState_SoftMaskInfo_HeldAsGiven`. The initial state's null `SoftMaskInfo` is also
checked by `PdfGraphicsState_Initial_StandardInitialValues`.

**PdfDashPattern_Values_CopiedAndComparedByValue** (error path): the lengths are copied from a list changed afterwards,
equal patterns are equal with equal hash codes, a different phase differs, the description is `[3 2] 1`, and null
lengths are refused. This scenario is tested by `PdfDashPattern_Values_CopiedAndComparedByValue`.

**PdfGraphicsState_IsOutsideClip_BoundsOverlap_ConservativeAtEdges** (boundary): the initial state has no clip and
nothing is outside it; for a state clipped to [0 0 100 100] a box inside, partly inside, and touching each edge is not
outside, and a box beyond each of the four sides is. This scenario is tested by
`PdfGraphicsState_IsOutsideClip_BoundsOverlap_ConservativeAtEdges`.

**PdfGraphicsState_IsOutsideClip_EmptyClip_EverythingOutside**: with an empty clip a box at the origin is outside. This
scenario is tested by `PdfGraphicsState_IsOutsideClip_EmptyClip_EverythingOutside`.
