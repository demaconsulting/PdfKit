### PdfExtGState

#### Verification Approach

The `PdfExtGState` unit is verified with unit tests in `Content/PdfExtGStateTests.cs`. The parameter dictionaries are
inspected through the object model, a documented dependency; the expected blend mode names are the names of ISO
32000-2, written out in the test. `PdfSoftMaskDefinition` is a documented dependency used as it is (the tests give
`ToDictionary` the entry its resource cache would build).

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Set parameters are written as `/ca`, `/CA`, and `/BM`; unset ones are left out.
- Every blend mode is written with its PDF name.
- Equal parameter sets are equal values; the soft mask is compared by instance.
- A soft-mask entry given by the resource cache is written as `/SMask`, otherwise nothing is.
- Opacities outside 0 to 1 and undefined blend modes are refused when set.

#### Test Scenarios

**PdfExtGState_ToDictionary_SetParameters_WrittenAndOthersOmitted**: a state with every parameter writes `/Type`,
`/ca 0.5`, `/CA 0.25`, and `/BM /ColorDodge`; an empty state writes only `/Type`. This scenario is tested by
`PdfExtGState_ToDictionary_SetParameters_WrittenAndOthersOmitted`.

**PdfExtGState_BlendMode_EveryMode_WrittenWithPdfName**: the 16 modes are written as `Normal` to `Luminosity` in order.
This scenario is tested by `PdfExtGState_BlendMode_EveryMode_WrittenWithPdfName`.

**PdfExtGState_Equality_EqualParameters_AreEqual**: equal fill opacities are equal; the same value as fill and as
stroke opacity is not. This scenario is tested by `PdfExtGState_Equality_EqualParameters_AreEqual`.

**PdfExtGState_ToDictionary_SoftMaskEntry_WrittenAsSMask**: the entry that the resource cache built is written as
`/SMask`, and a state without one has no `/SMask`. This scenario is tested by
`PdfExtGState_ToDictionary_SoftMaskEntry_WrittenAsSMask`.

**PdfExtGState_ToDictionary_SoftMaskNone_WritesName**: the clearing mask is written as the name `/None` next to a fill
opacity. This scenario is tested by `PdfExtGState_ToDictionary_SoftMaskNone_WritesName`.

**PdfExtGState_Equality_SoftMaskInstances_ComparedByInstance**: states with the same mask instance are equal, states
with different instances (also of equal definitions) or without a mask are not, and two states with the clearing mask
are equal. This scenario is tested by `PdfExtGState_Equality_SoftMaskInstances_ComparedByInstance`.

**PdfExtGState_Init_InvalidValues_ThrowArgumentOutOfRangeException** (error path): −0.1, 1.5, and NaN are refused for
both opacities, and an undefined blend mode is refused. This scenario is tested by
`PdfExtGState_Init_InvalidValues_ThrowArgumentOutOfRangeException`.
