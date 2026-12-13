using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the normalization options of the block text of the BlockSegmenter unit:
///     <see cref="PdfBlockTextOptions.ExpandLigatures"/>, <see cref="PdfBlockTextOptions.UnicodeNormalization"/>, and
///     their effect on <see cref="PdfLayoutBlock.GetText"/> and the page and document text.
/// </summary>
/// <remarks>
///     The pages use a font whose ToUnicode map gives the codes A and D the text of the ligatures U+FB01 and U+FB00 and
///     the code C the text of a letter e with a combining accent, so the blocks hold real letters of such text.
/// </remarks>
public class BlockTextNormalizationTests
{
    /// <summary>
    ///     The content of a page with two lines: "o", the ligature ff, "ice", then the ligature fi, "xed".
    /// </summary>
    private const string Content = "BT /F1 10 Tf 72 700 Td (oDice) Tj 0 -12 Td (Axed) Tj ET";

    /// <summary>
    ///     The text of the block as the font maps it: the ligatures are single characters.
    /// </summary>
    private const string Raw = "o\uFB00ice" + "\n" + "\uFB01xed";

    /// <summary>
    ///     The text of the block with the ligatures expanded.
    /// </summary>
    private const string Clean = "office" + "\n" + "fixed";

    /// <summary>
    ///     Proves that the defaults keep the ligatures, that expansion and NFKC give the letters, and that NFC keeps the
    ///     ligatures, for the block, the page, and the document.
    /// </summary>
    [Fact]
    public void PdfLayoutBlock_GetText_LigatureOptions_ExpandedOnRequestOnly()
    {
        // Arrange: a block whose lines hold the ligatures ff and fi
        using var document = RawPdfFile.OpenMappedText(Content);
        var layout = PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken);
        var block = Assert.Single(layout.Pages[0].Blocks);
        var expand = new PdfBlockTextOptions { ExpandLigatures = true };
        var compatibility = new PdfBlockTextOptions { UnicodeNormalization = PdfUnicodeNormalization.NFKC };
        var composed = new PdfBlockTextOptions { UnicodeNormalization = PdfUnicodeNormalization.NFC };

        // Act / Assert: the default text is as the font maps it, and so is Text
        Assert.Equal(Raw, block.GetText(null));
        Assert.Equal(block.Text, block.GetText(PdfBlockTextOptions.Default));
        Assert.Equal(Raw, block.Text);

        // Assert: the expansion and the compatibility form give the letters, composition does not
        Assert.Equal(Clean, block.GetText(expand));
        Assert.Equal(Clean, block.GetText(compatibility));
        Assert.Equal(Raw, block.GetText(composed));

        // Assert: joined into a paragraph, the expansion is applied to the joined text; the page and the document too
        Assert.Equal("office fixed", block.GetText(new PdfBlockTextOptions { LineBreaks = false, ExpandLigatures = true }));
        Assert.Equal(Clean, layout.Pages[0].GetText(expand));
        Assert.Equal(Clean, layout.GetText(expand));
        Assert.Equal(Raw, layout.GetText());
    }

    /// <summary>
    ///     Proves that NFC composes a letter and its combining accent in the block text, and that an undefined form is
    ///     refused.
    /// </summary>
    [Fact]
    public void PdfLayoutBlock_GetText_NormalizationForm_ComposesAndRefusesUndefined()
    {
        // Arrange: a block with a letter e and a combining acute accent
        using var document = RawPdfFile.OpenMappedText("BT /F1 10 Tf 72 700 Td (oCo) Tj ET");
        var block = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages[0].Blocks);

        // Act / Assert: the default keeps the two code points; NFC and NFKC compose them
        Assert.Equal("oe\u0301o", block.GetText(null));
        Assert.Equal("o\u00E9o", block.GetText(new PdfBlockTextOptions { UnicodeNormalization = PdfUnicodeNormalization.NFC }));
        Assert.Equal("o\u00E9o", block.GetText(new PdfBlockTextOptions { UnicodeNormalization = PdfUnicodeNormalization.NFKC }));
        Assert.Throws<ArgumentOutOfRangeException>(() => block.GetText(new PdfBlockTextOptions { UnicodeNormalization = (PdfUnicodeNormalization)9 }));
    }
}
