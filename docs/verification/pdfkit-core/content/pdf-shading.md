### PdfShading

#### Verification Approach

The `PdfShading` unit (with `PdfGradientStop` and `PdfShadingOptions`) is verified with unit tests in
`Content/PdfShadingTests.cs`. The shading dictionary is inspected through the internal `ToDictionary` member, and the
written color function is loaded and evaluated with `PdfFunction`, the function reader of the same library, which is a
documented test-only dependency: it proves that what is written computes the colors that the stops describe, not only
that it has a certain shape. The soft mask of the stop opacities is applied through a `PdfContentBuilder` over a
`RecordingContentTarget`, whose resource cache adds the group form and the gray shading to a `TestImageCollector`.
`PdfSoftMaskDefinition`, `PdfContentBuilder`, `DocumentResourceCache`, and `PdfColor` are documented dependencies used
as they are; nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- An axial shading is `/ShadingType 2` with four coordinates and a radial shading `/ShadingType 3` with six; the
  `/ColorSpace` is the device name of the stops, `/Extend` has two booleans (true by default), and `/Function` is a
  direct dictionary.
- Two stops at 0 and 1 are one exponential function with exponent 1; more stops, or a first or last stop inside the
  range, are a stitching function of exponential functions with strictly increasing bounds and no piece of zero length.
- The written function, loaded and evaluated, gives the interpolated stop colors in DeviceGray, DeviceRGB, and
  DeviceCMYK, the end colors outside the first and last stop, and a step at a hard edge.
- Invalid arguments are refused with the documented exception types and parameter names.
- `HasTransparency` is true exactly when a stop opacity is below 1, and then the soft mask is a luminosity mask whose
  group paints a DeviceGray shading of the same geometry, extension, and offsets with the opacities as gray levels, over
  the bounding box `[-32767 -32767 32767 32767]`.
- The shading keeps a private copy of its stops.

#### Test Scenarios

**PdfShading_Axial_TwoStops_WritesType2ShadingWithExponentialFunction**: a red-to-blue axial shading writes type 2,
`/DeviceRGB`, the four coordinates, and an exponential function with `/C0 [1 0 0]`, `/C1 [0 0 1]`, `/N 1`, and
`/Domain [0 1]`; the properties report the kind, points, and zero radii. This scenario is tested by
`PdfShading_Axial_TwoStops_WritesType2ShadingWithExponentialFunction`.

**PdfShading_Radial_TwoStops_WritesType3ShadingWithSixCoords**: a radial shading with a focal point writes type 3 with
the start circle first in `/Coords`. This scenario is tested by
`PdfShading_Radial_TwoStops_WritesType3ShadingWithSixCoords`.

**PdfShading_Axial_ThreeStops_WritesStitchingFunctionWithBoundsAndEncode**: three stops write a type 3 function with two
exponential pieces, the bound at the middle stop, and `/Encode [0 1 0 1]`. This scenario is tested by
`PdfShading_Axial_ThreeStops_WritesStitchingFunctionWithBoundsAndEncode`.

**PdfShading_Axial_FirstStopAfterZeroAndLastBeforeOne_PadsWithConstantPieces**: stops at 0.2 and 0.8 write three pieces
with the bounds 0.2 and 0.8, and the evaluated function is the first color up to 0.2, the blend at 0.5, and the last
color from 0.8. This scenario is tested by
`PdfShading_Axial_FirstStopAfterZeroAndLastBeforeOne_PadsWithConstantPieces`.

**PdfShading_Axial_HardStop_WritesNoZeroLengthPiece**: two stops at 0.5 write two pieces and one bound; the function is
the first color just before 0.5 and the second color at 0.5. This scenario is tested by
`PdfShading_Axial_HardStop_WritesNoZeroLengthPiece`.

**PdfShading_Axial_AllStopsSameOffset_WritesStep**: stops at one offset in the middle make a step; at offset 0 or 1 a
single constant function remains, with the inner stop's color. This scenario is tested by
`PdfShading_Axial_AllStopsSameOffset_WritesStep`.

**PdfShading_Functions_EvaluatedAtOffsets_InterpolateColors**: three-stop RGB, two-stop gray, and two-stop CMYK shadings
evaluate to the interpolated components with one output per component. This scenario is tested by
`PdfShading_Functions_EvaluatedAtOffsets_InterpolateColors`.

**PdfShading_Options_ExtendFlags_WrittenAsBooleans**: the default extends both ends; `ExtendStart` false and `ExtendEnd`
false are written in their positions for axial and radial shadings; the default options object is the one used. This
scenario is tested by `PdfShading_Options_ExtendFlags_WrittenAsBooleans`.

**PdfShading_ColorSpace_FromStops_WrittenAsDeviceName**: gray, RGB, and CMYK stops write `/DeviceGray`, `/DeviceRGB`,
and `/DeviceCMYK`, and `ColorSpace` reports them. This scenario is tested by
`PdfShading_ColorSpace_FromStops_WrittenAsDeviceName`.

**PdfShading_Axial_MixedColorSpaces_ThrowsArgumentException** (error path): stops in RGB and gray are refused by both
factories. This scenario is tested by `PdfShading_Axial_MixedColorSpaces_ThrowsArgumentException`.

**PdfShading_Factories_InvalidInput_Throw** (error path): null stops, no stop, one stop, a null stop, decreasing
offsets, coincident points, a NaN or infinite coordinate, a negative or NaN radius, both radii zero, and equal circles
are refused with the documented exception. This scenario is tested by `PdfShading_Factories_InvalidInput_Throw`.

**PdfShading_HasTransparency_StopOpacityBelowOne_IsTrue**: an opaque shading has no transparency and no mask; an opacity
of 0.999 makes it transparent with one shared mask. This scenario is tested by
`PdfShading_HasTransparency_StopOpacityBelowOne_IsTrue`.

**PdfShading_AlphaMask_Stops_GrayShadingOfOpacitiesWithSameGeometry**: applying the mask of a radial shading with three
opacities adds a group form that paints `/Sh1 sh`, a `/Group` with `/CS /DeviceGray`, and a DeviceGray type 3 shading
with the same coordinates and extension whose function evaluates to the opacities. This scenario is tested by
`PdfShading_AlphaMask_Stops_GrayShadingOfOpacitiesWithSameGeometry`.

**PdfShading_Stops_SourceArrayChangedAfterwards_ShadingUnchanged**: changing the array that the stops came from does not
change the shading. This scenario is tested by `PdfShading_Stops_SourceArrayChangedAfterwards_ShadingUnchanged`.

**PdfGradientStop_Constructor_InvalidValues_ThrowArgumentOutOfRangeException** (error path): an offset or an opacity
below 0, above 1, or NaN is refused with the parameter name, and the default opacity is 1. This scenario is tested by
`PdfGradientStop_Constructor_InvalidValues_ThrowArgumentOutOfRangeException`.

**PdfGradientStop_Equality_EqualValues_AreEqual**: stops with equal values are equal with equal hash codes, and a
different opacity differs. This scenario is tested by `PdfGradientStop_Equality_EqualValues_AreEqual`.
