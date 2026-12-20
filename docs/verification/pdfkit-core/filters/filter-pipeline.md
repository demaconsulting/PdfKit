### FilterPipeline

#### Verification Approach

The `FilterPipeline` unit is verified with unit tests in `Filters/FilterPipelineTests.cs`. The filter units and the
object model are documented dependencies and are used for real; no mocking is used. Indirect entries are served by
`TestObjectResolver` (`TestSupport/TestObjectResolver.cs`), an in-memory resolver double. Encoded data comes from the
independent encoders in `TestSupport/TestEncoders.cs`.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Without a filter the data is returned as is; each standard filter, in full or abbreviated form, decodes its data.
- Filter arrays are applied in order with correctly aligned parameters, including shared, short, and null entries.
- Indirect entries are resolved through a resolver and refused without one.
- Predictors and the LZW code-width setting are honored.
- Decoding stops before every image filter, reporting full names and parameters.
- `Crypt` passes data through; unknown filters, malformed entries, and output beyond the limit of any decoding
  filter, including `ASCIIHexDecode`, are reported.
- A chain of more than 16 filters is refused; a shared decoding budget is charged every filter's output and the length
  of unfiltered data, and is spent by a refused expanding filter or unfiltered data beyond it.
- Encoding applies the encodable filters (full or abbreviated names) so that decoding in `/Filter` order restores the
  data, and refuses every other filter and null input.
- Removing crypt filters drops every `/Crypt` with the decode parameters at its position in every shape of entry,
  follows indirect `/Filter`, `/DecodeParms`, and filter-array elements through a resolver when one is given, omits
  entries that become empty or hold only nulls, keeps entries without a crypt filter (references included) as they
  are, reports whether anything was removed, and never changes the values passed in.

#### Test Scenarios

**FilterPipeline_Decode_NoFilter_ReturnsDataUnchanged**: a dictionary without `/Filter` returns the same memory,
complete. This scenario is tested by `FilterPipeline_Decode_NoFilter_ReturnsDataUnchanged`.

**FilterPipeline_Decode_NullFilter_ReturnsDataUnchanged** (boundary): a `null` filter entry means no filter. This
scenario is tested by `FilterPipeline_Decode_NullFilter_ReturnsDataUnchanged`.

**FilterPipeline_Decode_StandardFilterNames_DecodeData**: each standard filter decodes its data under its full name and
its abbreviation (ten cases) and `BrotliDecode` under its full name. This scenario is tested by
`FilterPipeline_Decode_StandardFilterNames_DecodeData`.

**FilterPipeline_Decode_FilterArray_AppliesInOrder**: hexadecimal over Flate is undone hexadecimal first. This
scenario is tested by `FilterPipeline_Decode_FilterArray_AppliesInOrder`.

**FilterPipeline_Decode_DecodeParmsArrayWithNull_AlignsParameters**: a parameter array `[null, PNG parameters]` applies
the predictor after the second filter only. This scenario is tested by
`FilterPipeline_Decode_DecodeParmsArrayWithNull_AlignsParameters`.

**FilterPipeline_Decode_SingleDecodeParmsForFilterArray_AppliesToEachFilter** (boundary): one parameter dictionary for
two filters reaches the compression filter. This scenario is tested by
`FilterPipeline_Decode_SingleDecodeParmsForFilterArray_AppliesToEachFilter`.

**FilterPipeline_Decode_ShortDecodeParmsArray_RemainingFiltersWithoutParameters** (boundary): a one-entry parameter
array for two filters leaves the second without parameters. This scenario is tested by
`FilterPipeline_Decode_ShortDecodeParmsArray_RemainingFiltersWithoutParameters`.

**FilterPipeline_Decode_IndirectEntries_ResolvedThroughResolver**: the filter array, its name, the parameter
dictionary, and a parameter value are all references and are resolved. This scenario is tested by
`FilterPipeline_Decode_IndirectEntries_ResolvedThroughResolver`.

**FilterPipeline_Decode_IndirectEntryWithoutResolver_ThrowsInvalidOperationException** (error path): a reference
without a resolver is a caller error. This scenario is tested by
`FilterPipeline_Decode_IndirectEntryWithoutResolver_ThrowsInvalidOperationException`.

**FilterPipeline_Decode_LzwWithTiffPredictorAndLateWidening_ReturnsOriginal**: LZW data with `/EarlyChange 0` and a
TIFF predictor decodes to the original. This scenario is tested by
`FilterPipeline_Decode_LzwWithTiffPredictorAndLateWidening_ReturnsOriginal`.

**FilterPipeline_Decode_RealParameter_UsedAsInteger** (boundary): `/Columns 2.0` is used as 2. This scenario is
tested by `FilterPipeline_Decode_RealParameter_UsedAsInteger`.

**FilterPipeline_Decode_ImageFilterAfterFlate_StopsWithRemainingFilters**: Flate is undone and `DCTDecode` remains
with its own parameter dictionary instance. This scenario is tested by
`FilterPipeline_Decode_ImageFilterAfterFlate_StopsWithRemainingFilters`.

**FilterPipeline_Decode_ImageFilters_StopBeforeThem**: each image filter, including the `DCT` and `CCF`
abbreviations, stops decoding and is reported by its full name. This scenario is tested by
`FilterPipeline_Decode_ImageFilters_StopBeforeThem`.

**FilterPipeline_Decode_FiltersAfterImageFilter_ReportedAsRemaining** (boundary): an unknown filter after an image
filter is reported, not rejected. This scenario is tested by
`FilterPipeline_Decode_FiltersAfterImageFilter_ReportedAsRemaining`.

**FilterPipeline_Decode_CryptFilter_PassesThrough**: an Identity crypt filter before Flate passes the data through.
This scenario is tested by `FilterPipeline_Decode_CryptFilter_PassesThrough`.

**FilterPipeline_TryRemoveCryptFilters_FilterShapes_RemovesCryptFiltersAndAlignedParameters** (boundary): a lone
`/Crypt` is dropped with its parameters; `[/Crypt /FlateDecode]` with `[<<crypt>> <<Predictor 12>>]` becomes
`[/FlateDecode]` with the Flate parameters; parameters left holding only null, and a single parameter dictionary of a
leading crypt filter, are dropped; `[/Crypt]` alone is dropped; every call reports a removal and the inputs are
unchanged. This scenario is tested by
`FilterPipeline_TryRemoveCryptFilters_FilterShapes_RemovesCryptFiltersAndAlignedParameters`.

**FilterPipeline_TryRemoveCryptFilters_NoCryptFilter_ReturnsFalseWithInputs** (boundary): no filter, a Flate filter
with parameters, a filter array without `/Crypt`, and indirect `/Filter` and `/DecodeParms` entries without a
resolver, and, with a resolver, indirect entries and a filter array with an indirect element that name no crypt
filter, report no removal and return the inputs themselves (the same references). This scenario is tested by
`FilterPipeline_TryRemoveCryptFilters_NoCryptFilter_ReturnsFalseWithInputs`.

**FilterPipeline_TryRemoveCryptFilters_IndirectEntries_ResolvedAndRemoved** (boundary): with a resolver, a `/Filter`
reference to `/Crypt` is dropped with direct or indirect parameters; a reference to `[/Crypt /FlateDecode]` with a
reference to `[<<crypt>> <<Predictor 12>>]` becomes direct `[/FlateDecode]` with the direct Flate parameters; a
direct `[/Crypt /FlateDecode]` whose indirect parameters leave only null drops them; `[R /FlateDecode]` with `R`
naming `/Crypt` becomes `[/FlateDecode]`; `[/FlateDecode R]` with an indirect single parameter dictionary keeps the
parameters as the same reference; every call reports a removal and the inputs are unchanged. This scenario is tested
by `FilterPipeline_TryRemoveCryptFilters_IndirectEntries_ResolvedAndRemoved`.

**FilterPipeline_Decode_UnknownFilter_ThrowsPdfUnsupportedFeatureException** (error path): an undefined filter is
unsupported. This scenario is tested by `FilterPipeline_Decode_UnknownFilter_ThrowsPdfUnsupportedFeatureException`.

**FilterPipeline_Decode_FilterNotName_ThrowsPdfFormatException** (error path): an integer filter and an array holding
an integer are malformed. This scenario is tested by `FilterPipeline_Decode_FilterNotName_ThrowsPdfFormatException`.

**FilterPipeline_Decode_ParameterNotInteger_ThrowsPdfFormatException** (error path): a string `/Predictor` is
malformed. This scenario is tested by `FilterPipeline_Decode_ParameterNotInteger_ThrowsPdfFormatException`.

**FilterPipeline_Decode_OutputBeyondLimit_ThrowsPdfFormatException** (boundary): 1,000 decoded bytes with a limit of
999 are refused. This scenario is tested by `FilterPipeline_Decode_OutputBeyondLimit_ThrowsPdfFormatException`.

**FilterPipeline_Decode_AsciiHexBeyondLimit_ThrowsPdfFormatException** (boundary): `ASCIIHexDecode` data of 22 digits
(eleven bytes) with a limit of ten is refused, so the limit binds a filter that cannot expand its input. This scenario
is tested by `FilterPipeline_Decode_AsciiHexBeyondLimit_ThrowsPdfFormatException`.

**FilterPipeline_Decode_FilterChainBeyondLimit_ThrowsPdfFormatException** (boundary): a chain of 16 `Crypt` filters
passes the data through, and a chain of 17 is refused with a message naming the count; `MaxFilters` is 16. This
scenario is tested by `FilterPipeline_Decode_FilterChainBeyondLimit_ThrowsPdfFormatException`.

**FilterPipeline_Decode_Budget_ChargesEveryFilterOutput** (boundary): decoding an `ASCIIHexDecode`-then-`FlateDecode`
chain and 100 unfiltered bytes with one budget charges the hex output, the 1,000 Flate bytes, and the 100 bytes; with
one byte too few left for the Flate output the decode is refused and the budget spent; unfiltered data longer than
what is left is refused and spends the budget; a hex filter failing on a bad digit is charged its three input bytes
only. This scenario is tested by `FilterPipeline_Decode_Budget_ChargesEveryFilterOutput`.

**FilterPipeline_Encode_TwoFilterChain_DecodesThroughDictionary**: data encoded for `ASCII85Decode` then `FlateDecode`
is ASCII base-85 text on the outside and decodes through a dictionary listing the same filters. This scenario is
tested by `FilterPipeline_Encode_TwoFilterChain_DecodesThroughDictionary`.

**FilterPipeline_Encode_AbbreviatedNames_EncodesData**: the abbreviations `AHx`, `A85`, and `Fl` are accepted and the
data round-trips. This scenario is tested by `FilterPipeline_Encode_AbbreviatedNames_EncodesData`.

**FilterPipeline_Encode_NoFilters_ReturnsCopyOfData** (boundary): with no filters the result is an independent copy of
the data. This scenario is tested by `FilterPipeline_Encode_NoFilters_ReturnsCopyOfData`.

**FilterPipeline_Encode_UnsupportedFilter_ThrowsPdfUnsupportedFeatureException** (error path): `LZWDecode`,
`RunLengthDecode`, `DCTDecode`, `Crypt`, and an unknown name are refused. This scenario is tested by
`FilterPipeline_Encode_UnsupportedFilter_ThrowsPdfUnsupportedFeatureException`.

**FilterPipeline_Decode_BrotliDecodeWithPredictors_ReturnsOriginal**: Brotli-compressed rows with the PNG Up predictor
(`/Predictor 12`, `/Colors 3`, `/Columns 2`) and one Brotli-compressed row with the TIFF predictor decode to the
original data. This scenario is tested by `FilterPipeline_Decode_BrotliDecodeWithPredictors_ReturnsOriginal`.

**FilterPipeline_Decode_BrotliInChainAndAbbreviation_ChainsAndRejectsAbbreviation** (error path): Brotli data that is
base-85 encoded decodes through the chain `[ASCII85Decode BrotliDecode]`, and the made-up abbreviation `Br` is an
unknown filter and an unsupported feature. This scenario is tested by
`FilterPipeline_Decode_BrotliInChainAndAbbreviation_ChainsAndRejectsAbbreviation`.

**FilterPipeline_Decode_BrotliCharged_ToBudget** (boundary): the 1,000 zero bytes of a Brotli stream are charged to a
budget; with one byte too few left the decode is refused with the code `limit.decoded-size` and the budget spent. This
scenario is tested by `FilterPipeline_Decode_BrotliCharged_ToBudget`.

**FilterPipeline_Encode_BrotliDecode_ThrowsPdfUnsupportedFeatureException** (error path): encoding for `BrotliDecode` is
refused with a message that names `/BrotliDecode` and the code `filter.unsupported`. This scenario is tested by
`FilterPipeline_Encode_BrotliDecode_ThrowsPdfUnsupportedFeatureException`.

**FilterPipeline_Encode_NullFilters_ThrowsArgumentNullException** (error path): a null list and a null name are
rejected. This scenario is tested by `FilterPipeline_Encode_NullFilters_ThrowsArgumentNullException`.
