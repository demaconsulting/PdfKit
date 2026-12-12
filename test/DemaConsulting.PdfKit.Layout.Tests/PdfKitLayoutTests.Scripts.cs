using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for the superscript and subscript classification of words and the monospace classification of
///     letters, words, lines, and blocks, through the public analyzer on tagged and untagged pages.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     Draws a line of 10-point text with a footnote marker (a raised 6-point digit) and a chemical formula (a
    ///     lowered 6-point digit).
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <returns>The content builder.</returns>
    private static PdfContentBuilder DrawScriptLine(PdfContentBuilder content) => content
        .BeginText().SetFont(PdfStandardFont.Helvetica, Size).MoveText(72, 700)
        .ShowText("See note")
        .SetFont(PdfStandardFont.Helvetica, 6).SetTextRise(4).ShowText("1")
        .SetFont(PdfStandardFont.Helvetica, Size).SetTextRise(0).ShowText(" about H")
        .SetFont(PdfStandardFont.Helvetica, 6).SetTextRise(-2).ShowText("2")
        .SetFont(PdfStandardFont.Helvetica, Size).SetTextRise(0).ShowText("O")
        .EndText();

    /// <summary>
    ///     Proves that a footnote marker is a superscript and a chemical index a subscript on an untagged page and on a
    ///     tagged page alike, that the text of the line is unchanged, and that the line options switch the
    ///     classification off.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Scripts_FootnoteMarker_Superscript()
    {
        // Arrange: the same line on an untagged page and inside a tagged paragraph
        using var untagged = LayoutTestDocuments.Build(content => DrawScriptLine(content));
        using var tagged = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent().Tagged("P", 0, content => DrawScriptLine(content)).Finish();
            structure.Mcid(structure.Element(structure.Element(null, "Document"), "P", pages[0]), 0);
        });

        // Act: analyze both, and the untagged one with the classification off
        var geometry = PdfLayoutAnalyzer.Analyze(untagged, null, cancellationToken: TestContext.Current.CancellationToken);
        var structured = PdfLayoutAnalyzer.Analyze(tagged, null, cancellationToken: TestContext.Current.CancellationToken);
        var off = PdfLayoutAnalyzer.Analyze(
            untagged, new PdfLayoutOptions { Lines = new PdfLineOptions { DetectBaselineShift = false } }, TestContext.Current.CancellationToken);

        // Assert: both paths classify the same words and keep the text
        Assert.Equal((PdfLayoutSource.Geometry, PdfLayoutSource.Structure), (geometry.Pages[0].Source, structured.Pages[0].Source));
        foreach (var layout in new[] { geometry, structured })
        {
            var words = layout.Pages[0].Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).ToList();
            Assert.Equal("See note1 about H2O", layout.Pages[0].GetText());
            Assert.Equal(
                [("1", PdfBaselineShift.Superscript), ("2", PdfBaselineShift.Subscript)],
                words.Where(word => word.BaselineShift != PdfBaselineShift.None).Select(word => (word.Text, word.BaselineShift)));
        }

        // Assert: the switch removes the classification and nothing else
        var plain = off.Pages[0].Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).ToList();
        Assert.All(plain, word => Assert.Equal(PdfBaselineShift.None, word.BaselineShift));
        Assert.Equal("See note1 about H2O", off.Pages[0].GetText());
    }

    /// <summary>
    ///     Proves that a block of Courier lines is monospace with a ratio of 1, that a block of Helvetica prose is not,
    ///     and that a mixed line has the fraction of its letters in the monospace font, on an untagged and a tagged
    ///     page.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Monospace_CourierBlock_FractionOne()
    {
        // Arrange: a Courier code block, a Helvetica paragraph, and a Helvetica line with an inline Courier word
        static PdfContentBuilder Draw(PdfContentBuilder content) => content
            .TextLines(PdfStandardFont.Courier, Size, 72, 700, Leading, "int main(void)", "{ return 0; }")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 600, Leading, "Plain prose in a proportional font")
            .BeginText().SetFont(PdfStandardFont.Helvetica, Size).MoveText(72, 500)
            .ShowText("Call ").SetFont(PdfStandardFont.Courier, Size).ShowText("main")
            .EndText();
        using var untagged = LayoutTestDocuments.Build(content => Draw(content));
        using var tagged = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent().Tagged("P", 0, content => Draw(content)).Finish();
            structure.Mcid(structure.Element(structure.Element(null, "Document"), "P", pages[0]), 0);
        });

        // Act: analyze both
        var geometry = PdfLayoutAnalyzer.Analyze(untagged, null, cancellationToken: TestContext.Current.CancellationToken);
        var structured = PdfLayoutAnalyzer.Analyze(tagged, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the geometry path has one block per paragraph with the expected ratios
        var blocks = geometry.Pages[0].Blocks;
        Assert.Equal(3, blocks.Count);
        Assert.Equal([1.0, 0.0], blocks.Take(2).Select(block => block.Font.MonospaceRatio));
        Assert.Equal([true, false], blocks.Take(2).Select(block => block.Font.IsMonospace));
        Assert.All(blocks[0].Lines, line => Assert.True(line.Font.IsMonospace));
        Assert.All(blocks[0].Lines.SelectMany(line => line.Words), word => Assert.True(word.IsMonospace));

        // Assert: the inline Courier word is monospace, the rest of its line is not, and the line holds the fraction
        var mixed = Assert.Single(blocks[2].Lines);
        Assert.Equal([false, true], mixed.Words.Select(word => word.IsMonospace));
        Assert.Equal(4.0 / 8.0, mixed.Font.MonospaceRatio, 6);

        // Assert: the tagged path agrees on the letters of its single block
        var all = structured.Pages[0].Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).ToList();
        Assert.Equal(["int", "main(void)", "{", "return", "0;", "}"], all.Where(word => word.IsMonospace).Select(word => word.Text).Take(6));
        Assert.Contains(all, word => word.Text == "Plain" && !word.IsMonospace);
    }
}
