using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests for the text normalization of the PdfTextExtractor unit: <see cref="PdfTextNormalizer"/>,
///     <see cref="PdfUnicodeNormalization"/>, the ligature and normalization options of
///     <see cref="PdfTextExtractionOptions"/>, and the private use count and issue.
/// </summary>
/// <remarks>
///     The pages use a font whose ToUnicode map gives the codes A, B, and C the text of the ligature U+FB01, of the
///     private use character U+F0B7, and of a letter with a combining accent, so the extraction runs on real letters.
/// </remarks>
public class PdfTextNormalizationTests
{
    /// <summary>
    ///     The ligature fi (U+FB01), which the code A maps to.
    /// </summary>
    private const string Ligature = "\uFB01";

    /// <summary>
    ///     The private use character U+F0B7, which the code B maps to (the bullet of a symbol font).
    /// </summary>
    private const string Bullet = "\uF0B7";

    /// <summary>
    ///     A letter e and a combining acute accent, which the code C maps to.
    /// </summary>
    private const string Decomposed = "e\u0301";

    /// <summary>
    ///     Proves that the default options keep the text exactly as the fonts map it, and that the private use glyph is
    ///     counted, flagged on its letter, and summarized by one issue of information severity.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_PrivateUseGlyph_CountedFlaggedAndReported()
    {
        // Arrange: the ligature, the private use character, and the decomposed letter
        using var document = Open("BT /F 10 Tf (ABC) Tj ET");

        // Act: extract with the default options
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the text is unchanged; one private use glyph, on the second letter
        Assert.Equal(Ligature + Bullet + Decomposed, text.Text);
        Assert.Equal(1, text.Statistics.PrivateUseCount);
        Assert.Equal([false, true, false], text.Letters.Select(letter => letter.IsPrivateUse));
        Assert.Equal(0, text.Statistics.UnmappedGlyphCount);

        // Assert: one issue for the font, named, counted, and not a warning
        var issue = Assert.Single(text.Issues);
        Assert.Equal(
            (PdfIssueKind.PrivateUseCharacters, PdfIssueSeverity.Information, 1, 0),
            (issue.Kind, issue.Severity, issue.Count, issue.PageIndex));
        Assert.Equal("font F (Helvetica): 1 glyph maps to private use characters, which have no standard meaning", issue.Message);
        Assert.Equal(24, (int)PdfIssueKind.PrivateUseCharacters);
    }

    /// <summary>
    ///     Proves that ligature expansion rewrites the plain text only: the letters keep their own text.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ExpandLigatures_TextExpandedLettersKept()
    {
        // Arrange: the ligature, the private use character, and the decomposed letter
        using var document = Open("BT /F 10 Tf (ABC) Tj ET");

        // Act: extract with ligatures expanded
        var text = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { ExpandLigatures = true }, TestContext.Current.CancellationToken);

        // Assert: the text holds the letters; the letter still holds the ligature; the private use glyph is still counted
        Assert.Equal("fi" + Bullet + Decomposed, text.Text);
        Assert.Equal(Ligature, text.Letters[0].Text);
        Assert.Equal(1, text.Statistics.PrivateUseCount);
    }

    /// <summary>
    ///     Proves that NFC composes a letter and its accent, that NFKC also expands the ligature, and that neither
    ///     changes the private use character or its count.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_UnicodeNormalization_NfcComposesNfkcExpands()
    {
        // Arrange: the ligature, the private use character, and the decomposed letter
        using var document = Open("BT /F 10 Tf (ABC) Tj ET");
        var page = document.Pages[0];

        // Act: extract with NFC, with NFKC, and with NFC after expanding the ligatures
        var nfc = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { UnicodeNormalization = PdfUnicodeNormalization.NFC }, TestContext.Current.CancellationToken);
        var nfkc = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { UnicodeNormalization = PdfUnicodeNormalization.NFKC }, TestContext.Current.CancellationToken);
        var both = PdfTextExtractor.Extract(
            page,
            new PdfTextExtractionOptions { ExpandLigatures = true, UnicodeNormalization = PdfUnicodeNormalization.NFC },
            TestContext.Current.CancellationToken);

        // Assert: NFC keeps the ligature and composes; NFKC and the combination expand and compose
        Assert.Equal(Ligature + Bullet + "\u00E9", nfc.Text);
        Assert.Equal("fi" + Bullet + "\u00E9", nfkc.Text);
        Assert.Equal(nfkc.Text, both.Text);
        Assert.All([nfc, nfkc, both], result => Assert.Equal(1, result.Statistics.PrivateUseCount));
    }

    /// <summary>
    ///     Proves that a private use glyph inside an applied replacement text is not counted, and is counted when the
    ///     replacement text is not applied.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ActualTextCoversPrivateUse_NotCounted()
    {
        // Arrange: the private use glyph inside a span whose replacement text is a bullet sign
        using var document = Open("BT /F 10 Tf /Span <</ActualText (-)>> BDC (B) Tj EMC ET");
        var page = document.Pages[0];

        // Act: extract with replacement text applied (the default) and not applied
        var applied = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var notApplied = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { ApplyActualText = false }, TestContext.Current.CancellationToken);

        // Assert: applied, the text is the replacement and nothing is counted or reported; not applied, the glyph counts
        Assert.Equal(("-", 0), (applied.Text, applied.Statistics.PrivateUseCount));
        Assert.Empty(applied.Issues);
        Assert.Equal((Bullet, 1), (notApplied.Text, notApplied.Statistics.PrivateUseCount));
        Assert.Single(notApplied.Issues, issue => issue.Kind == PdfIssueKind.PrivateUseCharacters);
    }

    /// <summary>
    ///     Proves that the private use issue counts against the issue budget like the other summaries.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_PrivateUseIssue_CountsAgainstIssueLimit()
    {
        // Arrange: a private use glyph and an issue budget of 0
        using var document = Open("BT /F 10 Tf (B) Tj ET");

        // Act: extract with no issue allowed
        var text = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { MaxIssues = 0 }, TestContext.Current.CancellationToken);

        // Assert: the glyph is counted, the summary dropped, and the page says the budget was spent
        Assert.Equal(1, text.Statistics.PrivateUseCount);
        Assert.DoesNotContain(text.Issues, issue => issue.Kind == PdfIssueKind.PrivateUseCharacters);
        Assert.Single(text.Issues, issue => issue.Kind == PdfIssueKind.IssueLimitReached);
    }

    /// <summary>
    ///     Proves that the extractor refuses a normalization form that is not defined.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Constructor_UndefinedNormalization_Throws()
    {
        // Arrange: a page
        using var document = Open("BT ET");

        // Act / Assert: an undefined form is refused
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextExtractor(
            document.Pages[0], new PdfTextExtractionOptions { UnicodeNormalization = (PdfUnicodeNormalization)99 }));
    }

    /// <summary>
    ///     Proves that ligatures are expanded to their letters, that the same instance comes back when there is none, and
    ///     that null is refused.
    /// </summary>
    [Fact]
    public void PdfTextNormalizer_ExpandLigatures_LatinAndArmenian_Letters()
    {
        // Arrange: every Latin ligature and every Armenian ligature between ordinary text
        var latin = "a\uFB00 \uFB01 \uFB02 \uFB03 \uFB04 \uFB05 \uFB06z";
        var armenian = "\uFB13\uFB14\uFB15\uFB16\uFB17";
        const string Plain = "no ligatures here";

        // Act / Assert: each becomes its letters
        Assert.Equal("aff fi fl ffi ffl st stz", PdfTextNormalizer.ExpandLigatures(latin));
        Assert.Equal("\u0574\u0576\u0574\u0565\u0574\u056B\u057E\u0576\u0574\u056D", PdfTextNormalizer.ExpandLigatures(armenian));
        Assert.Same(Plain, PdfTextNormalizer.ExpandLigatures(Plain));
        Assert.Throws<ArgumentNullException>(() => PdfTextNormalizer.ExpandLigatures(null!));
    }

    /// <summary>
    ///     Proves that the forms are applied after the ligatures, that an undefined form and null are refused, and that
    ///     text that is not valid Unicode is kept as it is.
    /// </summary>
    [Fact]
    public void PdfTextNormalizer_Normalize_FormsAndInvalidText_Applied()
    {
        // Arrange: a decomposed letter, a compatibility character, and an unpaired surrogate
        var unpaired = "a\uD800b";

        // Act / Assert: no form and no ligatures keeps the instance; each form does its work
        Assert.Same(Decomposed, PdfTextNormalizer.Normalize(Decomposed, false, PdfUnicodeNormalization.None));
        Assert.Equal("\u00E9", PdfTextNormalizer.Normalize(Decomposed, false, PdfUnicodeNormalization.NFC));
        Assert.Equal("\uFB01", PdfTextNormalizer.Normalize("\uFB01", false, PdfUnicodeNormalization.NFC));
        Assert.Equal("fi", PdfTextNormalizer.Normalize("\uFB01", false, PdfUnicodeNormalization.NFKC));
        Assert.Equal("\u00E9fi", PdfTextNormalizer.Normalize(Decomposed + "\uFB01", true, PdfUnicodeNormalization.NFC));
        Assert.Equal(unpaired, PdfTextNormalizer.Normalize(unpaired, true, PdfUnicodeNormalization.NFKC));
        Assert.Throws<ArgumentNullException>(() => PdfTextNormalizer.Normalize(null!, false, PdfUnicodeNormalization.None));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfTextNormalizer.Normalize("a", false, (PdfUnicodeNormalization)7));
    }

    /// <summary>
    ///     Proves that private use code points are found in the BMP and in the supplementary planes, and that ordinary
    ///     text, the neighbors of the range, and an unpaired surrogate are not.
    /// </summary>
    [Fact]
    public void PdfTextNormalizer_ContainsPrivateUse_RangesAndNeighbors()
    {
        // Act / Assert: the ends of the BMP range and the supplementary planes are private use
        Assert.True(PdfTextNormalizer.ContainsPrivateUse("a\uE000"));
        Assert.True(PdfTextNormalizer.ContainsPrivateUse("\uF8FF"));
        Assert.True(PdfTextNormalizer.ContainsPrivateUse(char.ConvertFromUtf32(0xF0000)));
        Assert.True(PdfTextNormalizer.ContainsPrivateUse("x" + char.ConvertFromUtf32(0x10FFFD)));

        // Assert: the neighbors, ordinary text, a lone surrogate, and an empty text are not
        Assert.False(PdfTextNormalizer.ContainsPrivateUse("\uF900"));
        Assert.False(PdfTextNormalizer.ContainsPrivateUse("\uFB01 and text"));
        Assert.False(PdfTextNormalizer.ContainsPrivateUse(char.ConvertFromUtf32(0x1F600)));
        Assert.False(PdfTextNormalizer.ContainsPrivateUse("\uD800"));
        Assert.False(PdfTextNormalizer.ContainsPrivateUse(string.Empty));
        Assert.Throws<ArgumentNullException>(() => PdfTextNormalizer.ContainsPrivateUse(null!));
    }

    /// <summary>
    ///     Opens a one-page document whose font <c>/F</c> maps the codes A, B, and C to a ligature, a private use
    ///     character, and a letter with a combining accent.
    /// </summary>
    /// <param name="content">The content-stream text.</param>
    /// <returns>The document.</returns>
    private static PdfDocument Open(string content) => ExtractionTestFile.OpenLigatureFont(content);
}
