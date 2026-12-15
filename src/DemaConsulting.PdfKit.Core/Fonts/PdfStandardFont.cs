using System.Diagnostics.CodeAnalysis;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One of the 14 standard fonts that every PDF reader provides, used without embedding a font program.
/// </summary>
/// <remarks>
///     <para>
///         Each standard font has exactly one instance, available through the static properties (such as
///         <see cref="Helvetica"/>) or <see cref="Get"/>. Its metrics, glyph widths, and kerning pairs come from
///         Adobe's Core14 AFM files, embedded unmodified (stored compressed) in the library, and are loaded once, on
///         the first use of the font's metrics or text members.
///     </para>
///     <para>
///         The 12 text fonts (Helvetica, Times, and Courier families) encode text with WinAnsiEncoding, which covers
///         the Windows code page 1252 character set (Latin-1 plus the euro sign, curly quotes, dashes, and a few
///         more). Symbol and ZapfDingbats use their built-in encodings, so text for them is written with the Unicode
///         characters their glyphs show (for example U+03B1 for Symbol's alpha and U+2701 for the first
///         ZapfDingbats scissors). The substitute for characters the font cannot encode is the question mark, or the space for
///         ZapfDingbats, which has no question mark.
///     </para>
///     <para>
///         A document refers to the font through a font dictionary of subtype <c>Type1</c> naming the font, with
///         <c>/Encoding /WinAnsiEncoding</c> for the text fonts and no encoding for Symbol and ZapfDingbats. No
///         <c>/Widths</c> array is written: ISO 32000-2 lets readers take the widths of the standard 14 fonts from
///         their own metrics, which are the same AFM data.
///     </para>
///     <para>
///         Where the AFM file of Symbol or ZapfDingbats states no ascender, descender, cap height, or x-height, the
///         metrics use the top and bottom of the font bounding box as ascent and descent, the ascent as cap height,
///         and 0 as x-height. Instances are immutable and thread-safe; loading is synchronized.
///     </para>
/// </remarks>
public sealed class PdfStandardFont : PdfFont
{
    /// <summary>
    ///     The PostScript name of each standard font, indexed by <see cref="PdfStandardFontName"/>.
    /// </summary>
    private static readonly string[] BaseFontNames =
    [
        "Helvetica", "Helvetica-Bold", "Helvetica-Oblique", "Helvetica-BoldOblique",
        "Times-Roman", "Times-Bold", "Times-Italic", "Times-BoldItalic",
        "Courier", "Courier-Bold", "Courier-Oblique", "Courier-BoldOblique",
        "Symbol", "ZapfDingbats",
    ];

    /// <summary>
    ///     The name <c>Font</c>, the type of a font dictionary.
    /// </summary>
    private static readonly PdfName FontTypeName = new("Font");

    /// <summary>
    ///     The name <c>Type1</c>, the subtype of a standard font's dictionary.
    /// </summary>
    private static readonly PdfName Type1Name = new("Type1");

    /// <summary>
    ///     The name <c>BaseFont</c>, the key of the font's PostScript name.
    /// </summary>
    private static readonly PdfName BaseFontKey = new("BaseFont");

    /// <summary>
    ///     The name <c>Encoding</c>, the key of the font's encoding.
    /// </summary>
    private static readonly PdfName EncodingKey = new("Encoding");

    /// <summary>
    ///     The name <c>WinAnsiEncoding</c>, the encoding of the text fonts.
    /// </summary>
    private static readonly PdfName WinAnsiEncodingName = new("WinAnsiEncoding");

    /// <summary>
    ///     The family names documents use for the standard fonts, each mapped to the regular face of its family
    ///     (Symbol and ZapfDingbats have one face); compared without regard to case.
    /// </summary>
    private static readonly Dictionary<string, PdfStandardFontName> FamilyAliases =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Helvetica"] = PdfStandardFontName.Helvetica,
            ["Arial"] = PdfStandardFontName.Helvetica,
            ["Times"] = PdfStandardFontName.TimesRoman,
            ["TimesRoman"] = PdfStandardFontName.TimesRoman,
            ["TimesNewRoman"] = PdfStandardFontName.TimesRoman,
            ["Courier"] = PdfStandardFontName.Courier,
            ["CourierNew"] = PdfStandardFontName.Courier,
            ["Symbol"] = PdfStandardFontName.Symbol,
            ["ZapfDingbats"] = PdfStandardFontName.ZapfDingbats,
            ["Dingbats"] = PdfStandardFontName.ZapfDingbats,
        };

    /// <summary>
    ///     The style names documents append to a family name, each mapped to the offset of its face from the regular
    ///     face (regular, bold, italic, bold italic); compared without regard to case.
    /// </summary>
    private static readonly Dictionary<string, int> StyleOffsets = new(StringComparer.OrdinalIgnoreCase)
    {
        [string.Empty] = 0,
        ["Roman"] = 0,
        ["Regular"] = 0,
        ["Normal"] = 0,
        ["Bold"] = 1,
        ["Italic"] = 2,
        ["Oblique"] = 2,
        ["BoldItalic"] = 3,
        ["BoldOblique"] = 3,
    };

    /// <summary>
    ///     The single instance of each standard font, indexed by <see cref="PdfStandardFontName"/>.
    /// </summary>
    private static readonly PdfStandardFont[] Fonts =
        [.. Enum.GetValues<PdfStandardFontName>().Select(name => new PdfStandardFont(name))];

    /// <summary>
    ///     The font's metrics, widths, encoding, and kerning, loaded on first use.
    /// </summary>
    private readonly Lazy<FontData> _data;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfStandardFont"/> class.
    /// </summary>
    /// <param name="name">The standard font.</param>
    private PdfStandardFont(PdfStandardFontName name)
    {
        Name = name;
        BaseFontName = BaseFontNames[(int)name];
        _data = new Lazy<FontData>(() => FontData.Load(this), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>
    ///     Gets the Helvetica font.
    /// </summary>
    public static PdfStandardFont Helvetica => Fonts[(int)PdfStandardFontName.Helvetica];

    /// <summary>
    ///     Gets the Helvetica Bold font.
    /// </summary>
    public static PdfStandardFont HelveticaBold => Fonts[(int)PdfStandardFontName.HelveticaBold];

    /// <summary>
    ///     Gets the Helvetica Oblique font.
    /// </summary>
    public static PdfStandardFont HelveticaOblique => Fonts[(int)PdfStandardFontName.HelveticaOblique];

    /// <summary>
    ///     Gets the Helvetica Bold Oblique font.
    /// </summary>
    public static PdfStandardFont HelveticaBoldOblique => Fonts[(int)PdfStandardFontName.HelveticaBoldOblique];

    /// <summary>
    ///     Gets the Times Roman font.
    /// </summary>
    public static PdfStandardFont TimesRoman => Fonts[(int)PdfStandardFontName.TimesRoman];

    /// <summary>
    ///     Gets the Times Bold font.
    /// </summary>
    public static PdfStandardFont TimesBold => Fonts[(int)PdfStandardFontName.TimesBold];

    /// <summary>
    ///     Gets the Times Italic font.
    /// </summary>
    public static PdfStandardFont TimesItalic => Fonts[(int)PdfStandardFontName.TimesItalic];

    /// <summary>
    ///     Gets the Times Bold Italic font.
    /// </summary>
    public static PdfStandardFont TimesBoldItalic => Fonts[(int)PdfStandardFontName.TimesBoldItalic];

    /// <summary>
    ///     Gets the Courier font.
    /// </summary>
    public static PdfStandardFont Courier => Fonts[(int)PdfStandardFontName.Courier];

    /// <summary>
    ///     Gets the Courier Bold font.
    /// </summary>
    public static PdfStandardFont CourierBold => Fonts[(int)PdfStandardFontName.CourierBold];

    /// <summary>
    ///     Gets the Courier Oblique font.
    /// </summary>
    public static PdfStandardFont CourierOblique => Fonts[(int)PdfStandardFontName.CourierOblique];

    /// <summary>
    ///     Gets the Courier Bold Oblique font.
    /// </summary>
    public static PdfStandardFont CourierBoldOblique => Fonts[(int)PdfStandardFontName.CourierBoldOblique];

    /// <summary>
    ///     Gets the Symbol font.
    /// </summary>
    public static PdfStandardFont Symbol => Fonts[(int)PdfStandardFontName.Symbol];

    /// <summary>
    ///     Gets the ZapfDingbats font.
    /// </summary>
    public static PdfStandardFont ZapfDingbats => Fonts[(int)PdfStandardFontName.ZapfDingbats];

    /// <summary>
    ///     Gets which standard font this is.
    /// </summary>
    public PdfStandardFontName Name { get; }

    /// <inheritdoc/>
    public override string BaseFontName { get; }

    /// <inheritdoc/>
    /// <remarks>
    ///     Loads the font's data on first use.
    /// </remarks>
    public override PdfFontMetrics Metrics => _data.Value.Metrics;

    /// <summary>
    ///     Gets a value indicating whether the font uses its built-in encoding (Symbol and ZapfDingbats) rather than
    ///     WinAnsiEncoding.
    /// </summary>
    internal bool IsSymbolic => Name is PdfStandardFontName.Symbol or PdfStandardFontName.ZapfDingbats;

    /// <inheritdoc/>
    internal override PdfGlyph SubstituteGlyph => _data.Value.Substitute;

    /// <summary>
    ///     Gets the instance of a standard font by name.
    /// </summary>
    /// <remarks>
    ///     Lets callers select a font from data, such as a style setting, without a switch over the properties.
    /// </remarks>
    /// <param name="name">The standard font.</param>
    /// <returns>The single instance of that font; the same instance on every call.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="name"/> is not defined.</exception>
    public static PdfStandardFont Get(PdfStandardFontName name) =>
        Enum.IsDefined(name)
            ? Fonts[(int)name]
            : throw new ArgumentOutOfRangeException(nameof(name), name, "The standard font name is not defined.");

    /// <summary>
    ///     Finds the standard font a font name refers to, including the common aliases documents use.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Documents often name a standard font by an alias instead of its PostScript name, and readers substitute
    ///         the standard font for it (ISO 32000-2 §9.6.2.2 leaves the substitution to the reader). The name matches
    ///         when it is one of the 14 PostScript names, or when it is a family name followed by an optional style,
    ///         separated by a comma or a hyphen:
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description>Families: <c>Helvetica</c> and <c>Arial</c> (Helvetica); <c>Times</c>,
    ///         <c>TimesRoman</c>, and <c>TimesNewRoman</c> (Times); <c>Courier</c> and <c>CourierNew</c> (Courier);
    ///         <c>Symbol</c>; and <c>ZapfDingbats</c> and <c>Dingbats</c>. Spaces are ignored, case is not, and a
    ///         trailing <c>MT</c>, <c>PS</c>, or <c>PSMT</c> (as in <c>ArialMT</c> or <c>TimesNewRomanPSMT</c>) is
    ///         dropped.</description></item>
    ///         <item><description>Styles: none, <c>Roman</c>, <c>Regular</c>, <c>Normal</c>, <c>Bold</c>,
    ///         <c>Italic</c>, <c>Oblique</c>, <c>BoldItalic</c>, and <c>BoldOblique</c>, also with a trailing
    ///         <c>MT</c>. Symbol and ZapfDingbats accept any style, since they have one face.</description></item>
    ///     </list>
    ///     <para>
    ///         So <c>Arial,Bold</c>, <c>Arial-BoldMT</c>, and <c>Helvetica,Bold</c> all find Helvetica-Bold. A subset
    ///         tag (<c>ABCDEF+</c>) is not removed; callers strip it first. Pure and thread-safe.
    ///     </para>
    /// </remarks>
    /// <param name="name">The font name, such as a font dictionary's <c>/BaseFont</c>; must not be null.</param>
    /// <param name="font">The standard font when found; otherwise null.</param>
    /// <returns><see langword="true"/> when the name refers to a standard font.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is null.</exception>
    public static bool TryGetByName(string name, [NotNullWhen(true)] out PdfStandardFont? font)
    {
        ArgumentNullException.ThrowIfNull(name);

        // The exact PostScript names come first
        var exact = Array.IndexOf(BaseFontNames, name);
        if (exact >= 0)
        {
            font = Fonts[exact];
            return true;
        }

        // Otherwise split the name into family and style and look both up
        var compact = name.Replace(" ", string.Empty, StringComparison.Ordinal);
        var separator = compact.IndexOfAny([',', '-']);
        var family = StripMtSuffix(separator >= 0 ? compact[..separator] : compact);
        var style = StripMtSuffix(separator >= 0 ? compact[(separator + 1)..] : string.Empty);
        font = FindByFamilyAndStyle(family, style);
        return font is not null;
    }

    /// <summary>
    ///     Gets the width of a glyph of the font by glyph name, as the AFM file states it.
    /// </summary>
    /// <remarks>
    ///     Lets readers of existing documents find the width of a code whose encoding maps it to a glyph name, when
    ///     the font dictionary names a standard font without stating widths. Loads the font's data on first use.
    /// </remarks>
    /// <param name="glyphName">The glyph name; must not be null.</param>
    /// <param name="width">The width in glyph space units (1/1000 of the font size); 0 when not found.</param>
    /// <returns><see langword="true"/> when the font has the glyph.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="glyphName"/> is null.</exception>
    /// <exception cref="PdfFormatException">Thrown when the embedded data is corrupt.</exception>
    internal bool TryGetGlyphWidth(string glyphName, out double width)
    {
        ArgumentNullException.ThrowIfNull(glyphName);

        var found = _data.Value.WidthsByName.TryGetValue(glyphName, out var units);
        width = units;
        return found;
    }

    /// <summary>
    ///     Gets the font's built-in encoding: the AFM encoding of Symbol and ZapfDingbats, and StandardEncoding for the
    ///     text fonts.
    /// </summary>
    /// <remarks>
    ///     This is the encoding a font dictionary naming the font without <c>/Encoding</c> uses, unlike the
    ///     WinAnsiEncoding the library writes for the text fonts. Loads the font's data on first use.
    /// </remarks>
    /// <returns>The encoding.</returns>
    /// <exception cref="PdfFormatException">Thrown when the embedded data is corrupt.</exception>
    internal StandardEncoding GetBuiltInEncoding() => IsSymbolic ? _data.Value.Encoding : StandardEncodings.Standard;

    /// <summary>
    ///     Removes a trailing <c>PSMT</c>, <c>MT</c>, or <c>PS</c> from a family or style name.
    /// </summary>
    /// <param name="value">The name part.</param>
    /// <returns>The name part without the suffix.</returns>
    private static string StripMtSuffix(string value)
    {
        ReadOnlySpan<string> suffixes = ["PSMT", "MT", "PS"];
        foreach (var suffix in suffixes)
        {
            if (value.Length > suffix.Length && value.EndsWith(suffix, StringComparison.Ordinal))
            {
                return value[..^suffix.Length];
            }
        }

        return value;
    }

    /// <summary>
    ///     Finds the standard font of a family alias and style.
    /// </summary>
    /// <param name="family">The family name, without spaces or <c>MT</c> suffix.</param>
    /// <param name="style">The style, possibly empty.</param>
    /// <returns>The standard font, or null when the family or style is not recognized.</returns>
    private static PdfStandardFont? FindByFamilyAndStyle(string family, string style)
    {
        // Map the family to the regular face of its standard family; the single-face fonts ignore the style
        if (!FamilyAliases.TryGetValue(family, out var regular))
        {
            return null;
        }

        if (regular is PdfStandardFontName.Symbol or PdfStandardFontName.ZapfDingbats)
        {
            return Fonts[(int)regular];
        }

        // The three text families list their faces as regular, bold, italic, and bold italic
        return StyleOffsets.TryGetValue(style, out var offset) ? Fonts[(int)regular + offset] : null;
    }

    /// <inheritdoc/>
    internal override bool TryMapCodePoint(int codePoint, out PdfGlyph glyph)
    {
        // A character maps when the encoding covers it and the font has a glyph at that code
        var data = _data.Value;
        if (data.Encoding.TryGetCode(codePoint, out var code) && data.HasGlyph[code])
        {
            glyph = new PdfGlyph(code, 1, data.Widths[code]);
            return true;
        }

        glyph = default;
        return false;
    }

    /// <inheritdoc/>
    internal override double GetKerning(PdfGlyph left, PdfGlyph right) =>
        _data.Value.Kerning.TryGetValue(KerningKey(left.Code, right.Code), out var adjustment) ? adjustment : 0.0;

    /// <inheritdoc/>
    /// <remarks>
    ///     Adds <c>&lt;&lt;/Type /Font /Subtype /Type1 /BaseFont /{name} /Encoding /WinAnsiEncoding&gt;&gt;</c> (no
    ///     <c>/Encoding</c> for Symbol and ZapfDingbats) and returns a resource that records nothing, because a
    ///     standard font embeds nothing. Does not load the font's metrics.
    /// </remarks>
    internal override PdfFontResource CreateResource(Func<PdfObject, PdfReference> addObject)
    {
        ArgumentNullException.ThrowIfNull(addObject);

        // Build the font dictionary that names the font and, for the text fonts, its encoding
        var dictionary = new PdfDictionary
        {
            [PdfNames.Type] = FontTypeName,
            [PdfNames.Subtype] = Type1Name,
            [BaseFontKey] = new PdfName(BaseFontName),
        };
        if (!IsSymbolic)
        {
            dictionary[EncodingKey] = WinAnsiEncodingName;
        }

        return new PdfFontResource(addObject(dictionary));
    }

    /// <summary>
    ///     Computes the key of a code pair in the kerning table.
    /// </summary>
    /// <param name="left">The code of the first glyph.</param>
    /// <param name="right">The code of the second glyph.</param>
    /// <returns>The key.</returns>
    private static int KerningKey(uint left, uint right) => (int)((left << 8) | right);

    /// <summary>
    ///     Converts an AFM width or kerning value into the whole font units that the per-font tables store.
    /// </summary>
    /// <remarks>
    ///     The Core14 AFM files state every width and kerning value as a whole number of 1/1000 text space units,
    ///     so the tables store them as <see cref="short"/> values, a quarter of the memory of <see cref="double"/>
    ///     values; they are widened to <see cref="double"/> where they are used. A fraction, a value outside the
    ///     <see cref="short"/> range, or a value that is not a number can only come from corrupt data. Pure and
    ///     thread-safe.
    /// </remarks>
    /// <param name="value">The value from the AFM file.</param>
    /// <returns>The same value as a <see cref="short"/>.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when <paramref name="value"/> is not a whole number from -32,768 to 32,767.
    /// </exception>
    internal static short ToFontUnits(double value) =>
        double.IsInteger(value) && value is >= short.MinValue and <= short.MaxValue
            ? (short)value
            : throw new PdfFormatException($"The font metric value {value} is not a whole number of font units.") { Code = PdfErrorCodes.FontProgramInvalid };

    /// <summary>
    ///     The data of one standard font, derived from its AFM file and encoding.
    /// </summary>
    /// <remarks>
    ///     Immutable once loaded; shared by every thread that uses the font.
    /// </remarks>
    private sealed class FontData
    {
        /// <summary>
        ///     Gets the font-wide metrics.
        /// </summary>
        public required PdfFontMetrics Metrics { get; init; }

        /// <summary>
        ///     Gets the encoding that maps characters to codes.
        /// </summary>
        public required StandardEncoding Encoding { get; init; }

        /// <summary>
        ///     Gets the width of the glyph at each code, in whole font units; 0 where there is none.
        /// </summary>
        public required short[] Widths { get; init; }

        /// <summary>
        ///     Gets the width of each glyph of the AFM file by glyph name, in whole font units.
        /// </summary>
        public required Dictionary<string, short> WidthsByName { get; init; }

        /// <summary>
        ///     Gets whether the font has a glyph at each code.
        /// </summary>
        public required bool[] HasGlyph { get; init; }

        /// <summary>
        ///     Gets the kerning adjustment of each kerned code pair, in whole font units, keyed by
        ///     <see cref="KerningKey"/>.
        /// </summary>
        public required Dictionary<int, short> Kerning { get; init; }

        /// <summary>
        ///     Gets the glyph that replaces characters the font cannot encode.
        /// </summary>
        public required PdfGlyph Substitute { get; init; }

        /// <summary>
        ///     Loads the data of a standard font from its embedded AFM file.
        /// </summary>
        /// <param name="font">The font.</param>
        /// <returns>The data.</returns>
        /// <exception cref="PdfFormatException">Thrown when the embedded data is corrupt.</exception>
        public static FontData Load(PdfStandardFont font)
        {
            // Read the metrics and select the encoding: WinAnsi for text fonts, built in for the symbolic fonts
            var afm = AfmParser.Parse(FontDataResources.ReadText(font.BaseFontName + ".afm"));
            var codeNames = afm.Characters.Where(c => c.Code >= 0).ToDictionary(c => c.Code, c => c.Name);
            var encoding = font.Name switch
            {
                PdfStandardFontName.Symbol => StandardEncodings.CreateSymbol(codeNames),
                PdfStandardFontName.ZapfDingbats => StandardEncodings.CreateZapfDingbats(codeNames),
                _ => StandardEncodings.WinAnsi,
            };

            // Look up each code's width by its glyph name, since AFM codes follow another encoding
            var widthsByName = new Dictionary<string, short>(StringComparer.Ordinal);
            foreach (var character in afm.Characters)
            {
                widthsByName.TryAdd(character.Name, ToFontUnits(character.Width));
            }

            var widths = new short[256];
            var hasGlyph = new bool[256];
            var codesByName = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            for (var code = 0; code < 256; code++)
            {
                if (encoding.GetGlyphName(code) is { } name && widthsByName.TryGetValue(name, out var width))
                {
                    widths[code] = width;
                    hasGlyph[code] = true;
                    if (!codesByName.TryGetValue(name, out var codes))
                    {
                        codes = [];
                        codesByName.Add(name, codes);
                    }

                    codes.Add(code);
                }
            }

            return new FontData
            {
                Metrics = CreateMetrics(afm),
                Encoding = encoding,
                Widths = widths,
                WidthsByName = widthsByName,
                HasGlyph = hasGlyph,
                Kerning = CreateKerning(afm, codesByName),
                Substitute = CreateSubstitute(encoding, widths, hasGlyph),
            };
        }

        /// <summary>
        ///     Converts the AFM global values into font metrics, deriving the values the file does not state.
        /// </summary>
        /// <param name="afm">The AFM metrics.</param>
        /// <returns>The font metrics.</returns>
        private static PdfFontMetrics CreateMetrics(AfmFontMetrics afm)
        {
            var box = afm.FontBoundingBox;
            var ascent = afm.Ascender ?? box.Top;
            return new PdfFontMetrics
            {
                Ascent = ascent,
                Descent = afm.Descender ?? box.Bottom,
                CapHeight = afm.CapHeight ?? ascent,
                XHeight = afm.XHeight ?? 0.0,
                BoundingBox = new PdfRectangle(box.Left, box.Bottom, box.Right, box.Top),
                ItalicAngle = afm.ItalicAngle,
                IsFixedPitch = afm.IsFixedPitch,
                UnderlinePosition = afm.UnderlinePosition,
                UnderlineThickness = afm.UnderlineThickness,
            };
        }

        /// <summary>
        ///     Converts the AFM kerning pairs, given by glyph name, into adjustments per code pair.
        /// </summary>
        /// <remarks>
        ///     A glyph at several codes (such as <c>space</c> at 0x20 and 0xA0 in WinAnsiEncoding) is kerned at every
        ///     one of them; pairs of glyphs the encoding does not reach are dropped.
        /// </remarks>
        /// <param name="afm">The AFM metrics.</param>
        /// <param name="codesByName">The codes of each encoded glyph name.</param>
        /// <returns>The kerning table.</returns>
        private static Dictionary<int, short> CreateKerning(AfmFontMetrics afm, Dictionary<string, List<int>> codesByName)
        {
            var kerning = new Dictionary<int, short>();
            foreach (var pair in afm.KernPairs)
            {
                if (!codesByName.TryGetValue(pair.Left, out var leftCodes) ||
                    !codesByName.TryGetValue(pair.Right, out var rightCodes))
                {
                    continue;
                }

                foreach (var left in leftCodes)
                {
                    foreach (var right in rightCodes)
                    {
                        kerning[KerningKey((uint)left, (uint)right)] = ToFontUnits(pair.Adjustment);
                    }
                }
            }

            return kerning;
        }

        /// <summary>
        ///     Selects the substitute glyph: the question mark, or the space when the font has no question mark.
        /// </summary>
        /// <param name="encoding">The font's encoding.</param>
        /// <param name="widths">The width at each code.</param>
        /// <param name="hasGlyph">Whether the font has a glyph at each code.</param>
        /// <returns>The substitute glyph.</returns>
        /// <exception cref="PdfFormatException">Thrown when the font has neither glyph, which means corrupt data.</exception>
        private static PdfGlyph CreateSubstitute(StandardEncoding encoding, short[] widths, bool[] hasGlyph)
        {
            ReadOnlySpan<int> codePoints = ['?', ' '];
            foreach (var codePoint in codePoints)
            {
                if (encoding.TryGetCode(codePoint, out var code) && hasGlyph[code])
                {
                    return new PdfGlyph(code, 1, widths[code]);
                }
            }

            throw new PdfFormatException("The font metrics have neither a question mark nor a space glyph.") { Code = PdfErrorCodes.FontProgramInvalid };
        }
    }
}
