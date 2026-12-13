using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the text quality reporting of the PdfLayoutAnalyzer unit: the private use letters and their issue
///     on every path, and the effect of the replacement text options on the text of the layout.
/// </summary>
/// <remarks>
///     The pages use a font whose ToUnicode map gives the code B the private use character U+F0B7, built through the
///     public PdfKitCore API and analyzed through <see cref="PdfLayoutAnalyzer"/>.
/// </remarks>
public class LayoutTextQualityTests
{
    /// <summary>
    ///     Proves that the private use letters are counted on the page and the document, reported by an issue per font,
    ///     and left in the text, and that a page without any has no count and no issue.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_PrivateUseLetters_CountAndIssue()
    {
        // Arrange: a bullet of a symbol font and a line of ordinary text
        using var document = RawPdfFile.OpenMappedText("BT /F1 10 Tf 72 700 Td (B) Tj 20 0 Td (item text) Tj 0 -40 Td (BB) Tj ET");
        using var plain = RawPdfFile.OpenMappedText("BT /F1 10 Tf 72 700 Td (item text) Tj ET");

        // Act: analyze both
        var layout = PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken);
        var clean = PdfLayoutAnalyzer.Analyze(plain, null, TestContext.Current.CancellationToken);

        // Assert: three private use letters, one issue for the font, and the characters stay in the text
        var page = Assert.Single(layout.Pages);
        Assert.Equal((3, 3), (page.PrivateUseCount, layout.PrivateUseCount));
        var issue = Assert.Single(page.Issues, candidate => candidate.Kind == PdfExtractionIssueKind.PrivateUseCharacters);
        Assert.Equal((3, PdfExtractionIssueSeverity.Information), (issue.Count, issue.Severity));
        Assert.Contains("\uF0B7", page.GetText(), StringComparison.Ordinal);
        Assert.Equal(0, page.UnmappedGlyphCount);

        // Assert: the clean page reports nothing
        Assert.Equal((0, 0), (clean.Pages[0].PrivateUseCount, clean.PrivateUseCount));
        Assert.DoesNotContain(clean.Pages[0].Issues, candidate => candidate.Kind == PdfExtractionIssueKind.PrivateUseCharacters);
    }

    /// <summary>
    ///     Proves that the letters a caller extracted give the same count and issue, and that a letter inside an applied
    ///     replacement text is not counted.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnalyzeLetters_PrivateUseLetters_CountAndIssue()
    {
        // Arrange: two private use letters, and one inside a replacement text
        using var document = RawPdfFile.OpenMappedText("BT /F1 10 Tf 72 700 Td (BB) Tj /Span <</ActualText (-)>> BDC (B) Tj EMC ET");
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken).Letters;

        // Act: analyze the letters with replacement text applied (the default) and not applied
        var applied = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, null, TestContext.Current.CancellationToken);
        var notApplied = PdfLayoutAnalyzer.AnalyzeLetters(
            page,
            letters,
            null,
            new PdfLayoutOptions { Text = new PdfTextExtractionOptions { ApplyActualText = false } },
            TestContext.Current.CancellationToken);

        // Assert: the covered letter counts only when the replacement is not applied, and each count has one issue
        Assert.Equal(2, applied.PrivateUseCount);
        Assert.Equal(3, notApplied.PrivateUseCount);
        Assert.Equal(2, Assert.Single(applied.Issues, issue => issue.Kind == PdfExtractionIssueKind.PrivateUseCharacters).Count);
        Assert.Equal(3, Assert.Single(notApplied.Issues, issue => issue.Kind == PdfExtractionIssueKind.PrivateUseCharacters).Count);
    }

    /// <summary>
    ///     Proves that the replacement text of an <c>/ActualText</c> span is in the word, line, and block text by default,
    ///     and that it is left out when either the text options or the word options turn it off.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_ActualText_AppliedUnlessEitherOptionIsOff()
    {
        // Arrange: a span whose replacement text is "xy" around the glyphs "ab"
        using var document = RawPdfFile.OpenText("BT /F1 10 Tf 72 700 Td /Span <</ActualText (xy)>> BDC (ab) Tj EMC ET");

        // Act: analyze with the defaults, with the extraction option off, and with the word option off
        var byDefault = PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken);
        var textOff = PdfLayoutAnalyzer.Analyze(
            document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { ApplyActualText = false } }, TestContext.Current.CancellationToken);
        var wordsOff = PdfLayoutAnalyzer.Analyze(
            document, new PdfLayoutOptions { Words = new PdfWordOptions { ApplyActualText = false } }, TestContext.Current.CancellationToken);

        // Assert: the replacement is in the word, the block, and the page text only by default
        var block = Assert.Single(byDefault.Pages[0].Blocks);
        Assert.Equal("xy", block.Lines[0].Words[0].Text);
        Assert.Equal("xy", block.Text);
        Assert.Equal("xy", byDefault.GetText());
        Assert.Equal("ab", Assert.Single(textOff.Pages[0].Blocks).Text);
        Assert.Equal("ab", Assert.Single(wordsOff.Pages[0].Blocks).Text);
    }
}
