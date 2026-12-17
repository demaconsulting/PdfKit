using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for the heading levels of the layout: the levels inferred from the font statistics of untagged
///     pages and the levels of the tagged structure.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     Proves that the untagged pages of a document get heading levels from their font statistics through the public
    ///     analyzer, the same on every page, and that the tagged structure keeps its own levels.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_UntaggedHeadings_LevelsFromFontStatistics()
    {
        // Arrange: two pages with a 24 point title, a 16 point heading, and a bold heading of the body size on the
        // first, and the last two on the second; a large page number and a table cell are no headings
        using var document = LayoutTestDocuments.BuildPages(2, (content, index) =>
        {
            if (index == 0)
            {
                content.TextLines(PdfStandardFont.HelveticaBold, 24, 72, 700, 28, "Annual Report");
            }

            content
                .TextLines(PdfStandardFont.Helvetica, 16, 72, index == 0 ? 640 : 700, 20, "Background")
                .Paragraph(PdfStandardFont.Helvetica, 11, 72, index == 0 ? 610 : 670, 468, 14, LayoutTestDocuments.Filler(index + 1, 60) + ".")
                .TextLines(PdfStandardFont.HelveticaBold, 11, 72, 480, 14, "Scope of the Study")
                .Paragraph(PdfStandardFont.Helvetica, 11, 72, 458, 468, 14, LayoutTestDocuments.Filler(index + 5, 60) + ".")
                .TextLines(PdfStandardFont.Helvetica, 20, 500, 36, 22, (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        });

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the levels follow the sizes on both pages, the source says where they come from, and the page
        // numbers and paragraphs have none
        var headings = layout.Pages.Select(page => page.Blocks.Where(block => block.HeadingLevel is not null).Select(block => (block.Text, block.HeadingLevel!.Value)).ToList()).ToList();
        Assert.Equal([("Annual Report", 1), ("Background", 2), ("Scope of the Study", 3)], headings[0]);
        Assert.Equal([("Background", 2), ("Scope of the Study", 3)], headings[1]);
        Assert.All(layout.Pages.SelectMany(page => page.Blocks), block => Assert.Equal(
            block.HeadingLevel is null ? PdfLayoutHeadingSource.None : PdfLayoutHeadingSource.FontStatistics,
            block.HeadingSource));

        // Assert: a tagged document keeps the levels of its structure
        using var tagged = BuildTaggedArticle();
        var taggedPage = Assert.Single(PdfLayoutAnalyzer.Analyze(tagged, null, cancellationToken: TestContext.Current.CancellationToken).Pages);
        Assert.Equal(PdfLayoutHeadingSource.Structure, taggedPage.Items[0].HeadingSource);
        Assert.Equal(1, taggedPage.Items[0].HeadingLevel);
        Assert.All(taggedPage.Items.Skip(1), item => Assert.Equal(PdfLayoutHeadingSource.None, item.HeadingSource));
    }
}
