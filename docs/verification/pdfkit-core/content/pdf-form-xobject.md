### PdfFormXObject

#### Verification Approach

The `PdfFormXObject` unit is verified with unit tests in `Content/PdfFormXObjectTests.cs`. Forms are created with the
resource cache of a `RecordingContentTarget`, whose `TestImageCollector` receives the form streams, so the forms are
tested without a document. The content builder, the resource cache, the standard fonts, and the object model are
documented dependencies used as they are.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A finished form is a stream with `/Type`, `/Subtype /Form`, `/BBox`, `/Matrix` unless identity, its own
  `/Resources`, `/Group` when set, and its content; its reference is reported.
- A group writes `/CS`, `/I`, and `/K` only when set.
- Values are reported before finishing, without a reference; the content can be begun once; a form cannot draw itself.
- A form can draw another finished form, named in its own resources.

#### Test Scenarios

**PdfFormXObject_Finish_FormWithMatrixAndGroup_AddsFormStream**: a form with a scaling matrix and an isolated knockout
RGB group, drawing Helvetica text, is a stream with its type, subtype, bounding box, matrix, `/F1` resource, group
(`/S /Transparency`, `/CS /DeviceRGB`, `/I true`, `/K true`), and content. This scenario is tested by
`PdfFormXObject_Finish_FormWithMatrixAndGroup_AddsFormStream`.

**PdfFormXObject_Finish_Defaults_OmitsMatrixAndGroupEntries** (boundary): a form with the identity matrix and no group
has neither entry; a default group writes only `/Type` and `/S`. This scenario is tested by
`PdfFormXObject_Finish_Defaults_OmitsMatrixAndGroupEntries`.

**PdfFormXObject_Properties_BeforeFinish_ReportValuesWithoutReference**: an form not yet drawn reports its bounding box,
matrix, and group, is not finished, has no reference, and has added nothing. This scenario is tested by
`PdfFormXObject_Properties_BeforeFinish_ReportValuesWithoutReference`.

**PdfFormXObject_BeginContent_TwiceOrDrawingItself_ThrowsInvalidOperationException** (error path): a second
`BeginContent`, before and after finishing, and drawing the form in its own content are refused. This scenario is
tested by `PdfFormXObject_BeginContent_TwiceOrDrawingItself_ThrowsInvalidOperationException`.

**PdfFormXObject_BeginContent_NestedForm_RegisteredInFormResources**: an outer form drawing a finished inner form names
it `/Fm1` in its own `/XObject` resources. This scenario is tested by
`PdfFormXObject_BeginContent_NestedForm_RegisteredInFormResources`.

**PdfTransparencyGroup_Init_Values_CheckedAndCompared** (error path): an undefined group color space and a null cache
are refused; equal groups are equal. This scenario is tested by `PdfTransparencyGroup_Init_Values_CheckedAndCompared`.
