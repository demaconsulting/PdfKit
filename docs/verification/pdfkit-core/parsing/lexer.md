### Lexer

#### Verification Approach

The `Lexer` unit is verified with unit tests in `Parsing/LexerTests.cs`. The lexer is a pure function of its input
bytes and depends only on the exception types, so no mocking is used. Each test builds a lexer over literal PDF text
and checks the tokens, values, and offsets returned. Expected values for names, strings, and numbers are taken from
the examples of ISO 32000-2 §7.3.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Whitespace and comments are skipped, and every delimiter and keyword is recognized.
- Integers, reals, and the malformed number forms read with their documented values; every integer of the signed
  64-bit range, including `long.MinValue`, stays an integer.
- Names decode `#xx` escapes and keep invalid ones.
- Literal strings handle nesting, escapes, octal escapes, continuations, and end-of-line normalization.
- Hexadecimal strings ignore whitespace and complete an odd digit.
- Each invalid token is reported as `PdfFormatException` with the right offset.
- Lookahead does not consume, and the keyword searches skip matches inside larger tokens.

#### Test Scenarios

**Lexer_NextToken_WhitespaceAndComments_AreSkipped**: every whitespace byte and comments ending in CR and LF leave
only the three integers. This scenario is tested by `Lexer_NextToken_WhitespaceAndComments_AreSkipped`.

**Lexer_NextToken_Delimiters_ReturnsDelimiterTokens**: `[]<<>>{}` run together yields six delimiter tokens. This
scenario is tested by `Lexer_NextToken_Delimiters_ReturnsDelimiterTokens`.

**Lexer_NextToken_Keywords_ReturnsKeywordText**: keywords keep their text and end at a delimiter. This scenario is
tested by `Lexer_NextToken_Keywords_ReturnsKeywordText`.

**Lexer_NextToken_KeywordBeyondMaxLength_ConsumesRunWithBoundedText** (boundary): with a maximum keyword length of 8, a
one-megabyte keyword is consumed whole, its text is nine characters, and the next keyword reads normally. This scenario
is tested by `Lexer_NextToken_KeywordBeyondMaxLength_ConsumesRunWithBoundedText`.

**Lexer_NextToken_DefaultMaxKeywordLength_ReturnsFullText**: without a limit a 100,000-character keyword keeps its full
text. This scenario is tested by `Lexer_NextToken_DefaultMaxKeywordLength_ReturnsFullText`.

**Lexer_NextToken_EndOfData_ReturnsEndOfInput** (boundary): reading past the end repeatedly yields end of input.
This scenario is tested by `Lexer_NextToken_EndOfData_ReturnsEndOfInput`.

**Lexer_NextToken_Integers_ReturnsIntegerValues**: the standard's integer examples, leading zeros, and the largest
64-bit value read exactly (seven cases). This scenario is tested by `Lexer_NextToken_Integers_ReturnsIntegerValues`.

**Lexer_NextToken_Reals_ReturnsRealValues**: the standard's real examples, including `4.`, `-.002`, and `.5`, read
correctly (seven cases). This scenario is tested by `Lexer_NextToken_Reals_ReturnsRealValues`.

**Lexer_NextToken_MalformedNumbers_ReadsTolerantly** (error path): `--5` and `+-3` read as negative numbers and lone
signs or points as 0 (five cases). This scenario is tested by `Lexer_NextToken_MalformedNumbers_ReadsTolerantly`.

**Lexer_NextToken_NumberFollowedByOtherBytes_EndsNumber** (boundary): `1.2.3` splits at the second point and `5abc`
splits into a number and a keyword. This scenario is tested by `Lexer_NextToken_NumberFollowedByOtherBytes_EndsNumber`.

**Lexer_NextToken_IntegerBeyond64Bits_ReturnsReal** (boundary): an integer beyond 64 bits reads as a real. This
scenario is tested by `Lexer_NextToken_IntegerBeyond64Bits_ReturnsReal`.

**Lexer_NextToken_MinimumInt64_ReturnsInteger** (boundary): `-9223372036854775808`, whose magnitude does not fit a
positive 64-bit integer, reads as the integer `long.MinValue`. This scenario is tested by
`Lexer_NextToken_MinimumInt64_ReturnsInteger`.

**Lexer_NextToken_JustBeyondInt64Range_ReturnsReal** (boundary): `9223372036854775808` and `-9223372036854775809`, one
beyond each end of the 64-bit range, read as reals (two cases). This scenario is tested by
`Lexer_NextToken_JustBeyondInt64Range_ReturnsReal`.

**Lexer_NextToken_RealTooLarge_ThrowsPdfFormatException** (error path): a 400-digit real is reported at its offset.
This scenario is tested by `Lexer_NextToken_RealTooLarge_ThrowsPdfFormatException`.

**Lexer_NextToken_NameWithHexEscapes_DecodesBytes**: the standard's name examples decode their escapes (seven cases).
This scenario is tested by `Lexer_NextToken_NameWithHexEscapes_DecodesBytes`.

**Lexer_NextToken_NameWithInvalidEscape_KeepsNumberSign** (error path): a number sign without two hexadecimal digits
is kept (three cases). This scenario is tested by `Lexer_NextToken_NameWithInvalidEscape_KeepsNumberSign`.

**Lexer_NextToken_AdjacentAndEmptyNames_SplitAtDelimiters** (boundary): names run together split at the slash, and
the empty name is valid. This scenario is tested by `Lexer_NextToken_AdjacentAndEmptyNames_SplitAtDelimiters`.

**Lexer_NextToken_LiteralStringWithBalancedParentheses_KeepsParentheses**: the standard's example with nested
parentheses reads whole. This scenario is tested by
`Lexer_NextToken_LiteralStringWithBalancedParentheses_KeepsParentheses`.

**Lexer_NextToken_LiteralStringEscapes_DecodesEscapes**: every simple escape decodes, and an unknown escape keeps its
character. This scenario is tested by `Lexer_NextToken_LiteralStringEscapes_DecodesEscapes`.

**Lexer_NextToken_LiteralStringOctalEscapes_DecodesBytes**: one- to three-digit octal escapes decode, and `\777`
keeps its low byte. This scenario is tested by `Lexer_NextToken_LiteralStringOctalEscapes_DecodesBytes`.

**Lexer_NextToken_LiteralStringLineContinuation_JoinsLines**: backslash before LF, CR LF, and CR joins the lines. This
scenario is tested by `Lexer_NextToken_LiteralStringLineContinuation_JoinsLines`.

**Lexer_NextToken_LiteralStringEndOfLine_NormalizesToLineFeed**: unescaped CR LF, CR, and LF all become LF. This
scenario is tested by `Lexer_NextToken_LiteralStringEndOfLine_NormalizesToLineFeed`.

**Lexer_NextToken_UnterminatedLiteralString_ThrowsPdfFormatException** (error path): strings ending early, including
inside a nested group or after a backslash, are reported at the opening parenthesis (three cases). This scenario is
tested by `Lexer_NextToken_UnterminatedLiteralString_ThrowsPdfFormatException`.

**Lexer_NextToken_HexStringWithWhitespace_DecodesBytes**: the standard's example with whitespace inserted, and a
mixed-case byte, decode. This scenario is tested by `Lexer_NextToken_HexStringWithWhitespace_DecodesBytes`.

**Lexer_NextToken_HexStringOddDigits_AppendsZero** (boundary): `<901FA>` decodes to 90 1F A0. This scenario is tested
by `Lexer_NextToken_HexStringOddDigits_AppendsZero`.

**Lexer_NextToken_HexStringInvalidCharacter_ThrowsPdfFormatException** (error path): a `G` is reported at its offset.
This scenario is tested by `Lexer_NextToken_HexStringInvalidCharacter_ThrowsPdfFormatException`.

**Lexer_NextToken_UnterminatedHexString_ThrowsPdfFormatException** (error path): a hexadecimal string without `>` is
reported at its opening bracket. This scenario is tested by
`Lexer_NextToken_UnterminatedHexString_ThrowsPdfFormatException`.

**Lexer_NextToken_StrayClosingDelimiter_ThrowsPdfFormatException** (error path): a stray `)` or `>` is reported at its
offset (two cases). This scenario is tested by `Lexer_NextToken_StrayClosingDelimiter_ThrowsPdfFormatException`.

**Lexer_PeekToken_NextToken_DoesNotAdvance**: a peeked token is read again by the next call. This scenario is tested
by `Lexer_PeekToken_NextToken_DoesNotAdvance`.

**Lexer_Position_SetAndOutOfRange_RereadsOrThrows** (boundary): rewinding rereads a token; positions outside the data
are rejected. This scenario is tested by `Lexer_Position_SetAndOutOfRange_RereadsOrThrows`.

**Lexer_IndexOfKeyword_KeywordInsideLargerToken_SkipsMatch**: `obj` inside `endobj`, `objects`, and `/obj` is skipped,
and the `endobj` tail is found when no leading boundary is required. This scenario is tested by
`Lexer_IndexOfKeyword_KeywordInsideLargerToken_SkipsMatch`.

**Lexer_LastIndexOfKeyword_MultipleMatches_ReturnsLastStandalone**: the last real `startxref` is found before a decoy
name `/startxref`. This scenario is tested by `Lexer_LastIndexOfKeyword_MultipleMatches_ReturnsLastStandalone`.
