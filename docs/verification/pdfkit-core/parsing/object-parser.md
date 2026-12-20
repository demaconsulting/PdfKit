### ObjectParser

#### Verification Approach

The `ObjectParser` unit is verified with unit tests in `Parsing/ObjectParserTests.cs`. Each test parses literal PDF
text through a real `Lexer`, the parser's documented dependency, and checks the object-model values, identities,
offsets, and stream data returned. Indirect stream lengths are supplied by the in-memory `TestObjectResolver` double,
which also counts lookups and can hold a reference cycle.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every direct object type parses into its object-model type, with the string form and the key order kept.
- References parse, and out-of-range references read as null.
- A key without a value reads as null, and a duplicated key keeps its last value.
- Indirect objects parse with identity and extent. A missing `endobj` and an empty body are tolerated; a wrong number
  or an invalid header is reported.
- Stream data is delimited by direct and indirect lengths (a comment may precede `endstream`), and by the `endstream`
  that ends the object when the length is wrong or cannot be resolved, even when the data itself contains `endstream`.
- Nesting is accepted to 64 levels and reported beyond, without exhausting the stack, and refused when the stack is
  nearly exhausted.
- Parsed values are charged to the value budget by their approximate memory, shared budgets limit parsers together,
  and a value beyond the budget is reported as `PdfFormatException` whose message names the library's resource limit.
- Invalid syntax is reported as `PdfFormatException`.

#### Test Scenarios

**ObjectParser_ParseObject_ScalarObjects_ReturnsObjectTypes**: an array of every scalar type parses into the
matching types and values. This scenario is tested by `ObjectParser_ParseObject_ScalarObjects_ReturnsObjectTypes`.

**ObjectParser_ParseObject_StringForms_RecordsFormat**: the same bytes as literal and hexadecimal strings keep their
forms. This scenario is tested by `ObjectParser_ParseObject_StringForms_RecordsFormat`.

**ObjectParser_ParseObject_NestedArraysAndDictionaries_ReturnsStructure**: nested containers keep structure and key
order. This scenario is tested by `ObjectParser_ParseObject_NestedArraysAndDictionaries_ReturnsStructure`.

**ObjectParser_ParseObject_Reference_ReturnsReference**: `12 0 R` and a reference split over lines parse as
references between plain integers. This scenario is tested by `ObjectParser_ParseObject_Reference_ReturnsReference`.

**ObjectParser_ParseObject_OutOfRangeReference_ReturnsNull** (error path): references with a negative number, a
generation above 65535, or a number above 32 bits read as null (three cases). This scenario is tested by
`ObjectParser_ParseObject_OutOfRangeReference_ReturnsNull`.

**ObjectParser_ParseObject_DictionaryKeyWithoutValue_ReadsNull** (error path): a last key without a value is null.
This scenario is tested by `ObjectParser_ParseObject_DictionaryKeyWithoutValue_ReadsNull`.

**ObjectParser_ParseObject_DuplicateKey_KeepsLastValue** (error path): a duplicated key keeps the last value. This
scenario is tested by `ObjectParser_ParseObject_DuplicateKey_KeepsLastValue`.

**ObjectParser_ParseObject_NestingAtLimit_Succeeds** (boundary): arrays nested 64 deep parse. This scenario is tested
by `ObjectParser_ParseObject_NestingAtLimit_Succeeds`.

**ObjectParser_ParseObject_NestingBeyondLimit_ThrowsPdfFormatException** (boundary): 65 and 100,000 levels are
reported with an offset (two cases). This scenario is tested by
`ObjectParser_ParseObject_NestingBeyondLimit_ThrowsPdfFormatException`.

**ObjectParser_ParseObject_StackNearlyExhausted_ThrowsPdfFormatException** (boundary): two nested arrays parsed with
the stack nearly exhausted are refused with a `PdfFormatException` marked as a refusal. This scenario is tested by
`ObjectParser_ParseObject_StackNearlyExhausted_ThrowsPdfFormatException`.

**ObjectParser_ParseObject_ValuesBeyondBudget_ThrowsPdfFormatException** (boundary): a dictionary with names, a
string, and an array charges 16 units to a shared 19-unit budget, so a second parser with the same budget is refused
with a message naming the resource limit; an 11-value array is refused by a 10-unit budget; a negative limit is
refused. This scenario is tested by
`ObjectParser_ParseObject_ValuesBeyondBudget_ThrowsPdfFormatException`.

**ObjectParser_ParseObject_InvalidSyntax_ThrowsPdfFormatException** (error path): unterminated containers, a numeric
key, an unexpected keyword, a stray `]`, and empty input are reported (six cases). This scenario is tested by
`ObjectParser_ParseObject_InvalidSyntax_ThrowsPdfFormatException`.

**ObjectParser_ParseIndirectObject_Object_ReturnsIdValueAndExtent**: an object with generation 3 returns its
identity, value, header offset, and end after `endobj`. This scenario is tested by
`ObjectParser_ParseIndirectObject_Object_ReturnsIdValueAndExtent`.

**ObjectParser_ParseIndirectObject_MissingEndobjAndEmptyBody_AreTolerated** (error path): an object without `endobj`
and an empty object both parse. This scenario is tested by
`ObjectParser_ParseIndirectObject_MissingEndobjAndEmptyBody_AreTolerated`.

**ObjectParser_ParseIndirectObject_WrongNumber_ThrowsPdfFormatException** (error path): object 5 where 6 is expected
is reported before its invalid body is read. This scenario is tested by
`ObjectParser_ParseIndirectObject_WrongNumber_ThrowsPdfFormatException`.

**ObjectParser_ParseIndirectObject_InvalidHeader_ThrowsPdfFormatException** (error path): headers that are missing,
references, negative, too high in generation, or real are reported (five cases). This scenario is tested by
`ObjectParser_ParseIndirectObject_InvalidHeader_ThrowsPdfFormatException`.

**ObjectParser_ParseIndirectObject_LenientGeneration_ClampsToZero**: with the lenient option, generations 65536, 233245,
and 18446744073709551616 (past the 64-bit range, which the lexer reads as a real) give generation 0 and the text as
written, and the strict parse of the same text reports the header at offset 0. This scenario is tested by
`ObjectParser_ParseIndirectObject_LenientGeneration_ClampsToZero`.

**ObjectParser_ParseIndirectObject_LenientGenerationNotDigits_ThrowsPdfFormatException** (error path): with the lenient
option a generation that is a decimal number (`1.5`, `70000.5`), signed (`-1`, `+70000`), or 25 digits long is still
rejected. This scenario is tested by
`ObjectParser_ParseIndirectObject_LenientGenerationNotDigits_ThrowsPdfFormatException`.

**ObjectParser_ParseIndirectObject_LenientGenerationInRange_IsNotClamped** (boundary): the largest valid generation,
65535, is read as written with no written text. This scenario is tested by
`ObjectParser_ParseIndirectObject_LenientGenerationInRange_IsNotClamped`.

**ObjectParser_ParseIndirectObject_StreamWithDirectLength_ReturnsData**: data containing `endstream` is kept whole by
its direct length. This scenario is tested by `ObjectParser_ParseIndirectObject_StreamWithDirectLength_ReturnsData`.

**ObjectParser_ParseIndirectObject_StreamWithIndirectLength_ResolvesLength**: an indirect length is resolved with one
lookup. This scenario is tested by `ObjectParser_ParseIndirectObject_StreamWithIndirectLength_ResolvesLength`.

**ObjectParser_ParseIndirectObject_StreamEndOfLineForms_SkipsMarker** (boundary): CR LF, LF, CR, and spaces before CR
LF after `stream` are skipped (four cases). This scenario is tested by
`ObjectParser_ParseIndirectObject_StreamEndOfLineForms_SkipsMarker`.

**ObjectParser_ParseIndirectObject_WrongLength_FindsEndstream** (error path): too long, too short, negative,
non-numeric, and missing lengths fall back to `endstream` (five cases). This scenario is tested by
`ObjectParser_ParseIndirectObject_WrongLength_FindsEndstream`.

**ObjectParser_ParseIndirectObject_UnresolvableLength_FindsEndstream** (error path): an indirect length without a
resolver, with a missing object, and with a cycle falls back to `endstream`. This scenario is tested by
`ObjectParser_ParseIndirectObject_UnresolvableLength_FindsEndstream`.

**ObjectParser_ParseIndirectObject_CommentBeforeEndstream_UsesDeclaredLength** (boundary): data containing `endstream`
followed by a comment line before the real keyword is kept whole by its length, and is not flagged as repaired. This
scenario is tested by `ObjectParser_ParseIndirectObject_CommentBeforeEndstream_UsesDeclaredLength`.

**ObjectParser_ParseIndirectObject_EndstreamInsidePayload_PrefersEndstreamBeforeEndobj** (error path): with a wrong
length, an `endstream` inside the data is skipped in favor of the one followed by `endobj`. This scenario is tested by
`ObjectParser_ParseIndirectObject_EndstreamInsidePayload_PrefersEndstreamBeforeEndobj`.

**ObjectParser_ParseIndirectObject_WordEndingInEndstream_NotTakenAsKeyword** (error path): with a wrong length, the text
`not` + `endstream` followed by `endobj` inside the data does not end the stream, while an `endstream` glued to the data
of a malformed stream with no other candidate still does. This scenario is tested by
`ObjectParser_ParseIndirectObject_WordEndingInEndstream_NotTakenAsKeyword`.

**ObjectParser_ParseIndirectObject_MissingEndobjBeforeNextObject_KeepsFirstEndstream** (error path): with a wrong length
and no `endobj`, the `endstream` followed by the next object's header ends the first stream when that next object has a
stream of its own. This scenario is tested by
`ObjectParser_ParseIndirectObject_MissingEndobjBeforeNextObject_KeepsFirstEndstream`.

**ObjectParser_ParseIndirectObject_MissingEndobjBeforePlainObject_KeepsFirstEndstream** (boundary): with a wrong
length, no `endobj`, and a plain object after the stream (no `endstream` is followed by `endobj`), the first
`endstream` still ends the stream. This scenario is tested by
`ObjectParser_ParseIndirectObject_MissingEndobjBeforePlainObject_KeepsFirstEndstream`.

**ObjectParser_ParseIndirectObject_FalseEndstreamBeforeDecoyObject_TakesEndstreamBeforeEndobj** (error path): with an
unresolvable indirect length and with a direct length beyond the data, a false `endstream` followed by a decoy
`3 0 obj` inside the payload does not end the stream; the data runs to the `endstream` followed by `endobj` and the
next object is untouched. This scenario is tested by
`ObjectParser_ParseIndirectObject_FalseEndstreamBeforeDecoyObject_TakesEndstreamBeforeEndobj`.

**ObjectParser_ParseIndirectObject_FalseEndstreamBeforeDecoyStreamKeyword_TakesEndstreamBeforeEndobj** (error path): a
false `endstream` followed by a plain decoy object whose text contains `stream` (in a string, in a string that holds
`>> stream` and a line break, or after the dictionary) does not end the stream; the data runs to the `endstream`
followed by `endobj`. This scenario is tested by
`ObjectParser_ParseIndirectObject_FalseEndstreamBeforeDecoyStreamKeyword_TakesEndstreamBeforeEndobj`.

**ObjectParser_ParseIndirectObject_MissingEndobjBeforePlainThenStreamObject_KeepsFirstEndstream** (boundary): with a
wrong length and no `endobj`, a plain object followed by an object with a genuine stream still leaves the first
`endstream` as the end of the first stream. This scenario is tested by
`ObjectParser_ParseIndirectObject_MissingEndobjBeforePlainThenStreamObject_KeepsFirstEndstream`.

**ObjectParser_ParseIndirectObject_GluedEndstreamAfterFalseEndstream_EndsBeforeNextObject** (error path): with a wrong
length (and a duplicate `/Length` key), a false `endstream` followed by an optional decoy object and then an
`endstream` glued to the data and followed by `endobj` ends the stream at the glued keyword when the next object has a
stream of its own. This scenario is tested by
`ObjectParser_ParseIndirectObject_GluedEndstreamAfterFalseEndstream_EndsBeforeNextObject`.

**ObjectParser_ParseIndirectObject_GluedEndstreamInsidePayload_KeepsRealEndstream** (boundary): a glued `endstream` and
`endobj` inside the data, with plain text after them, does not end the stream; the data runs to the token-start
`endstream`. This scenario is tested by
`ObjectParser_ParseIndirectObject_GluedEndstreamInsidePayload_KeepsRealEndstream`.

**ObjectParser_ParseIndirectObject_StreamWithoutEndstream_ThrowsPdfFormatException** (error path): a truncated stream
is reported at the start of its data. This scenario is tested by
`ObjectParser_ParseIndirectObject_StreamWithoutEndstream_ThrowsPdfFormatException`.
