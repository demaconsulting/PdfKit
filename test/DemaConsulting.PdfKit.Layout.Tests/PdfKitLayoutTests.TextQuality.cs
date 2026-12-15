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
}
