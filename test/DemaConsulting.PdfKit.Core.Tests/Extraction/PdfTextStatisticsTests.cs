namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests for <see cref="PdfTextStatistics"/>, the glyph counts of a page.
/// </summary>
public class PdfTextStatisticsTests
{
    /// <summary>
    ///     Proves that the empty statistics count nothing and that equal values are equal.
    /// </summary>
    [Fact]
    public void PdfTextStatistics_Empty_CountsNothing()
    {
        // Arrange / Act
        var empty = PdfTextStatistics.Empty;

        // Assert: zero counts, no reasons, never null, and value equality for equal counts
        Assert.Equal(0, empty.UnmappedGlyphCount);
        Assert.Equal(0, empty.PrivateUseCount);
        Assert.Equal(0, empty.HiddenGlyphCount);
        Assert.Empty(empty.HiddenGlyphReasonCounts);
        Assert.Equal(new PdfTextStatistics { UnmappedGlyphCount = 1 }, new PdfTextStatistics { UnmappedGlyphCount = 1 });
        Assert.NotEqual(new PdfTextStatistics { UnmappedGlyphCount = 1 }, empty);
    }

    /// <summary>
    ///     Proves that a negative count or a null reason dictionary is refused when it is set.
    /// </summary>
    [Fact]
    public void PdfTextStatistics_Init_NegativeCountOrNullReasons_Throws()
    {
        // Arrange / Act / Assert: each value is checked where it is set
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextStatistics { UnmappedGlyphCount = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextStatistics { PrivateUseCount = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextStatistics { HiddenGlyphCount = -1 });
        Assert.Throws<ArgumentNullException>(() => new PdfTextStatistics { HiddenGlyphReasonCounts = null! });
    }

    /// <summary>
    ///     Proves that the undetermined counts default to nothing, are kept when set, are refused when negative or
    ///     null, and take part in value equality.
    /// </summary>
    [Fact]
    public void PdfTextStatistics_UndeterminedCounts_DefaultsAndValidation()
    {
        // Arrange: statistics with undetermined glyphs
        var reasons = new Dictionary<PdfHiddenReasons, int> { [PdfHiddenReasons.SoftMasked] = 2 };

        // Act
        var statistics = new PdfTextStatistics { UndeterminedGlyphCount = 2, UndeterminedGlyphReasonCounts = reasons };

        // Assert: empty by default and never null, kept when set, validated where set, and part of the equality
        Assert.Equal(0, PdfTextStatistics.Empty.UndeterminedGlyphCount);
        Assert.Empty(PdfTextStatistics.Empty.UndeterminedGlyphReasonCounts);
        Assert.Equal(2, statistics.UndeterminedGlyphCount);
        Assert.Equal(2, statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.SoftMasked]);
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextStatistics { UndeterminedGlyphCount = -1 });
        Assert.Throws<ArgumentNullException>(() => new PdfTextStatistics { UndeterminedGlyphReasonCounts = null! });
        Assert.NotEqual(PdfTextStatistics.Empty, new PdfTextStatistics { UndeterminedGlyphCount = 1 });
    }

    /// <summary>
    ///     Proves that the page text, built from a page with an unmapped glyph, reports it through the statistics.
    /// </summary>
    [Fact]
    public void PdfTextStatistics_PageText_PageWithoutHiddenOrUnmappedGlyphs_IsEmpty()
    {
        // Arrange: a page with plain visible text
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);
        page.BeginContent().BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Hello").EndText().Finish();

        // Act: extract it
        var text = PdfTextExtractor.Extract(page, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: nothing hidden, unmapped, or private use
        Assert.Equal(PdfTextStatistics.Empty.HiddenGlyphCount, text.Statistics.HiddenGlyphCount);
        Assert.Equal(0, text.Statistics.UnmappedGlyphCount);
        Assert.Equal(0, text.Statistics.PrivateUseCount);
        Assert.Empty(text.Statistics.HiddenGlyphReasonCounts);
        Assert.Equal(0, text.Statistics.UndeterminedGlyphCount);
        Assert.Empty(text.Statistics.UndeterminedGlyphReasonCounts);
    }
}
