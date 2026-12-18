### PdfPageLabels

#### Verification Approach

The `PdfPageLabels` unit is verified with unit tests in `Document/PdfPageLabelsTests.cs` (the document and page members
also in `Document/PdfDocumentTests.cs` and `Document/PdfPageTests.cs`) and, for writing, in
`Document/PdfPageLabelsWriterTests.cs`, which sets labels through the document and checks them with the reader and the
raw number tree. Each reading test opens a hand-written document from the
`PageLabelTestFile` helper, whose catalog entries (the `/PageLabels` number tree) and pages are written in PDF syntax by
the independent `PdfTestFileBuilder`, so the entry that produces each expected label is visible in the test and no
PdfKit writer is involved in the structure under test. Expected labels are hand-evaluated: the Roman numerals (IV, IX,
XLIX, MCMXCIV, MMMCMXCIX, and MMMM for 4000) and the letter sequences (Z, AA, ZZ, AAA) are independent constants, and a
prefix written as a UTF-16 hexadecimal string checks the text decoding. Damaged and hostile structures are produced
directly: a tree whose kids list the root again, a negative key, a range that is a number, an unknown style, a first
number of zero and of text, a prefix that is a number, a first number of `2147483647`, a prefix of 2,000 characters, and
a tree of 100,001 ranges (checked against the internal constant, which the tests of this repository may read). The
bound of 1,048,576 tree entries is the bound of `NumberTreeReader.ReadAll`, which its own tests prove with small
budgets.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Pages are labeled from the range they are in: a flat tree and a tree with kids in any order give the ranges sorted by
  start page, with the stored styles, prefixes, and first numbers.
- Every style writes its numbers correctly, including the subtractive Roman notation, `M` repeated from 4000, and
  letters that repeat after Z; a number too large for a Roman or letter style is written in decimal digits with an
  issue.
- A range without a style labels its pages with its prefix, and the first of several pages with a label is found.
- A page before the first range, and every page of a document without labels, has its decimal page number; a lookup in
  a document without labels finds only canonical page numbers within the page count.
- The reverse lookup uses ordinal comparison, reports a missing label with the index -1, follows a change of the page
  count,
  and refuses a null label.
- Damaged entries are skipped or read as absent with one issue each; the number of ranges and the prefix length are
  bounded and reported; nothing throws for malformed data.
- Ranges written through the document read back equal (every style, prefix, and first number), with the style, prefix,
  and first number written only when needed, a balanced tree beyond 32 ranges, replacement of existing labels in full
  and incremental saves with reuse of the objects, removal, and refusal of invalid ranges without a change.

#### Test Scenarios

**PdfPageLabels_Ranges_RomanDecimalAndPrefixed_PagesLabeledFromRangeStart**: ten pages in three ranges (lowercase Roman
from the start, decimal from page 4, decimal with the prefix `A-` and the first number 5 from page 8) are labeled
`i ii iii 1 2 3 4 A-5 A-6 A-7`; the list holds the three ranges with their stored values; nothing is reported. This
scenario is tested by `PdfPageLabels_Ranges_RomanDecimalAndPrefixed_PagesLabeledFromRangeStart`.

**PdfPageLabels_Ranges_KidsOutOfOrderAndCycle_SortedAndTerminates**: a root whose kids hold the later range first and
list the root again gives the two ranges sorted by start page, the labels `A1 A2 B1 B2`, and no issues. This scenario is
tested by `PdfPageLabels_Ranges_KidsOutOfOrderAndCycle_SortedAndTerminates`.

**PdfPageLabels_GetLabel_Styles_NumbersWrittenInStyle** (boundary): fourteen cases, each a one-page document whose range
has a style and a first number, give the hand-evaluated numeral (for example `R` with 1994 gives `MCMXCIV`, `R` with
4000 gives `MMMM`, `A` with 27 gives `AA`, and `a` with 28 gives `bb`). This scenario is tested by
`PdfPageLabels_GetLabel_Styles_NumbersWrittenInStyle`.

**PdfPageLabels_GetLabel_PrefixOnlyRange_LabelsRepeat**: two pages of a range without a style are both labeled with its
prefix and the lookup of that label gives the first, and a prefix written as UTF-16 text is decoded. This scenario is
tested by `PdfPageLabels_GetLabel_PrefixOnlyRange_LabelsRepeat`.

**PdfPageLabels_TryGetPageIndex_Labels_FoundOrdinalAndFollowsPageCount**: `ii` is found at index 1, the repeated `1` at
its first page, `II` and a label no page has are not found with the index -1, and after a page is added the label `2` of
the new range is found; a null label is refused by the document and by the snapshot. This scenario is tested by
`PdfPageLabels_TryGetPageIndex_Labels_FoundOrdinalAndFollowsPageCount`.

**PdfPageLabels_Default_NoLabels_DecimalPageNumbers** (boundary): a document without a tree and one whose `/PageLabels`
is a number have page labels that are not null and not present (`IsPresent` is false, no ranges, no issues); the pages
are labeled `1 2 3`; `3` is found at index 2; `03`, `0`, `4`, `-1`, and `x` are
not. This scenario is tested by `PdfPageLabels_Default_NoLabels_DecimalPageNumbers`.

**PdfPageLabels_GetLabel_FirstRangeNotAtZero_EarlierPagesDecimalWithIssue** (boundary): a single range that starts at
the third page leaves the first two pages with the labels `1` and `2`, labels the others `i` and `ii`, and reports one
defect that says the first range does not start at page 1. This scenario is tested by
`PdfPageLabels_GetLabel_FirstRangeNotAtZero_EarlierPagesDecimalWithIssue`.

**PdfPageLabels_Issues_DamagedEntries_SkippedOrAbsentAndReported** (error path): a negative key and a range that is a
number are skipped; an unknown style reads as none, a first number of zero or of text as 1, and a prefix that is a
number as absent; each is one `MetadataDefect` warning and the other labels are unaffected. This scenario is tested by
`PdfPageLabels_Issues_DamagedEntries_SkippedOrAbsentAndReported`.

**PdfPageLabels_GetLabel_HugeFirstNumber_DecimalDigitsWithIssue** (boundary): Roman and letter ranges with the first
number 2147483647 are labeled with the decimal digits and each reports one defect. This scenario is tested by
`PdfPageLabels_GetLabel_HugeFirstNumber_DecimalDigitsWithIssue`.

**PdfPageLabels_Bounds_LongPrefix_CutWithIssue**, **PdfPageLabels_Bounds_TooManyRanges_TruncatedWithLimitIssue**
(boundary): a prefix of 2,000 characters is cut to 1,024 with one defect; 100,001 ranges give 100,000 (the lowest start
pages), the truncated flag, and one `LimitReached` issue named `PageLabelRanges`. These scenarios are tested by the
tests of the same names.

**PdfPageLabels_Ranges_TreeDeeperThanLimit_ReportsDepthLimitNotEntryLimit** (boundary): a number tree whose range lies
33 levels below the root gives one `LimitReached` issue named `PageLabelTreeDepth` with the value 32 (not
`PageLabelEntries` and not the value 1,048,576), the truncated flag, and no ranges. This scenario is tested by
`PdfPageLabels_Ranges_TreeDeeperThanLimit_ReportsDepthLimitNotEntryLimit`.

**PdfPageLabels_GetLabel_OutOfRangeCachedAndDisposed_ThrowsAndCaches** (error path) and
**PdfPage_Label_DocumentLabels_FromDocumentOrDecimal**: an
index of -1 or of the page count is refused by the document and by the snapshot, also for a document without labels; the
snapshot is the same instance on every access; the members throw `ObjectDisposedException` after disposal. A page gives
the labels of its document, the decimal page number without a document and without labels, and again the decimal number
after it has been removed. These scenarios are tested by the tests of the same names.

**PdfPageLabelsWriter_SetPageLabels_AllStyles_RoundTripAsEqualRanges**: twelve pages get one range of each style (with
prefixes and first numbers); the ranges read back equal in the same document and after saving and reopening, with no
issues; the labels are `i ii 1 2 3 App-III App-IV A B xb xc Back`; and `App-IV` is found at index 6. This scenario is
tested by `PdfPageLabelsWriter_SetPageLabels_AllStyles_RoundTripAsEqualRanges`.

**PdfPageLabelsWriter_SetPageLabels_RangeDictionaries_HaveOnlyNeededEntries**: in the raw tree the keys are the start
pages; a range with an empty prefix has only `/S` and reads back without a prefix; one with a prefix and the first
number 7 has `/S`, `/P`, and `/St`; a range without a style has no `/S`; and the Roman and letter style names are `R`,
`r`, and `A`. This scenario is tested by `PdfPageLabelsWriter_SetPageLabels_RangeDictionaries_HaveOnlyNeededEntries`.

**PdfPageLabelsWriter_SetPageLabels_ManyRanges_BalancedTreeReadBack** (boundary): 100 ranges are written as a root of
`/Kids` without `/Limits` and read back equal. This scenario is tested by
`PdfPageLabelsWriter_SetPageLabels_ManyRanges_BalancedTreeReadBack`.

**PdfPageLabelsWriter_SetPageLabels_ExistingLabels_ReplacedReusedAndRemoved**: a hand-written file with labels gets new
ones; a full save and an incremental update both give the labels `A B C N1 N2 N3`; setting labels again adds no object
(the next object number moves only by the probe), the document labels the fifth page `e`; removing the labels (twice)
gives the decimal label `5`, no snapshot, and no catalog entry. This scenario is tested by
`PdfPageLabelsWriter_SetPageLabels_ExistingLabels_ReplacedReusedAndRemoved`.

**PdfPageLabelsWriter_SetPageLabels_InvalidRanges_ThrowAndChangeNothing** (error path): a null list, an empty list, a
null range, a first range at page 1, repeated and descending start pages, a negative start page, a first number of 0 and
of 2,000,000 for a Roman style, an undefined style, and a prefix of 1,025 characters are refused with the documented
exceptions, the document has no labels afterwards, and a disposed document throws `ObjectDisposedException`. This
scenario is tested by `PdfPageLabelsWriter_SetPageLabels_InvalidRanges_ThrowAndChangeNothing`.
