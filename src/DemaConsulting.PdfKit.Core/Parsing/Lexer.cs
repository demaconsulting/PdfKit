using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Parsing;

/// <summary>
///     Splits PDF bytes into lexical tokens: numbers, strings, names, delimiters, and keywords.
/// </summary>
/// <remarks>
///     <para>
///         The lexer implements the lexical conventions of ISO 32000-2 §7.2 and the object syntax of §7.3 at the
///         token level. Byte classes follow the standard exactly: the whitespace bytes are NUL, HT, LF, FF, CR, and
///         space; the delimiters are <c>( ) &lt; &gt; [ ] { } / %</c>; every other byte is regular. Comments run
///         from <c>%</c> to the end of the line and are skipped like whitespace.
///     </para>
///     <para>
///         Common defects are tolerated the way mainstream readers tolerate them: repeated signs (<c>--5</c> reads
///         as -5), numbers with a missing integer or fraction part (<c>.5</c>, <c>5.</c>), a number without digits
///         (read as 0), integers too large for 64 bits (read as reals), an invalid <c>#</c> escape in a name (kept
///         literally), an unknown escape in a literal string (the backslash is dropped), and an odd number of hex
///         digits (a final 0 is assumed). Defects that leave no sensible reading — an unterminated string, a
///         non-hexadecimal character in a hex string, or a stray <c>)</c> or <c>&gt;</c> — are reported as
///         <see cref="PdfFormatException"/> with the offset of the token.
///     </para>
///     <para>
///         Every token is read in a single forward pass with no recursion, so the work is linear in the input
///         size. The lexer holds a position and is therefore not thread-safe; create one per thread. It never
///         modifies the data it reads.
///     </para>
/// </remarks>
internal sealed class Lexer
{
    /// <summary>
    ///     The data being tokenized.
    /// </summary>
    private readonly ReadOnlyMemory<byte> _data;

    /// <summary>
    ///     The current position, see <see cref="Position"/>.
    /// </summary>
    private int _position;

    /// <summary>
    ///     Initializes a new instance of the <see cref="Lexer"/> class.
    /// </summary>
    /// <param name="data">The bytes to tokenize: a whole PDF file or the decoded data of an object stream.</param>
    /// <param name="position">The zero-based position to start at; must be between 0 and the data length.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="position"/> is out of range.</exception>
    public Lexer(ReadOnlyMemory<byte> data, int position = 0)
    {
        _data = data;
        Position = position;
    }

    /// <summary>
    ///     Gets the data being tokenized.
    /// </summary>
    /// <remarks>
    ///     Exposed so that the object parser can slice stream data out of the same memory without copying.
    /// </remarks>
    public ReadOnlyMemory<byte> Data => _data;

    /// <summary>
    ///     Gets the number of characters a keyword token's text is limited to (plus one, which tells a caller that
    ///     the keyword was longer); <see cref="int.MaxValue"/> less one (in effect no limit) by default.
    /// </summary>
    /// <remarks>
    ///     The lexer always consumes the whole run of regular bytes, so the position after the token is the same
    ///     with or without a limit. A caller that rejects keywords beyond a length of its own (the content parser
    ///     rejects operators over 64 bytes) sets the limit so that a multi-megabyte run of junk bytes does not
    ///     allocate a multi-megabyte string. The true length is the difference between the lexer position after the
    ///     token and the token offset.
    /// </remarks>
    public int MaxKeywordLength { get; init; } = int.MaxValue - 1;

    /// <summary>
    ///     Gets the number of bytes in the data.
    /// </summary>
    public int Length => _data.Length;

    /// <summary>
    ///     Gets or sets the zero-based position of the next byte to read.
    /// </summary>
    /// <remarks>
    ///     Callers save and restore the position to look ahead (for example to tell <c>1 0 R</c> from two
    ///     numbers) and set it to start reading at a cross-reference offset. Offsets taken from the file must be
    ///     validated by the caller first, so that a bad offset is reported as malformed input.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a value outside 0 to <see cref="Length"/>.</exception>
    public int Position
    {
        get => _position;
        set
        {
            // A position outside the data is a programming error, never a property of the input
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, _data.Length);
            _position = value;
        }
    }

    /// <summary>
    ///     Determines whether a byte is PDF whitespace (ISO 32000-2 Table 1).
    /// </summary>
    /// <param name="value">The byte.</param>
    /// <returns><see langword="true"/> for NUL, HT, LF, FF, CR, and space.</returns>
    public static bool IsWhitespace(byte value) => value is 0x00 or 0x09 or 0x0A or 0x0C or 0x0D or 0x20;

    /// <summary>
    ///     Determines whether a byte is a PDF delimiter (ISO 32000-2 Table 2).
    /// </summary>
    /// <param name="value">The byte.</param>
    /// <returns><see langword="true"/> for <c>( ) &lt; &gt; [ ] { } / %</c>.</returns>
    public static bool IsDelimiter(byte value) =>
        value is (byte)'(' or (byte)')' or (byte)'<' or (byte)'>' or (byte)'[' or (byte)']'
            or (byte)'{' or (byte)'}' or (byte)'/' or (byte)'%';

    /// <summary>
    ///     Determines whether a byte is a regular character: neither whitespace nor a delimiter.
    /// </summary>
    /// <param name="value">The byte.</param>
    /// <returns><see langword="true"/> when the byte can be part of a number, name, or keyword.</returns>
    public static bool IsRegular(byte value) => !IsWhitespace(value) && !IsDelimiter(value);

    /// <summary>
    ///     Finds the first occurrence of a keyword that stands as a token of its own.
    /// </summary>
    /// <remarks>
    ///     Raw searching is used where tokenizing is not possible: to find <c>startxref</c>, <c>%%EOF</c>, and
    ///     <c>endstream</c> across binary data. A match must not be followed by a regular byte (so <c>objects</c>
    ///     does not match <c>obj</c>) and, when <paramref name="requireLeadingBoundary"/> is set, must not be
    ///     preceded by a regular byte or by <c>/</c> (so <c>endobj</c> and the name <c>/obj</c> do not match
    ///     <c>obj</c>). The search is linear and allocation-free.
    /// </remarks>
    /// <param name="data">The data to search.</param>
    /// <param name="keyword">The keyword bytes; must not be empty.</param>
    /// <param name="start">The position to start searching at; must be between 0 and the data length.</param>
    /// <param name="requireLeadingBoundary">
    ///     <see langword="true"/> to require a token boundary before the match; <see langword="false"/> where
    ///     arbitrary bytes may precede the keyword, such as <c>endstream</c> directly after stream data.
    /// </param>
    /// <returns>The offset of the match, or -1 when there is none.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="start"/> is out of range.</exception>
    public static int IndexOfKeyword(
        ReadOnlySpan<byte> data,
        ReadOnlySpan<byte> keyword,
        int start,
        bool requireLeadingBoundary = true)
    {
        // Reject a start outside the data, which is a programming error
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start, data.Length);

        // Search with the vectorized span search, skipping matches that are part of a larger token
        var position = start;
        while (position <= data.Length - keyword.Length)
        {
            var relative = data[position..].IndexOf(keyword);
            if (relative < 0)
            {
                return -1;
            }

            var match = position + relative;
            if (IsStandaloneMatch(data, match, keyword.Length, requireLeadingBoundary))
            {
                return match;
            }

            position = match + 1;
        }

        return -1;
    }

    /// <summary>
    ///     Finds the last occurrence of a keyword that stands as a token of its own.
    /// </summary>
    /// <remarks>
    ///     Used to find the final <c>startxref</c>, which points at the newest cross-reference section. The
    ///     boundary rules are those of <see cref="IndexOfKeyword"/> with a leading boundary required.
    /// </remarks>
    /// <param name="data">The data to search.</param>
    /// <param name="keyword">The keyword bytes; must not be empty.</param>
    /// <returns>The offset of the last match, or -1 when there is none.</returns>
    public static int LastIndexOfKeyword(ReadOnlySpan<byte> data, ReadOnlySpan<byte> keyword)
    {
        // Search backward with the vectorized span search, skipping matches inside larger tokens
        var end = data.Length;
        while (end >= keyword.Length)
        {
            var match = data[..end].LastIndexOf(keyword);
            if (match < 0)
            {
                return -1;
            }

            if (IsStandaloneMatch(data, match, keyword.Length, requireLeadingBoundary: true))
            {
                return match;
            }

            end = match + keyword.Length - 1;
        }

        return -1;
    }

    /// <summary>
    ///     Reads the next token, skipping whitespace and comments first.
    /// </summary>
    /// <returns>The token; a token of kind <see cref="TokenKind.EndOfInput"/> when the data is exhausted.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown for an unterminated string, a non-hexadecimal character in a hex string, a stray <c>)</c> or
    ///     <c>&gt;</c>, or a real number too large to represent; the exception carries the token offset.
    /// </exception>
    public Token NextToken()
    {
        // Skip insignificant bytes, then dispatch on the first byte of the token
        SkipWhitespaceAndComments();
        var span = _data.Span;
        var start = _position;
        if (start >= span.Length)
        {
            return Token.Simple(TokenKind.EndOfInput, start);
        }

        var first = span[start];
        switch (first)
        {
            case (byte)'[':
                _position++;
                return Token.Simple(TokenKind.ArrayStart, start);

            case (byte)']':
                _position++;
                return Token.Simple(TokenKind.ArrayEnd, start);

            case (byte)'{':
            case (byte)'}':
                // Braces only occur in PostScript calculator functions; they are passed on as keywords
                _position++;
                return Token.Keyword(first == (byte)'{' ? "{" : "}", start);

            case (byte)'/':
                return ReadName(span);

            case (byte)'(':
                return ReadLiteralString(span);

            case (byte)'<':
                if (start + 1 < span.Length && span[start + 1] == (byte)'<')
                {
                    _position += 2;
                    return Token.Simple(TokenKind.DictionaryStart, start);
                }

                return ReadHexString(span);

            case (byte)'>':
                if (start + 1 < span.Length && span[start + 1] == (byte)'>')
                {
                    _position += 2;
                    return Token.Simple(TokenKind.DictionaryEnd, start);
                }

                throw new PdfFormatException("Unexpected '>' outside a hexadecimal string.", start) { Code = PdfErrorCodes.FormatSyntax };

            case (byte)')':
                throw new PdfFormatException("Unexpected ')' outside a literal string.", start) { Code = PdfErrorCodes.FormatSyntax };

            default:
                break;
        }

        // A regular byte starts a number when it is a digit, sign, or decimal point, otherwise a keyword
        return first is (byte)'+' or (byte)'-' or (byte)'.' or (>= (byte)'0' and <= (byte)'9')
            ? ReadNumber(span)
            : ReadKeyword(span);
    }

    /// <summary>
    ///     Reads the next token without consuming it.
    /// </summary>
    /// <returns>The token that the next call to <see cref="NextToken"/> will return.</returns>
    /// <exception cref="PdfFormatException">Thrown for the same malformed tokens as <see cref="NextToken"/>.</exception>
    public Token PeekToken()
    {
        // Read and rewind, so the lookahead has no lasting effect on the position
        var saved = _position;
        try
        {
            return NextToken();
        }
        finally
        {
            _position = saved;
        }
    }

    /// <summary>
    ///     Advances the position past whitespace and comments.
    /// </summary>
    /// <remarks>
    ///     A comment runs from <c>%</c> to, but not including, the next CR or LF (or the end of the data).
    /// </remarks>
    public void SkipWhitespaceAndComments()
    {
        var span = _data.Span;
        while (_position < span.Length)
        {
            var value = span[_position];
            if (IsWhitespace(value))
            {
                _position++;
            }
            else if (value == (byte)'%')
            {
                // Skip the comment body up to the end of the line
                while (_position < span.Length && span[_position] is not ((byte)'\r' or (byte)'\n'))
                {
                    _position++;
                }
            }
            else
            {
                return;
            }
        }
    }

    /// <summary>
    ///     Determines whether a raw match is a standalone token according to the boundary rules.
    /// </summary>
    /// <param name="data">The data searched.</param>
    /// <param name="match">The offset of the match.</param>
    /// <param name="length">The keyword length.</param>
    /// <param name="requireLeadingBoundary">Whether a token boundary is required before the match.</param>
    /// <returns><see langword="true"/> when the match is not part of a larger token.</returns>
    private static bool IsStandaloneMatch(ReadOnlySpan<byte> data, int match, int length, bool requireLeadingBoundary)
    {
        // The byte after the keyword must end the token
        var after = match + length;
        if (after < data.Length && IsRegular(data[after]))
        {
            return false;
        }

        // The byte before must not continue a keyword or make the match a name
        return !requireLeadingBoundary || match == 0 || (!IsRegular(data[match - 1]) && data[match - 1] != (byte)'/');
    }

    /// <summary>
    ///     Gets the value of a hexadecimal digit, or -1 when the byte is not one.
    /// </summary>
    /// <param name="value">The byte.</param>
    /// <returns>The digit value 0 to 15, or -1.</returns>
    private static int HexValue(byte value) => value switch
    {
        >= (byte)'0' and <= (byte)'9' => value - '0',
        >= (byte)'a' and <= (byte)'f' => value - 'a' + 10,
        >= (byte)'A' and <= (byte)'F' => value - 'A' + 10,
        _ => -1,
    };

    /// <summary>
    ///     Reads a name token starting at the <c>/</c>.
    /// </summary>
    /// <remarks>
    ///     The name runs to the first byte that is not regular. Each <c>#</c> followed by two hexadecimal digits
    ///     is decoded to one byte (ISO 32000-2 §7.3.5); any other <c>#</c> is kept literally, as PDF 1.1 allowed.
    ///     The empty name <c>/</c> is valid.
    /// </remarks>
    /// <param name="span">The data.</param>
    /// <returns>The name token.</returns>
    private Token ReadName(ReadOnlySpan<byte> span)
    {
        // Find the end of the name: the first byte that is not regular
        var start = _position;
        var end = start + 1;
        while (end < span.Length && IsRegular(span[end]))
        {
            end++;
        }

        // Decode the #xx escapes into a buffer no longer than the raw name
        var bytes = new byte[end - start - 1];
        var count = 0;
        var i = start + 1;
        while (i < end)
        {
            var value = span[i];
            if (value == (byte)'#' && i + 2 < end)
            {
                var high = HexValue(span[i + 1]);
                var low = HexValue(span[i + 2]);
                if (high >= 0 && low >= 0)
                {
                    bytes[count++] = (byte)((high << 4) | low);
                    i += 3;
                    continue;
                }
            }

            bytes[count++] = value;
            i++;
        }

        _position = end;
        return Token.WithBytes(TokenKind.Name, bytes.AsSpan(0, count).ToArray(), start);
    }

    /// <summary>
    ///     Reads a literal string token starting at the <c>(</c>.
    /// </summary>
    /// <remarks>
    ///     Implements ISO 32000-2 §7.3.4.2: balanced parentheses need no escape, the escapes <c>\n \r \t \b \f
    ///     \( \) \\</c> and one to three octal digits are decoded (an octal value above 255 keeps its low byte),
    ///     a backslash before an end of line continues the string on the next line, an unescaped end of line
    ///     (CR, LF, or CR LF) becomes a single LF, and the backslash of any other escape is dropped.
    /// </remarks>
    /// <param name="span">The data.</param>
    /// <returns>The literal string token.</returns>
    /// <exception cref="PdfFormatException">Thrown when the data ends before the closing parenthesis.</exception>
    private Token ReadLiteralString(ReadOnlySpan<byte> span)
    {
        var start = _position;
        var bytes = new List<byte>();
        var depth = 1;
        var i = start + 1;
        while (i < span.Length)
        {
            var value = span[i++];
            switch (value)
            {
                case (byte)'\\':
                    i = ReadEscape(span, i, bytes);
                    break;

                case (byte)'(':
                    depth++;
                    bytes.Add(value);
                    break;

                case (byte)')':
                    if (--depth == 0)
                    {
                        _position = i;
                        return Token.WithBytes(TokenKind.LiteralString, [.. bytes], start);
                    }

                    bytes.Add(value);
                    break;

                case (byte)'\r':
                    // Normalize an unescaped CR or CR LF to a single LF
                    if (i < span.Length && span[i] == (byte)'\n')
                    {
                        i++;
                    }

                    bytes.Add((byte)'\n');
                    break;

                default:
                    bytes.Add(value);
                    break;
            }
        }

        throw new PdfFormatException("Unterminated literal string.", start) { Code = PdfErrorCodes.FormatSyntax };
    }

    /// <summary>
    ///     Decodes the escape sequence that follows a backslash in a literal string.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="index">The offset of the byte after the backslash.</param>
    /// <param name="bytes">The decoded string bytes to append to.</param>
    /// <returns>The offset of the first byte after the escape sequence.</returns>
    private static int ReadEscape(ReadOnlySpan<byte> span, int index, List<byte> bytes)
    {
        // A backslash as the very last byte leaves the string unterminated; the caller reports that
        if (index >= span.Length)
        {
            return index;
        }

        var value = span[index++];
        switch (value)
        {
            case (byte)'\r':
                // Line continuation: backslash CR or backslash CR LF produces nothing
                return index < span.Length && span[index] == (byte)'\n' ? index + 1 : index;

            case (byte)'\n':
                // Line continuation: backslash LF produces nothing
                return index;

            case >= (byte)'0' and <= (byte)'7':
                {
                    // One to three octal digits; overflow beyond a byte is discarded per the standard
                    var code = value - '0';
                    for (var digits = 1; digits < 3 && index < span.Length && span[index] is >= (byte)'0' and <= (byte)'7'; digits++)
                    {
                        code = (code * 8) + (span[index++] - '0');
                    }

                    bytes.Add((byte)(code & 0xFF));
                    return index;
                }

            default:
                // Simple escapes map to control bytes; any other escaped byte stands for itself
                bytes.Add(value switch
                {
                    (byte)'n' => (byte)'\n',
                    (byte)'r' => (byte)'\r',
                    (byte)'t' => (byte)'\t',
                    (byte)'b' => (byte)'\b',
                    (byte)'f' => (byte)'\f',
                    _ => value,
                });
                return index;
        }
    }

    /// <summary>
    ///     Reads a hexadecimal string token starting at the <c>&lt;</c>.
    /// </summary>
    /// <remarks>
    ///     Whitespace between the digits is ignored and an odd final digit is completed with 0
    ///     (ISO 32000-2 §7.3.4.3).
    /// </remarks>
    /// <param name="span">The data.</param>
    /// <returns>The hexadecimal string token.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown for a byte that is neither a hexadecimal digit nor whitespace, or when the data ends before the
    ///     closing <c>&gt;</c>.
    /// </exception>
    private Token ReadHexString(ReadOnlySpan<byte> span)
    {
        var start = _position;
        var bytes = new List<byte>();
        var high = -1;
        for (var i = start + 1; i < span.Length; i++)
        {
            var value = span[i];
            if (value == (byte)'>')
            {
                // Complete an odd final digit with zero
                if (high >= 0)
                {
                    bytes.Add((byte)(high << 4));
                }

                _position = i + 1;
                return Token.WithBytes(TokenKind.HexString, [.. bytes], start);
            }

            if (IsWhitespace(value))
            {
                continue;
            }

            var digit = HexValue(value);
            if (digit < 0)
            {
                throw new PdfFormatException("Invalid character in a hexadecimal string.", i) { Code = PdfErrorCodes.FormatSyntax };
            }

            if (high < 0)
            {
                high = digit;
            }
            else
            {
                bytes.Add((byte)((high << 4) | digit));
                high = -1;
            }
        }

        throw new PdfFormatException("Unterminated hexadecimal string.", start) { Code = PdfErrorCodes.FormatSyntax };
    }

    /// <summary>
    ///     Reads a number token starting at a sign, digit, or decimal point.
    /// </summary>
    /// <remarks>
    ///     A run of signs is accepted and the number is negative when any of them is <c>-</c> (so <c>--5</c> is
    ///     -5, as Adobe Reader reads it). The number continues over digits and at most one decimal point. Without
    ///     a decimal point the token is an integer; an integer outside the signed 64-bit range (-2^63 to
    ///     2^63 - 1, so <see cref="long.MinValue"/> itself stays an integer) becomes a real. A token with no
    ///     digits at all (for example a lone <c>-</c>) reads as the integer 0.
    /// </remarks>
    /// <param name="span">The data.</param>
    /// <returns>The integer or real token.</returns>
    /// <exception cref="PdfFormatException">Thrown when a real value is too large to represent.</exception>
    private Token ReadNumber(ReadOnlySpan<byte> span)
    {
        // Consume the sign run
        var start = _position;
        var i = SkipSigns(span, start, out var negative);

        // Consume digits and at most one decimal point, accumulating the magnitude while it fits; the sign is
        // known already, so the limit is 2^63 for a negative number (long.MinValue) and 2^63 - 1 otherwise
        var digitsStart = i;
        var sawDigit = false;
        var sawPoint = false;
        var overflow = false;
        var limit = negative ? (ulong)long.MaxValue + 1 : (ulong)long.MaxValue;
        ulong magnitude = 0;
        for (; i < span.Length; i++)
        {
            var value = span[i];
            if (value is >= (byte)'0' and <= (byte)'9')
            {
                sawDigit = true;
                overflow |= !TryAppendDigit(ref magnitude, (ulong)(value - '0'), limit);
            }
            else if (value == (byte)'.' && !sawPoint)
            {
                sawPoint = true;
            }
            else
            {
                break;
            }
        }

        _position = i;

        // Interpret the digits: none is zero, an integer that fits stays an integer, anything else is real
        if (!sawDigit)
        {
            return Token.Integer(0, start);
        }

        if (!sawPoint && !overflow)
        {
            // Two's complement negation maps the magnitude 2^63 to long.MinValue without overflow
            return Token.Integer(negative ? unchecked((long)(0UL - magnitude)) : (long)magnitude, start);
        }

        return ReadRealToken(span[digitsStart..i], negative, start);
    }

    /// <summary>
    ///     Skips a run of signs, so that a number with any <c>-</c> in front of it is negative.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="index">The index of the first sign.</param>
    /// <param name="negative">Receives whether any sign of the run is <c>-</c>.</param>
    /// <returns>The index after the run.</returns>
    private static int SkipSigns(ReadOnlySpan<byte> span, int index, out bool negative)
    {
        negative = false;
        while (index < span.Length && span[index] is (byte)'+' or (byte)'-')
        {
            negative |= span[index] == (byte)'-';
            index++;
        }

        return index;
    }

    /// <summary>
    ///     Appends a decimal digit to a magnitude unless the result would exceed the limit.
    /// </summary>
    /// <param name="magnitude">The magnitude so far; unchanged when the digit does not fit.</param>
    /// <param name="digit">The digit value, 0 to 9.</param>
    /// <param name="limit">The largest magnitude that still fits the integer range.</param>
    /// <returns><see langword="true"/> when the digit was appended; <see langword="false"/> when it would overflow.</returns>
    private static bool TryAppendDigit(ref ulong magnitude, ulong digit, ulong limit)
    {
        if (magnitude > (limit - digit) / 10)
        {
            return false;
        }

        magnitude = (magnitude * 10) + digit;
        return true;
    }

    /// <summary>
    ///     Reads the digits of a number that is a real, or an integer outside the signed 64-bit range, as a real token.
    /// </summary>
    /// <param name="digits">The digits and the decimal point, without the signs.</param>
    /// <param name="negative">Whether the number is negative.</param>
    /// <param name="start">The offset of the token.</param>
    /// <returns>The real token.</returns>
    /// <exception cref="PdfFormatException">Thrown when the value is too large to represent.</exception>
    private static Token ReadRealToken(ReadOnlySpan<byte> digits, bool negative, int start)
    {
        var text = Encoding.ASCII.GetString(digits);
        var real = double.Parse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        if (!double.IsFinite(real))
        {
            throw new PdfFormatException("Number is too large to represent.", start) { Code = PdfErrorCodes.FormatSyntax };
        }

        return Token.Real(negative ? -real : real, start);
    }

    /// <summary>
    ///     Reads a keyword token: a run of regular bytes that does not start a number.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <returns>The keyword token, whose text is the bytes read as ISO 8859-1.</returns>
    private Token ReadKeyword(ReadOnlySpan<byte> span)
    {
        var start = _position;
        var end = start;
        while (end < span.Length && IsRegular(span[end]))
        {
            end++;
        }

        // The whole run is consumed, but at most MaxKeywordLength + 1 bytes become text: enough for a caller to see
        // that the keyword is too long without allocating for a huge run of regular bytes
        _position = end;
        var textEnd = (int)Math.Min(end, (long)start + MaxKeywordLength + 1);
        return Token.Keyword(Encoding.Latin1.GetString(span[start..textEnd]), start);
    }
}
