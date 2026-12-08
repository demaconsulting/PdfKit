### ObjectStreamReader

#### Verification Approach

The `ObjectStreamReader` unit is verified with unit tests in `Parsing/ObjectStreamReaderTests.cs`. Object streams are
built in memory from literal header and body text, compressed where wanted by the independent `TestEncoders` (the
.NET zlib implementation). The documented dependencies (filter pipeline, lexer, object parser) are real; indirect
parameters come from the `TestObjectResolver` double, and `/Extends` chains from callbacks over readers built in the
test.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Objects are read by index from compressed streams, with direct or indirect parameters.
- A mismatched index is resolved by number; an absent object is reported.
- `/Extends` chains are searched, and cyclic or exhausted chains are reported.
- Invalid streams, entries, and decoded data beyond the limit, filtered or not, are reported as `PdfFormatException`.
- Headers and objects beyond a value budget are reported as `PdfFormatException`.

#### Test Scenarios

**ObjectStreamReader_ReadObject_ByIndex_ReturnsObjects**: a compressed stream yields a dictionary, an integer, and an
array by index. This scenario is tested by `ObjectStreamReader_ReadObject_ByIndex_ReturnsObjects`.

**ObjectStreamReader_ReadObject_IndexNamesOtherObject_FindsByNumber** (error path): asking for object 6 at object 5's
index finds object 6. This scenario is tested by `ObjectStreamReader_ReadObject_IndexNamesOtherObject_FindsByNumber`.

**ObjectStreamReader_ReadObject_ObjectNotInStream_ThrowsPdfFormatException** (error path): an absent object and an
index out of range are reported. This scenario is tested by
`ObjectStreamReader_ReadObject_ObjectNotInStream_ThrowsPdfFormatException`.

**ObjectStreamReader_ReadObjectFromChain_ObjectInExtendedStream_ReturnsObject**: an object in the extended stream is
found. This scenario is tested by `ObjectStreamReader_ReadObjectFromChain_ObjectInExtendedStream_ReturnsObject`.

**ObjectStreamReader_ReadObjectFromChain_CyclicOrExhaustedChain_ThrowsPdfFormatException** (error path): two streams
extending each other are reported as cyclic within a timeout; a chain without the object is reported as not found.
This scenario is tested by `ObjectStreamReader_ReadObjectFromChain_CyclicOrExhaustedChain_ThrowsPdfFormatException`.

**ObjectStreamReader_Constructor_IndirectParameters_UsesResolver**: indirect `/N` and `/First` are resolved. This
scenario is tested by `ObjectStreamReader_Constructor_IndirectParameters_UsesResolver`.

**ObjectStreamReader_Constructor_InvalidStream_ThrowsPdfFormatException** (error path): a wrong type, a missing or
negative `/N`, a `/First` beyond the data or not an integer, a short or malformed header, an image filter, and an
unresolved indirect `/N` are reported (nine cases). This scenario is tested by
`ObjectStreamReader_Constructor_InvalidStream_ThrowsPdfFormatException`.

**ObjectStreamReader_ReadObject_BadEntry_ThrowsPdfFormatException** (error path): an entry outside the data and a
malformed object are reported while a valid entry still reads. This scenario is tested by
`ObjectStreamReader_ReadObject_BadEntry_ThrowsPdfFormatException`.

**ObjectStreamReader_Constructor_DecodedBeyondLimit_ThrowsPdfFormatException** (boundary): about 10,000 decoded bytes
are refused under a 1,000-byte limit. This scenario is tested by
`ObjectStreamReader_Constructor_DecodedBeyondLimit_ThrowsPdfFormatException`.

**ObjectStreamReader_Constructor_UnfilteredBeyondLimit_ThrowsPdfFormatException** (boundary): about 10,000 unfiltered
bytes, which the pipeline returns as given, are refused under a 1,000-byte limit. This scenario is tested by
`ObjectStreamReader_Constructor_UnfilteredBeyondLimit_ThrowsPdfFormatException`.

**ObjectStreamReader_ValueBudget_HeaderOrObjectBeyondBudget_ThrowsPdfFormatException** (boundary): a stream of three
objects (six header units) is refused with a 5-unit budget and opened with a 6-unit budget, and a 10-value array is
refused when read with a 9-unit budget. This scenario is tested by
`ObjectStreamReader_ValueBudget_HeaderOrObjectBeyondBudget_ThrowsPdfFormatException`.
