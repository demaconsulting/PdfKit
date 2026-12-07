### PdfStream

#### Verification Approach

The `PdfStream` unit is verified with unit tests in `Objects/PdfStreamTests.cs`. The stream dictionary is a real
`PdfDictionary` and decoding uses the real `FilterPipeline` (both documented dependencies); no mocking is used.
Compressed data comes from the .NET compression library (`TestSupport/TestEncoders.cs`), and indirect decode
parameters are served by the `TestObjectResolver` double.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The dictionary instance and the data bytes are kept exactly as given, including empty data.
- A wrong `/Length` entry neither changes the data nor is rewritten.
- A null dictionary is rejected.
- Decoding returns the decoded data without changing the stream, returns the encoded data itself when there is no
  filter, reports remaining image filters with their parameters, and follows indirect parameters through a resolver.
- The fully decoded data is a new array per call; an image filter makes it unavailable with
  `PdfUnsupportedFeatureException`.

#### Test Scenarios

**PdfStream_Constructor_DictionaryAndData_Retained**: a stream keeps the same dictionary and bytes and formats as its
byte count. This scenario is tested by `PdfStream_Constructor_DictionaryAndData_Retained`.

**PdfStream_Constructor_EmptyData_Allowed** (boundary): a stream with no data is created. This scenario is tested by
`PdfStream_Constructor_EmptyData_Allowed`.

**PdfStream_Constructor_WrongLengthEntry_DataLengthIsAuthoritative** (boundary): a `/Length` of 99 with three bytes of
data leaves both unchanged. This scenario is tested by
`PdfStream_Constructor_WrongLengthEntry_DataLengthIsAuthoritative`.

**PdfStream_Dictionary_Modified_VisibleThroughStream**: an entry added to the dictionary is visible through the
stream. This scenario is tested by `PdfStream_Dictionary_Modified_VisibleThroughStream`.

**PdfStream_Constructor_NullDictionary_ThrowsArgumentNullException** (error path): a null dictionary is rejected.
This scenario is tested by `PdfStream_Constructor_NullDictionary_ThrowsArgumentNullException`.

**PdfStream_Decode_FlateStream_ReturnsDecodedData**: a compressed content stream decodes completely and its encoded
data is unchanged. This scenario is tested by `PdfStream_Decode_FlateStream_ReturnsDecodedData`.

**PdfStream_Decode_NoFilter_ReturnsEncodedData** (boundary): a stream without filters decodes to its encoded data
memory. This scenario is tested by `PdfStream_Decode_NoFilter_ReturnsEncodedData`.

**PdfStream_Decode_ImageFilter_ReturnsRemainingFilters**: hexadecimal over `DCTDecode` yields the JPEG bytes with
`DCTDecode` and its parameter dictionary remaining. This scenario is tested by
`PdfStream_Decode_ImageFilter_ReturnsRemainingFilters`.

**PdfStream_Decode_IndirectDecodeParms_UsesResolver**: an indirect parameter dictionary is fetched through the
resolver. This scenario is tested by `PdfStream_Decode_IndirectDecodeParms_UsesResolver`.

**PdfStream_GetDecodedData_FlateStream_ReturnsDecodedBytes**: two calls return the decoded content in separate arrays.
This scenario is tested by `PdfStream_GetDecodedData_FlateStream_ReturnsDecodedBytes`.

**PdfStream_GetDecodedData_ImageFilter_ThrowsPdfUnsupportedFeatureException** (error path): a `JPXDecode` stream
cannot be fully decoded and the message names the filter. This scenario is tested by
`PdfStream_GetDecodedData_ImageFilter_ThrowsPdfUnsupportedFeatureException`.
