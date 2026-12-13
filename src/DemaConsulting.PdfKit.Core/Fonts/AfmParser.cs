using System.Globalization;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Reads Adobe Font Metrics (AFM) files, the format in which Adobe publishes the metrics of the standard 14 fonts.
/// </summary>
/// <remarks>
///     <para>
///         The parser implements the part of the AFM format (Adobe Technical Note 5004) that text layout needs: the
///         global values <c>FontName</c>, <c>FontBBox</c>, <c>ItalicAngle</c>, <c>IsFixedPitch</c>,
///         <c>UnderlinePosition</c>, <c>UnderlineThickness</c>, <c>CapHeight</c>, <c>XHeight</c>, <c>Ascender</c>,
///         and <c>Descender</c>; the character metrics section with each character's code (<c>C</c> or <c>CH</c>),
///         width (<c>WX</c> or <c>W0X</c>), and name (<c>N</c>); and the kerning pairs (<c>KPX</c>). Other keys,
///         such as character bounding boxes, ligatures, composites, and vertical metrics, are skipped.
///     </para>
///     <para>
///         The files the library reads are its own embedded data, so any deviation from the expected structure
///         means the data is corrupt; it is reported as malformed input rather than tolerated. Numbers use the
///         invariant culture. The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class AfmParser
{
    /// <summary>
    ///     The parser state: which part of the file the current line belongs to.
    /// </summary>
    private enum Section
    {
        /// <summary>Before the <c>StartFontMetrics</c> line.</summary>
        Start,

        /// <summary>The global values, and anything between the sections.</summary>
        Header,

        /// <summary>Inside <c>StartCharMetrics</c> … <c>EndCharMetrics</c>.</summary>
        CharacterMetrics,

        /// <summary>Inside <c>StartKernPairs</c> … <c>EndKernPairs</c>.</summary>
        KernPairs,

        /// <summary>After the <c>EndFontMetrics</c> line.</summary>
        End,
    }

    /// <summary>
    ///     Parses the text of an AFM file.
    /// </summary>
    /// <param name="text">The file content; lines may end with LF or CR LF. Must not be null.</param>
    /// <returns>The metrics the file states.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the file does not start with <c>StartFontMetrics</c>, ends before <c>EndFontMetrics</c> or
    ///     inside a section, lacks <c>FontName</c>, <c>FontBBox</c>, or the character metrics, or holds a value
    ///     that is not valid for its key; the message names the line.
    /// </exception>
    public static AfmFontMetrics Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // Feed every non-empty line to the handler of the section it belongs to
        var builder = new Builder();
        var section = Section.Start;
        var lines = text.Split('\n');
        for (var index = 0; index < lines.Length && section != Section.End; index++)
        {
            var line = lines[index].Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var lineNumber = index + 1;
            var (key, value) = SplitKey(line);
            section = ReadLine(builder, section, key, value, line, lineNumber);
        }

        // The data must be complete: a truncated file would silently lose glyphs or kerning pairs
        if (section != Section.End)
        {
            throw Malformed(lines.Length, "the file ends before EndFontMetrics");
        }

        return builder.Build(lines.Length);
    }

    /// <summary>
    ///     Hands one line to the handler of the section it belongs to.
    /// </summary>
    /// <param name="builder">The collector of the values of the file.</param>
    /// <param name="section">The section the line belongs to.</param>
    /// <param name="key">The key of the line.</param>
    /// <param name="value">The rest of the line.</param>
    /// <param name="line">The whole trimmed line.</param>
    /// <param name="lineNumber">The one-based line number, for error messages.</param>
    /// <returns>The section the next line belongs to.</returns>
    /// <exception cref="PdfFormatException">Thrown when the line is not valid in its section.</exception>
    private static Section ReadLine(Builder builder, Section section, string key, string value, string line, int lineNumber) =>
        section switch
        {
            Section.Start => key == "StartFontMetrics"
                ? Section.Header
                : throw Malformed(lineNumber, "the file does not start with StartFontMetrics"),
            Section.Header => builder.ReadGlobal(key, value, lineNumber),
            Section.CharacterMetrics => key == "EndCharMetrics"
                ? Section.Header
                : builder.ReadCharacter(line, lineNumber),
            _ => key == "EndKernPairs" ? Section.Header : builder.ReadKernPair(key, value, lineNumber),
        };

    /// <summary>
    ///     Splits a line into its key and the rest of the line.
    /// </summary>
    /// <param name="line">The trimmed, non-empty line.</param>
    /// <returns>The first whitespace-separated token and the trimmed remainder (empty when there is none).</returns>
    private static (string Key, string Value) SplitKey(string line)
    {
        var separator = line.IndexOfAny([' ', '\t']);
        return separator < 0 ? (line, string.Empty) : (line[..separator], line[(separator + 1)..].Trim());
    }

    /// <summary>
    ///     Creates the exception that reports malformed font metrics.
    /// </summary>
    /// <param name="lineNumber">The one-based line number where the problem was found.</param>
    /// <param name="detail">What is wrong.</param>
    /// <returns>The exception to throw.</returns>
    private static PdfFormatException Malformed(int lineNumber, string detail) =>
        new(string.Create(CultureInfo.InvariantCulture, $"The font metrics are malformed at line {lineNumber}: {detail}.")) { Code = PdfErrorCodes.FontProgramInvalid };

    /// <summary>
    ///     Collects the values of one file while it is parsed.
    /// </summary>
    /// <remarks>
    ///     Each instance is used by one <see cref="Parse"/> call only, so it needs no synchronization.
    /// </remarks>
    private sealed class Builder
    {
        /// <summary>The character metrics read so far, in file order.</summary>
        private readonly List<AfmCharacterMetric> _characters = [];

        /// <summary>The kerning pairs read so far, in file order.</summary>
        private readonly List<AfmKernPair> _kernPairs = [];

        /// <summary>The font name, once read.</summary>
        private string? _fontName;

        /// <summary>The font bounding box, once read.</summary>
        private AfmBoundingBox? _boundingBox;

        /// <summary>Whether the character metrics section was seen.</summary>
        private bool _hasCharacterMetrics;

        /// <summary>The italic angle; 0 until read.</summary>
        private double _italicAngle;

        /// <summary>Whether the font is fixed pitch; false until read.</summary>
        private bool _isFixedPitch;

        /// <summary>The underline position; 0 until read.</summary>
        private double _underlinePosition;

        /// <summary>The underline thickness; 0 until read.</summary>
        private double _underlineThickness;

        /// <summary>The cap height, once read.</summary>
        private double? _capHeight;

        /// <summary>The x-height, once read.</summary>
        private double? _xHeight;

        /// <summary>The ascender, once read.</summary>
        private double? _ascender;

        /// <summary>The descender, once read.</summary>
        private double? _descender;

        /// <summary>
        ///     Reads a line of the global section.
        /// </summary>
        /// <param name="key">The key of the line.</param>
        /// <param name="value">The rest of the line.</param>
        /// <param name="lineNumber">The line number, for error messages.</param>
        /// <returns>The section the next line belongs to.</returns>
        /// <exception cref="PdfFormatException">Thrown when the value is not valid for its key.</exception>
        public Section ReadGlobal(string key, string value, int lineNumber)
        {
            // Values that select the next section, then the font-wide values; other keys are skipped
            switch (key)
            {
                case "StartCharMetrics":
                    _hasCharacterMetrics = true;
                    return Section.CharacterMetrics;
                case "StartKernPairs" or "StartKernPairs0":
                    return Section.KernPairs;
                case "EndFontMetrics":
                    return Section.End;
                case "FontName":
                    _fontName = value.Length > 0 ? value : throw Malformed(lineNumber, "FontName is empty");
                    break;
                case "FontBBox":
                    _boundingBox = ParseBoundingBox(value, lineNumber);
                    break;
                case "IsFixedPitch":
                    _isFixedPitch = value switch
                    {
                        "true" => true,
                        "false" => false,
                        _ => throw Malformed(lineNumber, $"IsFixedPitch '{value}' is not true or false"),
                    };
                    break;
                case "ItalicAngle":
                    _italicAngle = ParseNumber(value, lineNumber);
                    break;
                case "UnderlinePosition":
                    _underlinePosition = ParseNumber(value, lineNumber);
                    break;
                case "UnderlineThickness":
                    _underlineThickness = ParseNumber(value, lineNumber);
                    break;
                case "CapHeight":
                    _capHeight = ParseNumber(value, lineNumber);
                    break;
                case "XHeight":
                    _xHeight = ParseNumber(value, lineNumber);
                    break;
                case "Ascender":
                    _ascender = ParseNumber(value, lineNumber);
                    break;
                case "Descender":
                    _descender = ParseNumber(value, lineNumber);
                    break;
            }

            return Section.Header;
        }

        /// <summary>
        ///     Reads a line of the character metrics section, such as <c>C 65 ; WX 667 ; N A ; B 14 0 654 718 ;</c>.
        /// </summary>
        /// <param name="line">The whole line.</param>
        /// <param name="lineNumber">The line number, for error messages.</param>
        /// <returns>The character metrics section, which continues.</returns>
        /// <exception cref="PdfFormatException">
        ///     Thrown when the code, width, or name is missing or invalid.
        /// </exception>
        public Section ReadCharacter(string line, int lineNumber)
        {
            int? code = null;
            double? width = null;
            string? name = null;

            // Each semicolon-separated item is a key and its values; only the code, width, and name are kept
            foreach (var tokens in line.Split(';').Select(Tokens))
            {
                if (tokens.Length < 2)
                {
                    continue;
                }

                switch (tokens[0])
                {
                    case "C":
                        code = ParseCode(tokens[1], NumberStyles.AllowLeadingSign, lineNumber);
                        break;
                    case "CH":
                        code = ParseCode(HexDigits(tokens[1], lineNumber), NumberStyles.AllowHexSpecifier, lineNumber);
                        break;
                    case "WX" or "W0X":
                        width = ParseNumber(tokens[1], lineNumber);
                        break;
                    case "N":
                        name = tokens[1];
                        break;
                }
            }

            // Every character needs all three values to be usable
            if (code is null || width is null || name is null)
            {
                throw Malformed(lineNumber, "a character lacks its code, width, or name");
            }

            _characters.Add(new AfmCharacterMetric(code.Value, name, width.Value));
            return Section.CharacterMetrics;
        }

        /// <summary>
        ///     Reads a line of the kerning pairs section, such as <c>KPX A V -70</c>.
        /// </summary>
        /// <param name="key">The key of the line.</param>
        /// <param name="value">The rest of the line.</param>
        /// <param name="lineNumber">The line number, for error messages.</param>
        /// <returns>The kerning pairs section, which continues.</returns>
        /// <exception cref="PdfFormatException">Thrown when a <c>KPX</c> line is not two names and a number.</exception>
        public Section ReadKernPair(string key, string value, int lineNumber)
        {
            // Only horizontal pairs are needed; other pair kinds are skipped
            if (key != "KPX")
            {
                return Section.KernPairs;
            }

            var tokens = Tokens(value);
            if (tokens.Length != 3)
            {
                throw Malformed(lineNumber, "a KPX pair is not two glyph names and an adjustment");
            }

            _kernPairs.Add(new AfmKernPair(tokens[0], tokens[1], ParseNumber(tokens[2], lineNumber)));
            return Section.KernPairs;
        }

        /// <summary>
        ///     Creates the metrics from the values read.
        /// </summary>
        /// <param name="lineNumber">The last line number, for error messages.</param>
        /// <returns>The metrics.</returns>
        /// <exception cref="PdfFormatException">
        ///     Thrown when <c>FontName</c>, <c>FontBBox</c>, or the character metrics are missing.
        /// </exception>
        public AfmFontMetrics Build(int lineNumber)
        {
            if (_fontName is null || _boundingBox is null || !_hasCharacterMetrics)
            {
                throw Malformed(lineNumber, "FontName, FontBBox, or the character metrics are missing");
            }

            return new AfmFontMetrics
            {
                FontName = _fontName,
                FontBoundingBox = _boundingBox.Value,
                ItalicAngle = _italicAngle,
                IsFixedPitch = _isFixedPitch,
                UnderlinePosition = _underlinePosition,
                UnderlineThickness = _underlineThickness,
                CapHeight = _capHeight,
                XHeight = _xHeight,
                Ascender = _ascender,
                Descender = _descender,
                Characters = _characters.AsReadOnly(),
                KernPairs = _kernPairs.AsReadOnly(),
            };
        }

        /// <summary>
        ///     Parses a number of an AFM file.
        /// </summary>
        /// <param name="value">The token.</param>
        /// <param name="lineNumber">The line number, for the error message.</param>
        /// <returns>The finite number.</returns>
        /// <exception cref="PdfFormatException">Thrown when the token is not a finite number.</exception>
        private static double ParseNumber(string value, int lineNumber)
        {
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ||
                !double.IsFinite(number))
            {
                throw Malformed(lineNumber, $"'{value}' is not a number");
            }

            return number;
        }

        /// <summary>
        ///     Splits a value into whitespace-separated tokens.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The tokens; empty when the value is blank.</returns>
        private static string[] Tokens(string value) =>
            value.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

        /// <summary>
        ///     Parses the four numbers of a bounding box.
        /// </summary>
        /// <param name="value">The value of the <c>FontBBox</c> line.</param>
        /// <param name="lineNumber">The line number, for error messages.</param>
        /// <returns>The bounding box.</returns>
        /// <exception cref="PdfFormatException">Thrown when the value is not four numbers.</exception>
        private static AfmBoundingBox ParseBoundingBox(string value, int lineNumber)
        {
            var tokens = Tokens(value);
            if (tokens.Length != 4)
            {
                throw Malformed(lineNumber, "FontBBox is not four numbers");
            }

            return new AfmBoundingBox(
                ParseNumber(tokens[0], lineNumber),
                ParseNumber(tokens[1], lineNumber),
                ParseNumber(tokens[2], lineNumber),
                ParseNumber(tokens[3], lineNumber));
        }

        /// <summary>
        ///     Parses a character code: −1 for an unencoded glyph, otherwise 0 to 255.
        /// </summary>
        /// <param name="token">The code token.</param>
        /// <param name="style">Decimal (with sign) or hexadecimal.</param>
        /// <param name="lineNumber">The line number, for error messages.</param>
        /// <returns>The code.</returns>
        /// <exception cref="PdfFormatException">Thrown when the token is not a code in that range.</exception>
        private static int ParseCode(string token, NumberStyles style, int lineNumber)
        {
            if (!int.TryParse(token, style, CultureInfo.InvariantCulture, out var code) || code is < -1 or > 255)
            {
                throw Malformed(lineNumber, $"'{token}' is not a character code");
            }

            return code;
        }

        /// <summary>
        ///     Returns the hexadecimal digits of a <c>CH</c> code token, which must be enclosed in exactly one pair of
        ///     angle brackets, such as <c>&lt;56&gt;</c>.
        /// </summary>
        /// <param name="token">The token.</param>
        /// <param name="lineNumber">The line number, for error messages.</param>
        /// <returns>The digits between the brackets.</returns>
        /// <exception cref="PdfFormatException">
        ///     Thrown when the token is not enclosed in exactly one pair of angle brackets.
        /// </exception>
        private static string HexDigits(string token, int lineNumber)
        {
            var digits = token.Length >= 2 && token[0] == '<' && token[^1] == '>' ? token[1..^1] : null;
            if (string.IsNullOrEmpty(digits) || digits.Contains('<') || digits.Contains('>'))
            {
                throw Malformed(lineNumber, $"'{token}' is not a hexadecimal character code in angle brackets");
            }

            return digits;
        }
    }
}
