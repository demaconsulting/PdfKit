### Predictor

#### Verification Approach

The `Predictor` unit is verified with unit tests in `Filters/PredictorTests.cs`. The unit has no dependencies beyond
the exception types, so no mocking is used. PNG-predicted data is produced by the independent test encoder
`TestEncoders.PngPredict` (`TestSupport/TestEncoders.cs`); TIFF-predicted data is written as hand-computed vectors so
each component size, wrap-around, and row padding can be checked bit by bit.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Predictor 1 returns the data unchanged.
- Every PNG filter type is reversed for several sample layouts, and the row tags decide the filter for every PNG
  predictor value.
- The TIFF predictor is reversed for 1-, 2-, 4-, 8-, and 16-bit components, modulo the component size, leaving row
  padding unchanged.
- Partial final rows are restored as far as they go, even for very large declared rows.
- Invalid parameters and unknown PNG tags are reported as `PdfFormatException`.

#### Test Scenarios

**Predictor_Decode_PredictorOne_ReturnsDataUnchanged**: predictor 1 returns the same array. This scenario is tested by
`Predictor_Decode_PredictorOne_ReturnsDataUnchanged`.

**Predictor_Decode_PngFilterTypes_ReturnsOriginal**: each PNG filter type for RGB 8-bit samples, Paeth for 16-bit
samples, and Sub and Paeth for 1- and 4-bit samples restore the original (eight cases). This scenario is tested by
`Predictor_Decode_PngFilterTypes_ReturnsOriginal`.

**Predictor_Decode_AnyPngPredictorValue_UsesRowTags**: rows with mixed tags decode identically for predictor values 10
to 15. This scenario is tested by `Predictor_Decode_AnyPngPredictorValue_UsesRowTags`.

**Predictor_Decode_PngPartialFinalRow_ReturnsAvailableBytes** (boundary): a final row missing two bytes yields the
bytes it has. This scenario is tested by `Predictor_Decode_PngPartialFinalRow_ReturnsAvailableBytes`.

**Predictor_Decode_PngUnknownTag_ThrowsPdfFormatException** (error path): a row tagged 5 is reported at its offset.
This scenario is tested by `Predictor_Decode_PngUnknownTag_ThrowsPdfFormatException`.

**Predictor_Decode_TiffEightBit_ReturnsOriginal**: two rows of RGB samples are restored, including a sum that wraps
past 255. This scenario is tested by `Predictor_Decode_TiffEightBit_ReturnsOriginal`.

**Predictor_Decode_TiffSixteenBit_ReturnsOriginal**: 16-bit samples are restored modulo 2^16. This scenario is tested
by `Predictor_Decode_TiffSixteenBit_ReturnsOriginal`.

**Predictor_Decode_TiffFourBit_ReturnsOriginal**: 4-bit samples are restored modulo 16. This scenario is tested by
`Predictor_Decode_TiffFourBit_ReturnsOriginal`.

**Predictor_Decode_TiffTwoBit_ReturnsOriginal**: 2-bit samples are restored modulo 4. This scenario is tested by
`Predictor_Decode_TiffTwoBit_ReturnsOriginal`.

**Predictor_Decode_TiffOneBit_ReturnsOriginalAndKeepsPadding** (boundary): three 1-bit samples are restored and the five
padding bits are unchanged. This scenario is tested by `Predictor_Decode_TiffOneBit_ReturnsOriginalAndKeepsPadding`.

**Predictor_Decode_TiffPartialFinalRow_ReturnsAvailableBytes** (boundary): a second row of two out of three samples is
restored as far as it goes. This scenario is tested by `Predictor_Decode_TiffPartialFinalRow_ReturnsAvailableBytes`.

**Predictor_Decode_InvalidParameters_ThrowsPdfFormatException** (error path): undefined predictors 5 and 16, zero
colors, 3-bit components, zero columns, and a row size that would overflow 64-bit arithmetic are rejected. This
scenario is tested by `Predictor_Decode_InvalidParameters_ThrowsPdfFormatException`.

**Predictor_Decode_RowLargerThanData_DecodesAvailableBytes** (boundary): a row declared one million samples wide with
four bytes present is restored from the bytes present. This scenario is tested by
`Predictor_Decode_RowLargerThanData_DecodesAvailableBytes`.
