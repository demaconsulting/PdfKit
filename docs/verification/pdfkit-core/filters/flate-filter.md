### FlateFilter

#### Verification Approach

The `FlateFilter` unit is verified with unit tests in `Filters/FlateFilterTests.cs`. The unit has no dependencies
beyond the exception types, so no mocking is used. Compressed test data is produced by the .NET compression library
(`ZLibStream` and `DeflateStream` in `TestSupport/TestEncoders.cs`), an independent zlib implementation, at every
compression level so that stored, fixed-Huffman, and dynamic-Huffman blocks are all exercised. Published zlib vectors
and hand-built bit streams cover specific cases. The encoder is verified by decoding its output with the unit's own
decoder (itself verified against the independent library) and with the platform `ZLibStream`; tests never compare
compressed bytes, because they may differ between .NET versions.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Data compressed at every level, including multi-block data, decodes to the original.
- Raw deflate data and data with a wrong or missing checksum decode completely.
- Truncated and corrupt data yield exactly the data decoded before the damage.
- Output of exactly the limit is accepted; one byte more is refused with `PdfFormatException`.
- Encoded data of any size decodes back exactly, and is a valid zlib stream for the platform decompressor.
- `Inspect` reports the header, completeness, checksum, trailing bytes, and length of intact and damaged streams, and
  enforces the output limit.

#### Test Scenarios

**FlateFilter_Decode_ZlibData_ReturnsOriginal**: sample data from 1 to 300,000 bytes compressed with no compression,
fastest, optimal, and smallest size decodes to the original (seven cases). This scenario is tested by
`FlateFilter_Decode_ZlibData_ReturnsOriginal`.

**FlateFilter_Decode_KnownZlibVectors_ReturnsText**: the reference-library encodings of "a" and "hello" decode to the
text. This scenario is tested by `FlateFilter_Decode_KnownZlibVectors_ReturnsText`.

**FlateFilter_Decode_RawDeflateWithoutHeader_ReturnsOriginal**: deflate data without the zlib header decodes. This
scenario is tested by `FlateFilter_Decode_RawDeflateWithoutHeader_ReturnsOriginal`.

**FlateFilter_Decode_WrongChecksum_ReturnsOriginal** (error path): corrupted checksum bytes do not prevent decoding.
This scenario is tested by `FlateFilter_Decode_WrongChecksum_ReturnsOriginal`.

**FlateFilter_Decode_MissingChecksum_ReturnsOriginal** (boundary): data without its checksum decodes completely. This
scenario is tested by `FlateFilter_Decode_MissingChecksum_ReturnsOriginal`.

**FlateFilter_Decode_TruncatedData_ReturnsDecodedPrefix** (error path): data cut in half yields a non-empty prefix of
the original. This scenario is tested by `FlateFilter_Decode_TruncatedData_ReturnsDecodedPrefix`.

**FlateFilter_Decode_CorruptBlock_ReturnsDataBeforeCorruption** (error path): a complete 20-byte stored block
followed by a block of the invalid type 3 yields exactly the 20 bytes. This scenario is tested by
`FlateFilter_Decode_CorruptBlock_ReturnsDataBeforeCorruption`.

**FlateFilter_Decode_DistanceBeforeStart_ReturnsDataBeforeCorruption** (error path): a back-reference four bytes back
after one literal yields only the literal. This scenario is tested by
`FlateFilter_Decode_DistanceBeforeStart_ReturnsDataBeforeCorruption`.

**FlateFilter_Decode_EmptyData_ReturnsEmpty** (boundary): no data decodes to nothing. This scenario is tested by
`FlateFilter_Decode_EmptyData_ReturnsEmpty`.

**FlateFilter_Decode_OutputAtLimit_ReturnsData** (boundary): 10,000 bytes decode with a limit of 10,000. This
scenario is tested by `FlateFilter_Decode_OutputAtLimit_ReturnsData`.

**FlateFilter_Decode_OutputBeyondLimit_ThrowsPdfFormatException** (boundary): one megabyte of zeros with a limit one
byte smaller is refused. This scenario is tested by `FlateFilter_Decode_OutputBeyondLimit_ThrowsPdfFormatException`.

**FlateFilter_Decode_HostileStream_StopsAtLimitWithoutFullOutput** (boundary, error path): 64 MiB of zeros with a limit
of one megabyte is refused, and the allocation made while refusing stays below 16 MiB, so decoding stops at the limit
rather than inflating everything first. This scenario is tested by
`FlateFilter_Decode_HostileStream_StopsAtLimitWithoutFullOutput`.

**FlateFilter_Decode_NegativeLimit_ThrowsArgumentOutOfRangeException** (error path): a negative limit is rejected.
This scenario is tested by `FlateFilter_Decode_NegativeLimit_ThrowsArgumentOutOfRangeException`.

**FlateFilter_Inspect_CompleteStream_ReportsChecksumAndLength**: 100,000 bytes compressed with no compression, the
smallest size, and the optimal level (stored, fixed, and dynamic blocks) are inspected: the stream is complete, the
stored checksum equals an independent Adler-32 of the data, nothing follows it, the length is exact, and the sink
received the original bytes. This scenario is tested by `FlateFilter_Inspect_CompleteStream_ReportsChecksumAndLength`.

**FlateFilter_Inspect_DamagedStreams_ReportEachFraming** (error path): raw deflate data and a preset dictionary have no
valid header; a stream cut in half is incomplete; a stream without its checksum is complete without a checksum; two
bytes after the checksum are counted; empty data has no header. This scenario is tested by
`FlateFilter_Inspect_DamagedStreams_ReportEachFraming`.

**FlateFilter_Inspect_OutputBeyondLimit_ThrowsPdfFormatException** (boundary, error path): 10,000 bytes of zeros are
inspected with a limit of 9,999 (refused with `limit.decoded-size`) and 10,000 (accepted); a negative limit is
rejected. This scenario is tested by `FlateFilter_Inspect_OutputBeyondLimit_ThrowsPdfFormatException`.

**FlateFilter_Encode_VariousData_RoundTripsThroughDecode** (boundary): empty data, one byte, 100 KiB of seeded random
data, and highly compressible text each encode and decode back exactly. This scenario is tested by
`FlateFilter_Encode_VariousData_RoundTripsThroughDecode`.

**FlateFilter_Encode_CompressibleData_WritesSmallerZlibStream**: repetitive content encodes to less than a tenth of its
size and the platform `ZLibStream` decompresses it to the content. This scenario is tested by
`FlateFilter_Encode_CompressibleData_WritesSmallerZlibStream`.

**FlateFilter_Decode_BombBeyondLimit_AllocatesNearLimit** (regression, not linked to a requirement): refusing 32 MiB of
zeros at an 8 MiB limit allocates less than 1.5 times the limit plus 256 KiB on the current thread (a doubling buffer
allocated about twice the limit). This scenario is tested by `FlateFilter_Decode_BombBeyondLimit_AllocatesNearLimit`.

**FlateFilter_Decode_OutputSpanningChunks_RoundTrips** (boundary): 3.5 MiB of words from a small vocabulary, compressed
by the platform compressor, decodes to the original across several buffer chunks. This scenario is tested by
`FlateFilter_Decode_OutputSpanningChunks_RoundTrips`.
