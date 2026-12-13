using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     The single-byte base encodings of simple fonts: WinAnsiEncoding (also the encoding the library writes for the
///     standard text fonts), StandardEncoding, MacRomanEncoding, MacExpertEncoding, and the built-in encodings of
///     Symbol and ZapfDingbats, with their Unicode mapping and the glyph lists behind it.
/// </summary>
/// <remarks>
///     <para>
///         <b>WinAnsiEncoding</b> (ISO 32000-2 Annex D) is written out here as a table of glyph names per code: ASCII
///         from 0x20 to 0x7E (with the straight apostrophe and the grave accent at 0x27 and 0x60), the Windows code
///         page 1252 characters from 0x80 to 0x9F, and Latin-1 from 0xA0 to 0xFF, where 0xA0 is the <c>space</c>
///         glyph and 0xAD the <c>hyphen</c> glyph. The Unicode value of each code is the code itself, except from
///         0x80 to 0x9F, where it is the code page 1252 character. Codes the encoding leaves undefined (below 0x20,
///         0x7F, 0x81, 0x8D, 0x8F, 0x90, and 0x9D) are not mapped, so no character encodes to them.
///     </para>
///     <para>
///         <b>StandardEncoding</b> is taken from the character codes of the embedded Helvetica AFM file, whose
///         encoding scheme is AdobeStandardEncoding; <b>MacRomanEncoding</b> and <b>MacExpertEncoding</b> come from
///         the glyph-name tables of <see cref="BaseEncodingTables"/>. Their characters come from the Adobe Glyph
///         List.
///     </para>
///     <para>
///         <b>Built-in encodings</b> (Symbol and ZapfDingbats) take each code's glyph name from the font's own
///         metrics and the glyph name's Unicode value from the Adobe Glyph List; ZapfDingbats names (<c>a1</c> …
///         <c>a191</c>) come from the ITC Zapf Dingbats Glyph List, falling back to the Adobe Glyph List for
///         <c>space</c>. The Adobe Glyph List maps Symbol's <c>Delta</c>, <c>Omega</c>, and <c>mu</c> to the
///         increment, ohm, and micro signs; Greek text uses U+0394, U+03A9, and U+03BC instead, so these are added
///         as aliases of the same codes.
///     </para>
///     <para>
///         Every table is built once, on first use, from embedded data (see <see cref="FontDataResources"/>). The
///         class is thread-safe.
///     </para>
/// </remarks>
internal static class StandardEncodings
{
    /// <summary>
    ///     The glyph names of WinAnsiEncoding from 0x20 to 0x7E.
    /// </summary>
    private const string AsciiGlyphNames =
        "space exclam quotedbl numbersign dollar percent ampersand quotesingle parenleft parenright asterisk plus " +
        "comma hyphen period slash zero one two three four five six seven eight nine colon semicolon less equal " +
        "greater question at A B C D E F G H I J K L M N O P Q R S T U V W X Y Z bracketleft backslash " +
        "bracketright asciicircum underscore grave a b c d e f g h i j k l m n o p q r s t u v w x y z braceleft " +
        "bar braceright asciitilde";

    /// <summary>
    ///     The glyph names of WinAnsiEncoding from 0x80 to 0x9F; <c>-</c> marks an undefined code.
    /// </summary>
    private const string Windows1252GlyphNames =
        "Euro - quotesinglbase florin quotedblbase ellipsis dagger daggerdbl circumflex perthousand Scaron " +
        "guilsinglleft OE - Zcaron - - quoteleft quoteright quotedblleft quotedblright bullet endash emdash tilde " +
        "trademark scaron guilsinglright oe - zcaron Ydieresis";

    /// <summary>
    ///     The glyph names of WinAnsiEncoding from 0xA0 to 0xFF.
    /// </summary>
    private const string Latin1GlyphNames =
        "space exclamdown cent sterling currency yen brokenbar section dieresis copyright ordfeminine guillemotleft " +
        "logicalnot hyphen registered macron degree plusminus twosuperior threesuperior acute mu paragraph " +
        "periodcentered cedilla onesuperior ordmasculine guillemotright onequarter onehalf threequarters " +
        "questiondown Agrave Aacute Acircumflex Atilde Adieresis Aring AE Ccedilla Egrave Eacute Ecircumflex " +
        "Edieresis Igrave Iacute Icircumflex Idieresis Eth Ntilde Ograve Oacute Ocircumflex Otilde Odieresis " +
        "multiply Oslash Ugrave Uacute Ucircumflex Udieresis Yacute Thorn germandbls agrave aacute acircumflex " +
        "atilde adieresis aring ae ccedilla egrave eacute ecircumflex edieresis igrave iacute icircumflex " +
        "idieresis eth ntilde ograve oacute ocircumflex otilde odieresis divide oslash ugrave uacute ucircumflex " +
        "udieresis yacute thorn ydieresis";

    /// <summary>
    ///     The Unicode values of the Windows code page 1252 characters from 0x80 to 0x9F; 0 marks an undefined code.
    /// </summary>
    private static readonly int[] Windows1252CodePoints =
    [
        0x20AC, 0, 0x201A, 0x0192, 0x201E, 0x2026, 0x2020, 0x2021, 0x02C6, 0x2030, 0x0160, 0x2039, 0x0152, 0, 0x017D, 0,
        0, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2013, 0x2014, 0x02DC, 0x2122, 0x0161, 0x203A, 0x0153, 0, 0x017E,
        0x0178,
    ];

    /// <summary>
    ///     The Greek characters that Symbol encodes under glyph names the Adobe Glyph List maps to other characters.
    /// </summary>
    private static readonly (int CodePoint, string GlyphName)[] SymbolGreekAliases =
    [
        (0x0394, "Delta"),
        (0x03A9, "Omega"),
        (0x03BC, "mu"),
    ];

    /// <summary>
    ///     WinAnsiEncoding, built on first use.
    /// </summary>
    private static readonly Lazy<StandardEncoding> WinAnsiEncoding = new(CreateWinAnsi);

    /// <summary>
    ///     StandardEncoding, built on first use from the Helvetica AFM file.
    /// </summary>
    private static readonly Lazy<StandardEncoding> StandardEncodingData = new(CreateStandard);

    /// <summary>
    ///     MacRomanEncoding, built on first use.
    /// </summary>
    private static readonly Lazy<StandardEncoding> MacRomanEncoding =
        new(() => CreateFromNameTable(BaseEncodingTables.MacRomanGlyphNames));

    /// <summary>
    ///     MacExpertEncoding, built on first use.
    /// </summary>
    private static readonly Lazy<StandardEncoding> MacExpertEncoding =
        new(() => CreateFromNameTable(BaseEncodingTables.MacExpertGlyphNames));

    /// <summary>
    ///     The Adobe Glyph List, read on first use.
    /// </summary>
    private static readonly Lazy<IReadOnlyDictionary<string, int>> AdobeGlyphListData =
        new(() => ParseGlyphList(FontDataResources.ReadText(FontDataResources.GlyphListFileName)));

    /// <summary>
    ///     The character-sequence entries of the Adobe Glyph List, read on first use.
    /// </summary>
    private static readonly Lazy<IReadOnlyDictionary<string, string>> AdobeGlyphListSequenceData =
        new(() => ParseGlyphListSequences(FontDataResources.ReadText(FontDataResources.GlyphListFileName)));

    /// <summary>
    ///     The ITC Zapf Dingbats Glyph List, read on first use.
    /// </summary>
    private static readonly Lazy<IReadOnlyDictionary<string, int>> ZapfDingbatsGlyphListData =
        new(() => ParseGlyphList(FontDataResources.ReadText(FontDataResources.ZapfDingbatsGlyphListFileName)));

    /// <summary>
    ///     Gets WinAnsiEncoding, the encoding the library uses for the 12 standard text fonts.
    /// </summary>
    public static StandardEncoding WinAnsi => WinAnsiEncoding.Value;

    /// <summary>
    ///     Gets StandardEncoding, Adobe's standard Latin-text encoding and the built-in encoding of the standard text
    ///     fonts, which a Type 1 font dictionary without <c>/Encoding</c> uses.
    /// </summary>
    /// <remarks>
    ///     Built from the character codes of the embedded Helvetica AFM file, whose encoding scheme is
    ///     AdobeStandardEncoding (149 codes); each glyph's character comes from the Adobe Glyph List.
    /// </remarks>
    public static StandardEncoding Standard => StandardEncodingData.Value;

    /// <summary>
    ///     Gets MacRomanEncoding (ISO 32000-2 Annex D), with each glyph's character from the Adobe Glyph List.
    /// </summary>
    public static StandardEncoding MacRoman => MacRomanEncoding.Value;

    /// <summary>
    ///     Gets MacExpertEncoding (ISO 32000-2 Annex D), with each glyph's character from the Adobe Glyph List.
    /// </summary>
    public static StandardEncoding MacExpert => MacExpertEncoding.Value;

    /// <summary>
    ///     Gets the Adobe Glyph List: glyph name to Unicode scalar value.
    /// </summary>
    public static IReadOnlyDictionary<string, int> AdobeGlyphList => AdobeGlyphListData.Value;

    /// <summary>
    ///     Gets the Adobe Glyph List entries that map a glyph name to a sequence of several characters (such as the
    ///     Hebrew presentation forms with points), as text.
    /// </summary>
    public static IReadOnlyDictionary<string, string> AdobeGlyphListSequences => AdobeGlyphListSequenceData.Value;

    /// <summary>
    ///     Gets the ITC Zapf Dingbats Glyph List: ZapfDingbats glyph name to Unicode scalar value.
    /// </summary>
    public static IReadOnlyDictionary<string, int> ZapfDingbatsGlyphList => ZapfDingbatsGlyphListData.Value;

    /// <summary>
    ///     Creates the built-in encoding of the Symbol font from its glyph names per code.
    /// </summary>
    /// <param name="codeNames">The glyph name of each encoded code, from the font metrics; must not be null.</param>
    /// <returns>The encoding, with the Greek aliases added.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="codeNames"/> is null.</exception>
    public static StandardEncoding CreateSymbol(IReadOnlyDictionary<int, string> codeNames) =>
        CreateBuiltIn(codeNames, name => AdobeGlyphList.TryGetValue(name, out var value) ? value : null, SymbolGreekAliases);

    /// <summary>
    ///     Creates the built-in encoding of the ZapfDingbats font from its glyph names per code.
    /// </summary>
    /// <param name="codeNames">The glyph name of each encoded code, from the font metrics; must not be null.</param>
    /// <returns>The encoding.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="codeNames"/> is null.</exception>
    public static StandardEncoding CreateZapfDingbats(IReadOnlyDictionary<int, string> codeNames) =>
        CreateBuiltIn(
            codeNames,
            name => ZapfDingbatsGlyphList.TryGetValue(name, out var value) || AdobeGlyphList.TryGetValue(name, out value)
                ? value
                : null,
            []);

    /// <summary>
    ///     Creates a built-in encoding from the glyph names per code and a glyph name to Unicode mapping.
    /// </summary>
    /// <remarks>
    ///     When two codes show the same character, the lower code is used to encode it. Aliases map further
    ///     characters to the code of a glyph name; an alias whose glyph is not encoded is ignored.
    /// </remarks>
    /// <param name="codeNames">The glyph name of each encoded code; codes outside 0 to 255 are ignored.</param>
    /// <param name="toUnicode">Returns the Unicode scalar value of a glyph name, or null when it has none.</param>
    /// <param name="aliases">Further characters and the glyph names that show them.</param>
    /// <returns>The encoding.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static StandardEncoding CreateBuiltIn(
        IReadOnlyDictionary<int, string> codeNames,
        Func<string, int?> toUnicode,
        IReadOnlyList<(int CodePoint, string GlyphName)> aliases)
    {
        ArgumentNullException.ThrowIfNull(codeNames);
        ArgumentNullException.ThrowIfNull(toUnicode);
        ArgumentNullException.ThrowIfNull(aliases);

        // Place each glyph name at its code
        var glyphNames = new string?[256];
        foreach (var (code, name) in codeNames)
        {
            if (code is >= 0 and < 256)
            {
                glyphNames[code] = name;
            }
        }

        // Map each glyph's character to its code, lowest code first, then add the aliases
        var codes = new Dictionary<int, byte>();
        for (var code = 0; code < glyphNames.Length; code++)
        {
            if (glyphNames[code] is { } name && toUnicode(name) is { } codePoint)
            {
                codes.TryAdd(codePoint, (byte)code);
            }
        }

        foreach (var (codePoint, glyphName) in aliases)
        {
            var code = Array.IndexOf(glyphNames, glyphName);
            if (code >= 0)
            {
                codes.TryAdd(codePoint, (byte)code);
            }
        }

        return new StandardEncoding(glyphNames, codes);
    }

    /// <summary>
    ///     Parses a glyph list in the Adobe Glyph List format.
    /// </summary>
    /// <remarks>
    ///     Each line is a glyph name and its Unicode value as hexadecimal digits, separated by a semicolon; lines
    ///     starting with <c>#</c> are comments. Entries that map a name to a sequence of several characters are
    ///     skipped, because a single-byte font code shows a single character. When a name appears twice, the first
    ///     entry is kept.
    /// </remarks>
    /// <param name="text">The glyph list text; must not be null.</param>
    /// <returns>The glyph name to Unicode scalar value mapping.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a line is not a name and hexadecimal values separated by a semicolon, or a value is not a
    ///     Unicode scalar value; the message names the line.
    /// </exception>
    public static IReadOnlyDictionary<string, int> ParseGlyphList(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // Keep the single-character entries, the first of a duplicated name winning
        var glyphList = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (name, values) in ReadGlyphListEntries(text))
        {
            if (values.Length == 1)
            {
                glyphList.TryAdd(name, values[0]);
            }
        }

        return glyphList;
    }

    /// <summary>
    ///     Parses the character-sequence entries of a glyph list in the Adobe Glyph List format.
    /// </summary>
    /// <remarks>
    ///     The counterpart of <see cref="ParseGlyphList"/> for decoding: a glyph name that stands for several
    ///     characters (for example <c>dalethatafpatah</c>, U+05D3 U+05B2) decodes to all of them. Entries of one
    ///     character are skipped; when a name appears twice, the first entry is kept.
    /// </remarks>
    /// <param name="text">The glyph list text; must not be null.</param>
    /// <returns>The glyph name to text mapping.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a line is not a name and hexadecimal values separated by a semicolon, or a value is not a
    ///     Unicode scalar value; the message names the line.
    /// </exception>
    public static IReadOnlyDictionary<string, string> ParseGlyphListSequences(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var sequences = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, values) in ReadGlyphListEntries(text))
        {
            if (values.Length > 1)
            {
                sequences.TryAdd(name, string.Concat(values.Select(char.ConvertFromUtf32)));
            }
        }

        return sequences;
    }

    /// <summary>
    ///     Reads the entries of a glyph list in the Adobe Glyph List format, in file order.
    /// </summary>
    /// <param name="text">The glyph list text.</param>
    /// <returns>Each entry's glyph name and Unicode values.</returns>
    /// <exception cref="PdfFormatException">Thrown when a line is malformed; the message names the line.</exception>
    private static List<(string Name, int[] Values)> ReadGlyphListEntries(string text)
    {
        var entries = new List<(string Name, int[] Values)>();
        var lines = text.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            // Skip blank lines and comments
            var line = lines[index].Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            // Split the name from its values, each a hexadecimal Unicode scalar value
            var parts = line.Split(';');
            var values = parts.Length == 2
                ? parts[1].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                : [];
            var parsed = new int[values.Length];
            var valid = parts.Length == 2 && parts[0].Length > 0 && values.Length > 0;
            for (var position = 0; valid && position < values.Length; position++)
            {
                valid = int.TryParse(values[position], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out parsed[position]) &&
                        Rune.IsValid(parsed[position]);
            }

            if (!valid)
            {
                throw new PdfFormatException(
                    string.Create(CultureInfo.InvariantCulture, $"The glyph list is malformed at line {index + 1}."))
                {
                    Code = PdfErrorCodes.FontProgramInvalid,
                };
            }

            entries.Add((parts[0], parsed));
        }

        return entries;
    }

    /// <summary>
    ///     Builds StandardEncoding from the character codes of the Helvetica AFM file.
    /// </summary>
    /// <returns>The encoding.</returns>
    /// <exception cref="PdfFormatException">Thrown when the embedded data is corrupt.</exception>
    private static StandardEncoding CreateStandard()
    {
        var afm = AfmParser.Parse(FontDataResources.ReadText("Helvetica.afm"));
        var codeNames = new Dictionary<int, string>();
        foreach (var character in afm.Characters.Where(character => character.Code >= 0))
        {
            codeNames.TryAdd(character.Code, character.Name);
        }

        return CreateBuiltIn(codeNames, LookUpAdobeGlyphList, []);
    }

    /// <summary>
    ///     Builds an encoding from a table of glyph names for the codes 0x20 to 0xFF.
    /// </summary>
    /// <param name="names">The space-separated names; <c>-</c> leaves a code undefined.</param>
    /// <returns>The encoding, each glyph's character from the Adobe Glyph List.</returns>
    private static StandardEncoding CreateFromNameTable(string names)
    {
        var glyphNames = new string?[256];
        PlaceNames(glyphNames, 0x20, names);
        var codeNames = new Dictionary<int, string>();
        for (var code = 0; code < glyphNames.Length; code++)
        {
            if (glyphNames[code] is { } name)
            {
                codeNames.Add(code, name);
            }
        }

        return CreateBuiltIn(codeNames, LookUpAdobeGlyphList, []);
    }

    /// <summary>
    ///     Looks a glyph name up in the Adobe Glyph List.
    /// </summary>
    /// <param name="name">The glyph name.</param>
    /// <returns>The Unicode scalar value, or null when the list has no single-character entry for the name.</returns>
    private static int? LookUpAdobeGlyphList(string name) =>
        AdobeGlyphList.TryGetValue(name, out var value) ? value : null;

    /// <summary>
    ///     Builds WinAnsiEncoding from the glyph name tables.
    /// </summary>
    /// <returns>The encoding.</returns>
    private static StandardEncoding CreateWinAnsi()
    {
        // Place the three ranges of glyph names at their codes
        var glyphNames = new string?[256];
        PlaceNames(glyphNames, 0x20, AsciiGlyphNames);
        PlaceNames(glyphNames, 0x80, Windows1252GlyphNames);
        PlaceNames(glyphNames, 0xA0, Latin1GlyphNames);

        // Each defined code shows its own Unicode value, except the code page 1252 range
        var codes = new Dictionary<int, byte>();
        for (var code = 0; code < glyphNames.Length; code++)
        {
            if (glyphNames[code] is not null)
            {
                var codePoint = code is >= 0x80 and <= 0x9F ? Windows1252CodePoints[code - 0x80] : code;
                codes.Add(codePoint, (byte)code);
            }
        }

        return new StandardEncoding(glyphNames, codes);
    }

    /// <summary>
    ///     Places space-separated glyph names at consecutive codes; <c>-</c> leaves a code undefined.
    /// </summary>
    /// <param name="glyphNames">The table to fill.</param>
    /// <param name="firstCode">The code of the first name.</param>
    /// <param name="names">The names.</param>
    private static void PlaceNames(string?[] glyphNames, int firstCode, string names)
    {
        var code = firstCode;
        foreach (var name in names.Split(' '))
        {
            glyphNames[code++] = name == "-" ? null : name;
        }
    }
}

/// <summary>
///     A single-byte font encoding: the glyph name of each code and the code of each Unicode character.
/// </summary>
/// <remarks>
///     The glyph names select the widths and kerning pairs from the font metrics; the character mapping turns text
///     into codes. Instances are immutable and thread-safe.
/// </remarks>
internal sealed class StandardEncoding
{
    /// <summary>
    ///     The glyph name of each code from 0 to 255, or null for an undefined code.
    /// </summary>
    private readonly string?[] _glyphNames;

    /// <summary>
    ///     The code of each Unicode scalar value the encoding covers.
    /// </summary>
    private readonly Dictionary<int, byte> _codes;

    /// <summary>
    ///     Initializes a new instance of the <see cref="StandardEncoding"/> class.
    /// </summary>
    /// <param name="glyphNames">The glyph name of each of the 256 codes, or null; copied.</param>
    /// <param name="codes">The code of each Unicode scalar value; copied.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="glyphNames"/> does not have 256 entries.</exception>
    public StandardEncoding(string?[] glyphNames, IReadOnlyDictionary<int, byte> codes)
    {
        ArgumentNullException.ThrowIfNull(glyphNames);
        ArgumentNullException.ThrowIfNull(codes);
        if (glyphNames.Length != 256)
        {
            throw new ArgumentException("An encoding has exactly 256 codes.", nameof(glyphNames));
        }

        _glyphNames = (string?[])glyphNames.Clone();
        _codes = new Dictionary<int, byte>(codes);
    }

    /// <summary>
    ///     Gets the glyph name of a code.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>The glyph name, or null when the code is undefined or outside 0 to 255.</returns>
    public string? GetGlyphName(int code) => code is >= 0 and < 256 ? _glyphNames[code] : null;

    /// <summary>
    ///     Gets the code that shows a Unicode character.
    /// </summary>
    /// <param name="codePoint">The Unicode scalar value.</param>
    /// <param name="code">The code when the encoding covers the character; otherwise 0.</param>
    /// <returns><see langword="true"/> when the encoding covers the character.</returns>
    public bool TryGetCode(int codePoint, out byte code) => _codes.TryGetValue(codePoint, out code);
}
