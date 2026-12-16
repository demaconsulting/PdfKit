### PdfSaveOptions

#### Verification Approach

The `PdfSaveOptions` unit is verified with unit tests in `Writing/PdfSaveOptionsTests.cs`. The unit has no
dependencies beyond the object model, so no mocking is used; tests create options and call the internal validation
directly.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every default is as documented and valid; valid combinations pass validation.
- Every invalid combination is refused with `ArgumentException`.

#### Test Scenarios

**PdfSaveOptions_Defaults_AreFullTableCompressedAndValid**: new options are a full save with a classic table, compressed
streams, no object streams, no encryption or encryption removal, nothing tracked, and pass validation. This scenario is
tested by `PdfSaveOptions_Defaults_AreFullTableCompressedAndValid`.

**PdfSaveOptions_Validate_ValidCombinations_Pass**: object streams with a cross-reference stream, an uncompressed
decrypted copy, an uncompressed incremental save with a tracked value, and full saves with encryption (AES-256 with
object streams, AES-128 with metadata in the clear, and RC4-40) pass. This scenario is tested by
`PdfSaveOptions_Validate_ValidCombinations_Pass`.

**PdfSaveOptions_Validate_InvalidCombinations_ThrowsArgumentException** (error path): object streams with a table and an
incremental save with a cross-reference stream, with encryption removal, or with encryption, encryption together with
encryption removal, RC4 with metadata in the clear, and passwords that PDFDocEncoding cannot represent for AES-128 and
RC4 are refused when the options are used, and undefined mode and format values, a null tracked collection, and a
collection holding null are refused when they are set. This scenario is tested by
`PdfSaveOptions_Validate_InvalidCombinations_ThrowsArgumentException`.
