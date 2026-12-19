### PdfContentParser

#### Verification Approach

The `PdfContentParser` unit (with `PdfContentIssue` and `PdfContentIssueKind`) is verified with unit tests in
`Content/PdfContentParserTests.cs` and, for its internal scan mode, `Content/PdfContentParserScanTests.cs`. The lexer,
the object parser, the content operation, `PdfStream` decoding, and the object model are documented dependencies used as
they are; nothing is mocked. Content is written as ISO 8859-1 text, one character per byte, so binary bytes, CR LF, and
NUL are placed exactly; operations are compared with the `ContentOperationText` test helper, which describes each
operand with its type. The value budget is reached with small content through the internal constructor that takes a
budget limit. The scan mode is verified against the mode that builds operations: both read one corpus of valid and
damaged content, and the operators and the kinds of the issues must be the same; the operators the scan tells apart, the
operand rules, and the names are checked with their own scenarios.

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
- The scan mode reads one operation per operator with the issues of the other mode, tells apart the operators of
  interest (the color operators when their operands match the signature, `Other` otherwise; `Tf` and the text showing
  operators whatever their operands), builds names only for the operators that use
  them, returns the expanded parameters of an inline image, charges the value budget, and excludes the other mode.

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

**PdfContentParser_Parse_NestedOpenersThenManyNumbers_WorkDoesNotGrowWithNesting** (boundary, error path): 60 nested
openers followed by 4,000 numbers read the numbers as an array once (60 times when every opener was retried), allocate
less than three times what one opener and the same numbers allocate, and still report one issue per opener. This
scenario is tested by `PdfContentParser_Parse_NestedOpenersThenManyNumbers_WorkDoesNotGrowWithNesting`.

**PdfContentParser_Parse_ClosedContainersBetweenOpeners_EachReadOnce** (boundary, error path): 30 openers each followed
by a closed array, then 1,000 numbers, make 31 container reads: the first opener fails once and each closed array is
read once. This scenario is tested by `PdfContentParser_Parse_ClosedContainersBetweenOpeners_EachReadOnce`.

**PdfContentParser_Parse_NestedContainersThatFail_SameOperationsAndIssues** (error path): ten contents of nested
containers that fail (cut by an operator, by the end of the content, by a key that is not a name, by an unterminated
string, and by the nesting limit) give the operands and the issues (kinds, offsets, messages, and their order) of the
version that retried every opener, read as a list and lazily. This scenario is tested by
`PdfContentParser_Parse_NestedContainersThatFail_SameOperationsAndIssues`.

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

**PdfContentParser_TryReadScan_Corpus_SameOperationsAndIssuesAsReadOperations**: for each of 37 contents (valid
operators, text, color spaces, inline images, comments, containers, and damage: stray delimiters, unterminated strings
and containers, operands without an operator, inline images without data, references, and dictionaries whose keys are
not names) the scan mode reads as many operations as `ReadOperations` and records issues of the same kinds in the same
order. This scenario is tested by `PdfContentParser_TryReadScan_Corpus_SameOperationsAndIssuesAsReadOperations`.

**PdfContentParser_TryReadScan_Operation_ToldApartByOperatorAndOperands**: for 63 operations the scan mode reports the
operator it is told apart as and the name it uses: `rg RG k K` with three or four numbers (more leading operands are
ignored, fewer or a name among them make the operation `Other`), `cs CS sh Do` with a name, `scn SCN` with numbers and a
final name (`sc` never), `Tf` always (with the name of its first operand when that is a name, also with a missing or
extra operand, and without a name when the first operand is another kind or there is none), `q`, `Q`, and `Tj TJ ' "`
always, whatever their operands (an empty string, a string that only has a line continuation, an array without a
string, no operand), and names with `#` escapes. This scenario is tested by
`PdfContentParser_TryReadScan_Operation_ToldApartByOperatorAndOperands`.

**PdfContentParser_TryReadScan_LongName_OperationIsSkipped** (boundary): a name of 256 characters makes its operation
`Other`, and one of 255 is used; a `Tf` with a name of 256 characters is a font selection without a name. This
scenario is tested by `PdfContentParser_TryReadScan_LongName_OperationIsSkipped`.

**PdfContentParser_TryReadScan_InlineImage_OneOperationWithExpandedParameters**: an inline image whose data holds
bytes that look like content is one operation with the parameters expanded (`/CS /CMYK` is `/DeviceCMYK`), the operator
after it is read, and there is no issue. This scenario is tested by
`PdfContentParser_TryReadScan_InlineImage_OneOperationWithExpandedParameters`.

**PdfContentParser_TryReadScan_OperandsWithoutOperator_DroppedWithIssue** (error path): operands before an inline
image, before an operator of 70 bytes, and at the end are dropped with their issues in order, and the inline image and
`q` are read. This scenario is tested by `PdfContentParser_TryReadScan_OperandsWithoutOperator_DroppedWithIssue`.

**PdfContentParser_TryReadScan_InvalidContainer_ContentsReadAsPlainTokens** (error path): a dictionary whose key is not
a name is skipped up to its opening delimiter and its contents are read as plain tokens, so the color space operator in
it is an operation, with the syntax issues of the other mode. This scenario is tested by
`PdfContentParser_TryReadScan_InvalidContainer_ContentsReadAsPlainTokens`.

**PdfContentParser_TryReadScan_DeepNesting_SameAsReadOperations** (boundary): arrays nested 64 levels are read without
an issue, and arrays nested 65 levels are handled as `ReadOperations` handles them, without a stack overflow. This
scenario is tested by `PdfContentParser_TryReadScan_DeepNesting_SameAsReadOperations`.

**PdfContentParser_TryReadScan_NestedOpenersThenManyNumbers_ReadOnce** (boundary, error path): 60 nested openers
followed by 4,000 numbers make one quick skip and one read of a container (60 each when every opener was retried), with
the same issues as `ReadOperations`. This scenario is tested by
`PdfContentParser_TryReadScan_NestedOpenersThenManyNumbers_ReadOnce`.

**PdfContentParser_TryReadScan_ClosedContainersBetweenOpeners_EachReadOnce** (boundary, error path): 30 openers each
followed by a closed array holding a reference, then 1,000 numbers, make 31 container reads (the first opener and each
closed array once), with the same issue messages as `ReadOperations`. This scenario is tested by
`PdfContentParser_TryReadScan_ClosedContainersBetweenOpeners_EachReadOnce`.

**PdfContentParser_TryReadScan_ManyOperands_ReadWithoutKeepingThem** (boundary): 10,000 numbers before `0 0 0 1 k` are
read and the flat color is told apart. This scenario is tested by
`PdfContentParser_TryReadScan_ManyOperands_ReadWithoutKeepingThem`.

**PdfContentParser_TryReadScan_ValueBudget_ExceededThrowsAndIsReported** (boundary, error path): with a budget of 50
units, 30 operations of three numbers throw `PdfFormatException`, `IsValueLimitExceeded` is set, and no more than 50
units are used. This scenario is tested by `PdfContentParser_TryReadScan_ValueBudget_ExceededThrowsAndIsReported`.

**PdfContentParser_TryReadScan_AfterReadOperations_ThrowsInvalidOperationException** (error path): the scan mode after
`ReadOperations`, and `ReadOperations` after the scan mode, throw `InvalidOperationException`. This scenario is tested
by `PdfContentParser_TryReadScan_AfterReadOperations_ThrowsInvalidOperationException`.

**PdfContentParser_TryReadScan_EndOfContent_KeepsReturningFalse** (boundary): after the last operator, and after an
unterminated string that ends parsing, the scan mode returns false every time. This scenario is tested by
`PdfContentParser_TryReadScan_EndOfContent_KeepsReturningFalse`.

**PdfContentIssue_ContextProperties_NullFromParserAndSettableOnCopies**: the issue of a stray parenthesis read by the
parser has no font, font resource name, limit name, or limit value; a copy that sets the limit name `MaxOperations`, the
limit value 5, and the font resource name `F1` carries them and keeps the kind, message, and offset. This scenario is
tested by `PdfContentIssue_ContextProperties_NullFromParserAndSettableOnCopies`.
