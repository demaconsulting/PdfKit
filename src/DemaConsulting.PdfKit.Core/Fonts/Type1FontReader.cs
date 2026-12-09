using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Reads the cleartext part of an embedded Type 1 font program: its font name, font matrix, and built-in encoding.
/// </summary>
/// <remarks>
///     <para>
///         A Type 1 font program (Adobe Type 1 Font Format, chapters 2 and 7) starts with a PostScript cleartext part
///         that defines the font dictionary's <c>/FontName</c>, <c>/FontMatrix</c>, and <c>/Encoding</c>, followed by
///         <c>currentfile eexec</c> and the encrypted private dictionary and glyph programs. A decoded font needs only
///         the built-in encoding (the base encoding of a font whose dictionary names none, ISO 32000-2 §9.6.5.2) and
///         the font matrix, so only the cleartext is read; nothing is decrypted and no glyph program is interpreted.
///     </para>
///     <para>
///         The cleartext is the program's first <c>/Length1</c> bytes (the length the stream dictionary states), or the
///         ASCII segment of a PFB file (segment marker 0x80 0x01), ending at the <c>eexec</c> keyword when it comes
///         earlier, and at most <see cref="MaxCleartextLength"/> bytes. Its tokens are read with the PDF
///         <see cref="Lexer"/>, whose syntax matches PostScript's for the definitions read: <c>/Encoding
///         StandardEncoding def</c>, or a 256-entry array filled by <c>dup code /name put</c> entries up to the next
///         <c>def</c>; <c>/FontMatrix</c> as an array or procedure of six numbers; and <c>/FontName</c> as a name.
///         Other PostScript is skipped.
///     </para>
///     <para>
///         The reader never throws for malformed data: lexical errors skip one byte (an unterminated string ends the
///         cleartext), reading stops after <see cref="MaxSyntaxErrors"/> errors, definitions of the wrong shape are
///         ignored, and each defect is described in the result's warnings. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class Type1FontReader
{
    /// <summary>
    ///     The largest number of cleartext bytes read; real cleartext parts are a few kilobytes.
    /// </summary>
    public const int MaxCleartextLength = 1 << 20;

    /// <summary>
    ///     The largest number of lexical errors tolerated before reading stops, which bounds the work on binary data.
    /// </summary>
    public const int MaxSyntaxErrors = 100;

    /// <summary>
    ///     The number of lexical errors described in warnings; later ones are only counted.
    /// </summary>
    private const int MaxDescribedErrors = 5;

    /// <summary>
    ///     The number of elements of a font matrix.
    /// </summary>
    private const int MatrixElementCount = 6;

    /// <summary>
    ///     The first byte of a PFB segment header.
    /// </summary>
    private const byte PfbMarker = 0x80;

    /// <summary>
    ///     The PFB segment type of an ASCII (cleartext) segment.
    /// </summary>
    private const byte PfbAsciiSegment = 0x01;

    /// <summary>
    ///     The length of a PFB segment header: marker, type, and a four-byte little-endian length.
    /// </summary>
    private const int PfbHeaderLength = 6;

    /// <summary>
    ///     Reads the cleartext part of a Type 1 font program.
    /// </summary>
    /// <param name="data">The decoded font program (the <c>/FontFile</c> stream data); must not be null.</param>
    /// <param name="length1">
    ///     The stream dictionary's <c>/Length1</c> (the cleartext length), or null when absent; a value that is not
    ///     between 1 and the data length is ignored with a warning.
    /// </param>
    /// <returns>The values found; never null, with any defects in its warnings.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    public static Type1FontInfo Read(byte[] data, long? length1)
    {
        ArgumentNullException.ThrowIfNull(data);

        // Find the cleartext: the PFB ASCII segment or the first Length1 bytes, up to eexec
        var info = new Type1FontInfo();
        var (start, length) = FindCleartext(data, length1, info);
        if (length == 0)
        {
            info.AddWarning("The Type 1 font program has no cleartext part.");
            return info;
        }

        // Interpret the definitions the decoded font needs
        var scanner = new Scanner(new Lexer(data.AsMemory(start, length)), info);
        while (scanner.TryNext(out var token))
        {
            if (token.Kind == TokenKind.Name)
            {
                ReadDefinition(scanner, info, DecodeName(token));
            }
        }

        if (info.FontName is null && info.Encoding is null && info.FontMatrix is null)
        {
            info.AddWarning("The Type 1 font program's cleartext defines no font name, font matrix, or encoding.");
        }

        return info;
    }

    /// <summary>
    ///     Finds the cleartext part of the program.
    /// </summary>
    /// <param name="data">The font program.</param>
    /// <param name="length1">The stated cleartext length, or null.</param>
    /// <param name="info">Receives warnings.</param>
    /// <returns>The start and length of the cleartext; length 0 when there is none.</returns>
    private static (int Start, int Length) FindCleartext(byte[] data, long? length1, Type1FontInfo info)
    {
        // A PFB file states the length of its first (ASCII) segment in a six-byte header
        int start;
        int end;
        if (data.Length >= PfbHeaderLength && data[0] == PfbMarker && data[1] == PfbAsciiSegment)
        {
            start = PfbHeaderLength;
            var segmentLength = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(2));
            end = (int)Math.Min(data.Length, start + (long)segmentLength);
        }
        else
        {
            // A PDF font file states its cleartext length as /Length1
            start = 0;
            end = data.Length;
            if (length1 is { } stated)
            {
                if (stated >= 1 && stated <= data.Length)
                {
                    end = (int)stated;
                }
                else
                {
                    info.AddWarning("The Type 1 font program's /Length1 is outside its data; the eexec keyword ends the cleartext.");
                }
            }
        }

        // The eexec keyword starts the encrypted part, whatever length is stated
        var eexec = Lexer.IndexOfKeyword(data.AsSpan(start, end - start), "eexec"u8, 0);
        if (eexec >= 0)
        {
            end = start + eexec;
        }

        if (end - start > MaxCleartextLength)
        {
            info.AddWarning("The Type 1 font program's cleartext is longer than 1 MiB; only its start is read.");
            end = start + MaxCleartextLength;
        }

        return (start, end - start);
    }

    /// <summary>
    ///     Interprets the definition that follows a name, when the name is one the decoded font needs.
    /// </summary>
    /// <param name="scanner">The scanner, positioned after the name.</param>
    /// <param name="info">The values found so far.</param>
    /// <param name="name">The name.</param>
    private static void ReadDefinition(Scanner scanner, Type1FontInfo info, string name)
    {
        switch (name)
        {
            case "FontName" when info.FontName is null:
                if (scanner.TryNext(out var value) && value.Kind == TokenKind.Name)
                {
                    info.FontName = DecodeName(value);
                }

                break;

            case "FontMatrix" when info.FontMatrix is null:
                ReadFontMatrix(scanner, info);
                break;

            case "Encoding" when info.Encoding is null:
                ReadEncoding(scanner, info);
                break;

            default:
                // Every other definition carries nothing the decoded font needs
                break;
        }
    }

    /// <summary>
    ///     Reads the six numbers of a <c>/FontMatrix</c> array or procedure.
    /// </summary>
    /// <param name="scanner">The scanner, positioned after <c>/FontMatrix</c>.</param>
    /// <param name="info">Receives the matrix, or a warning.</param>
    private static void ReadFontMatrix(Scanner scanner, Type1FontInfo info)
    {
        // The matrix opens with [ or {, holds six numbers, and closes with ] or }
        if (!scanner.TryNext(out var open) || !(open.Kind == TokenKind.ArrayStart || open.IsKeyword("{")))
        {
            info.AddWarning("The Type 1 font program's /FontMatrix is not an array; it is ignored.");
            return;
        }

        var values = new double[MatrixElementCount];
        for (var index = 0; index < MatrixElementCount; index++)
        {
            if (!scanner.TryNext(out var number) || !TryGetNumber(number, out values[index]))
            {
                info.AddWarning("The Type 1 font program's /FontMatrix is not six numbers; it is ignored.");
                return;
            }
        }

        if (!scanner.TryNext(out var close) || !(close.Kind == TokenKind.ArrayEnd || close.IsKeyword("}")))
        {
            info.AddWarning("The Type 1 font program's /FontMatrix is not six numbers; it is ignored.");
            return;
        }

        info.FontMatrix = values;
    }

    /// <summary>
    ///     Reads an <c>/Encoding</c> definition: <c>StandardEncoding</c>, or an array filled by <c>put</c> entries.
    /// </summary>
    /// <param name="scanner">The scanner, positioned after <c>/Encoding</c>.</param>
    /// <param name="info">Receives the encoding, or a warning.</param>
    private static void ReadEncoding(Scanner scanner, Type1FontInfo info)
    {
        if (!scanner.TryNext(out var first))
        {
            return;
        }

        if (first.IsKeyword("StandardEncoding"))
        {
            info.Encoding = StandardEncodings.Standard;
            info.UsesStandardEncoding = true;
            return;
        }

        if (first.Kind != TokenKind.Integer)
        {
            info.AddWarning("The Type 1 font program's /Encoding is neither StandardEncoding nor an array; it is ignored.");
            return;
        }

        // Each "code /name put" (usually after dup) names one code; the array ends at the next def
        var glyphNames = new string?[256];
        var entries = 0;
        Token beforePrevious = default;
        Token previous = default;
        while (scanner.TryNext(out var token))
        {
            if (token.IsKeyword("def"))
            {
                break;
            }

            if (token.IsKeyword("put") && beforePrevious.Kind == TokenKind.Integer && previous.Kind == TokenKind.Name &&
                beforePrevious.IntegerValue is >= 0 and < 256)
            {
                var glyphName = DecodeName(previous);
                glyphNames[(int)beforePrevious.IntegerValue] = glyphName == ".notdef" ? null : glyphName;
                entries++;
            }

            beforePrevious = previous;
            previous = token;
        }

        if (entries == 0)
        {
            info.AddWarning("The Type 1 font program's /Encoding array names no codes; it is ignored.");
            return;
        }

        info.Encoding = new StandardEncoding(glyphNames, new Dictionary<int, byte>());
    }

    /// <summary>
    ///     Gets the value of a number token.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <param name="value">The number, finite.</param>
    /// <returns><see langword="true"/> when the token is a finite number.</returns>
    private static bool TryGetNumber(Token token, out double value)
    {
        value = token.Kind switch
        {
            TokenKind.Integer => token.IntegerValue,
            TokenKind.Real => token.RealValue,
            _ => double.NaN,
        };
        return double.IsFinite(value);
    }

    /// <summary>
    ///     Decodes a name token's bytes.
    /// </summary>
    /// <param name="token">The name token.</param>
    /// <returns>The name, its bytes read as ISO 8859-1.</returns>
    private static string DecodeName(Token token) => Encoding.Latin1.GetString(token.Bytes ?? []);

    /// <summary>
    ///     Reads tokens from the cleartext, skipping lexical errors and stopping after too many of them.
    /// </summary>
    /// <param name="lexer">The lexer over the cleartext.</param>
    /// <param name="info">Receives a warning per lexical error.</param>
    private sealed class Scanner(Lexer lexer, Type1FontInfo info)
    {
        /// <summary>
        ///     The number of lexical errors met so far.
        /// </summary>
        private int _errors;

        /// <summary>
        ///     Whether reading has ended (end of the cleartext, an unterminated string, or too many errors).
        /// </summary>
        private bool _ended;

        /// <summary>
        ///     Reads the next token.
        /// </summary>
        /// <param name="token">The token read.</param>
        /// <returns><see langword="false"/> at the end of the cleartext or after too many errors, and ever after.</returns>
        public bool TryNext(out Token token)
        {
            while (!_ended)
            {
                var start = lexer.Position;
                try
                {
                    token = lexer.NextToken();
                    _ended = token.Kind == TokenKind.EndOfInput;
                    return !_ended;
                }
                catch (PdfFormatException exception)
                {
                    SkipError(exception, start);
                }
            }

            token = default;
            return false;
        }

        /// <summary>
        ///     Records a lexical error and moves past it, or ends reading.
        /// </summary>
        /// <param name="exception">The lexer's error.</param>
        /// <param name="start">The position the failed token started at.</param>
        private void SkipError(PdfFormatException exception, int start)
        {
            // Describe the first few defects; skip one byte past each, as an unterminated string has no end to resume after
            var offset = (int)Math.Clamp(exception.Offset ?? start, start, lexer.Length);
            if (_errors < MaxDescribedErrors)
            {
                info.AddWarning(string.Create(
                    CultureInfo.InvariantCulture,
                    $"The Type 1 font program's cleartext is malformed at byte {offset}: {exception.Message}"));
            }

            if (++_errors >= MaxSyntaxErrors)
            {
                info.AddWarning("The Type 1 font program's cleartext has too many syntax errors; reading stopped.");
                _ended = true;
                return;
            }

            if (offset >= lexer.Length || lexer.Data.Span[offset] == (byte)'(')
            {
                _ended = true;
                return;
            }

            lexer.Position = offset + 1;
        }
    }
}

/// <summary>
///     The values read from the cleartext part of a Type 1 font program.
/// </summary>
/// <remarks>
///     Filled by <see cref="Type1FontReader"/> and not changed afterward; safe for concurrent reading once returned.
/// </remarks>
internal sealed class Type1FontInfo
{
    /// <summary>
    ///     The largest number of warnings recorded; later defects are not described.
    /// </summary>
    private const int MaxWarnings = 20;

    /// <summary>
    ///     The defects found while reading.
    /// </summary>
    private readonly List<string> _warnings = [];

    /// <summary>
    ///     Gets the program's <c>/FontName</c>, or null when it defines none.
    /// </summary>
    public string? FontName { get; internal set; }

    /// <summary>
    ///     Gets the six finite numbers of the program's <c>/FontMatrix</c>, or null when it defines none.
    /// </summary>
    public double[]? FontMatrix { get; internal set; }

    /// <summary>
    ///     Gets the program's built-in encoding (StandardEncoding, or the codes its array names), or null when it
    ///     defines none.
    /// </summary>
    public StandardEncoding? Encoding { get; internal set; }

    /// <summary>
    ///     Gets a value indicating whether the built-in encoding is StandardEncoding by name.
    /// </summary>
    public bool UsesStandardEncoding { get; internal set; }

    /// <summary>
    ///     Gets the defects found while reading, in the order found (at most 20).
    /// </summary>
    public IReadOnlyList<string> Warnings => _warnings;

    /// <summary>
    ///     Records a defect.
    /// </summary>
    /// <param name="message">The description of the defect.</param>
    internal void AddWarning(string message)
    {
        if (_warnings.Count < MaxWarnings)
        {
            _warnings.Add(message);
        }
    }
}
