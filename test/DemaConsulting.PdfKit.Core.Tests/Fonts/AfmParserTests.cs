using DemaConsulting.PdfKit.Fonts;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the AfmParser unit.
/// </summary>
/// <remarks>
///     The inputs are small hand-written AFM files, so every value the parser reports can be checked against the
///     text it was read from without depending on the embedded font data.
/// </remarks>
public class AfmParserTests
{
    /// <summary>
    ///     A complete AFM file with every global value the parser reads, unencoded and hexadecimal codes, and kerning.
    /// </summary>
    private const string SampleAfm = """
        StartFontMetrics 4.1
        Comment A sample font for the parser tests
        FontName Sample-Bold
        FullName Sample Bold
        Weight Bold
        ItalicAngle -12.5
        IsFixedPitch true
        FontBBox -166 -225 1000 931
        UnderlinePosition -100
        UnderlineThickness 50
        EncodingScheme AdobeStandardEncoding
        CapHeight 718
        XHeight 523
        Ascender 718
        Descender -207
        StartCharMetrics 4
        C 32 ; WX 278 ; N space ; B 0 0 0 0 ;
        C 65 ; WX 667 ; N A ; B 14 0 654 718 ;
        CH <56> ; W0X 667.5 ; N V ; B 20 0 647 718 ;
        C -1 ; WX 556 ; N Euro ; B 0 0 0 0 ;
        EndCharMetrics
        StartKernData
        StartKernPairs 3
        KPX A V -70
        KPY A V 10
        KPX V A -80
        EndKernPairs
        EndKernData
        EndFontMetrics
        """;

    /// <summary>
    ///     Proves that the global values are read as the file states them.
    /// </summary>
    [Fact]
    public void AfmParser_Parse_GlobalValues_ReadsEveryValue()
    {
        // Act: parse the sample file
        var metrics = AfmParser.Parse(SampleAfm);

        // Assert: every global value matches the text
        Assert.Equal("Sample-Bold", metrics.FontName);
        Assert.Equal(new AfmBoundingBox(-166, -225, 1000, 931), metrics.FontBoundingBox);
        Assert.Equal(-12.5, metrics.ItalicAngle);
        Assert.True(metrics.IsFixedPitch);
        Assert.Equal(-100, metrics.UnderlinePosition);
        Assert.Equal(50, metrics.UnderlineThickness);
        Assert.Equal(718, metrics.CapHeight);
        Assert.Equal(523, metrics.XHeight);
        Assert.Equal(718, metrics.Ascender);
        Assert.Equal(-207, metrics.Descender);
    }

    /// <summary>
    ///     Proves that the character metrics keep each code, width, and name, including unencoded glyphs and
    ///     hexadecimal codes.
    /// </summary>
    [Fact]
    public void AfmParser_Parse_CharacterMetrics_ReadsCodeWidthAndName()
    {
        // Act: parse the sample file
        var metrics = AfmParser.Parse(SampleAfm);

        // Assert: the four characters in file order
        Assert.Equal(
            [
                new AfmCharacterMetric(32, "space", 278),
                new AfmCharacterMetric(65, "A", 667),
                new AfmCharacterMetric(0x56, "V", 667.5),
                new AfmCharacterMetric(-1, "Euro", 556),
            ],
            metrics.Characters);
    }

    /// <summary>
    ///     Proves that the horizontal kerning pairs are read and other pair kinds are skipped.
    /// </summary>
    [Fact]
    public void AfmParser_Parse_KernPairs_ReadsHorizontalPairs()
    {
        // Act: parse the sample file
        var metrics = AfmParser.Parse(SampleAfm);

        // Assert: the two KPX pairs, without the KPY pair
        Assert.Equal([new AfmKernPair("A", "V", -70), new AfmKernPair("V", "A", -80)], metrics.KernPairs);
    }

    /// <summary>
    ///     Proves that values the file does not state are null or take their defaults, and that a file without
    ///     kerning has no pairs.
    /// </summary>
    [Fact]
    public void AfmParser_Parse_MissingOptionalValues_LeavesDefaults()
    {
        // Arrange: a file with only the required values, as the Symbol metrics are
        const string text = """
            StartFontMetrics 4.1
            FontName Minimal
            FontBBox -180 -293 1090 1010
            StartCharMetrics 1
            C 32 ; WX 250 ; N space ;
            EndCharMetrics
            EndFontMetrics
            """;

        // Act: parse it
        var metrics = AfmParser.Parse(text);

        // Assert: optional heights are null, other values default, and there is no kerning
        Assert.Null(metrics.CapHeight);
        Assert.Null(metrics.XHeight);
        Assert.Null(metrics.Ascender);
        Assert.Null(metrics.Descender);
        Assert.Equal(0, metrics.ItalicAngle);
        Assert.False(metrics.IsFixedPitch);
        Assert.Equal(0, metrics.UnderlinePosition);
        Assert.Equal(0, metrics.UnderlineThickness);
        Assert.Empty(metrics.KernPairs);
        Assert.Single(metrics.Characters);
    }

    /// <summary>
    ///     Proves that a file with CR LF line endings parses like one with LF line endings.
    /// </summary>
    [Fact]
    public void AfmParser_Parse_CrLfLineEndings_ParsesSameValues()
    {
        // Arrange: the sample file with each kind of line ending
        var crLfText = SampleAfm.ReplaceLineEndings("\r\n");
        var lfText = SampleAfm.ReplaceLineEndings("\n");

        // Act: parse both forms
        var crLf = AfmParser.Parse(crLfText);
        var lf = AfmParser.Parse(lfText);

        // Assert: the same name, characters, and pairs
        Assert.Equal(lf.FontName, crLf.FontName);
        Assert.Equal(lf.Characters, crLf.Characters);
        Assert.Equal(lf.KernPairs, crLf.KernPairs);
    }

    /// <summary>
    ///     Proves that malformed font metrics are reported as malformed input.
    /// </summary>
    /// <param name="original">A line of the sample file to replace.</param>
    /// <param name="replacement">The malformed replacement.</param>
    [Theory]
    [InlineData("StartFontMetrics 4.1", "Comment no start line")]
    [InlineData("EndFontMetrics", "Comment truncated")]
    [InlineData("EndCharMetrics", "Comment truncated inside the character metrics")]
    [InlineData("FontName Sample-Bold", "FontName")]
    [InlineData("FontName Sample-Bold", "FullName only")]
    [InlineData("FontBBox -166 -225 1000 931", "FontBBox -166 -225 1000")]
    [InlineData("FontBBox -166 -225 1000 931", "Comment no bounding box")]
    [InlineData("CapHeight 718", "CapHeight tall")]
    [InlineData("IsFixedPitch true", "IsFixedPitch yes")]
    [InlineData("C 65 ; WX 667 ; N A ; B 14 0 654 718 ;", "C 65 ; WX 667 ; B 14 0 654 718 ;")]
    [InlineData("C 65 ; WX 667 ; N A ; B 14 0 654 718 ;", "C 300 ; WX 667 ; N A ;")]
    [InlineData("C 65 ; WX 667 ; N A ; B 14 0 654 718 ;", "C 65 ; WX wide ; N A ;")]
    [InlineData("KPX A V -70", "KPX A -70")]
    [InlineData("CH <56>", "CH 56")]
    [InlineData("CH <56>", "CH <<56>>")]
    [InlineData("CH <56>", "CH <56")]
    [InlineData("CH <56>", "CH <>")]
    public void AfmParser_Parse_MalformedMetrics_ThrowsPdfFormatException(string original, string replacement)
    {
        // Arrange: damage one line of the sample file
        var text = SampleAfm.ReplaceLineEndings("\n").Replace(original, replacement, StringComparison.Ordinal);

        // Act / Assert: the damage is reported as malformed input naming a line
        var exception = Assert.Throws<PdfFormatException>(() => AfmParser.Parse(text));
        Assert.Contains("line", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a file without a character metrics section is reported as malformed input.
    /// </summary>
    [Fact]
    public void AfmParser_Parse_NoCharacterMetrics_ThrowsPdfFormatException()
    {
        // Arrange: a file with the global values only
        const string text = """
            StartFontMetrics 4.1
            FontName Empty
            FontBBox 0 0 1000 1000
            EndFontMetrics
            """;

        // Act / Assert: the missing section is reported
        Assert.Throws<PdfFormatException>(() => AfmParser.Parse(text));
    }

    /// <summary>
    ///     Proves that a null text is rejected.
    /// </summary>
    [Fact]
    public void AfmParser_Parse_NullText_ThrowsArgumentNullException()
    {
        // Act / Assert: null is not a file
        Assert.Throws<ArgumentNullException>(() => AfmParser.Parse(null!));
    }
}
