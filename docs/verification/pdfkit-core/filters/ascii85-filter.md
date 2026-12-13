### Ascii85Filter

#### Verification Approach

The `Ascii85Filter` unit is verified with unit tests in `Filters/Ascii85FilterTests.cs`. The unit has no dependencies
beyond the exception types, so no mocking is used. Tests decode published vectors (`Man ` as `9jqo^`), hand-written
text, and data encoded by the independent test encoder `TestEncoders.Ascii85Encode` (`TestSupport/TestEncoders.cs`).
The encoder is verified against the same published vectors and by decoding its output with the unit's decoder.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Full groups, final partial groups of every size, and `z` decode correctly; white space is ignored.
- Missing or incomplete end markers and a leading start marker are tolerated; a single trailing digit is ignored.
- Invalid characters, `z` inside a group, and group values beyond 32 bits are reported as `PdfFormatException`.
- Output of exactly the limit is accepted; one byte more is refused.
- Encoding produces the published vectors, abbreviates only complete zero groups, breaks lines at 75 characters, and
  decodes back exactly for every final-group size.

#### Test Scenarios

**Ascii85Filter_Decode_FullGroups_ReturnsBytes**: `9jqo^` decodes to `Man ` and `!!*-'` to `00 01 02 03`. This
scenario is tested by `Ascii85Filter_Decode_FullGroups_ReturnsBytes`.

**Ascii85Filter_Decode_EncodedData_ReturnsOriginal** (boundary): data of 0 to 5 and 255 bytes, covering every final
group size, decodes to the original. This scenario is tested by `Ascii85Filter_Decode_EncodedData_ReturnsOriginal`.

**Ascii85Filter_Decode_ZeroGroup_ReturnsFourZeros**: `z` between two groups writes four zero bytes. This scenario is
tested by `Ascii85Filter_Decode_ZeroGroup_ReturnsFourZeros`.

**Ascii85Filter_Decode_WhiteSpace_Ignored**: a group split by white space decodes. This scenario is tested by
`Ascii85Filter_Decode_WhiteSpace_Ignored`.

**Ascii85Filter_Decode_LooseEndOfData_DecodesAllData** (error path): no marker, `~` alone, `~` followed by another
character, and a leading `<~` all decode the group (four cases). This scenario is tested by
`Ascii85Filter_Decode_LooseEndOfData_DecodesAllData`.

**Ascii85Filter_Decode_SingleFinalDigit_Ignored** (boundary): one digit after a full group is ignored. This scenario
is tested by `Ascii85Filter_Decode_SingleFinalDigit_Ignored`.

**Ascii85Filter_Decode_InvalidCharacter_ThrowsPdfFormatException** (error path): `v` at offset 3 is reported with that
offset. This scenario is tested by `Ascii85Filter_Decode_InvalidCharacter_ThrowsPdfFormatException`.

**Ascii85Filter_Decode_ZeroInsideGroup_ThrowsPdfFormatException** (error path): `z` after two digits is rejected. This
scenario is tested by `Ascii85Filter_Decode_ZeroInsideGroup_ThrowsPdfFormatException`.

**Ascii85Filter_Decode_GroupValueTooLarge_ThrowsPdfFormatException** (boundary): `uuuuu` exceeds 2^32 - 1. This
scenario is tested by `Ascii85Filter_Decode_GroupValueTooLarge_ThrowsPdfFormatException`.

**Ascii85Filter_Decode_OutputBeyondLimit_ThrowsPdfFormatException** (boundary): three `z` (twelve bytes) with a limit
of eleven are refused. This scenario is tested by `Ascii85Filter_Decode_OutputBeyondLimit_ThrowsPdfFormatException`.

**Ascii85Filter_Decode_OutputAtLimit_ReturnsData** (boundary): three `z` with a limit of twelve decode. This scenario
is tested by `Ascii85Filter_Decode_OutputAtLimit_ReturnsData`.

**Ascii85Filter_Encode_KnownVectors_ReturnsDigits**: "Man " encodes to `9jqo^~>`, `00 01 02 03` to `!!*-'~>`, four
zero bytes to `z~>`, two zero bytes to `!!!~>`, and empty data to `~>`. This scenario is tested by
`Ascii85Filter_Encode_KnownVectors_ReturnsDigits`.

**Ascii85Filter_Encode_AnyLength_RoundTripsThroughDecode** (boundary): data of 0 to 5 and 255 bytes, including a zero
group, encodes and decodes back exactly. This scenario is tested by
`Ascii85Filter_Encode_AnyLength_RoundTripsThroughDecode`.

**Ascii85Filter_Encode_LongData_BreaksLines**: 400 bytes encode to six lines of 75 characters and a last line ending
with the marker. This scenario is tested by `Ascii85Filter_Encode_LongData_BreaksLines`.

**Ascii85Filter_Decode_BombBeyondLimit_AllocatesNearLimit** (regression, not linked to a requirement): refusing three
million `z` characters (12 MB) at a 4 MiB limit allocates less than 1.5 times the limit plus 256 KiB on the current
thread. This scenario is tested by `Ascii85Filter_Decode_BombBeyondLimit_AllocatesNearLimit`.
