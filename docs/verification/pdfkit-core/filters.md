## Filters

### Verification Approach

The `Filters` subsystem is verified with integration tests in `Filters/FiltersSubsystemTests.cs`. Each test drives the
subsystem through its entry point, `FilterPipeline.Decode`, with a stream dictionary built from the object model (a
documented dependency) and encoded data, and asserts on the decoded data, the remaining filters, or the reported error.
The filter units are real; nothing is mocked.

The encoded test data is produced independently of the decoders under test, by the encoders in
`TestSupport/TestEncoders.cs`: Flate data by the .NET compression library (a separate zlib implementation), and LZW,
ASCII base-85, and PNG predictor data by small test-only encoders that implement the encoding side of each algorithm.
Hexadecimal data comes from `Convert.ToHexString`, and run-length and TIFF-predicted data are built inline.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- Data encoded with each standard filter decodes to the original data.
- A chain of filters with aligned parameters, including a predictor, decodes in order.
- PNG and TIFF predictors are reversed after compression.
- Damaged data (bad checksum, truncation, missing markers) yields the data decoded before the damage.
- A decompression bomb is reported as `PdfFormatException`.
- A chain of more than 16 filters is refused, and a decoding budget shared by several decodes refuses the decode that
  would exceed it and is spent.
- Decoding stops before an image filter, returning the partial data, the filter's full name, and its parameters.
- The Identity crypt filter passes data through.
- Removing the crypt filters leaves filters and aligned parameters that still decode the data.
- An unknown filter is reported as `PdfUnsupportedFeatureException`; malformed text and parameters as
  `PdfFormatException`.
- A zlib stream larger than one decode chunk is inspected into a sink that receives every byte in order, with its
  framing and length reported.
- Data encoded for each encodable filter, and for chains of them, decodes through a matching stream dictionary to the
  original data.

### Test Scenarios

**FiltersSubsystem_StandardFilters_EachFilter_DecodesOriginalData**: a content stream encoded with each of the six
standard filters (the Brotli one included) decodes to the original text. This scenario is tested by
`FiltersSubsystem_StandardFilters_EachFilter_DecodesOriginalData`.

**FiltersSubsystem_FilterChain_Ascii85ThenFlateWithPngPredictor_DecodesOriginalData**: cross-reference-like rows,
PNG-predicted, compressed, and base-85 encoded, with a parameter array whose first entry is null, decode to the rows.
This scenario is tested by `FiltersSubsystem_FilterChain_Ascii85ThenFlateWithPngPredictor_DecodesOriginalData`.

**FiltersSubsystem_Predictors_PngAndTiff_DecodeOriginalData**: RGB rows PNG-predicted (Paeth) under Flate and
TIFF-predicted under LZW both decode to the pixels. This scenario is tested by
`FiltersSubsystem_Predictors_PngAndTiff_DecodeOriginalData`.

**FiltersSubsystem_DamagedData_ChecksumTruncationAndMissingMarkers_DecodeAvailableData** (error path): Flate data
with a corrupted checksum and ASCII data without end markers decode completely; Flate data cut in half yields a
prefix of the content. This scenario is tested by
`FiltersSubsystem_DamagedData_ChecksumTruncationAndMissingMarkers_DecodeAvailableData`.

**FiltersSubsystem_OutputLimit_DecompressionBomb_ThrowsPdfFormatException** (boundary): four megabytes of zeros with
a one-megabyte limit are refused. This scenario is tested by
`FiltersSubsystem_OutputLimit_DecompressionBomb_ThrowsPdfFormatException`.

**FiltersSubsystem_ChainAndBudgetLimits_ManyDecodesBounded** (boundary): a chain of 17 Flate filters is refused; a
Flate stream of one megabyte of zeros decodes three times with a shared budget of three megabytes, and the fourth
decode is refused with the budget spent. This scenario is tested by
`FiltersSubsystem_ChainAndBudgetLimits_ManyDecodesBounded`.

**FiltersSubsystem_ImageFilters_FlateThenDct_StopsWithRemainingFilter**: JPEG bytes under Flate and the abbreviated
`DCT` filter are returned with `DCTDecode` and its parameter dictionary remaining. This scenario is tested by
`FiltersSubsystem_ImageFilters_FlateThenDct_StopsWithRemainingFilter`.

**FiltersSubsystem_CryptFilter_IdentityCrypt_PassesThrough**: an Identity crypt filter before Flate leaves only the
compression to undo. This scenario is tested by `FiltersSubsystem_CryptFilter_IdentityCrypt_PassesThrough`.

**FiltersSubsystem_RemoveCryptFilters_CryptBeforeFlate_RemainingFiltersDecode**: the crypt filters are removed from
`[/Crypt /FlateDecode]` with `[<</Name /StdCF>> <</Predictor 12 ...>>]`, and a stream dictionary rebuilt from the
result decodes PNG-predicted, Flate-compressed data to the original content, which only works when the predictor
parameters stay with Flate. This scenario is tested by
`FiltersSubsystem_RemoveCryptFilters_CryptBeforeFlate_RemainingFiltersDecode`.

**FiltersSubsystem_RemoveCryptFilters_IndirectEntries_RemainingFiltersDecode**: the same filters and parameters,
given as indirect references held by an in-memory resolver, are removed through the resolver; the result is a direct
`[/FlateDecode]` with the Flate parameters, and a stream dictionary rebuilt from it decodes the PNG-predicted,
Flate-compressed data to the original content. This scenario is tested by
`FiltersSubsystem_RemoveCryptFilters_IndirectEntries_RemainingFiltersDecode`.

**FiltersSubsystem_UnsupportedFilter_UnknownName_ThrowsPdfUnsupportedFeatureException** (error path): an undefined
filter name is reported as unsupported. This scenario is tested by
`FiltersSubsystem_UnsupportedFilter_UnknownName_ThrowsPdfUnsupportedFeatureException`.

**FiltersSubsystem_InvalidData_MalformedAsciiAndParameters_ThrowsPdfFormatException** (error path): text that is not
hexadecimal and an undefined predictor value are reported as malformed. This scenario is tested by
`FiltersSubsystem_InvalidData_MalformedAsciiAndParameters_ThrowsPdfFormatException`.

**FiltersSubsystem_InspectFlate_MultiChunkStream_FeedsSinkAndReportsFraming**: a 2.5 MiB repeating pattern compressed by
the platform is inspected through `FlateFilter.Inspect`: the stream is complete with its checksum, no trailing bytes,
the exact length, every byte reaches the sink in order, and a limit one byte short is refused. This scenario is tested
by `FiltersSubsystem_InspectFlate_MultiChunkStream_FeedsSinkAndReportsFraming`.

**FiltersSubsystem_Encode_EncodableFiltersAndChains_DecodeToOriginalData**: content is encoded through the pipeline
for each of `FlateDecode`, `ASCIIHexDecode`, and `ASCII85Decode`, for an abbreviated two-filter chain, and for a
three-filter chain, then decoded through a dictionary naming the same filters; the content is restored completely.
This scenario is tested by `FiltersSubsystem_Encode_EncodableFiltersAndChains_DecodeToOriginalData`.
