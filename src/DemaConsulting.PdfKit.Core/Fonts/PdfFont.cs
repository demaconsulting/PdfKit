using System.Globalization;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A font that page content can show text with: it encodes text into the font's character codes and measures it.
/// </summary>
/// <remarks>
///     <para>
///         The class is the common abstraction of every font kind the library supports: the standard 14 fonts
///         (<see cref="PdfStandardFont"/>), which use one-byte codes, and embedded TrueType and OpenType fonts
///         (<see cref="PdfEmbeddedFont"/>), which use two-byte glyph codes of a composite font. Text layout code
///         written against <see cref="PdfFont"/> works with every font. Only the library can derive from it.
///     </para>
///     <para>
///         Text is processed by Unicode scalar value: a surrogate pair is one character, so fonts that cover
///         characters outside the Basic Multilingual Plane can map them. Each character maps to one glyph through the
///         font's own character mapping; text is not shaped (no ligatures, contextual forms, or reordering). A
///         character the font cannot encode (an unpaired surrogate is never encodable) is handled as
///         <see cref="PdfUnmappableCharacterHandling"/> selects. Widths are reported in points for a given font size
///         and exclude the character spacing, word spacing, and horizontal scaling a content stream may apply.
///     </para>
///     <para>
///         Every font is immutable after construction and safe for concurrent use; a font instance is not tied to a
///         document and can be used in any number of documents.
///     </para>
/// </remarks>
public abstract class PdfFont
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFont"/> class.
    /// </summary>
    /// <remarks>
    ///     The constructor is private protected so that only the library's font kinds, whose codes and font dictionaries the
    ///     content building code understands, can exist.
    /// </remarks>
    private protected PdfFont()
    {
    }

    /// <summary>
    ///     Gets the PostScript name of the font, as written in the <c>/BaseFont</c> entry of its font dictionary
    ///     (for example <c>Helvetica-Bold</c>).
    /// </summary>
    public abstract string BaseFontName { get; }

    /// <summary>
    ///     Gets the font-wide metrics in glyph space units (1/1000 of the font size).
    /// </summary>
    public abstract PdfFontMetrics Metrics { get; }

    /// <summary>
    ///     Gets the glyph that replaces a character the font cannot encode when
    ///     <see cref="PdfUnmappableCharacterHandling.Substitute"/> is selected.
    /// </summary>
    internal abstract PdfGlyph SubstituteGlyph { get; }

    /// <summary>
    ///     Determines whether every character of a text can be encoded with this font.
    /// </summary>
    /// <remarks>
    ///     Lets callers choose another font, or warn, before drawing text that would otherwise be substituted or
    ///     rejected. Pure and thread-safe.
    /// </remarks>
    /// <param name="text">The text to check; must not be null. The empty text can always be encoded.</param>
    /// <returns><see langword="true"/> when no character of the text needs substitution.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public bool CanEncode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // Walk the text by Unicode scalar value and stop at the first character the font lacks
        for (var index = 0; index < text.Length;)
        {
            var codePoint = ReadCodePoint(text, index, out var length);
            if (!TryMapCodePoint(codePoint, out _))
            {
                return false;
            }

            index += length;
        }

        return true;
    }

    /// <summary>
    ///     Encodes a text into the character codes of this font, as a text-showing operator writes them.
    /// </summary>
    /// <remarks>
    ///     Each character is mapped to the font's code for it; codes are written with the font's code length,
    ///     most significant byte first (one byte per character for the standard fonts, two bytes holding the glyph
    ///     ID for embedded fonts). Pure and thread-safe.
    /// </remarks>
    /// <param name="text">The text to encode; must not be null.</param>
    /// <param name="handling">What to do with a character the font cannot encode; substitution by default.</param>
    /// <returns>A new array holding the codes; empty for the empty text.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="handling"/> is not defined.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="handling"/> is <see cref="PdfUnmappableCharacterHandling.Throw"/> and the text
    ///     holds a character the font cannot encode; the message names the character and its index.
    /// </exception>
    public byte[] Encode(string text, PdfUnmappableCharacterHandling handling = PdfUnmappableCharacterHandling.Substitute)
    {
        ArgumentNullException.ThrowIfNull(text);
        return GetCodeBytes(MapText(text, handling));
    }

    /// <summary>
    ///     Measures the advance width of a text drawn with this font at a font size.
    /// </summary>
    /// <remarks>
    ///     The width is the sum of the glyph widths, plus the kerning adjustments between neighboring glyphs when
    ///     <paramref name="kerning"/> is set, scaled by the font size. Characters the font cannot encode are measured
    ///     as the substitute glyph, matching what is drawn by default. Character spacing, word spacing, and
    ///     horizontal scaling set in a content stream are not included. Pure and thread-safe.
    /// </remarks>
    /// <param name="text">The text to measure; must not be null.</param>
    /// <param name="fontSize">The font size in points; must be finite. The result scales linearly with it.</param>
    /// <param name="kerning">
    ///     Whether to apply the font's kerning pairs: for an embedded font those of the <c>GPOS</c> <c>kern</c> feature
    ///     when it has one, otherwise those of its <c>kern</c> table; no shaping is done.
    /// </param>
    /// <returns>The width in points (text space units at the given size).</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="fontSize"/> is NaN or infinite.</exception>
    public double MeasureWidth(string text, double fontSize, bool kerning = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        ThrowIfNotFinite(fontSize);
        return MeasureGlyphs(MapText(text, PdfUnmappableCharacterHandling.Substitute), kerning) * fontSize / 1000.0;
    }

    /// <summary>
    ///     Gets the kerning adjustment between two neighboring characters drawn with this font at a font size.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The value is the exact adjustment <see cref="MeasureWidth"/> adds between the two characters when its
    ///         <c>kerning</c> argument is set, scaled by the font size: negative to move the characters closer (the
    ///         usual case), positive to move them apart, and 0 when the pair is not kerned. A character the font
    ///         cannot encode is looked up as the substitute glyph, matching what is measured and drawn by default.
    ///     </para>
    ///     <para>
    ///         The pairs come from the font: for an embedded font those of the <c>GPOS</c> <c>kern</c> feature when it
    ///         has a usable one, otherwise those of its <c>kern</c> table (never both); for a standard 14 font the
    ///         <c>KPX</c> pairs of its Adobe AFM file, so the Courier fonts, Symbol, and ZapfDingbats, whose AFM files
    ///         hold none, are never kerned. Only the pair is looked up; text is not shaped. To place the characters with
    ///         the same adjustment in a content stream, use <see cref="PdfContentBuilder.ShowText(string, bool)"/> with
    ///         kerning. For an embedded font, <see cref="PdfEmbeddedFont.GetGlyphKerning"/> looks a pair up by glyph
    ///         ID. Pure and thread-safe.
    ///     </para>
    /// </remarks>
    /// <param name="leftCodePoint">The Unicode scalar value of the first character.</param>
    /// <param name="rightCodePoint">The Unicode scalar value of the character that follows it.</param>
    /// <param name="fontSize">The font size in points; must be finite. The result scales linearly with it.</param>
    /// <returns>The adjustment in points (text space units at the given size) to add to the advance of the first character.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="fontSize"/> is NaN or infinite.</exception>
    public double GetKerning(int leftCodePoint, int rightCodePoint, double fontSize)
    {
        ThrowIfNotFinite(fontSize);
        return GetKerning(MapOrSubstitute(leftCodePoint), MapOrSubstitute(rightCodePoint)) * fontSize / 1000.0;
    }

    /// <summary>
    ///     Gets the advance of each character of a text drawn with this font at a font size, optionally including the
    ///     kerning adjustment that follows it.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The text is split into characters exactly as <see cref="Encode"/> and
    ///         <see cref="PdfContentBuilder.ShowText(string, bool)"/> split it, by Unicode scalar value: a surrogate pair
    ///         is one character (one element), and an unpaired surrogate is one character that is substituted. A
    ///         character the font cannot encode is measured as the substitute glyph. Each element is the character's
    ///         glyph advance plus, when <paramref name="kerning"/> is set, the kerning adjustment between it and the
    ///         next character (see <see cref="GetKerning(int, int, double)"/>); the last character has no adjustment.
    ///     </para>
    ///     <para>
    ///         The sum of the elements equals <see cref="MeasureWidth"/> of the same arguments up to floating-point
    ///         rounding (the values are scaled per character here, and once for the whole text there). Character
    ///         spacing, word spacing, and horizontal scaling set in a content stream are not included. Pure and
    ///         thread-safe.
    ///     </para>
    /// </remarks>
    /// <param name="text">The text to measure; must not be null.</param>
    /// <param name="fontSize">The font size in points; must be finite. The results scale linearly with it.</param>
    /// <param name="kerning">Whether to include the font's kerning pairs; see <see cref="MeasureWidth"/>.</param>
    /// <returns>A new array of advances in points, one per character; empty for the empty text.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="fontSize"/> is NaN or infinite.</exception>
    public double[] GetAdvances(string text, double fontSize, bool kerning = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        ThrowIfNotFinite(fontSize);

        // Each advance is the glyph width plus the adjustment of the pair it forms with the next glyph
        var glyphs = MapText(text, PdfUnmappableCharacterHandling.Substitute);
        var advances = new double[glyphs.Length];
        for (var index = 0; index < glyphs.Length; index++)
        {
            var units = glyphs[index].Width;
            if (kerning && index + 1 < glyphs.Length)
            {
                units += GetKerning(glyphs[index], glyphs[index + 1]);
            }

            advances[index] = units * fontSize / 1000.0;
        }

        return advances;
    }

    /// <summary>
    ///     Computes the height of a line of text drawn with this font at a font size.
    /// </summary>
    /// <remarks>
    ///     The line height is the distance from the ascent to the descent, <c>(Ascent − Descent) × fontSize / 1000</c>,
    ///     the usual baseline-to-baseline distance for single-spaced text. Pure and thread-safe.
    /// </remarks>
    /// <param name="fontSize">The font size in points; must be finite.</param>
    /// <returns>The line height in points.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="fontSize"/> is NaN or infinite.</exception>
    public double GetLineHeight(double fontSize)
    {
        ThrowIfNotFinite(fontSize);
        var metrics = Metrics;
        return (metrics.Ascent - metrics.Descent) * fontSize / 1000.0;
    }

    /// <summary>
    ///     Returns the PostScript name of the font, for diagnostics.
    /// </summary>
    /// <returns>The value of <see cref="BaseFontName"/>.</returns>
    public override string ToString() => BaseFontName;

    /// <summary>
    ///     Maps one Unicode scalar value to the glyph of this font that shows it.
    /// </summary>
    /// <param name="codePoint">
    ///     The Unicode scalar value; an unpaired surrogate is passed as its own value and must not map.
    /// </param>
    /// <param name="glyph">The glyph when the font can encode the character; otherwise the default value.</param>
    /// <returns><see langword="true"/> when the font can encode the character.</returns>
    internal abstract bool TryMapCodePoint(int codePoint, out PdfGlyph glyph);

    /// <summary>
    ///     Gets the kerning adjustment between two neighboring glyphs of this font.
    /// </summary>
    /// <param name="left">The first glyph.</param>
    /// <param name="right">The glyph that follows it.</param>
    /// <returns>
    ///     The adjustment to add to the advance of <paramref name="left"/>, in 1/1000 of the font size; negative to
    ///     move the glyphs closer, zero when the pair is not kerned.
    /// </returns>
    internal abstract double GetKerning(PdfGlyph left, PdfGlyph right);

    /// <summary>
    ///     Creates the font dictionary of this font in a document and returns the resource that refers to it.
    /// </summary>
    /// <remarks>
    ///     Called once per document by the content building code, which caches the result, so that every page and
    ///     form of a document shares one font dictionary. The font adds its dictionary (and, for embedding fonts,
    ///     its other objects) through <paramref name="addObject"/>.
    /// </remarks>
    /// <param name="addObject">
    ///     Adds an object to the target document and returns its reference; must not be null. Whatever it throws
    ///     (for example <see cref="ObjectDisposedException"/> for a disposed document) propagates.
    /// </param>
    /// <returns>The resource holding the reference to the font dictionary.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="addObject"/> is null.</exception>
    internal abstract PdfFontResource CreateResource(Func<PdfObject, PdfReference> addObject);

    /// <summary>
    ///     Maps a text to the glyphs of this font, one per Unicode scalar value.
    /// </summary>
    /// <remarks>
    ///     This is the single place where text meets the font's character mapping: <see cref="Encode"/>,
    ///     <see cref="MeasureWidth"/>, and the content builder all use it, so the codes written and the widths
    ///     measured always agree.
    /// </remarks>
    /// <param name="text">The text to map; must not be null.</param>
    /// <param name="handling">What to do with a character the font cannot encode.</param>
    /// <returns>A new array holding one glyph per character; empty for the empty text.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="handling"/> is not defined.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="handling"/> is <see cref="PdfUnmappableCharacterHandling.Throw"/> and a
    ///     character cannot be encoded.
    /// </exception>
    internal PdfGlyph[] MapText(string text, PdfUnmappableCharacterHandling handling)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (handling is not (PdfUnmappableCharacterHandling.Substitute or PdfUnmappableCharacterHandling.Throw))
        {
            throw new ArgumentOutOfRangeException(nameof(handling), handling, "The handling value is not defined.");
        }

        // Map each scalar value, substituting or rejecting the characters the font lacks
        var glyphs = new List<PdfGlyph>(text.Length);
        for (var index = 0; index < text.Length;)
        {
            var codePoint = ReadCodePoint(text, index, out var length);
            if (!TryMapCodePoint(codePoint, out var glyph))
            {
                if (handling == PdfUnmappableCharacterHandling.Throw)
                {
                    throw new ArgumentException(
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"The character U+{codePoint:X4} at index {index} cannot be encoded with the font {BaseFontName}."),
                        nameof(text));
                }

                glyph = SubstituteGlyph;
            }

            glyphs.Add(glyph);
            index += length;
        }

        return [.. glyphs];
    }

    /// <summary>
    ///     Measures a sequence of glyphs of this font in glyph space units.
    /// </summary>
    /// <param name="glyphs">The glyphs, in drawing order.</param>
    /// <param name="kerning">Whether to add the kerning adjustment of each neighboring pair.</param>
    /// <returns>The total advance in 1/1000 of the font size.</returns>
    internal double MeasureGlyphs(ReadOnlySpan<PdfGlyph> glyphs, bool kerning)
    {
        // Sum the advances, adding each pair's adjustment to the advance of its first glyph
        var total = 0.0;
        for (var index = 0; index < glyphs.Length; index++)
        {
            total += glyphs[index].Width;
            if (kerning && index > 0)
            {
                total += GetKerning(glyphs[index - 1], glyphs[index]);
            }
        }

        return total;
    }

    /// <summary>
    ///     Writes the codes of a sequence of glyphs as content-stream bytes.
    /// </summary>
    /// <remarks>
    ///     Each code occupies its glyph's code length, most significant byte first, as ISO 32000-2 §9.4.3 requires for
    ///     the string operand of a text-showing operator.
    /// </remarks>
    /// <param name="glyphs">The glyphs, in drawing order.</param>
    /// <returns>A new array holding the codes.</returns>
    internal static byte[] GetCodeBytes(ReadOnlySpan<PdfGlyph> glyphs)
    {
        // Size the result first, then write every code big-endian
        var length = 0;
        foreach (var glyph in glyphs)
        {
            length += glyph.CodeLength;
        }

        var bytes = new byte[length];
        var position = 0;
        foreach (var glyph in glyphs)
        {
            for (var shift = (glyph.CodeLength - 1) * 8; shift >= 0; shift -= 8)
            {
                bytes[position++] = (byte)(glyph.Code >> shift);
            }
        }

        return bytes;
    }

    /// <summary>
    ///     Maps one Unicode scalar value to its glyph, or to the substitute glyph when the font cannot encode it.
    /// </summary>
    /// <param name="codePoint">The Unicode scalar value.</param>
    /// <returns>The glyph of the character, or <see cref="SubstituteGlyph"/>.</returns>
    private PdfGlyph MapOrSubstitute(int codePoint) =>
        TryMapCodePoint(codePoint, out var glyph) ? glyph : SubstituteGlyph;

    /// <summary>
    ///     Reads the Unicode scalar value that starts at a position of a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The position; must be inside the text.</param>
    /// <param name="length">The number of UTF-16 code units read: 2 for a surrogate pair, otherwise 1.</param>
    /// <returns>The scalar value, or the value of an unpaired surrogate.</returns>
    private static int ReadCodePoint(string text, int index, out int length)
    {
        // Combine a high surrogate with the low surrogate that follows it; anything else stands alone
        var value = text[index];
        if (char.IsHighSurrogate(value) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
        {
            length = 2;
            return char.ConvertToUtf32(value, text[index + 1]);
        }

        length = 1;
        return value;
    }

    /// <summary>
    ///     Throws when a font size is not a finite number.
    /// </summary>
    /// <param name="fontSize">The font size.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="fontSize"/> is NaN or infinite.</exception>
    private static void ThrowIfNotFinite(double fontSize)
    {
        if (!double.IsFinite(fontSize))
        {
            throw new ArgumentOutOfRangeException(nameof(fontSize), fontSize, "The font size must be a finite number.");
        }
    }
}
