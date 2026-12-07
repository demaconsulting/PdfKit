### LzwFilter

#### Verification Approach

The `LzwFilter` unit is verified with unit tests in `Filters/LzwFilterTests.cs`. The unit has no dependencies beyond
the exception types, so no mocking is used. Test data comes from the worked example of ISO 32000-2 §7.4.4.2, from the
independent test encoder `TestEncoders.LzwEncode` (`TestSupport/TestEncoders.cs`, ported from the CanvasNet test
suite), and from hand-packed 9-bit code sequences for the clear-code and damage cases.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The standard's example and data that fills the 4096-entry table decode correctly.
- Both code-width timings decode data encoded with the same timing, and the wrong timing does not restore the data.
- A clear code resets the table.
- Missing end codes and invalid codes yield the data decoded before them.
- Output of exactly the limit is accepted; one byte more is refused with `PdfFormatException`.

#### Test Scenarios

**LzwFilter_Decode_StandardExample_ReturnsExpectedText**: the standard's encoded bytes decode to `-----A---B`. This
scenario is tested by `LzwFilter_Decode_StandardExample_ReturnsExpectedText`.

**LzwFilter_Decode_EncodedData_ReturnsOriginal**: 40,000 varied bytes, enough to reach 12-bit codes and fill the
table, decode to the original. This scenario is tested by `LzwFilter_Decode_EncodedData_ReturnsOriginal`.

**LzwFilter_Decode_EarlyChangeZero_ReturnsOriginal**: data crossing the 9-to-10-bit boundary, encoded with late
widening, decodes with the matching setting. This scenario is tested by
`LzwFilter_Decode_EarlyChangeZero_ReturnsOriginal`.

**LzwFilter_Decode_EarlyChangeMismatch_DoesNotReturnOriginal** (error path): the same data encoded with early widening
does not decode to the original with late widening. This scenario is tested by
`LzwFilter_Decode_EarlyChangeMismatch_DoesNotReturnOriginal`.

**LzwFilter_Decode_ClearCodeMidStream_ResetsTable**: after a second clear code, code 258 is the new entry "BB", not the
stale "AA". This scenario is tested by `LzwFilter_Decode_ClearCodeMidStream_ResetsTable`.

**LzwFilter_Decode_NoInitialClearCode_ReturnsData** (boundary): data starting without a clear code decodes. This
scenario is tested by `LzwFilter_Decode_NoInitialClearCode_ReturnsData`.

**LzwFilter_Decode_MissingEndCode_ReturnsDecodedData** (error path): data without an end-of-data code yields its
bytes. This scenario is tested by `LzwFilter_Decode_MissingEndCode_ReturnsDecodedData`.

**LzwFilter_Decode_InvalidCode_ReturnsDataBeforeIt** (error path): an undefined code stops decoding after the byte
before it. This scenario is tested by `LzwFilter_Decode_InvalidCode_ReturnsDataBeforeIt`.

**LzwFilter_Decode_OutputBeyondLimit_ThrowsPdfFormatException** (boundary): 100,000 identical bytes with a limit one
byte smaller are refused. This scenario is tested by `LzwFilter_Decode_OutputBeyondLimit_ThrowsPdfFormatException`.

**LzwFilter_Decode_OutputAtLimit_ReturnsData** (boundary): the same data with a limit of exactly 100,000 decodes. This
scenario is tested by `LzwFilter_Decode_OutputAtLimit_ReturnsData`.
