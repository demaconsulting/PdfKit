using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the content kind of a page of the PdfLayoutAnalyzer unit: <see cref="PdfLayoutContentKind"/>,
///     <see cref="PdfLayoutPage.ContentKind"/>, <see cref="PdfLayoutPage.IsLikelyScanned"/>, and
///     <see cref="PageContentClassifier"/>, on pages with text, an invisible text layer, a page image, and nothing.
/// </summary>
/// <remarks>
///     The pages are synthetic, built with the PdfKitCore content builder (a page-sized picture stands for the scan) and
///     analyzed through <see cref="PdfLayoutAnalyzer"/>, so the kind is decided on the letters and images of the real
///     pipeline.
/// </remarks>
public class LayoutPageContentTests
{
    /// <summary>
    ///     Proves that a page of visible text is text, not a scan, also with a small figure, and that a blank page and a
    ///     page with only a small image are empty.
    /// </summary>
    [Fact]
    public void PdfLayoutPage_ContentKind_TextAndEmptyPages_TextOrEmpty()
    {
        // Arrange: a text page with a figure, a blank page, and a page with a small image only
        var text = Analyze(content => content
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 700, 400, 12, LayoutTestDocuments.Filler(1, 30))
            .Picture(72, 400, 200, 100));
        var blank = Analyze(_ => { });
        var small = Analyze(content => content.Picture(72, 400, 100, 100));

        // Act / Assert: text, empty, and empty; none is a scan
        Assert.Equal(PdfLayoutContentKind.Text, text.ContentKind);
        Assert.Equal(PdfLayoutContentKind.Empty, blank.ContentKind);
        Assert.Equal(PdfLayoutContentKind.Empty, small.ContentKind);
        Assert.All([text, blank, small], page => Assert.False(page.IsLikelyScanned));
    }

    /// <summary>
    ///     Proves that a page whose only content is a page-sized image is image only and probably scanned, although the
    ///     image is not a figure, and that no image is looked for when images are not included.
    /// </summary>
    [Fact]
    public void PdfLayoutPage_ContentKind_PageSizedImageWithoutText_ImageOnly()
    {
        // Arrange: a picture over the whole page, and one over a bit less than half of it
        using var scan = LayoutTestDocuments.Build(content => content.Picture(0, 0, 612, 792));
        var half = Analyze(content => content.Picture(0, 0, 612, 380));

        // Act: analyze the scan with images, and without
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(scan, null, TestContext.Current.CancellationToken).Pages);
        var noImages = Assert.Single(PdfLayoutAnalyzer.Analyze(scan, new PdfLayoutOptions { IncludeImages = false }, TestContext.Current.CancellationToken).Pages);

        // Assert: image only and scanned, with no figure; not so without images, and a picture below half is not a scan
        Assert.Equal((PdfLayoutContentKind.ImageOnly, true), (page.ContentKind, page.IsLikelyScanned));
        Assert.Empty(page.Figures);
        Assert.Equal(PdfLayoutContentKind.Empty, noImages.ContentKind);
        Assert.Equal(PdfLayoutContentKind.Empty, half.ContentKind);
    }

    /// <summary>
    ///     Proves that a page whose letters are mostly invisible is an OCR text layer and probably scanned, with the same
    ///     verdict as the hidden text issue, whatever the hidden text option says, and that a page with more visible
    ///     than invisible letters is text.
    /// </summary>
    [Fact]
    public void PdfLayoutPage_ContentKind_MostlyInvisibleLetters_OcrLayerLikeTheIssue()
    {
        // Arrange: a page image with an invisible text layer, and a page of visible text with a few invisible letters
        using var scan = LayoutTestDocuments.Build(content => content.Picture(0, 0, 612, 792).InvisibleText(72, 700, "recognized words of the scan"));
        using var mixed = LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 700, 400, 12, LayoutTestDocuments.Filler(2, 30))
            .InvisibleText(72, 300, "hidden"));

        // Act: analyze with each hidden text handling, and the mixed page with marking
        var kinds = new[] { PdfHiddenTextHandling.Include, PdfHiddenTextHandling.Mark, PdfHiddenTextHandling.Exclude }
            .Select(handling => Assert.Single(PdfLayoutAnalyzer.Analyze(scan, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = handling } }, TestContext.Current.CancellationToken).Pages))
            .ToList();
        var mark = Assert.Single(PdfLayoutAnalyzer.Analyze(mixed, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark } }, TestContext.Current.CancellationToken).Pages);

        // Assert: the scan is an OCR layer in every handling, and the marked ones keep the issue that says so
        Assert.All(kinds, page => Assert.Equal((PdfLayoutContentKind.OcrLayer, true), (page.ContentKind, page.IsLikelyScanned)));
        Assert.All(kinds.Skip(1), page => Assert.Contains("likely an OCR text layer", Assert.Single(page.Issues, issue => issue.Kind == PdfIssueKind.HiddenText).Message, StringComparison.Ordinal));

        // Assert: the mixed page is text, and its issue does not call the hidden letters a text layer
        Assert.Equal((PdfLayoutContentKind.Text, false), (mark.ContentKind, mark.IsLikelyScanned));
        Assert.DoesNotContain("OCR", Assert.Single(mark.Issues, issue => issue.Kind == PdfIssueKind.HiddenText).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the invisible letters count as seen when they are left out of the layout, that a text layer that is
    ///     not extracted leaves the page image only, and that caller letters give the same kind.
    /// </summary>
    [Fact]
    public void PdfLayoutPage_ContentKind_ExcludedAndDroppedInvisibleText_ConsistentKinds()
    {
        // Arrange: a scan with an invisible text layer
        using var scan = LayoutTestDocuments.Build(content => content.Picture(0, 0, 612, 792).InvisibleText(72, 700, "recognized words of the scan"));
        var page = scan.Pages[0];
        var token = TestContext.Current.CancellationToken;

        // Act: exclude the hidden letters, drop the invisible text at the extraction, and analyze caller letters
        var excluded = PdfLayoutAnalyzer.AnalyzePage(scan, 0, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude } }, token);
        var dropped = PdfLayoutAnalyzer.AnalyzePage(scan, 0, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { IncludeInvisibleText = false } }, token);
        var letters = PdfTextExtractor.Extract(page, null, token).Letters;
        var fromLetters = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, PdfImageExtractor.Extract(page, null, cancellationToken: token), null, token);

        // Assert: the left-out letters are still the text layer, dropped ones leave an image only page, caller letters agree
        Assert.Empty(excluded.Blocks);
        Assert.Equal(PdfLayoutContentKind.OcrLayer, excluded.ContentKind);
        Assert.Equal(PdfLayoutContentKind.ImageOnly, dropped.ContentKind);
        Assert.Equal(PdfLayoutContentKind.OcrLayer, fromLetters.ContentKind);
    }

    /// <summary>
    ///     Proves the text layer rule at its boundary: at least half of the letters seen, and at least one.
    /// </summary>
    [Fact]
    public void PageContentClassifier_IsOcrTextLayer_HalfOfLettersSeen_Boundary()
    {
        // Act / Assert: half is enough, fewer is not, none never is
        Assert.True(PageContentClassifier.IsOcrTextLayer(5, 10));
        Assert.False(PageContentClassifier.IsOcrTextLayer(4, 10));
        Assert.True(PageContentClassifier.IsOcrTextLayer(1, 1));
        Assert.False(PageContentClassifier.IsOcrTextLayer(0, 0));
    }

    /// <summary>
    ///     Proves the coverage of images: the largest counts, clipped to the page, and undrawn, hidden, and off-page
    ///     images and a page without area give none.
    /// </summary>
    [Fact]
    public void PageContentClassifier_Coverage_LargestClippedDrawnVisibleImage()
    {
        // Arrange: a 612 by 792 page with a quarter-page image, a half-page image hanging over the left edge by half,
        // and a page-sized image
        using var document = LayoutTestDocuments.Build(content => content
            .Picture(0, 0, 306, 396)
            .Picture(-306, 0, 612, 396)
            .Picture(0, 0, 612, 792));
        var images = PdfImageExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Act / Assert: all together cover the page, the first two cover a quarter, nothing covers nothing
        Assert.Equal(1.0, PageContentClassifier.Coverage(images, 612, 792), 6);
        Assert.Equal(0.25, PageContentClassifier.Coverage(images.Take(2), 612, 792), 6);
        Assert.Equal(0.0, PageContentClassifier.Coverage([], 612, 792));
        Assert.Equal(0.0, PageContentClassifier.Coverage(images, 0, 792));
    }

    /// <summary>
    ///     Analyzes a one-page document drawn by a callback.
    /// </summary>
    /// <param name="draw">Draws the page content.</param>
    /// <returns>The analyzed page.</returns>
    private static PdfLayoutPage Analyze(Action<PdfContentBuilder> draw)
    {
        using var document = LayoutTestDocuments.Build(draw);
        return Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);
    }
}
