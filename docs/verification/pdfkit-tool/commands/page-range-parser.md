### PageRangeParser

#### Verification Approach

`PageRangeParser` is verified with unit tests defined in `PageRangeParserTests.cs`. The parser is a
pure function of its arguments and uses only .NET BCL types, so no mocking or test doubles are
required. Tests call the methods directly with controlled range lists and page counts and assert on the
returned indexes or text, or on the thrown exception type and message.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Single pages, ranges, open ranges, and comma lists parse into zero-based indexes in the order given,
  with duplicates kept.
- Empty, malformed, page 0, backwards, and out-of-range lists cause `ArgumentException` with a message
  that names the problem; a null list causes `ArgumentNullException`.
- Rotation lists parse into page indexes with their angles; a missing angle, a malformed entry, an
  angle other than 90, 180, or 270, and an out-of-range page are rejected.
- `Format` sorts, removes duplicates, and collapses consecutive pages into one-based ranges.
- `LooksLikeRange` accepts only non-empty text of digits, commas, and hyphens.

#### Test Scenarios

**PageRangeParser_Parse_PagesRangesAndOpenRange_ReturnsZeroBasedIndexes**: The list `5, 1-2,4-` is
parsed for a six-page document; the result is `[4, 0, 1, 3, 4, 5]`, so the order given is kept and the
open range runs to the last page. This scenario is tested by
`PageRangeParser_Parse_PagesRangesAndOpenRange_ReturnsZeroBasedIndexes`.

**PageRangeParser_Parse_RepeatedPage_KeepsDuplicates**: The list `2,2` is parsed for a three-page
document; the result is `[1, 1]`. This scenario is tested by
`PageRangeParser_Parse_RepeatedPage_KeepsDuplicates`.

**PageRangeParser_Parse_InvalidList_ThrowsArgumentException**: Lists that are empty or blank, contain
an empty item, a non-numeric item, a leading hyphen, or two hyphens, name page 0, run backwards, or
name a page past the last page of a three-page document are parsed; an `ArgumentException` whose
message names the problem (for example "must not be empty", "Invalid page range", "numbered from 1",
"runs backwards", or "out of range") is thrown for each. This scenario is tested by
`PageRangeParser_Parse_InvalidList_ThrowsArgumentException`.

**PageRangeParser_Parse_NullList_ThrowsArgumentNullException**: `null` is passed as the list; an
`ArgumentNullException` is thrown. This scenario is tested by
`PageRangeParser_Parse_NullList_ThrowsArgumentNullException`.

**PageRangeParser_ParseRotations_AnglesAndRanges_ReturnsEntries**: The list `90:2-3,180:5` is parsed
for a five-page document; the result is one entry per page with its angle: `[(1, 90), (2, 90),
(4, 180)]`. This scenario is tested by
`PageRangeParser_ParseRotations_AnglesAndRanges_ReturnsEntries`.

**PageRangeParser_ParseRotations_InvalidList_ThrowsArgumentException**: Rotation lists that are empty,
lack an angle, have a non-numeric angle, use the angle 45, or name page 9 of a five-page document are
parsed; an `ArgumentException` whose message names the problem is thrown for each. This scenario is
tested by `PageRangeParser_ParseRotations_InvalidList_ThrowsArgumentException`.

**PageRangeParser_Format_ConsecutivePages_CollapsesRuns**: The indexes `[4, 0, 1, 2, 2, 6]` are
formatted; the result is `1-3,5,7`, so the pages are sorted, duplicates are removed, runs are collapsed,
and the pages are one-based. This scenario is tested by
`PageRangeParser_Format_ConsecutivePages_CollapsesRuns`.

**PageRangeParser_Format_NoPages_ReturnsEmpty**: No indexes are formatted; the result is an empty
string. This scenario is tested by `PageRangeParser_Format_NoPages_ReturnsEmpty`.

**PageRangeParser_LooksLikeRange_Text_ReportsCharacterSet**: The texts `1-3,5` and `7` are accepted,
and the empty text, a file name with a backslash, and a text with a space are rejected. This scenario
is tested by `PageRangeParser_LooksLikeRange_Text_ReportsCharacterSet`.
