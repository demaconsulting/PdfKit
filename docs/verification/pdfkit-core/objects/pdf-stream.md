### PdfStream

#### Verification Approach

The `PdfStream` unit is verified with unit tests in `Objects/PdfStreamTests.cs`. The stream dictionary is a real
`PdfDictionary` (a documented dependency); no mocking is used.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The dictionary instance and the data bytes are kept exactly as given, including empty data.
- A wrong `/Length` entry neither changes the data nor is rewritten.
- A null dictionary is rejected.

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
