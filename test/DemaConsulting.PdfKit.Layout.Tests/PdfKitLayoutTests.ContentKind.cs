using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for the content kind of a page: telling the scan of a page from a page of text.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     Proves through the public analyzer that a page of visible text is not a scan, that a page whose text is
    ///     invisible is an OCR text layer and probably scanned, and that the hidden text issue is still reported.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_ScannedAndTextPages_ContentKindAndIssue()
    {
        // Arrange: a page of visible text, and a page whose text is all invisible (rendering mode 3)
        using var visible = RawPdfFile.OpenText("BT /F1 12 Tf 72 700 Td (Ordinary visible text) Tj ET");
        using var invisible = RawPdfFile.OpenText("BT /F1 12 Tf 72 700 Td 3 Tr (Recognized text layer) Tj ET");
        var options = new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark } };

        // Act: analyze both
        var text = PdfLayoutAnalyzer.Analyze(visible, options, TestContext.Current.CancellationToken).Pages[0];
        var layer = PdfLayoutAnalyzer.Analyze(invisible, options, TestContext.Current.CancellationToken).Pages[0];

        // Assert: the visible page is text and not scanned; the invisible one is an OCR layer and probably scanned
        Assert.Equal((PdfLayoutContentKind.Text, false), (text.ContentKind, text.IsLikelyScanned));
        Assert.Equal((PdfLayoutContentKind.OcrLayer, true), (layer.ContentKind, layer.IsLikelyScanned));

        // Assert: the issue that says it is still there
        Assert.Contains("likely an OCR text layer", Assert.Single(layer.Issues, issue => issue.Kind == PdfIssueKind.HiddenText).Message, StringComparison.Ordinal);
    }
}
