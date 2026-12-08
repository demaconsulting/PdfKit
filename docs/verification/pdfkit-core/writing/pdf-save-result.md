### PdfSaveResult

#### Verification Approach

The `PdfSaveResult` unit is verified with unit tests in `Writing/PdfSaveResultTests.cs`, which also cover
`PdfByteRange`. Results are created through the internal constructor with hand-built data; no mocking is used.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every reported value equals what the result was created with and is unaffected by later changes to the source data.
- Positions are found by reference identity only.

#### Test Scenarios

**PdfSaveResult_Properties_ReportWrittenLayout**: length, start offset, section offset, revision flag, object
offsets, and identities are reported as given, and clearing the source dictionaries afterwards changes nothing. This
scenario is tested by `PdfSaveResult_Properties_ReportWrittenLayout`.

**PdfSaveResult_GetPositions_TrackedValue_ReturnsRangesByIdentity**: a tracked value written twice returns both
ranges, an equal but distinct instance returns none, and null is refused. This scenario is tested by
`PdfSaveResult_GetPositions_TrackedValue_ReturnsRangesByIdentity`.

**PdfSaveResult_PdfByteRange_ValueSemantics**: byte ranges with the same offset and length are equal, others are not,
and the members return their values. This scenario is tested by `PdfSaveResult_PdfByteRange_ValueSemantics`.
