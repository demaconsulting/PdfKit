using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Fonts;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests of the empty-outline probes of the PdfDocumentFont unit: TrueType glyphs without data or contours and
///     CFF charstrings without a line or curve, which give <see cref="PdfHiddenReasons.GlyphDrawsNothing"/>.
/// </summary>
public class GlyphOutlineProbeTests
{
    /// <summary>
    ///     Proves that a TrueType glyph without data or with a header that states no contours is empty, that glyphs with
    ///     an outline or components are not, and that a glyph outside the font is not reported empty, with short and long
    ///     <c>loca</c> offsets.
    /// </summary>
    /// <param name="longLoca">Whether the <c>loca</c> table holds 32-bit offsets.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GlyphOutlineProbe_IsGlyphEmpty_TrueTypeGlyphs_EmptyOnlyWithoutData(bool longLoca)
    {
        // Arrange: glyphs with an outline, no data, a header only, an outline, and components
        var font = SyntheticFontBuilder.GlyphFont(
            [
                SyntheticFontBuilder.SimpleGlyph([(0, 0, true), (100, 0, true), (100, 100, true)]),
                [],
                SyntheticFontBuilder.FillerGlyph(10),
                SyntheticFontBuilder.SimpleGlyph([(0, 0, true), (200, 0, true), (200, 200, true)]),
                SyntheticFontBuilder.CompositeGlyph([new SyntheticFontBuilder.CompositeComponent(0, 0, 0)]),
            ],
            longLoca).Build();
        var directory = SfntReader.TryReadTableDirectory(font);
        Assert.NotNull(directory);

        // Act: create the probe and ask about each glyph and two outside the font
        var probe = GlyphOutlineProbe.Create(directory);

        // Assert: only the glyphs without data and without contours are empty
        Assert.NotNull(probe);
        Assert.Equal(
            [false, true, true, false, false, false, false],
            new[] { 0, 1, 2, 3, 4, 5, -1 }.Select(probe.IsGlyphEmpty).ToArray());
    }

    /// <summary>
    ///     Proves that a program without the tables of TrueType outlines has no probe.
    /// </summary>
    [Fact]
    public void GlyphOutlineProbe_Create_WithoutGlyfTable_ReturnsNull()
    {
        // Arrange: a font without its glyf table
        var directory = SfntReader.TryReadTableDirectory(SyntheticFontBuilder.GlyphFont([[], []]).RemoveTable("glyf").Build());
        Assert.NotNull(directory);

        // Act / Assert: there is no probe
        Assert.Null(GlyphOutlineProbe.Create(directory));
    }

    /// <summary>
    ///     Proves which charstrings are provably empty: only numbers, stems, masks, and moves ending with endchar and at
    ///     most a width; and that anything that could draw (a line or curve, a subroutine call, an escape, an accent
    ///     composition) or cannot be followed (truncated, no endchar) is not reported as empty.
    /// </summary>
    /// <param name="bytes">The charstring bytes.</param>
    /// <param name="expected">Whether the charstring is empty.</param>
    [Theory]
    [InlineData(new byte[] { 14 }, true)]
    [InlineData(new byte[] { 139, 14 }, true)]
    [InlineData(new byte[] { 28, 0, 1, 14 }, true)]
    [InlineData(new byte[] { 255, 0, 1, 0, 0, 14 }, true)]
    [InlineData(new byte[] { 247, 5, 14 }, true)]
    [InlineData(new byte[] { 139, 139, 1, 139, 139, 21, 14 }, true)]
    [InlineData(new byte[] { 139, 139, 139, 22, 14 }, true)]
    [InlineData(new byte[] { 139, 139, 18, 19, 0x80, 14 }, true)]
    [InlineData(new byte[] { 139, 139, 5, 14 }, false)]
    [InlineData(new byte[] { 139, 139, 139, 139, 139, 139, 8, 14 }, false)]
    [InlineData(new byte[] { 139, 10, 14 }, false)]
    [InlineData(new byte[] { 139, 29, 14 }, false)]
    [InlineData(new byte[] { 12, 35, 14 }, false)]
    [InlineData(new byte[] { 139, 139, 139, 139, 14 }, false)]
    [InlineData(new byte[] { 139, 139, 14 }, false)]
    [InlineData(new byte[] { 139, 139, 21 }, false)]
    [InlineData(new byte[] { 139, 139, 18, 19 }, false)]
    [InlineData(new byte[] { 255, 0, 0 }, false)]
    [InlineData(new byte[] { }, false)]
    public void GlyphOutlineProbe_IsCharStringEmpty_Charstrings_EmptyOnlyWhenProvablyBlank(byte[] bytes, bool expected)
    {
        // Act / Assert: the probe tells blank charstrings from the rest
        Assert.Equal(expected, GlyphOutlineProbe.IsCharStringEmpty(bytes));
    }

    /// <summary>
    ///     Proves that the walk of a charstring is bounded: a charstring of more than the step limit of numbers is not
    ///     walked to its end and is not reported as empty.
    /// </summary>
    [Fact]
    public void GlyphOutlineProbe_IsCharStringEmpty_VeryLongCharstring_NotWalkedToTheEnd()
    {
        // Arrange: a long run of numbers before the end operator
        var bytes = new byte[GlyphOutlineProbe.MaxSteps + 10];
        Array.Fill(bytes, (byte)139);
        bytes[^1] = 14;

        // Act / Assert: given up on at the limit
        Assert.False(GlyphOutlineProbe.IsCharStringEmpty(bytes));
    }
}
