### AsciiHexFilter

#### Verification Approach

The `AsciiHexFilter` unit is verified with unit tests in `Filters/AsciiHexFilterTests.cs`. The unit has no
dependencies beyond the exception types, so no mocking is used. Tests decode hand-written hexadecimal text.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Digit pairs of either case decode to bytes; white space is ignored; an odd final digit is completed with zero.
- The end-of-data marker ends decoding, and its absence is tolerated.
- An invalid character is reported as `PdfFormatException` with its offset.
- Output of exactly the limit is accepted; one byte more, from a digit pair or an odd final digit, is refused, and a
  negative limit is an argument error.

#### Test Scenarios

**AsciiHexFilter_Decode_HexPairs_ReturnsBytes**: mixed-case hexadecimal decodes to "Hello". This scenario is tested by
`AsciiHexFilter_Decode_HexPairs_ReturnsBytes`.

**AsciiHexFilter_Decode_WhiteSpace_Ignored**: every PDF white-space character, even between the digits of one byte,
is ignored. This scenario is tested by `AsciiHexFilter_Decode_WhiteSpace_Ignored`.

**AsciiHexFilter_Decode_OddFinalDigit_PadsWithZero** (boundary): `ABC` decodes to `AB C0`. This scenario is tested by
`AsciiHexFilter_Decode_OddFinalDigit_PadsWithZero`.

**AsciiHexFilter_Decode_MissingEndMarker_DecodesAllData** (error path): digits without a marker decode completely.
This scenario is tested by `AsciiHexFilter_Decode_MissingEndMarker_DecodesAllData`.

**AsciiHexFilter_Decode_DataAfterEndMarker_Ignored** (boundary): text after the marker is not decoded. This scenario
is tested by `AsciiHexFilter_Decode_DataAfterEndMarker_Ignored`.

**AsciiHexFilter_Decode_EmptyData_ReturnsEmpty** (boundary): no data decodes to nothing. This scenario is tested by
`AsciiHexFilter_Decode_EmptyData_ReturnsEmpty`.

**AsciiHexFilter_Decode_InvalidCharacter_ThrowsPdfFormatException** (error path): `G` at offset 2 is reported with
that offset. This scenario is tested by `AsciiHexFilter_Decode_InvalidCharacter_ThrowsPdfFormatException`.

**AsciiHexFilter_Decode_OutputAtLimit_ReturnsData** (boundary): twenty digits with a limit of ten bytes decode to all
ten bytes. This scenario is tested by `AsciiHexFilter_Decode_OutputAtLimit_ReturnsData`.

**AsciiHexFilter_Decode_OutputBeyondLimit_ThrowsPdfFormatException** (boundary): twenty-two digits, and twenty-one
digits ending in an odd final digit, each decode to eleven bytes and are refused with a limit of ten. This scenario is
tested by `AsciiHexFilter_Decode_OutputBeyondLimit_ThrowsPdfFormatException`.

**AsciiHexFilter_Decode_NegativeLimit_ThrowsArgumentOutOfRangeException** (error path): a limit of -1 is refused as
`ArgumentOutOfRangeException`. This scenario is tested by
`AsciiHexFilter_Decode_NegativeLimit_ThrowsArgumentOutOfRangeException`.
