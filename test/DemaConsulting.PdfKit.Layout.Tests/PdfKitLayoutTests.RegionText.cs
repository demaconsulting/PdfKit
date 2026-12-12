using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for the text under regions: the words a highlight marks and a link covers, quoted from a layout.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     Proves that a highlight over a phrase and a link over a word give their text from the layout of a document:
    ///     the quote follows the words of the layout, and the same text is found by a region given in display space.
    /// </summary>
    [Fact]
    public void PdfKitLayout_TextUnderRegion_HighlightAndLink_QuotedFromLayout()
    {
        // Arrange: measure the words of a sentence, then highlight "brown fox" and link "jumps"
        const string Sentence = "BT /F1 12 Tf 72 700 Td (The quick brown fox jumps) Tj ET";
        using var plain = RawPdfFile.OpenText(Sentence);
        var measured = PdfLayoutAnalyzer.Analyze(plain, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var words = measured.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).ToDictionary(word => word.Text);
        var brown = words["brown"].Letters;
        var fox = words["fox"].Letters;
        var jumps = words["jumps"].Letters;
        static string Box(IEnumerable<PdfLetter> letters) => string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{letters.Min(letter => letter.Bounds.Left):0.###} {letters.Min(letter => letter.Bounds.Bottom):0.###} {letters.Max(letter => letter.Bounds.Right):0.###} {letters.Max(letter => letter.Bounds.Top):0.###}");
        var phrase = brown.Concat(fox).ToList();
        var left = phrase.Min(letter => letter.Bounds.Left).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        var right = phrase.Max(letter => letter.Bounds.Right).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        var bottom = phrase.Min(letter => letter.Bounds.Bottom).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        var top = phrase.Max(letter => letter.Bounds.Top).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        using var document = AnnotationTestFile.Open(
            new Dictionary<int, string>
            {
                [10] = $"<< /Type /Annot /Subtype /Highlight /Rect [{left} {bottom} {right} {top}] /QuadPoints [{left} {top} {right} {top} {left} {bottom} {right} {bottom}] >>",
                [11] = $"<< /Type /Annot /Subtype /Link /Rect [{Box(jumps)}] /A << /S /URI /URI (https://example.com/jump) >> >>",
            },
            null,
            Sentence);

        // Act: analyze the document and quote the annotations
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var page = layout.Pages[0];
        var annotations = document.Pages[0].GetAnnotations();
        var quote = Assert.IsType<PdfTextMarkupAnnotation>(annotations[0]).GetMarkedText(page);
        var link = Assert.IsType<PdfLinkAnnotation>(annotations[1]);
        var markdown = $"[{link.GetLinkText(page)}]({((PdfUriAction)link.Action!).Uri})";
        var display = page.GetTextIn(document.Pages[0].ToDisplay(PdfQuadrilateral.FromRectangle(new PdfRectangle(0, 0, 612, 792), PdfMatrix.Identity)));

        // Assert: the quote, the Markdown link, and the whole page by a display region
        Assert.Equal("brown fox", quote);
        Assert.Equal("[jumps](https://example.com/jump)", markdown);
        Assert.Equal("The quick brown fox jumps", display);
    }
}
