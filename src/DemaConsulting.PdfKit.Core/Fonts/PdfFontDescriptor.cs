using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The font-wide metrics and flags of a font read from a document, from its font descriptor (ISO 32000-2 §9.8).
/// </summary>
/// <remarks>
///     <para>
///         A decoded font reports its descriptor so that callers can size glyph boxes (ascent, descent, bounding
///         box), choose substitute fonts (family, weight, flags), and recognize symbolic fonts. Entries that are
///         missing or not numbers read as 0 (or null where the type allows it); the raw dictionary stays available
///         for entries not listed here.
///     </para>
///     <para>
///         Values are in glyph space units (1/1000 of the font size for all font types except Type 3, whose units
///         are those of its font matrix). Instances are immutable records; the referenced dictionary belongs to the
///         document and is not copied.
///     </para>
/// </remarks>
/// <param name="FontName">The PostScript name (<c>/FontName</c>), or null.</param>
/// <param name="FontFamily">The family name (<c>/FontFamily</c>), or null.</param>
/// <param name="Flags">The font flags (<c>/Flags</c>), a bit set described in ISO 32000-2 Table 121.</param>
/// <param name="FontBoundingBox">The bounding box of all glyphs (<c>/FontBBox</c>), or null when absent or malformed.</param>
/// <param name="ItalicAngle">The angle of the dominant vertical strokes, in degrees counterclockwise (<c>/ItalicAngle</c>).</param>
/// <param name="Ascent">The maximum height above the baseline (<c>/Ascent</c>).</param>
/// <param name="Descent">The maximum depth below the baseline, normally negative (<c>/Descent</c>).</param>
/// <param name="CapHeight">The height of flat capital letters (<c>/CapHeight</c>).</param>
/// <param name="XHeight">The height of flat lowercase letters (<c>/XHeight</c>).</param>
/// <param name="StemV">The thickness of the dominant vertical stems (<c>/StemV</c>).</param>
/// <param name="MissingWidth">The width of codes the font dictionary's widths do not cover (<c>/MissingWidth</c>).</param>
/// <param name="FontWeight">The weight, 100 to 900 (<c>/FontWeight</c>), or null when absent.</param>
/// <param name="Dictionary">The font descriptor dictionary itself.</param>
public sealed record PdfFontDescriptor(
    string? FontName,
    string? FontFamily,
    int Flags,
    PdfRectangle? FontBoundingBox,
    double ItalicAngle,
    double Ascent,
    double Descent,
    double CapHeight,
    double XHeight,
    double StemV,
    double MissingWidth,
    double? FontWeight,
    PdfDictionary Dictionary)
{
    /// <summary>
    ///     The flag bit of fixed-pitch fonts (bit 1).
    /// </summary>
    private const int FixedPitchFlag = 1 << 0;

    /// <summary>
    ///     The flag bit of serif fonts (bit 2).
    /// </summary>
    private const int SerifFlag = 1 << 1;

    /// <summary>
    ///     The flag bit of symbolic fonts (bit 3).
    /// </summary>
    private const int SymbolicFlag = 1 << 2;

    /// <summary>
    ///     The flag bit of nonsymbolic fonts (bit 6).
    /// </summary>
    private const int NonsymbolicFlag = 1 << 5;

    /// <summary>
    ///     The flag bit of italic fonts (bit 7).
    /// </summary>
    private const int ItalicFlag = 1 << 6;

    /// <summary>
    ///     Gets a value indicating whether all glyphs have the same width (flag bit 1).
    /// </summary>
    public bool IsFixedPitch => (Flags & FixedPitchFlag) != 0;

    /// <summary>
    ///     Gets a value indicating whether the glyphs have serifs (flag bit 2).
    /// </summary>
    public bool IsSerif => (Flags & SerifFlag) != 0;

    /// <summary>
    ///     Gets a value indicating whether the font has glyphs outside the Standard Latin character set (flag bit 3),
    ///     which changes how its codes map to glyphs.
    /// </summary>
    public bool IsSymbolic => (Flags & SymbolicFlag) != 0;

    /// <summary>
    ///     Gets a value indicating whether the font uses the Standard Latin character set (flag bit 6).
    /// </summary>
    public bool IsNonsymbolic => (Flags & NonsymbolicFlag) != 0;

    /// <summary>
    ///     Gets a value indicating whether the glyphs are italic or oblique (flag bit 7).
    /// </summary>
    public bool IsItalic => (Flags & ItalicFlag) != 0;

    /// <summary>
    ///     Reads a font descriptor dictionary.
    /// </summary>
    /// <remarks>
    ///     Never throws for malformed entries: each entry that is missing or of the wrong type takes its default.
    /// </remarks>
    /// <param name="dictionary">The font descriptor dictionary; must not be null.</param>
    /// <param name="resolver">The resolver for indirect values; must not be null.</param>
    /// <returns>The descriptor.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="PdfException">Thrown by the resolver when an object cannot be read.</exception>
    internal static PdfFontDescriptor Read(PdfDictionary dictionary, IPdfObjectResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        ArgumentNullException.ThrowIfNull(resolver);

        // Read each entry with its default, so one malformed entry does not lose the others
        double Number(string key) => dictionary.Get<PdfNumber>(key, resolver)?.ToDouble() ?? 0.0;
        PdfRectangle? box = PdfRectangle.TryRead(dictionary.Get("FontBBox"), resolver, out var rectangle) ? rectangle : null;
        var flags = dictionary.Get<PdfNumber>("Flags", resolver)?.ToDouble() ?? 0.0;
        return new PdfFontDescriptor(
            dictionary.Get<PdfName>("FontName", resolver)?.Value,
            dictionary.Get<PdfString>("FontFamily", resolver)?.ToText(),
            double.IsFinite(flags) ? unchecked((int)(long)Math.Clamp(flags, uint.MinValue, uint.MaxValue)) : 0,
            box,
            Number("ItalicAngle"),
            Number("Ascent"),
            Number("Descent"),
            Number("CapHeight"),
            Number("XHeight"),
            Number("StemV"),
            Number("MissingWidth"),
            dictionary.Get<PdfNumber>("FontWeight", resolver)?.ToDouble(),
            dictionary);
    }
}
