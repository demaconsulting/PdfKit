### RunLengthFilter

#### Verification Approach

The `RunLengthFilter` unit is verified with unit tests in `Filters/RunLengthFilterTests.cs`. The unit has no
dependencies beyond the exception types, so no mocking is used. Tests decode hand-written run sequences whose expected
output follows directly from the length bytes.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Literal and repeat runs, including the longest of each, decode correctly; the end-of-data byte stops decoding.
- A missing end-of-data byte and truncated final runs yield the bytes present.
- Output of exactly the limit is accepted; one byte more is refused with `PdfFormatException`.

#### Test Scenarios

**RunLengthFilter_Decode_LiteralRun_CopiesBytes**: length byte 2 copies three bytes. This scenario is tested by
`RunLengthFilter_Decode_LiteralRun_CopiesBytes`.

**RunLengthFilter_Decode_RepeatRun_RepeatsByte**: length byte 254 repeats a byte three times. This scenario is tested
by `RunLengthFilter_Decode_RepeatRun_RepeatsByte`.

**RunLengthFilter_Decode_LongestRuns_DecodeFully** (boundary): a 128-byte literal run and a 128-copy repeat run decode
in full. This scenario is tested by `RunLengthFilter_Decode_LongestRuns_DecodeFully`.

**RunLengthFilter_Decode_EndMarker_StopsDecoding**: a run after the end-of-data byte is ignored. This scenario is
tested by `RunLengthFilter_Decode_EndMarker_StopsDecoding`.

**RunLengthFilter_Decode_MissingEndMarker_DecodesAllRuns** (error path): two runs without the end-of-data byte both
decode. This scenario is tested by `RunLengthFilter_Decode_MissingEndMarker_DecodesAllRuns`.

**RunLengthFilter_Decode_TruncatedLiteralRun_ReturnsAvailableBytes** (error path): a six-byte literal run with two
bytes present yields those two. This scenario is tested by
`RunLengthFilter_Decode_TruncatedLiteralRun_ReturnsAvailableBytes`.

**RunLengthFilter_Decode_TruncatedRepeatRun_ReturnsPrecedingData** (error path): a repeat length byte with nothing
after it yields only the earlier run. This scenario is tested by
`RunLengthFilter_Decode_TruncatedRepeatRun_ReturnsPrecedingData`.

**RunLengthFilter_Decode_OutputBeyondLimit_ThrowsPdfFormatException** (boundary): 256 bytes with a limit of 255 are
refused. This scenario is tested by `RunLengthFilter_Decode_OutputBeyondLimit_ThrowsPdfFormatException`.

**RunLengthFilter_Decode_OutputAtLimit_ReturnsData** (boundary): 256 bytes with a limit of 256 decode. This scenario
is tested by `RunLengthFilter_Decode_OutputAtLimit_ReturnsData`.

**RunLengthFilter_Decode_BombBeyondLimit_AllocatesNearLimit** (regression, not linked to a requirement): refusing 8 MiB
of repeat runs at a 4 MiB limit allocates less than 1.5 times the limit plus 256 KiB on the current thread. This
scenario is tested by `RunLengthFilter_Decode_BombBeyondLimit_AllocatesNearLimit`.
