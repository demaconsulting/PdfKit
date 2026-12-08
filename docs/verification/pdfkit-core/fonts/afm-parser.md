### AfmParser

#### Verification Approach

The `AfmParser` unit is verified with unit tests in `Fonts/AfmParserTests.cs`. The inputs are small hand-written AFM
files, independent of the embedded font data, so every reported value can be checked against the text it came from.
The unit has no dependencies beyond the exception types, so no mocking is used.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every global value is read; absent heights are null and other absent values take their defaults.
- Character codes (decimal, hexadecimal, and unencoded), widths, and names are read in file order.
- Horizontal kerning pairs are read and other pair kinds skipped.
- CR LF and LF line endings give the same result.
- Every structural or value defect is reported as `PdfFormatException` naming a line.

#### Test Scenarios

**AfmParser_Parse_GlobalValues_ReadsEveryValue**: the sample file's font name, bounding box, italic angle −12.5, fixed
pitch, underline values, and four heights are read. This scenario is tested by
`AfmParser_Parse_GlobalValues_ReadsEveryValue`.

**AfmParser_Parse_CharacterMetrics_ReadsCodeWidthAndName**: four characters are read: `C 32`, `C 65`, `CH <56>` with
`W0X 667.5`, and the unencoded `C -1` euro. This scenario is tested by
`AfmParser_Parse_CharacterMetrics_ReadsCodeWidthAndName`.

**AfmParser_Parse_KernPairs_ReadsHorizontalPairs**: the two `KPX` pairs are read and the `KPY` pair skipped. This
scenario is tested by `AfmParser_Parse_KernPairs_ReadsHorizontalPairs`.

**AfmParser_Parse_MissingOptionalValues_LeavesDefaults** (boundary): a minimal file, shaped like the Symbol metrics,
gives null heights, default values, no kerning, and one character. This scenario is tested by
`AfmParser_Parse_MissingOptionalValues_LeavesDefaults`.

**AfmParser_Parse_CrLfLineEndings_ParsesSameValues**: the sample file with CR LF and with LF line endings parses to the
same name, characters, and pairs. This scenario is tested by `AfmParser_Parse_CrLfLineEndings_ParsesSameValues`.

**AfmParser_Parse_MalformedMetrics_ThrowsPdfFormatException** (error path): seventeen damaged variants (no start line,
truncated before the end or inside the character section, empty or missing font name, three-number or missing bounding
box, non-numeric height, invalid fixed pitch flag, character without name, code 300, non-numeric width, short `KPX`
line, and a `CH` code without brackets, with doubled brackets, without its closing bracket, or empty) are each reported
naming a line. This scenario is tested by
`AfmParser_Parse_MalformedMetrics_ThrowsPdfFormatException`.

**AfmParser_Parse_NoCharacterMetrics_ThrowsPdfFormatException** (error path): a file without a character section is
rejected. This scenario is tested by `AfmParser_Parse_NoCharacterMetrics_ThrowsPdfFormatException`.

**AfmParser_Parse_NullText_ThrowsArgumentNullException** (error path): a null text is rejected. This scenario is
tested by `AfmParser_Parse_NullText_ThrowsArgumentNullException`.
