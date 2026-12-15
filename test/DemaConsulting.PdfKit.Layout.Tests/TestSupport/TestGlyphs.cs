namespace DemaConsulting.PdfKit.Layout.Tests.TestSupport;

/// <summary>
///     Builds <see cref="LayoutGlyph"/> values directly from frame values, so unit tests can state edge cases
///     (ligatures, combining marks, duplicates, degenerate boxes, hostile sizes) without a PDF.
/// </summary>
/// <remarks>
///     A glyph of size <c>s</c> placed at <c>u0</c> on baseline <c>b</c> gets the box from <c>b − 0.8 s</c> to
///     <c>b + 0.2 s</c> (ascent and descent of a typical Latin font) and, unless given, a width of half its size.
/// </remarks>
internal static class TestGlyphs
{
    /// <summary>
    ///     The ascent of a test glyph, as a ratio of its size.
    /// </summary>
    public const double Ascent = 0.8;

    /// <summary>
    ///     The descent of a test glyph, as a ratio of its size.
    /// </summary>
    public const double Descent = 0.2;

    /// <summary>
    ///     The default advance of a test glyph, as a ratio of its size.
    /// </summary>
    public const double Advance = 0.5;

    /// <summary>
    ///     Creates one glyph.
    /// </summary>
    /// <param name="text">The text, or null for an unmapped glyph.</param>
    /// <param name="u0">The start along the baseline.</param>
    /// <param name="baseline">The baseline position.</param>
    /// <param name="contentIndex">The content index.</param>
    /// <param name="size">The size.</param>
    /// <param name="width">The width, or null for half the size.</param>
    /// <param name="frame">The frame, or null for upright text.</param>
    /// <param name="fontName">The font name.</param>
    /// <param name="isBold">Whether the font is bold.</param>
    /// <param name="isItalic">Whether the font is italic.</param>
    /// <param name="actualText">The replacement text of the glyph's span, or null.</param>
    /// <param name="actualTextSpan">The span number, or null.</param>
    /// <param name="hiddenReasons">The reasons the glyph is hidden from a reader.</param>
    /// <returns>The glyph.</returns>
    public static LayoutGlyph At(
        string? text,
        double u0,
        double baseline,
        int contentIndex,
        double size = 10.0,
        double? width = null,
        TextFrame? frame = null,
        string fontName = "Helvetica",
        bool isBold = false,
        bool isItalic = false,
        string? actualText = null,
        int? actualTextSpan = null,
        PdfHiddenReasons hiddenReasons = PdfHiddenReasons.None) =>
        LayoutGlyph.Create(
            text,
            frame ?? TextFrame.Horizontal,
            u0,
            baseline - (Ascent * size),
            u0 + (width ?? (Advance * size)),
            baseline + (Descent * size),
            baseline,
            size,
            contentIndex,
            fontName: fontName,
            isBold: isBold,
            isItalic: isItalic,
            actualText: actualText,
            actualTextSpan: actualTextSpan,
            hiddenReasons: hiddenReasons);

    /// <summary>
    ///     Creates one glyph per character of a text, spaces included, advancing by the glyph width plus a spacing.
    /// </summary>
    /// <param name="text">The text; each character becomes a glyph.</param>
    /// <param name="u0">The start of the first glyph along the baseline.</param>
    /// <param name="baseline">The baseline position.</param>
    /// <param name="firstIndex">The content index of the first glyph; the others follow.</param>
    /// <param name="size">The size.</param>
    /// <param name="spacing">The extra space after every glyph, in the same units as the size.</param>
    /// <param name="frame">The frame, or null for upright text.</param>
    /// <returns>The glyphs in content order.</returns>
    public static List<LayoutGlyph> Run(
        string text,
        double u0,
        double baseline,
        int firstIndex,
        double size = 10.0,
        double spacing = 0.0,
        TextFrame? frame = null)
    {
        var glyphs = new List<LayoutGlyph>();
        var position = u0;
        for (var index = 0; index < text.Length; index++)
        {
            glyphs.Add(At(text[index].ToString(), position, baseline, firstIndex + index, size, frame: frame));
            position += (Advance * size) + spacing;
        }

        return glyphs;
    }
}
