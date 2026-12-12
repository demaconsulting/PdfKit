using DemaConsulting.PdfKit.Layout.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the FigureDetector unit: <see cref="FigureDetector"/>, <see cref="PdfLayoutFigure"/>,
///     <see cref="PdfFigureOptions"/>, and <see cref="FigureExclusion"/>.
/// </summary>
/// <remarks>
///     Figures are tested on real images drawn with the PdfKitCore content builder and found by the PdfKitCore image
///     extractor, next to blocks segmented by the BlockSegmenter unit, all documented dependencies; the classification
///     of regions is also tested on display rectangles stated directly.
/// </remarks>
public class FigureDetectorTests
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
    ///     Proves that an image between two paragraphs becomes a figure with its image and display bounds.
    /// </summary>
    [Fact]
    public void FigureDetector_Detect_ImageBetweenParagraphs_FigureWithImage()
    {
        // Arrange / Act: two paragraphs with a 200 by 100 image between them
        var page = LayoutTestDocuments.Analyze(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, LayoutTestDocuments.Filler(70, 30))
            .Picture(72, 550, 200, 100)
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 520, 400, Leading, LayoutTestDocuments.Filler(71, 30)));

        // Assert: one figure at the image's place, with the image
        var figure = Assert.Single(page.Figures);
        Assert.Equal(PdfLayoutItemKind.Figure, figure.Kind);
        Assert.NotNull(figure.Image);
        Assert.Equal(72.0, figure.DisplayBounds.X, 3);
        Assert.Equal(792.0 - 650.0, figure.DisplayBounds.Y, 3);
        Assert.Equal(200.0, figure.DisplayBounds.Width, 3);
        Assert.Equal(100.0, figure.DisplayBounds.Height, 3);
        Assert.Null(figure.AlternateDescription);
        Assert.Null(figure.Text);
        Assert.StartsWith("Figure 72,", figure.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that images smaller than the minimum figure size (bullets, icons, rules) are left out.
    /// </summary>
    [Fact]
    public void FigureDetector_Detect_TinyImages_Excluded()
    {
        // Arrange / Act: a bullet, an inline icon, and a thin rule next to 10-point text
        var page = LayoutTestDocuments.Analyze(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 90, 700, 400, Leading, LayoutTestDocuments.Filler(72, 30))
            .Picture(72, 700, 6, 6)
            .Picture(500, 650, 16, 16)
            .Picture(72, 600, 468, 1));

        // Assert: no figure
        Assert.Empty(page.Figures);
    }

    /// <summary>
    ///     Proves that a full-page background image is left out.
    /// </summary>
    [Fact]
    public void FigureDetector_Detect_PageBackground_Excluded()
    {
        // Arrange / Act: a background covering 90 % of the page under text, and a normal figure
        var page = LayoutTestDocuments.Analyze(content => content
            .Picture(20, 20, 572, 752)
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, LayoutTestDocuments.Filler(73, 30))
            .Picture(72, 400, 200, 150));

        // Assert: only the normal figure
        var figure = Assert.Single(page.Figures);
        Assert.Equal(200.0, figure.DisplayBounds.Width, 3);
    }

    /// <summary>
    ///     Proves that an image behind a box of text is left out, while an image with a small label on it stays a
    ///     figure.
    /// </summary>
    [Fact]
    public void FigureDetector_Detect_TextBackgroundAndLabeledChart_BackgroundExcludedChartKept()
    {
        // Arrange / Act: a shaded box behind a paragraph, and a chart with one label on it
        var lines = LayoutTestDocuments.Wrap(PdfStandardFont.Helvetica, Size, 400, LayoutTestDocuments.Filler(74, 40));
        var boxHeight = (lines.Length * Leading) + 6;
        var page = LayoutTestDocuments.Analyze(content => content
            .Picture(66, 712 - boxHeight, 412, boxHeight)
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, lines)
            .Picture(72, 300, 300, 200)
            .TextLines(PdfStandardFont.Helvetica, Size, 100, 400, Leading, "Axis label"));

        // Assert: only the chart is a figure
        var figure = Assert.Single(page.Figures);
        Assert.Equal(300.0, figure.DisplayBounds.Width, 3);
    }

    /// <summary>
    ///     Proves that an image drawn as an artifact is left out when artifacts are honored and kept otherwise.
    /// </summary>
    [Fact]
    public void FigureDetector_Detect_ArtifactImage_ExcludedWhenHonored()
    {
        // Arrange: a logo drawn inside /Artifact marked content
        using var document = LayoutTestDocuments.Build(content => content
            .BeginMarkedContent(new PdfName("Artifact"), new PdfDictionary { ["Type"] = new PdfName("Pagination") })
            .Picture(72, 700, 100, 50)
            .EndMarkedContent());
        var page = document.Pages[0];
        var images = PdfImageExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: detect with and without honoring artifacts
        var honored = FigureDetector.Detect(images, [], [], page.DisplayWidth, page.DisplayHeight, true, PdfFigureOptions.Default, TestContext.Current.CancellationToken);
        var ignored = FigureDetector.Detect(images, [], [], page.DisplayWidth, page.DisplayHeight, false, PdfFigureOptions.Default, TestContext.Current.CancellationToken);

        // Assert: left out only when honored
        Assert.Empty(honored);
        Assert.Single(ignored);
    }

    /// <summary>
    ///     Proves that an image partly off the page is clipped to it and one entirely off the page is left out.
    /// </summary>
    [Fact]
    public void FigureDetector_Detect_OffPageImages_ClippedOrExcluded()
    {
        // Arrange / Act: an image overhanging the left edge and one entirely beyond the right edge
        var page = LayoutTestDocuments.Analyze(content => content
            .Picture(-100, 400, 300, 100)
            .Picture(700, 400, 100, 100));

        // Assert: one figure, clipped at the left page edge
        var figure = Assert.Single(page.Figures);
        Assert.Equal(0.0, figure.DisplayBounds.X, 3);
        Assert.Equal(200.0, figure.DisplayBounds.Width, 3);
    }

    /// <summary>
    ///     Proves that figure keys interleave with the content order of the text: an image drawn between two
    ///     paragraphs sorts between them, and an image drawn after all text sorts last.
    /// </summary>
    [Fact]
    public void FigureDetector_Detect_ContentKeys_InterleaveWithText()
    {
        // Arrange / Act: paragraph, image, paragraph, image
        var page = LayoutTestDocuments.Analyze(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, "Alpha " + LayoutTestDocuments.Filler(75, 20))
            .Picture(72, 500, 100, 100)
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 450, 400, Leading, "Bravo " + LayoutTestDocuments.Filler(76, 20))
            .Picture(300, 100, 100, 100));

        // Assert: the keys order alpha, first image, bravo, second image
        var alpha = Assert.Single(page.Blocks, block => block.Text.StartsWith("Alpha", StringComparison.Ordinal));
        var bravo = Assert.Single(page.Blocks, block => block.Text.StartsWith("Bravo", StringComparison.Ordinal));
        Assert.Equal(2, page.Figures.Count);
        Assert.True(alpha.ContentKey < page.Figures[0].ContentKey);
        Assert.True(page.Figures[0].ContentKey < bravo.ContentKey);
        Assert.True(bravo.ContentKey < page.Figures[1].ContentKey);
        Assert.Equal(bravo.FirstContentIndex, page.Figures[0].ContentKey.Slot);
        Assert.Equal((0, 1), (page.Figures[0].ContentKey.Rank, page.Figures[1].ContentKey.Rank));
    }

    /// <summary>
    ///     Proves that content keys of images without letters on the page, or without a location, are ranked in
    ///     content order after every glyph.
    /// </summary>
    [Fact]
    public void FigureDetector_ContentKeys_NoLettersOrLocations_RankedInOrder()
    {
        // Arrange: two images without locations, and glyphs without letters
        var glyphs = TestGlyphs.Run("ab", 0, 10, 0);

        // Act: key the images against no glyphs and against glyphs without letters
        var alone = FigureDetector.ContentKeys([null, null], [], TestContext.Current.CancellationToken);
        var afterGlyphs = FigureDetector.ContentKeys([null], glyphs, TestContext.Current.CancellationToken);

        // Assert: slots after the last glyph, ranks in list order
        Assert.Equal([LayoutContentKey.ForImage(0, 0), LayoutContentKey.ForImage(0, 1)], alone);
        Assert.Equal([LayoutContentKey.ForImage(2, 0)], afterGlyphs);
    }

    /// <summary>
    ///     Proves the classification of image regions: not drawn, artifact, off page, too small, page background,
    ///     text background, and figure.
    /// </summary>
    [Fact]
    public void FigureDetector_Classify_Regions_ExclusionReasons()
    {
        // Arrange: a 10-point paragraph block at the top left, and its grid
        var blocks = LayoutTestDocuments.BlocksOf([.. TestGlyphs.Run("text on a box", 100, 110, 0), .. TestGlyphs.Run("more text here", 100, 122, 20)]);
        var grid = FigureDetector.BlockGrid(blocks, Size);
        var options = PdfFigureOptions.Default;
        FigureExclusion Classify(PdfDisplayRectangle? bounds, bool isArtifact = false) =>
            FigureDetector.Classify(bounds, isArtifact, 600, 800, Size, grid, options).Exclusion;

        // Act / Assert: each region gets its reason
        Assert.Equal(FigureExclusion.NotDrawn, Classify(null));
        Assert.Equal(FigureExclusion.Artifact, Classify(new PdfDisplayRectangle(300, 300, 100, 100), isArtifact: true));
        Assert.Equal(FigureExclusion.OffPage, Classify(new PdfDisplayRectangle(700, 300, 100, 100)));
        Assert.Equal(FigureExclusion.TooSmall, Classify(new PdfDisplayRectangle(300, 300, 19, 100)));
        Assert.Equal(FigureExclusion.Background, Classify(new PdfDisplayRectangle(0, 0, 600, 800)));
        Assert.Equal(FigureExclusion.TextBackground, Classify(new PdfDisplayRectangle(95, 95, 75, 32)));
        Assert.Equal(FigureExclusion.None, Classify(new PdfDisplayRectangle(80, 80, 300, 200)));
        Assert.Equal(FigureExclusion.None, Classify(new PdfDisplayRectangle(300, 300, 20, 100)));
    }

    /// <summary>
    ///     Proves that the text coverage of an image counts every block lying on it, not a sample: an image under many
    ///     small blocks whose total coverage exceeds the limit is a text background, even though the blocks counted
    ///     before the default candidate limit would not exceed it.
    /// </summary>
    [Fact]
    public void FigureDetector_Classify_ManyBlocksOnImage_AllCountedForCoverage()
    {
        // Arrange: 100 identical small blocks in a column, one per 40 points, all lying on a tall narrow image
        var glyphs = new List<LayoutGlyph>();
        for (var index = 0; index < 100; index++)
        {
            glyphs.AddRange(TestGlyphs.Run("ab", 100, 50 + (index * 40.0), index * 2));
        }

        var blocks = LayoutTestDocuments.BlocksOf(glyphs);
        var grid = FigureDetector.BlockGrid(blocks, Size);
        var image = new PdfDisplayRectangle(90, 0, 40, 4100);
        var blockArea = blocks.Sum(block => block.DisplayBounds.Width * block.DisplayBounds.Height);
        var imageArea = image.Width * image.Height;

        // The limit lies between the coverage of the first 64 blocks and of all 100
        var limit = 0.9 * blockArea / imageArea;
        var options = new PdfFigureOptions { MaxTextCoverage = limit };

        // Act: classify the image
        var exclusion = FigureDetector.Classify(image, false, 600, 5000, Size, grid, options).Exclusion;

        // Assert: all 100 blocks were counted, so the image is a text background
        Assert.Equal(100, blocks.Count);
        Assert.True(0.64 * blockArea / imageArea < limit);
        Assert.Equal(FigureExclusion.TextBackground, exclusion);
    }

    /// <summary>
    ///     Proves that the minimum size and the page and text area limits follow the options.
    /// </summary>
    [Fact]
    public void FigureDetector_Classify_CustomOptions_LimitsFollowOptions()
    {
        // Arrange: no text, a strict and a lenient option set
        var grid = FigureDetector.BlockGrid([], Size);
        var strict = new PdfFigureOptions { MinSizeRatio = 20, MaxPageAreaRatio = 0.1 };
        var lenient = new PdfFigureOptions { MinSizeRatio = 0.1, MaxPageAreaRatio = 1.0, MaxTextCoverage = 1.0 };

        // Act / Assert: the same regions classify differently
        Assert.Equal(FigureExclusion.TooSmall, FigureDetector.Classify(new PdfDisplayRectangle(0, 0, 150, 150), false, 600, 800, Size, grid, strict).Exclusion);
        Assert.Equal(FigureExclusion.Background, FigureDetector.Classify(new PdfDisplayRectangle(0, 0, 300, 300), false, 600, 800, Size, grid, strict).Exclusion);
        Assert.Equal(FigureExclusion.None, FigureDetector.Classify(new PdfDisplayRectangle(0, 0, 2, 2), false, 600, 800, Size, grid, lenient).Exclusion);
        Assert.Equal(FigureExclusion.None, FigureDetector.Classify(new PdfDisplayRectangle(0, 0, 600, 800), false, 600, 800, Size, grid, lenient).Exclusion);
        Assert.Equal(ReadingOrderDetector.DefaultBodySize, FigureDetector.BodySize([]));
    }

    /// <summary>
    ///     Proves that invalid options and arguments are rejected, naming the option.
    /// </summary>
    [Fact]
    public void FigureDetector_Detect_InvalidArguments_Throws()
    {
        // Arrange: empty inputs
        IReadOnlyList<PdfPageImage> images = [];

        // Act / Assert: each invalid value names its option or argument; null arguments throw
        Assert.Equal("MinSizeRatio", Assert.Throws<ArgumentOutOfRangeException>(() => FigureDetector.Detect(images, [], [], 600, 800, true, new PdfFigureOptions { MinSizeRatio = 0 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("MaxPageAreaRatio", Assert.Throws<ArgumentOutOfRangeException>(() => FigureDetector.Detect(images, [], [], 600, 800, true, new PdfFigureOptions { MaxPageAreaRatio = 1.5 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("MaxTextCoverage", Assert.Throws<ArgumentOutOfRangeException>(() => FigureDetector.Detect(images, [], [], 600, 800, true, new PdfFigureOptions { MaxTextCoverage = double.NaN }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("pageWidth", Assert.Throws<ArgumentOutOfRangeException>(() => FigureDetector.Detect(images, [], [], 0, 800, true, PdfFigureOptions.Default, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("pageHeight", Assert.Throws<ArgumentOutOfRangeException>(() => FigureDetector.Detect(images, [], [], 600, double.PositiveInfinity, true, PdfFigureOptions.Default, TestContext.Current.CancellationToken)).ParamName);
        Assert.Throws<ArgumentNullException>(() => FigureDetector.Detect(null!, [], [], 600, 800, true, PdfFigureOptions.Default, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => FigureDetector.Detect(images, null!, [], 600, 800, true, PdfFigureOptions.Default, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => FigureDetector.Detect(images, [], null!, 600, 800, true, PdfFigureOptions.Default, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => FigureDetector.Detect(images, [], [], 600, 800, true, null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => FigureDetector.Detect([null!], [], [], 600, 800, true, PdfFigureOptions.Default, TestContext.Current.CancellationToken));
        Assert.Empty(FigureDetector.Detect(images, [], [], 600, 800, true, PdfFigureOptions.Default, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that a cancelled token stops the detection: a token that is already cancelled throws before any
    ///     work, a token cancelled while the images are read throws instead of completing, and a token that is not
    ///     cancelled
    ///     finds the figure.
    /// </summary>
    [Fact]
    public void FigureDetector_Detect_CancelledToken_ThrowsOperationCanceled()
    {
        // Arrange: a page with a paragraph and an image, its glyphs, blocks, and images, and a cancelled token
        using var document = LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, LayoutTestDocuments.Filler(73, 30))
            .Picture(72, 450, 200, 100));
        var page = document.Pages[0];
        var glyphs = LayoutTestDocuments.Glyphs(document);
        var blocks = LayoutTestDocuments.PageBlocks(document, 0);
        var images = PdfImageExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using var source = new CancellationTokenSource();
        var cancelOnRead = new CancelOnReadList<PdfPageImage>(images, source, 1);

        // Act / Assert: the cancelled token throws, and so does the token cancelled while the images were read
        Assert.ThrowsAny<OperationCanceledException>(() => FigureDetector.Detect(images, glyphs, blocks, page.DisplayWidth, page.DisplayHeight, true, PdfFigureOptions.Default, cancelled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => FigureDetector.Detect(cancelOnRead, glyphs, blocks, page.DisplayWidth, page.DisplayHeight, true, PdfFigureOptions.Default, source.Token));

        // Assert: a token that is not cancelled finds the figure
        Assert.Single(FigureDetector.Detect(images, glyphs, blocks, page.DisplayWidth, page.DisplayHeight, true, PdfFigureOptions.Default, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that keying images among the letters honors the token: a token that is already cancelled throws, and
    ///     a token cancelled while the glyphs are sorted stops the keying long before the end of a large input.
    /// </summary>
    [Fact]
    public void FigureDetector_ContentKeys_CancelledToken_ThrowsOperationCanceled()
    {
        // Arrange: one image and 3,000 glyphs, a cancelled token, and a list that cancels at the first glyph read
        var glyphs = TestGlyphs.Run(new string('a', 3_000), 0, 10, 0);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using var source = new CancellationTokenSource();
        var cancelOnRead = new CancelOnReadList<LayoutGlyph>(glyphs, source, 1);

        // Act / Assert: both tokens throw the standard cancellation, the second long before the sort could end
        Assert.Throws<OperationCanceledException>(() => FigureDetector.ContentKeys([null], glyphs, cancelled.Token));
        Assert.Throws<OperationCanceledException>(() => FigureDetector.ContentKeys([null], cancelOnRead, source.Token));
        Assert.InRange(cancelOnRead.Reads, 1, 4_000);
    }
}
