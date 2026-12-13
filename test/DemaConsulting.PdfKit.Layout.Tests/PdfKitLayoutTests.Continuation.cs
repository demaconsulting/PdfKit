using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for the continuation of paragraphs across page breaks.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     Proves that a paragraph broken by a page break is linked through the public analyzer, with the partner's page,
    ///     and that the text of the blocks is unchanged.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_ParagraphAcrossPages_BlocksLinked()
    {
        // Arrange: a paragraph that ends in the middle of a sentence, and its rest on the next page
        using var document = LayoutTestDocuments.BuildPages(2, (content, index) => content.Paragraph(
            PdfStandardFont.Helvetica,
            Size,
            72,
            700,
            400,
            Leading,
            index == 0 ? "The report was finished late because the" : "review took longer than planned."));

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the blocks reach each other, and each keeps its own text
        var (first, second) = (layout.Pages[0].Blocks[0], layout.Pages[1].Blocks[0]);
        Assert.Same(second, first.NextPart);
        Assert.Same(first, second.PreviousPart);
        Assert.Equal(1, first.NextPart!.PageIndex);
        Assert.Equal("The report was finished late because the", first.Text);
        Assert.Equal("review took longer than planned.", second.Text);
    }
}
