using System.Text;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit.Core.Tests.Parsing;

/// <summary>
///     Unit tests for the <see cref="Lexer"/> class.
/// </summary>
/// <remarks>
///     The lexer is a pure function of its input bytes, so every test builds a lexer over literal PDF text and
///     checks the tokens it returns. Expected values come from the examples of ISO 32000-2 §7.3.
/// </remarks>
public class LexerTests
{
    /// <summary>
    ///     Proves that whitespace and comments between tokens are skipped.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_WhitespaceAndComments_AreSkipped()
    {
        // Arrange: tokens separated by every whitespace byte and by comments ending in CR and LF
        var lexer = CreateLexer("\0\t\n\f\r 1 % comment one\r2%comment two\n 3 %end");

        // Act: read every token
        var tokens = ReadAll(lexer);

        // Assert: only the three integers remain
        Assert.Equal([1L, 2L, 3L], tokens.Select(token => token.IntegerValue));
        Assert.All(tokens, token => Assert.Equal(TokenKind.Integer, token.Kind));
    }

    /// <summary>
    ///     Proves that the delimiters produce their own tokens without whitespace around them.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_Delimiters_ReturnsDelimiterTokens()
    {
        // Arrange: every delimiter token run together
        var lexer = CreateLexer("[]<<>>{}");

        // Act: read every token
        var tokens = ReadAll(lexer);

        // Assert: the kinds in order, braces as keywords
        Assert.Equal(
            [TokenKind.ArrayStart, TokenKind.ArrayEnd, TokenKind.DictionaryStart, TokenKind.DictionaryEnd, TokenKind.Keyword, TokenKind.Keyword],
            tokens.Select(token => token.Kind));
        Assert.Equal("{", tokens[4].Text);
        Assert.Equal("}", tokens[5].Text);
    }

    /// <summary>
    ///     Proves that keywords are returned with their text and end at delimiters.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_Keywords_ReturnsKeywordText()
    {
        // Arrange: keywords, one directly followed by a delimiter
        var lexer = CreateLexer("obj endobj true null R[");

        // Act: read every token
        var tokens = ReadAll(lexer);

        // Assert: the keyword texts, then the array start
        Assert.Equal(["obj", "endobj", "true", "null", "R"], tokens.Take(5).Select(token => token.Text));
        Assert.True(tokens[4].IsKeyword("R"));
        Assert.Equal(TokenKind.ArrayStart, tokens[5].Kind);
    }

    /// <summary>
    ///     Proves that a keyword beyond the maximum length is consumed whole but its text is limited, so a huge run of
    ///     regular bytes allocates only a short string.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_KeywordBeyondMaxLength_ConsumesRunWithBoundedText()
    {
        // Arrange: a megabyte-long keyword followed by another keyword, with a limit of 8 characters
        var lexer = new Lexer(Encoding.Latin1.GetBytes($"{new string('k', 1024 * 1024)} next")) { MaxKeywordLength = 8 };

        // Act: read both keywords
        var first = lexer.NextToken();
        var positionAfter = lexer.Position;
        var second = lexer.NextToken();

        // Assert: the text is limited to the maximum plus one, the whole run was consumed, and reading goes on
        Assert.Equal(new string('k', 9), first.Text);
        Assert.Equal(1024 * 1024, positionAfter);
        Assert.Equal("next", second.Text);
    }

    /// <summary>
    ///     Proves that without a limit the full keyword text is returned.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_DefaultMaxKeywordLength_ReturnsFullText()
    {
        // Arrange: a keyword of 100,000 characters and a lexer with the default limit
        var text = new string('k', 100_000);
        var lexer = CreateLexer(text);

        // Act: read it
        var token = lexer.NextToken();

        // Assert: the whole text
        Assert.Equal(text, token.Text);
    }

    /// <summary>
    ///     Proves that the end of the data is reported as an end-of-input token, repeatedly.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_EndOfData_ReturnsEndOfInput()
    {
        // Arrange: data with only whitespace and a comment
        var lexer = CreateLexer("  % nothing");

        // Act: read twice past the end
        var first = lexer.NextToken();
        var second = lexer.NextToken();

        // Assert: both are end of input at the end of the data
        Assert.Equal(TokenKind.EndOfInput, first.Kind);
        Assert.Equal(TokenKind.EndOfInput, second.Kind);
        Assert.Equal(lexer.Length, first.Offset);
    }

    /// <summary>
    ///     Proves that integers are read with their sign and leading zeros.
    /// </summary>
    /// <param name="text">The number text.</param>
    /// <param name="expected">The expected value.</param>
    [Theory]
    [InlineData("123", 123L)]
    [InlineData("43445", 43445L)]
    [InlineData("+17", 17L)]
    [InlineData("-98", -98L)]
    [InlineData("0", 0L)]
    [InlineData("0043", 43L)]
    [InlineData("9223372036854775807", long.MaxValue)]
    public void Lexer_NextToken_Integers_ReturnsIntegerValues(string text, long expected)
    {
        // Arrange: a lexer over the number
        var lexer = CreateLexer(text);

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: an integer with the value
        Assert.Equal(TokenKind.Integer, token.Kind);
        Assert.Equal(expected, token.IntegerValue);
    }

    /// <summary>
    ///     Proves that reals are read, including those without an integer or fraction part.
    /// </summary>
    /// <param name="text">The number text.</param>
    /// <param name="expected">The expected value.</param>
    [Theory]
    [InlineData("34.5", 34.5)]
    [InlineData("-3.62", -3.62)]
    [InlineData("+123.6", 123.6)]
    [InlineData("4.", 4.0)]
    [InlineData("-.002", -0.002)]
    [InlineData(".5", 0.5)]
    [InlineData("0.0", 0.0)]
    public void Lexer_NextToken_Reals_ReturnsRealValues(string text, double expected)
    {
        // Arrange: a lexer over the number
        var lexer = CreateLexer(text);

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: a real with the value
        Assert.Equal(TokenKind.Real, token.Kind);
        Assert.Equal(expected, token.RealValue, 12);
    }

    /// <summary>
    ///     Proves that the most negative 64-bit integer, whose magnitude does not fit a positive 64-bit integer,
    ///     is still read as an integer.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_MinimumInt64_ReturnsInteger()
    {
        // Arrange: a lexer over -2^63
        var lexer = CreateLexer("-9223372036854775808");

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: an integer holding long.MinValue
        Assert.Equal(TokenKind.Integer, token.Kind);
        Assert.Equal(long.MinValue, token.IntegerValue);
    }

    /// <summary>
    ///     Proves that integers just outside the signed 64-bit range become reals.
    /// </summary>
    /// <param name="text">The number text.</param>
    /// <param name="expected">The expected value.</param>
    [Theory]
    [InlineData("9223372036854775808", 9.223372036854775808e18)]
    [InlineData("-9223372036854775809", -9.223372036854775809e18)]
    public void Lexer_NextToken_JustBeyondInt64Range_ReturnsReal(string text, double expected)
    {
        // Arrange: a lexer over the number
        var lexer = CreateLexer(text);

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: a real with the value
        Assert.Equal(TokenKind.Real, token.Kind);
        Assert.Equal(expected, token.RealValue);
    }

    /// <summary>
    ///     Proves that malformed numbers are read the way mainstream readers read them.
    /// </summary>
    /// <param name="text">The number text.</param>
    /// <param name="expected">The expected value.</param>
    [Theory]
    [InlineData("--5", -5L)]
    [InlineData("+-3", -3L)]
    [InlineData("-", 0L)]
    [InlineData(".", 0L)]
    [InlineData("+", 0L)]
    public void Lexer_NextToken_MalformedNumbers_ReadsTolerantly(string text, long expected)
    {
        // Arrange: a lexer over the malformed number
        var lexer = CreateLexer(text);

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: an integer with the tolerant value and the whole text consumed
        Assert.Equal(TokenKind.Integer, token.Kind);
        Assert.Equal(expected, token.IntegerValue);
        Assert.Equal(TokenKind.EndOfInput, lexer.NextToken().Kind);
    }

    /// <summary>
    ///     Proves that a number ends at a second decimal point or a non-digit byte.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_NumberFollowedByOtherBytes_EndsNumber()
    {
        // Arrange: a number with two points, and a number run into a keyword
        var lexer = CreateLexer("1.2.3 5abc");

        // Act: read every token
        var tokens = ReadAll(lexer);

        // Assert: 1.2, .3, 5, then the keyword abc
        Assert.Equal(1.2, tokens[0].RealValue, 12);
        Assert.Equal(0.3, tokens[1].RealValue, 12);
        Assert.Equal(5L, tokens[2].IntegerValue);
        Assert.Equal("abc", tokens[3].Text);
    }

    /// <summary>
    ///     Proves that an integer too large for 64 bits is read as a real.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_IntegerBeyond64Bits_ReturnsReal()
    {
        // Arrange: one more than the largest 64-bit integer, negated
        var lexer = CreateLexer("-9223372036854775808000");

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: a real of the right magnitude
        Assert.Equal(TokenKind.Real, token.Kind);
        Assert.Equal(-9.223372036854775808e21, token.RealValue, 1e6);
    }

    /// <summary>
    ///     Proves that a real too large to represent is reported as malformed input.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_RealTooLarge_ThrowsPdfFormatException()
    {
        // Arrange: a 400-digit real number after some whitespace
        var lexer = CreateLexer("  " + new string('9', 400) + ".0");

        // Act: read the token
        var exception = Assert.Throws<PdfFormatException>(() => lexer.NextToken());

        // Assert: the offset of the number is reported
        Assert.Equal(2, exception.Offset);
    }

    /// <summary>
    ///     Proves that names decode their #xx escapes, as in the standard's examples.
    /// </summary>
    /// <param name="text">The name text.</param>
    /// <param name="expected">The expected decoded name.</param>
    [Theory]
    [InlineData("/Name1", "Name1")]
    [InlineData("/A;Name_With-Various***Characters?", "A;Name_With-Various***Characters?")]
    [InlineData("/1.2", "1.2")]
    [InlineData("/Lime#20Green", "Lime Green")]
    [InlineData("/paired#28#29parentheses", "paired()parentheses")]
    [InlineData("/The_Key_of_F#23_Minor", "The_Key_of_F#_Minor")]
    [InlineData("/A#42", "AB")]
    public void Lexer_NextToken_NameWithHexEscapes_DecodesBytes(string text, string expected)
    {
        // Arrange: a lexer over the name
        var lexer = CreateLexer(text);

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: a name with the decoded bytes
        Assert.Equal(TokenKind.Name, token.Kind);
        Assert.Equal(expected, Encoding.Latin1.GetString(token.Bytes!));
    }

    /// <summary>
    ///     Proves that a number sign not followed by two hexadecimal digits is kept literally.
    /// </summary>
    /// <param name="text">The name text.</param>
    /// <param name="expected">The expected decoded name.</param>
    [Theory]
    [InlineData("/A#zz", "A#zz")]
    [InlineData("/A#4", "A#4")]
    [InlineData("/A#", "A#")]
    public void Lexer_NextToken_NameWithInvalidEscape_KeepsNumberSign(string text, string expected)
    {
        // Arrange: a lexer over the name
        var lexer = CreateLexer(text);

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: the number sign is kept
        Assert.Equal(expected, Encoding.Latin1.GetString(token.Bytes!));
    }

    /// <summary>
    ///     Proves that names end at delimiters and that the empty name is valid.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_AdjacentAndEmptyNames_SplitAtDelimiters()
    {
        // Arrange: two names run together, and an empty name before a space
        var lexer = CreateLexer("/Type/Page/ (x)");

        // Act: read every token
        var tokens = ReadAll(lexer);

        // Assert: Type, Page, the empty name, then the string
        Assert.Equal("Type", Encoding.Latin1.GetString(tokens[0].Bytes!));
        Assert.Equal("Page", Encoding.Latin1.GetString(tokens[1].Bytes!));
        Assert.Equal(TokenKind.Name, tokens[2].Kind);
        Assert.Empty(tokens[2].Bytes!);
        Assert.Equal(TokenKind.LiteralString, tokens[3].Kind);
    }

    /// <summary>
    ///     Proves that balanced parentheses in a literal string need no escape.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_LiteralStringWithBalancedParentheses_KeepsParentheses()
    {
        // Arrange: the standard's example of nested parentheses
        var lexer = CreateLexer("(Strings may contain balanced parentheses ( ) and special characters (*!&}^% and so on).)");

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: the text inside the outer parentheses
        Assert.Equal(TokenKind.LiteralString, token.Kind);
        Assert.Equal(
            "Strings may contain balanced parentheses ( ) and special characters (*!&}^% and so on).",
            Encoding.Latin1.GetString(token.Bytes!));
    }

    /// <summary>
    ///     Proves that the simple escape sequences are decoded and an unknown escape keeps its character.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_LiteralStringEscapes_DecodesEscapes()
    {
        // Arrange: every simple escape and one unknown escape
        var lexer = CreateLexer(@"(\n\r\t\b\f\(\)\\\q)");

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: the control bytes, the parentheses, the backslash, and q
        Assert.Equal("\n\r\t\b\f()\\q"u8.ToArray(), token.Bytes);
    }

    /// <summary>
    ///     Proves that octal escapes of one to three digits are decoded, keeping the low byte of large values.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_LiteralStringOctalEscapes_DecodesBytes()
    {
        // Arrange: three-digit, short, four-digit-looking, and overflowing octal escapes
        var lexer = CreateLexer(@"(\053\5x\0053\777)");

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: '+', 5 then 'x', 5 then '3', and 0xFF
        Assert.Equal(new byte[] { 0x2B, 0x05, (byte)'x', 0x05, (byte)'3', 0xFF }, token.Bytes);
    }

    /// <summary>
    ///     Proves that a backslash before an end of line continues the string without adding bytes.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_LiteralStringLineContinuation_JoinsLines()
    {
        // Arrange: continuations with LF, CR LF, and CR
        var lexer = CreateLexer("(These \\\ntwo \\\r\nthree \\\rlines)");

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: the lines are joined
        Assert.Equal("These two three lines", Encoding.Latin1.GetString(token.Bytes!));
    }

    /// <summary>
    ///     Proves that an unescaped end of line in a literal string becomes a single line feed.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_LiteralStringEndOfLine_NormalizesToLineFeed()
    {
        // Arrange: lines ended by CR LF, CR, and LF
        var lexer = CreateLexer("(a\r\nb\rc\nd)");

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: every end of line is LF
        Assert.Equal("a\nb\nc\nd", Encoding.Latin1.GetString(token.Bytes!));
    }

    /// <summary>
    ///     Proves that an unterminated literal string is reported with its offset.
    /// </summary>
    /// <param name="text">The unterminated string text.</param>
    [Theory]
    [InlineData(" (abc")]
    [InlineData(" (a(b)c")]
    [InlineData(" (abc\\")]
    public void Lexer_NextToken_UnterminatedLiteralString_ThrowsPdfFormatException(string text)
    {
        // Arrange: a lexer over the unterminated string
        var lexer = CreateLexer(text);

        // Act: read the token
        var exception = Assert.Throws<PdfFormatException>(() => lexer.NextToken());

        // Assert: the offset of the opening parenthesis is reported
        Assert.Equal(1, exception.Offset);
    }

    /// <summary>
    ///     Proves that hexadecimal strings ignore whitespace and accept both letter cases.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_HexStringWithWhitespace_DecodesBytes()
    {
        // Arrange: text in hexadecimal with whitespace inserted, and a mixed-case byte
        var lexer = CreateLexer("<4E6F762069 73206120\n636F6C64206D6F6E74682E>< aB >");

        // Act: read every token
        var tokens = ReadAll(lexer);

        // Assert: the decoded text and the mixed-case byte
        Assert.Equal(TokenKind.HexString, tokens[0].Kind);
        Assert.Equal("Nov is a cold month.", Encoding.Latin1.GetString(tokens[0].Bytes!));
        Assert.Equal(new byte[] { 0xAB }, tokens[1].Bytes);
    }

    /// <summary>
    ///     Proves that an odd final hexadecimal digit is completed with zero.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_HexStringOddDigits_AppendsZero()
    {
        // Arrange: the standard's example <901FA>
        var lexer = CreateLexer("<901FA>");

        // Act: read the token
        var token = lexer.NextToken();

        // Assert: 90 1F A0
        Assert.Equal(new byte[] { 0x90, 0x1F, 0xA0 }, token.Bytes);
    }

    /// <summary>
    ///     Proves that a character that is not a hexadecimal digit is reported with its offset.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_HexStringInvalidCharacter_ThrowsPdfFormatException()
    {
        // Arrange: a hex string with a G
        var lexer = CreateLexer("<41G2>");

        // Act: read the token
        var exception = Assert.Throws<PdfFormatException>(() => lexer.NextToken());

        // Assert: the offset of the G
        Assert.Equal(3, exception.Offset);
    }

    /// <summary>
    ///     Proves that an unterminated hexadecimal string is reported with its offset.
    /// </summary>
    [Fact]
    public void Lexer_NextToken_UnterminatedHexString_ThrowsPdfFormatException()
    {
        // Arrange: a hex string without the closing bracket
        var lexer = CreateLexer("  <4142");

        // Act: read the token
        var exception = Assert.Throws<PdfFormatException>(() => lexer.NextToken());

        // Assert: the offset of the opening bracket
        Assert.Equal(2, exception.Offset);
    }

    /// <summary>
    ///     Proves that a closing delimiter without its opening counterpart is reported with its offset.
    /// </summary>
    /// <param name="text">The stray delimiter.</param>
    [Theory]
    [InlineData(" )")]
    [InlineData(" >")]
    public void Lexer_NextToken_StrayClosingDelimiter_ThrowsPdfFormatException(string text)
    {
        // Arrange: a lexer over the stray delimiter
        var lexer = CreateLexer(text);

        // Act: read the token
        var exception = Assert.Throws<PdfFormatException>(() => lexer.NextToken());

        // Assert: the offset of the delimiter, named in the message
        Assert.Equal(1, exception.Offset);
        Assert.Contains(text.Trim(), exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that peeking returns the next token without consuming it.
    /// </summary>
    [Fact]
    public void Lexer_PeekToken_NextToken_DoesNotAdvance()
    {
        // Arrange: two tokens
        var lexer = CreateLexer("12 obj");

        // Act: peek, then read
        var peeked = lexer.PeekToken();
        var read = lexer.NextToken();

        // Assert: the same token, and the lexer moved on only once
        Assert.Equal(12L, peeked.IntegerValue);
        Assert.Equal(peeked.Offset, read.Offset);
        Assert.True(lexer.NextToken().IsKeyword("obj"));
    }

    /// <summary>
    ///     Proves that the position can be set back to re-read a token and that out-of-range positions are rejected.
    /// </summary>
    [Fact]
    public void Lexer_Position_SetAndOutOfRange_RereadsOrThrows()
    {
        // Arrange: a lexer that has read one token
        var lexer = CreateLexer("abc def");
        lexer.NextToken();

        // Act: rewind to the start
        lexer.Position = 0;

        // Assert: the first token is read again; invalid positions are programming errors
        Assert.Equal("abc", lexer.NextToken().Text);
        Assert.Throws<ArgumentOutOfRangeException>(() => lexer.Position = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => lexer.Position = lexer.Length + 1);
    }

    /// <summary>
    ///     Proves that the keyword search skips matches that are part of a larger token or a name.
    /// </summary>
    [Fact]
    public void Lexer_IndexOfKeyword_KeywordInsideLargerToken_SkipsMatch()
    {
        // Arrange: obj as the tail of endobj, inside objects, as a name, and finally on its own
        var data = "endobj objects /obj 1 0 obj"u8;

        // Act: search from the start, and without the leading boundary
        var standalone = Lexer.IndexOfKeyword(data, "obj"u8, 0);
        var anyPrefix = Lexer.IndexOfKeyword(data, "obj"u8, 0, requireLeadingBoundary: false);

        // Assert: the standalone keyword, or the endobj tail when a prefix is allowed
        Assert.Equal(24, standalone);
        Assert.Equal(3, anyPrefix);
    }

    /// <summary>
    ///     Proves that the reverse keyword search finds the last standalone match.
    /// </summary>
    [Fact]
    public void Lexer_LastIndexOfKeyword_MultipleMatches_ReturnsLastStandalone()
    {
        // Arrange: two real keywords followed by a decoy name with the same text
        var data = "startxref 1 startxref 2 /startxref"u8;

        // Act: search backward
        var index = Lexer.LastIndexOfKeyword(data, "startxref"u8);

        // Assert: the second real keyword; no match at all in other data
        Assert.Equal(12, index);
        Assert.Equal(-1, Lexer.LastIndexOfKeyword("nothing here"u8, "startxref"u8));
    }

    /// <summary>
    ///     Creates a lexer over ISO 8859-1 text.
    /// </summary>
    /// <param name="text">The PDF text.</param>
    /// <returns>The lexer.</returns>
    private static Lexer CreateLexer(string text) => new(Encoding.Latin1.GetBytes(text));

    /// <summary>
    ///     Reads every token up to the end of the input.
    /// </summary>
    /// <param name="lexer">The lexer.</param>
    /// <returns>The tokens, without the end-of-input token.</returns>
    private static List<Token> ReadAll(Lexer lexer)
    {
        var tokens = new List<Token>();
        for (var token = lexer.NextToken(); token.Kind != TokenKind.EndOfInput; token = lexer.NextToken())
        {
            tokens.Add(token);
        }

        return tokens;
    }
}
