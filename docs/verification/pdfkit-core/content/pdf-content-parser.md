### PdfContentParser

#### Verification Approach

The `PdfContentParser` unit (with `PdfContentIssue` and `PdfContentIssueKind`) is verified with unit tests in
`Content/PdfContentParserTests.cs`. The lexer, the object parser, the content operation, `PdfStream` decoding, and the
object model are documented dependencies used as they are; nothing is mocked. Content is written as ISO 8859-1 text,
one character per byte, so binary bytes, CR LF, and NUL are placed exactly; operations are compared with the
`ContentOperationText` test helper, which describes each operand with its type. The value budget is reached with small
content through the internal constructor that takes a budget limit.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every operand kind is read with its type; every keyword other than `true`, `false`, and `null` ends an operation;
  offsets are those of the first token.
- Operations are read lazily, once, with issues appearing as reading proceeds; content streams are decoded first.
- Inline images are one operation, and the end of their data is found by declared length, computed length, the JPEG
  end marker, the end marker of ASCII filters, or the first `EI` followed by content, without the end of line before
  `EI`; data without an end is the rest of the content with an issue.
- Every lexical defect is skipped and reported, operands are kept where documented, and parsing continues (except
  after an unterminated string, which ends it).
- Nesting, operator length, operand count, and the value budget are limited as documented; issues are capped at
  1,000.
- The interpretation context of an issue (the font, its resource name, the limit name, and the limit value) is empty on
  the issues the parser reports and can be set on a copy that keeps the rest of the issue.

#### Test Scenarios

**PdfContentParser_Parse_EveryOperandKind_ParsedAsObjects**: an integer, a real, a literal and a hexadecimal string,
a name, an array, a dictionary, `true`, `false`, and `null` are the typed operands of one operator, without issues.
This scenario is tested by `PdfContentParser_Parse_EveryOperandKind_ParsedAsObjects`.

**PdfContentParser_Parse_OperatorTokens_EachEndsOperation**: `q`, `cm`, `BT`, `T*`, `'`, `"`, `ET`, `{`, `}`, `Q`, and
an unknown operator each end an operation with the operands before it (`cm` six, `'` one, `"` three). This scenario
is tested by `PdfContentParser_Parse_OperatorTokens_EachEndsOperation`.

**PdfContentParser_Parse_Offsets_FirstTokenOfOperation**: across white space and a comment, the offsets are those of
`q`, the first operand of `m`, and `Q`. This scenario is tested by
`PdfContentParser_Parse_Offsets_FirstTokenOfOperation`.

**PdfContentParser_ReadOperations_Enumerated_YieldsLazilyWithIssues**: no issue exists before reading; the issue of a
stray bracket after `q` appears only when `Q`, which follows it, is read. This scenario is tested by
`PdfContentParser_ReadOperations_Enumerated_YieldsLazilyWithIssues`.

**PdfContentParser_ReadOperations_SecondRead_ThrowsInvalidOperationException** (error path): a second request and a
second enumeration of the sequence are refused. This scenario is tested by
`PdfContentParser_ReadOperations_SecondRead_ThrowsInvalidOperationException`.

**PdfContentParser_Parse_FilteredStream_DecodedAndParsed**: a Flate-encoded stream is decoded and parsed; a null stream
is refused. This scenario is tested by `PdfContentParser_Parse_FilteredStream_DecodedAndParsed`.

**PdfContentParser_Parse_StreamBeyondExplicitLimit_ThrowsPdfFormatException** (boundary): a Flate stream of 100,000
spaces is refused with a limit of 1,000 (the message names it) and read as no operations with a limit of 100,000; a
negative limit and a null stream are refused. This scenario is tested by
`PdfContentParser_Parse_StreamBeyondExplicitLimit_ThrowsPdfFormatException`.

**PdfContentParser_Parse_InlineImage_OneOperationWithParametersAndData**: an abbreviated ASCIIHex image between `q` and
`Q` is one `BI` operation at its offset with its parameters as written and its data ending with `>`. This scenario is
tested by `PdfContentParser_Parse_InlineImage_OneOperationWithParametersAndData`.

**PdfContentParser_Parse_InlineImageWithLength_EndsAtLength** (boundary): `/L 8` and `/Length 8` end Flate data that
holds `EI` followed by printable bytes. This scenario is tested by
`PdfContentParser_Parse_InlineImageWithLength_EndsAtLength`.

**PdfContentParser_Parse_InlineImageComputedLength_EndsAtLength** (boundary): gray, RGB, CMYK, image mask, indexed, and
16-bit images with an empty filter array end at their computed length although their data holds `EI` followed by
printable bytes. This scenario is tested by `PdfContentParser_Parse_InlineImageComputedLength_EndsAtLength`.

**PdfContentParser_Parse_InlineImageEiInBinaryData_SkipsFalseCandidate** (boundary): `EI` followed by binary bytes
and `EI` followed by a regular byte are skipped, and the data ends before the CR LF of the true `EI`. This scenario is
tested by `PdfContentParser_Parse_InlineImageEiInBinaryData_SkipsFalseCandidate`.

**PdfContentParser_Parse_InlineImageDct_EndsAfterJpegMarker** (boundary): JPEG data holding a line feed, `EI`, and 64
printable bytes ends only after its `FF D9` marker, with `EI` after a line feed or directly after the marker. This
scenario is tested by `PdfContentParser_Parse_InlineImageDct_EndsAfterJpegMarker`.

**PdfContentParser_Parse_InlineImageDctWithoutMarker_EndsAtPlainCandidate**: truncated JPEG data without an end marker
ends at an `EI` the plain rule accepts. This scenario is tested by
`PdfContentParser_Parse_InlineImageDctWithoutMarker_EndsAtPlainCandidate`.

**PdfContentParser_Parse_InlineImageAsciiFilters_EndAtEndMarker**: ASCIIHex and ASCII85 data (abbreviated, full, and
first in a filter array) ends with its `>` directly before `EI`. This scenario is tested by
`PdfContentParser_Parse_InlineImageAsciiFilters_EndAtEndMarker`.

**PdfContentParser_Parse_InlineImageCrLfAfterId_LineFeedNotData** (boundary): after `ID` CR LF, the line feed is not
data when the computed length fits only after it. This scenario is tested by
`PdfContentParser_Parse_InlineImageCrLfAfterId_LineFeedNotData`.

**PdfContentParser_Parse_InlineImageMissingEi_RestIsDataWithIssue** (error path): data without an `EI` that ends it,
including `EI` followed by a regular byte, is the rest of the content, with an `InlineImageEndNotFound` issue at the
offset of `BI` naming the image's index. This scenario is tested by
`PdfContentParser_Parse_InlineImageMissingEi_RestIsDataWithIssue`.

**PdfContentParser_Parse_InlineImageMalformedParameters_DroppedOrSkipped** (error path): operands before `BI` are
dropped; values in key position and stray brackets are skipped; an operator before `ID` drops the image and is read
as an operator; the end of the content before `ID` drops the image; a malformed dictionary value is skipped and the
other parameters kept. This scenario is tested by
`PdfContentParser_Parse_InlineImageMalformedParameters_DroppedOrSkipped`.

**PdfContentParser_Parse_StrayDelimiter_SkippedOperandsKept** (error path): a stray `)`, `>`, `]`, or `>>` between two
operands is reported at its offset with the expected kind and both operands reach the operator. This scenario is
tested by `PdfContentParser_Parse_StrayDelimiter_SkippedOperandsKept`.

**PdfContentParser_Parse_MalformedTokens_SkippedAndReported** (error path): a hexadecimal string holding `!` is
reported at the bad character and the content after it read; a number of 400 digits is skipped whole. This scenario
is tested by `PdfContentParser_Parse_MalformedTokens_SkippedAndReported`.

**PdfContentParser_Parse_UnterminatedString_EndsParsing** (error path): an unterminated literal string (holding an
operator) and an unterminated hexadecimal string end parsing at their offset, and the pending operand is dropped. This
scenario is tested by `PdfContentParser_Parse_UnterminatedString_EndsParsing`.

**PdfContentParser_Parse_MalformedContainers_ContentsReadAsTokens** (error path): an array cut by an operator, a
dictionary with a number as key, and an unterminated array are skipped up to their opening delimiters and their
contents read as operands. This scenario is tested by `PdfContentParser_Parse_MalformedContainers_ContentsReadAsTokens`.

**PdfContentParser_Parse_NestingBeyondLimit_OuterLevelSkipped** (boundary): 65 nested arrays lose their outermost
level, 64 are accepted. This scenario is tested by `PdfContentParser_Parse_NestingBeyondLimit_OuterLevelSkipped`.

**PdfContentParser_Parse_ManyOpenersWithoutClosers_AllocationBounded** (boundary, error path): 100,000 array openers
followed by an operator are read in bounded memory (under 256 MiB, where a failed read for every opener allocated about
2 GiB): after 512 failed arrays one issue reports the limit, the later openers are not parsed, and the operator is
still read. This scenario is tested by `PdfContentParser_Parse_ManyOpenersWithoutClosers_AllocationBounded`.

**PdfContentParser_Parse_LongOperator_SkippedWithOperands** (boundary): an operator of 65 bytes is skipped with its
operands and reported at its offset; one of 64 bytes is accepted. This scenario is tested by
`PdfContentParser_Parse_LongOperator_SkippedWithOperands`.

**PdfContentParser_Parse_VeryLongOperator_ReportsTrueLength** (boundary, error path): a one-megabyte run of letters
between `q` and `Q` is skipped, the issue names the true length (1048576 bytes), and both operators are read. This
scenario is tested by `PdfContentParser_Parse_VeryLongOperator_ReportsTrueLength`.

**PdfContentParser_Parse_TooManyOperands_OldestDropped** (boundary): of 4,100 operands the newest 4,096 reach the
operator, with one issue naming the operation's index. This scenario is tested by
`PdfContentParser_Parse_TooManyOperands_OldestDropped`.

**PdfContentParser_Parse_TrailingOperands_DroppedWithIssue** (error path): operands at the end are dropped and
reported at the first of them without an operation index. This scenario is tested by
`PdfContentParser_Parse_TrailingOperands_DroppedWithIssue`.

**PdfContentParser_Parse_ManyDefects_IssuesCapped** (boundary): 1,500 stray brackets record 1,000 issues, and the
operation after them is read. This scenario is tested by `PdfContentParser_Parse_ManyDefects_IssuesCapped`.

**PdfContentParser_ReadAll_BudgetExceeded_ThrowsPdfFormatException** (boundary, error path): with a budget of 50 units,
a list of 30 operations and an array of 60 numbers throw `PdfFormatException`, while a lazy read of the 30 operations
succeeds. This scenario is tested by `PdfContentParser_ReadAll_BudgetExceeded_ThrowsPdfFormatException`.

**PdfContentIssue_ContextProperties_NullFromParserAndSettableOnCopies**: the issue of a stray parenthesis read by the
parser has no font, font resource name, limit name, or limit value; a copy that sets the limit name `MaxOperations`, the
limit value 5, and the font resource name `F1` carries them and keeps the kind, message, and offset. This scenario is
tested by `PdfContentIssue_ContextProperties_NullFromParserAndSettableOnCopies`.
