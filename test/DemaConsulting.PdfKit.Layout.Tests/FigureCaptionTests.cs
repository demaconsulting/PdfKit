using DemaConsulting.PdfKit.Layout.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the figure captions of the FigureDetector unit: <see cref="FigureCaptions"/> and
///     <see cref="PdfLayoutFigure.CaptionBlocks"/>, on tagged pages and on geometric pages.
/// </summary>
/// <remarks>
///     The pages are synthetic documents built with the PdfKitCore content builder and analyzed through
///     <see cref="PdfLayoutAnalyzer"/>, so the caption rule works on the figures and blocks of the real pipeline.
/// </remarks>
public class FigureCaptionTests
{
    /// <summary>
    ///     The font size of the body text of the test pages.
    /// </summary>
    private const double Size = 10.0;

    /// <summary>
    ///     The distance between baselines of the body text of the test pages.
    /// </summary>
    private const double Leading = 12.0;

    /// <summary>
    ///     Proves that a labeled block directly below a figure is its caption, stays among the page's blocks, and
    ///     that a body paragraph further down is not.
    /// </summary>
    [Fact]
    public void FigureCaptions_Assign_LabeledBlockBelow_CaptionOfFigure()
    {
        // Arrange: a paragraph, a figure, its caption 5 points below, and a body paragraph further down
        var page = AnalyzePage(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, LayoutTestDocuments.Filler(1, 30))
            .Picture(72, 480, 200, 120)
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 468, Leading, "Figure 3: Timing diagram")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 400, 400, Leading, LayoutTestDocuments.Filler(2, 30)));

        // Act / Assert: the caption is the one block, and it is still one of the page's blocks
        var figure = Assert.Single(page.Figures);
        var caption = Assert.Single(figure.CaptionBlocks);
        Assert.Equal("Figure 3: Timing diagram", caption.Text);
        Assert.Equal("Figure 3: Timing diagram", figure.CaptionText);
        Assert.Equal(PdfLayoutSource.Geometry, figure.CaptionSource);
        Assert.Contains(caption, page.Blocks);
        Assert.Equal(3, page.Blocks.Count);
    }

    /// <summary>
    ///     Proves that a label in another language, with a number, is recognized above a figure.
    /// </summary>
    [Fact]
    public void FigureCaptions_Assign_LabeledBlockAbove_CaptionOfFigure()
    {
        // Arrange: a caption 8 points above a figure
        var page = AnalyzePage(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, LayoutTestDocuments.Filler(3, 30))
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 580, Leading, "Abbildung 2. Zeitdiagramm")
            .Picture(72, 450, 200, 120));

        // Act / Assert: the block above is the caption
        var figure = Assert.Single(page.Figures);
        Assert.Equal("Abbildung 2. Zeitdiagramm", Assert.Single(figure.CaptionBlocks).Text);
        Assert.Equal(PdfLayoutSource.Geometry, figure.CaptionSource);
    }

    /// <summary>
    ///     Proves that a short, small, italic block directly below a figure is a caption without a label, and that
    ///     the same block above the figure is not.
    /// </summary>
    [Fact]
    public void FigureCaptions_Assign_SmallItalicBlock_CaptionOnlyBelow()
    {
        // Arrange: body text, a figure with a small italic line below it, and a figure with the same line above it
        var below = AnalyzePage(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, LayoutTestDocuments.Filler(4, 40))
            .Picture(72, 480, 200, 120)
            .TextLines(PdfStandardFont.HelveticaOblique, 8, 72, 470, 10, "Timing of the interface"));
        var above = AnalyzePage(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, LayoutTestDocuments.Filler(4, 40))
            .TextLines(PdfStandardFont.HelveticaOblique, 8, 72, 580, 10, "Timing of the interface")
            .Picture(72, 450, 200, 120));

        // Act / Assert: only the block below is taken for a caption by its style
        Assert.Equal("Timing of the interface", Assert.Single(Assert.Single(below.Figures).CaptionBlocks).Text);
        Assert.Empty(Assert.Single(above.Figures).CaptionBlocks);
    }

    /// <summary>
    ///     Proves that blocks that are far from the figure, beside it, or ordinary body text give no caption, and that
    ///     the result then says so.
    /// </summary>
    [Fact]
    public void FigureCaptions_Assign_NoCandidate_NoCaption()
    {
        // Arrange: a labeled block beside the figure, a labeled block far below it, and an unlabeled body line
        // directly below it
        var page = AnalyzePage(content => content
            .Picture(72, 480, 200, 120)
            .TextLines(PdfStandardFont.Helvetica, Size, 400, 540, Leading, "Figure 4: Beside the figure")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 300, Leading, "Figure 5: Far below the figure")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 468, Leading, "An ordinary line of the body text"));

        // Act / Assert: no caption
        var figure = Assert.Single(page.Figures);
        Assert.Empty(figure.CaptionBlocks);
        Assert.Null(figure.CaptionText);
        Assert.Null(figure.CaptionSource);
    }

    /// <summary>
    ///     Proves that a block is the caption of one figure only: the closer of two figures gets it.
    /// </summary>
    [Fact]
    public void FigureCaptions_Assign_BlockBetweenTwoFigures_CaptionOfTheCloser()
    {
        // Arrange: two figures with a labeled line about 5 points below the upper one and 11 points above the lower one
        var page = AnalyzePage(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 740, 400, Leading, LayoutTestDocuments.Filler(5, 30))
            .Picture(72, 580, 200, 100)
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 568, Leading, "Figure 1: Upper")
            .Picture(72, 455, 200, 100));

        // Act / Assert: the upper figure has the caption, the lower one none
        Assert.Equal(2, page.Figures.Count);
        Assert.Equal("Figure 1: Upper", Assert.Single(page.Figures[0].CaptionBlocks).Text);
        Assert.Empty(page.Figures[1].CaptionBlocks);
    }

    /// <summary>
    ///     Proves that the <c>/Caption</c> child of a tagged figure is the figure's caption block, read after the
    ///     figure, and that its text is no longer part of the figure's own text.
    /// </summary>
    [Fact]
    public void FigureCaptions_Assign_TaggedCaptionChild_CaptionBlockAfterFigure()
    {
        // Arrange: a Figure element with an image and a Caption child with text
        using var document = BuildTaggedFigure(captionFirst: false);

        // Act: analyze the document
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);

        // Assert: the figure, then the caption block, which the figure names
        Assert.Equal(PdfLayoutSource.Structure, page.Source);
        Assert.Equal(["Figure", "Caption"], page.Items.Select(item => item.StructureType!.Value));
        var figure = Assert.Single(page.Figures);
        Assert.Same(page.Blocks[0], Assert.Single(figure.CaptionBlocks));
        Assert.Equal(("Timing diagram", PdfLayoutSource.Structure), (figure.CaptionText, figure.CaptionSource));
        Assert.Null(figure.Text);
        Assert.Empty(figure.Letters);
    }

    /// <summary>
    ///     Proves that a caption that is the first content of a tagged figure is read before the figure.
    /// </summary>
    [Fact]
    public void FigureCaptions_Assign_TaggedCaptionFirst_CaptionBlockBeforeFigure()
    {
        // Arrange: a Figure element whose first child is the caption
        using var document = BuildTaggedFigure(captionFirst: true);

        // Act: analyze the document
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);

        // Assert: the caption is read first and is the figure's caption
        Assert.Equal(["Caption", "Figure"], page.Items.Select(item => item.StructureType!.Value));
        Assert.Same(page.Blocks[0], Assert.Single(Assert.Single(page.Figures).CaptionBlocks));
    }

    /// <summary>
    ///     Proves that the blocks of a table are never the caption of a nearby figure, whether or not the regions are
    ///     reported.
    /// </summary>
    /// <param name="structuredRegions">Whether the page reports its regions.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FigureCaptions_Assign_TableBlockNearFigure_NotACaptionWithOrWithoutRegions(bool structuredRegions)
    {
        // Arrange: a tagged figure with a table cell right below it whose text reads like a caption
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("Figure", 0, content => content.Picture(72, 450, 200, 150))
                .Tagged("TD", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 436, Leading, "Figure 1. Timing diagram"))
                .Finish();
            var root = structure.Element(null, "Sect", pages[0]);
            structure.Mcid(structure.Element(root, "Figure", pages[0]), 0);
            var row = structure.Element(structure.Element(root, "Table", pages[0]), "TR");
            structure.Mcid(structure.Element(row, "TD"), 1);
        });

        // Act: analyze the document
        var options = new PdfLayoutOptions { StructuredRegions = structuredRegions };
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, options, TestContext.Current.CancellationToken).Pages);

        // Assert: the figure has no caption, and the regions are reported only when asked for
        Assert.Empty(Assert.Single(page.Figures).CaptionBlocks);
        Assert.Equal(structuredRegions ? 1 : 0, page.Regions.Count);
    }

    /// <summary>
    ///     Analyzes the first page of a one-page document drawn by a callback.
    /// </summary>
    /// <param name="draw">Draws the page content.</param>
    /// <returns>The analyzed page.</returns>
    private static PdfLayoutPage AnalyzePage(Action<PdfContentBuilder> draw)
    {
        using var document = LayoutTestDocuments.Build(draw);
        return Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);
    }

    /// <summary>
    ///     Builds a tagged one-page document with a figure element that has a caption child.
    /// </summary>
    /// <param name="captionFirst">Whether the caption is the first child of the figure element.</param>
    /// <returns>The reopened document; the caller disposes it.</returns>
    private static PdfDocument BuildTaggedFigure(bool captionFirst) =>
        LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("Figure", 0, content => content.Picture(72, 450, 200, 150))
                .Tagged("Caption", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 436, Leading, "Timing diagram"))
                .Finish();
            var root = structure.Element(null, "Sect", pages[0]);
            var figure = structure.Element(root, "Figure", pages[0]);
            if (captionFirst)
            {
                structure.Mcid(structure.Element(figure, "Caption"), 1);
                structure.Mcid(figure, 0);
            }
            else
            {
                structure.Mcid(figure, 0);
                structure.Mcid(structure.Element(figure, "Caption"), 1);
            }
        });
}
