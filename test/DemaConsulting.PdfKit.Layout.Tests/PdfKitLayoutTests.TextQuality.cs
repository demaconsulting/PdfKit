using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for the quality of the text of a layout: ligatures, normalization, and private use characters.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     Proves through the public analyzer that the text of a page with a ligature and a symbol-font bullet is kept as
    ///     the fonts map it by default, is cleaned on request, and that the bullet is counted and reported.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_LigatureAndPrivateUseText_NormalizedOnRequestAndReported()
    {
        // Arrange: the word "office" drawn with a ligature glyph, then a bullet glyph of a symbol font
        using var document = RawPdfFile.OpenMappedText("BT /F1 10 Tf 72 700 Td (oDice) Tj 40 0 Td (B) Tj ET");

        // Act: analyze the document, and read the text with the defaults and with form KC
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var plain = layout.GetText();
        var clean = layout.GetText(new PdfBlockTextOptions { UnicodeNormalization = PdfUnicodeNormalization.NFKC });

        // Assert: the default text keeps the ligature, the cleaned text has the letters, and both keep the bullet (a
        // block of its own, since it stands apart from the word)
        Assert.Equal("o\uFB00ice\n\n\uF0B7", plain);
        Assert.Equal("office\n\n\uF0B7", clean);

        // Assert: the bullet is counted for the page and the document and reported once for its font
        Assert.Equal((1, 1), (layout.Pages[0].Statistics.PrivateUseCount, layout.Statistics.PrivateUseCount));
        Assert.Single(layout.Issues, issue => issue.Kind == PdfIssueKind.PrivateUseCharacters);
    }

    /// <summary>
    ///     Proves that the text the aggregates of a layout expose (a table cell, the label and body of a list item, a
    ///     figure caption, and the text of a region of the page) is the cleaned text of their blocks: the clean-up of
    ///     <see cref="PdfLayoutOptions.Text"/> is attached to the blocks after the aggregates are built, so they must
    ///     follow it.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_CleanedLayoutText_AggregatesEqualCleanedBlockText()
    {
        // Arrange: a ruled table, a numbered list, and a figure with a caption whose texts hold the trade mark sign and
        // a vulgar fraction, which normalization form KC writes as letters and digits
        var cleaning = new PdfLayoutOptions
        {
            RegionDetection = PdfLayoutRegionDetection.TaggedThenGeometric,
            Text = new PdfTextExtractionOptions { ExpandLigatures = true, UnicodeNormalization = PdfUnicodeNormalization.NFKC, UnmappedCharacter = "?" },
        };
        double[] columns = [120, 80, 80];
        double[] rows = [20, 20, 20];
        var table = RegionTestPages.Analyze(
            content => content.Lines(72, 700, columns, rows).CellTexts(72, 700, columns, rows, [["Part\u2122", "Qty", "Price"], ["Bolt", "12", "0.40"], ["Nut", "30", "0.05"]]),
            cleaning);
        var list = RegionTestPages.Analyze(
            content =>
            {
                for (var index = 0; index < 3; index++)
                {
                    content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700 - (index * 18)).ShowText($"{index + 1}. Take \u00BD cup").EndText();
                }
            },
            cleaning);
        using var figureDocument = LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, "ABOVE " + LayoutTestDocuments.Filler(90, 30))
            .Picture(72, 480, 200, 120)
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 468, Leading, "Fig. 7 Block\u2122 diagram")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 400, 400, Leading, "BELOW " + LayoutTestDocuments.Filler(91, 30)));

        // Act: analyze the figure page with and without the clean-up
        var figurePage = PdfLayoutAnalyzer.Analyze(figureDocument, cleaning, TestContext.Current.CancellationToken).Pages[0];
        var plainFigure = PdfLayoutAnalyzer.Analyze(figureDocument, null, TestContext.Current.CancellationToken).Pages[0];

        // Assert: the table cell is the cleaned text of its block
        var region = Assert.IsType<PdfLayoutTable>(Assert.Single(table.Regions));
        var cells = region.Rows.SelectMany(row => row.Cells).Where(cell => cell.Blocks.Count > 0).ToList();
        Assert.NotEmpty(cells);
        Assert.All(cells, cell => Assert.Equal(string.Join('\n', cell.Blocks.Select(block => block.Text)), cell.Text));
        Assert.Contains(cells, cell => cell.Text == "PartTM");

        // Assert: the label and the body of each list item are the cleaned text of their blocks, and the fraction is cleaned
        var items = Assert.IsType<PdfLayoutList>(Assert.Single(list.Regions)).ListItems;
        Assert.Equal(["1.", "2.", "3."], items.Select(item => item.LabelText));
        Assert.Equal(["Take 1\u20442 cup", "Take 1\u20442 cup", "Take 1\u20442 cup"], items.Select(item => item.BodyText));
        Assert.All(items, item => Assert.Equal(string.Join('\n', item.BodyBlocks.Select(block => block.Text)), item.BodyText));
        Assert.All(items, item => Assert.Equal(string.Join(' ', item.LabelBlocks.Select(block => block.Text)), item.LabelText));

        // Assert: the caption and the text of the region of the page are the cleaned text, while the default keeps it
        var figure = Assert.Single(figurePage.Figures);
        Assert.Equal("Fig. 7 BlockTM diagram", figure.CaptionText);
        Assert.Equal("Fig. 7 BlockTM diagram", figurePage.GetTextIn(figure.CaptionBlocks[0].DisplayBounds));
        Assert.Equal("Fig. 7 Block\u2122 diagram", Assert.Single(plainFigure.Figures).CaptionText);
        Assert.Equal("Fig. 7 Block\u2122 diagram", plainFigure.GetTextIn(figure.CaptionBlocks[0].DisplayBounds));
    }
}
