### BrotliFilter

#### Verification Approach

The `BrotliFilter` unit is verified with unit tests in `Filters/BrotliFilterTests.cs`. The unit has no dependencies
beyond the exception type and the output buffer, so no mocking is used. The Brotli data is produced by the .NET
`BrotliStream`, the encoding side of the same library as the decoder under test (the .NET `BrotliDecoder`), so the tests
prove the wiring, the limits, and the damage handling rather than the Brotli algorithm; the expected output is the
original data.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Brotli data round-trips to the original bytes, for sizes below, at, and above the 64 KiB step of the decoder.
- Empty input decodes to nothing and bytes after the end of the stream are ignored.
- Cut-short and invalid data yield the bytes decoded so far without an exception.
- Output of exactly the limit is accepted; one byte more is refused with `PdfFormatException` and the code
  `limit.decoded-size`, and a decompression bomb is refused.

#### Test Scenarios

**BrotliFilter_Decode_RoundTrip_ReturnsOriginal**: sample data of 1, 600, 65,536, 65,537, and 300,000 bytes compressed
with Brotli decodes to the original. This scenario is tested by `BrotliFilter_Decode_RoundTrip_ReturnsOriginal`.

**BrotliFilter_Decode_EmptyInput_ReturnsEmpty** (boundary): no input gives no output. This scenario is tested by
`BrotliFilter_Decode_EmptyInput_ReturnsEmpty`.

**BrotliFilter_Decode_TrailingBytes_AreIgnored**: junk after the end of the Brotli stream does not change the output.
This scenario is tested by `BrotliFilter_Decode_TrailingBytes_AreIgnored`.

**BrotliFilter_Decode_TruncatedData_ReturnsPrefix** (error path): incompressible data cut in half yields a non-empty,
shorter prefix of the original and no exception. This scenario is tested by
`BrotliFilter_Decode_TruncatedData_ReturnsPrefix`.

**BrotliFilter_Decode_InvalidData_DoesNotThrow** (error path): bytes that are not a Brotli stream are tolerated. This
scenario is tested by `BrotliFilter_Decode_InvalidData_DoesNotThrow`.

**BrotliFilter_Decode_OutputAtAndBeyondLimit_AcceptsAndRefuses** (boundary): 100,000 bytes decode with a limit of
100,000 and are refused, with the code `limit.decoded-size`, with a limit one byte less. This scenario is tested by
`BrotliFilter_Decode_OutputAtAndBeyondLimit_AcceptsAndRefuses`.

**BrotliFilter_Decode_Bomb_IsRefusedByLimit** (error path): 8 MiB of zeros, compressed to a few bytes, are refused with
a limit of 1 MiB and with a limit of zero. This scenario is tested by `BrotliFilter_Decode_Bomb_IsRefusedByLimit`.

**BrotliFilter_Decode_NegativeLimit_ThrowsArgumentOutOfRangeException** (error path, not linked to a requirement): a
negative limit is a caller error. This scenario is tested by
`BrotliFilter_Decode_NegativeLimit_ThrowsArgumentOutOfRangeException`.
