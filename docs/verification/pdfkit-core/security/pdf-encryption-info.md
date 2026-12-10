### PdfEncryptionInfo

#### Verification Approach

The `PdfEncryptionInfo` unit is verified with unit tests in `Security/PdfEncryptionInfoTests.cs`. The values are passed
directly to the internal constructor, so the unit is tested without the security handler, a document, or any test
double.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every constructor value is reported by its property, and a null handler name is refused.
- Each of the eight permission bits decodes to its flag; a negative `/P` with the reserved bits set decodes to the eight
  flags only, and the raw value stays signed.
- The algorithm is the strongest cipher among the string, stream, and embedded file methods, or none.

#### Test Scenarios

**PdfEncryptionInfo_Constructor_Values_AreReported**: an instance with distinct values reports each of them. This
scenario is tested by `PdfEncryptionInfo_Constructor_Values_AreReported`.

**PdfEncryptionInfo_Constructor_NullFilter_ThrowsArgumentNullException** (error path): the handler name is required.
This scenario is tested by `PdfEncryptionInfo_Constructor_NullFilter_ThrowsArgumentNullException`.

**PdfEncryptionInfo_Permissions_SingleBit_DecodesFlag**: for bits 3, 4, 5, 6, 9, 10, 11, and 12, a `/P` with only that
bit set decodes to exactly the flag of ISO 32000-2 Table 22. This scenario is tested by
`PdfEncryptionInfo_Permissions_SingleBit_DecodesFlag`.

**PdfEncryptionInfo_Permissions_NegativeValueWithReservedBits_DecodesOnlyKnownFlags** (boundary): `-4` (all permissions
and the reserved bits) decodes to the eight flags with the raw value `-4`, and `0xFFFFF0C0` (reserved bits only)
decodes to none. This scenario is tested by
`PdfEncryptionInfo_Permissions_NegativeValueWithReservedBits_DecodesOnlyKnownFlags`.

**PdfEncryptionInfo_Algorithm_Methods_SummarizesStrongestCipher**: RC4, AES-128, and AES-256 filters, mixed filters
where the strongest wins, and all-clear filters give the expected algorithm. This scenario is tested by
`PdfEncryptionInfo_Algorithm_Methods_SummarizesStrongestCipher`.
