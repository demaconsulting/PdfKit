using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for figures: images placed in the reading order among the text blocks by their position.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     Proves that an image between two paragraphs of one column is read between them, even when it is drawn last.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_ImageBetweenParagraphs_FigureInReadingOrder()
    {
        // Arrange: two paragraphs with an image between them, the image drawn last
        using var document = LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, "ABOVE " + LayoutTestDocuments.Filler(90, 30))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 490, 400, Leading, "BELOW " + LayoutTestDocuments.Filler(91, 30))
            .Picture(72, 520, 200, 120));

        // Act: analyze the document
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: block, figure, block, as one sequence with the image's data and place
        Assert.Equal(["ABOVE", "FIGURE", "BELOW"], Sequence(page));
        var figure = Assert.Single(page.Figures);
        Assert.Equal((PdfLayoutItemKind.Figure, 1, 2), (figure.Kind, figure.ReadingIndex, figure.ContentIndex));
        Assert.NotNull(figure.Image);
        Assert.Equal((72.0, 792.0 - 640.0, 200.0, 120.0), (figure.DisplayBounds.X, figure.DisplayBounds.Y, figure.DisplayBounds.Width, figure.DisplayBounds.Height));
        Assert.Empty(figure.Letters);
        Assert.False(page.IsReadingOrderApproximate);
    }

    /// <summary>
    ///     Proves that an image in the second column is read in that column, between the paragraphs above and below
    ///     it, after the whole first column.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_ImagesInColumns_FiguresOrderedByPosition()
    {
        // Arrange: a long left column, and a right column with a paragraph, an image, and a paragraph; the image is
        // drawn first
        using var document = LayoutTestDocuments.Build(content => content
            .Picture(320, 480, 200, 150)
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "LEFT " + LayoutTestDocuments.Filler(92, 90))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, "RIGHT1 " + LayoutTestDocuments.Filler(93, 20))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 460, 220, Leading, "RIGHT2 " + LayoutTestDocuments.Filler(94, 20)));

        // Act: analyze the document
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: the figure is read in its column, between the paragraphs around it
        Assert.Equal(["LEFT", "RIGHT1", "FIGURE", "RIGHT2"], Sequence(page));
        Assert.Equal(0, Assert.Single(page.Figures).ContentIndex);
    }

    /// <summary>
    ///     Proves that a full-width figure between two bands of columns separates the bands in the reading order.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_FullWidthFigureAcrossColumns_SeparatesColumnBands()
    {
        // Arrange: two columns, a figure spanning both, and two more columns below it
        using var document = LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 720, 220, Leading, "A1 " + LayoutTestDocuments.Filler(95, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 720, 220, Leading, "B1 " + LayoutTestDocuments.Filler(96, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 440, 220, Leading, "A2 " + LayoutTestDocuments.Filler(97, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 440, 220, Leading, "B2 " + LayoutTestDocuments.Filler(98, 40))
            .Picture(72, 460, 468, 160));

        // Act: analyze the document
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: the upper band, the figure, then the lower band
        Assert.Equal(["A1", "B1", "FIGURE", "A2", "B2"], Sequence(page));
    }

    /// <summary>
    ///     Proves that a figure is tied to the caption block below it through the public analyzer, and that the
    ///     caption stays among the page's blocks and its text.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_FigureWithCaption_CaptionBlocksTiedAndKept()
    {
        // Arrange: a figure with a labeled caption below it, between two paragraphs
        using var document = LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, "ABOVE " + LayoutTestDocuments.Filler(90, 30))
            .Picture(72, 480, 200, 120)
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 468, Leading, "Fig. 7 Block diagram")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 400, 400, Leading, "BELOW " + LayoutTestDocuments.Filler(91, 30)));

        // Act: analyze the document
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: the caption is the figure's caption and is read among the blocks
        var figure = Assert.Single(page.Figures);
        Assert.Equal(("Fig. 7 Block diagram", PdfLayoutSource.Geometry), (figure.CaptionText, figure.CaptionSource));
        Assert.Contains("Fig. 7 Block diagram", page.GetText(), StringComparison.Ordinal);
        Assert.Equal(["ABOVE", "FIGURE", "Fig.", "BELOW"], Sequence(page));
    }

    /// <summary>
    ///     Proves that tiny decorative images, a page background, and a background behind text are not figures, while
    ///     a real figure is.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_DecorativeAndBackgroundImages_NotFigures()
    {
        // Arrange: a page background, a bullet, a rule, a shaded box behind a paragraph, and one real figure
        using var document = LayoutTestDocuments.Build(content => content
            .Picture(0, 0, 612, 792)
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, "FIRST " + LayoutTestDocuments.Filler(99, 30))
            .Picture(60, 698, 5, 5)
            .Picture(72, 620, 468, 1)
            .Picture(72, 380, 200, 150)
            .Picture(66, 266, 412, 48)
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 300, 400, Leading, "BOXED " + LayoutTestDocuments.Filler(100, 30)));

        // Act: analyze the document
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: only the real figure, between the paragraphs
        Assert.Equal(["FIRST", "FIGURE", "BOXED"], Sequence(page));
        var figure = Assert.Single(page.Figures);
        Assert.Equal((72.0, 792.0 - 530.0), (figure.DisplayBounds.X, figure.DisplayBounds.Y));
    }

    /// <summary>
    ///     Returns the reading sequence of a page: the first word of each block, and <c>FIGURE</c> for each figure.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The sequence.</returns>
    private static List<string> Sequence(PdfLayoutPage page) =>
        [.. page.Items.Select(item => item is PdfLayoutBlock block ? block.Lines[0].Words[0].Text : "FIGURE")];
}
