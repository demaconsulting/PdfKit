using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests of the hidden text behavior of the PdfTextExtractor unit: <see cref="PdfLetter.HiddenReasons"/>,
///     <see cref="PdfTextExtractionOptions.HiddenText"/>, <see cref="PdfTextExtractionOptions.OptionalContent"/>,
///     <see cref="PdfPageText.HiddenGlyphCount"/>, <see cref="PdfPageText.HiddenGlyphReasonCounts"/>, and the
///     <see cref="PdfExtractionIssueKind.HiddenText"/> issue.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="OptionalContentTestFile"/>: object 10 is a layer
///     that is on, object 11 a layer that is off, named <c>/On</c> and <c>/Off</c> in the page's properties) whose
///     content states the case directly. The test font is 500 units wide per code with a descent and ascent of −200 and
///     800, so a 10-point glyph box is 5 wide and 10 high.
/// </remarks>
public class PdfTextExtractorHiddenTextTests
{
    /// <summary>
    ///     Proves that invisible and clip-only rendering modes are hidden for the reason InvisibleRenderMode, that the
    ///     page counts them, and that the default keeps the text and reports no issue.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_InvisibleRenderModes_FlaggedAndCounted()
    {
        // Arrange: two glyphs in mode 3, one in mode 7 (clip only), and one in the default fill mode
        using var document = Open("BT /F1 10 Tf 3 Tr 72 700 Td (ab) Tj 7 Tr (c) Tj 0 Tr (d) Tj ET");

        // Act: extract with the default options
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the text is complete; three letters are hidden by render mode (only mode 3 is "invisible")
        Assert.Equal("abcd", text.Text);
        Assert.Equal(
            [PdfHiddenReason.InvisibleRenderMode, PdfHiddenReason.InvisibleRenderMode, PdfHiddenReason.InvisibleRenderMode, PdfHiddenReason.None],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal([true, true, false, false], text.Letters.Select(letter => letter.IsInvisible).ToArray());
        Assert.Equal([true, true, true, false], text.Letters.Select(letter => letter.IsHidden).ToArray());
        Assert.Equal(3, text.HiddenGlyphCount);
        Assert.Equal(3, Assert.Single(text.HiddenGlyphReasonCounts).Value);
        Assert.Equal(PdfHiddenReason.InvisibleRenderMode, Assert.Single(text.HiddenGlyphReasonCounts).Key);
        Assert.Empty(text.Issues);
    }

    /// <summary>
    ///     Proves that text is transparent only when every channel it paints has alpha zero: fill alpha for fill
    ///     modes, stroke alpha for stroke modes, and both for fill and stroke.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ZeroAlpha_TransparentWhenEveryPaintedChannelIsZero()
    {
        // Arrange: fill alpha 0, then fill and stroke alpha 0; modes fill, stroke, fill and stroke
        using var document = Open(
            "BT /F1 10 Tf 72 700 Td /Z gs (a) Tj 1 Tr (b) Tj 2 Tr (c) Tj /S gs (d) Tj 1 Tr (e) Tj 0 Tr (f) Tj ET",
            "/ExtGState << /Z << /ca 0 >> /S << /CA 0 >> >>");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a (fill, ca 0), d (fill and stroke, both 0), e (stroke, CA 0), and f (fill, ca 0) are transparent;
        // b (stroke, CA 1) and c (fill and stroke, CA 1) are not
        Assert.Equal(
            [true, false, false, true, true, true],
            text.Letters.Select(letter => (letter.HiddenReasons & PdfHiddenReason.Transparent) != 0).ToArray());
        Assert.Equal(4, text.HiddenGlyphCount);
    }

    /// <summary>
    ///     Proves that a glyph entirely outside the clip is clipped out, that a glyph partly inside or touching the clip
    ///     is not, and that a clip without area hides everything after it.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ClippedText_EntirelyOutsideOnly()
    {
        // Arrange: a clip to [0 0 100 100]; glyphs inside, straddling the edge, and far outside; then a clip with no area
        using var document = Open(
            "q 0 0 100 100 re W n BT /F1 10 Tf 50 50 Td (a) Tj 1 0 0 1 98 50 Tm (b) Tj 1 0 0 1 300 300 Tm (c) Tj ET Q " +
            "q 0 0 0 0 re W n BT /F1 10 Tf 50 50 Td (d) Tj ET Q BT /F1 10 Tf 50 50 Td (e) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only c and d are clipped out, and the clip is restored by Q for e
        Assert.Equal([false, false, true, true, false], text.Letters.Select(letter => letter.IsClippedOut).ToArray());
        Assert.Equal(PdfHiddenReason.ClippedOut, text.Letters[2].HiddenReasons);
        Assert.Equal(2, text.HiddenGlyphCount);
    }

    /// <summary>
    ///     Proves that a glyph entirely outside the crop box is flagged, that a glyph straddling the crop box edge is
    ///     not, and that the comparison is in page space on a rotated page too.
    /// </summary>
    /// <param name="pageEntries">The page entries: a crop box smaller than the media box, and a rotation or not.</param>
    [Theory]
    [InlineData("/CropBox [0 0 200 200]")]
    [InlineData("/CropBox [0 0 200 200] /Rotate 90")]
    public void PdfTextExtractor_Extract_OffCropBoxText_FlaggedOutsideOnly(string pageEntries)
    {
        // Arrange: glyphs inside the crop box, straddling its right edge, and outside it
        using var document = Open("BT /F1 10 Tf 50 50 Td (a) Tj 1 0 0 1 198 50 Tm (b) Tj 1 0 0 1 300 300 Tm (c) Tj ET", pageEntries: pageEntries);

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only the glyph outside is flagged
        Assert.Equal([false, false, true], text.Letters.Select(letter => letter.IsOutsideCropBox).ToArray());
        Assert.Equal(PdfHiddenReason.OutsideCropBox, text.Letters[2].HiddenReasons);
    }

    /// <summary>
    ///     Proves that text in optional content that is off is hidden, text in a layer that is on is not, and that the
    ///     context of the options decides: the print context shows a layer that prints.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_OptionalContent_HiddenByLayerAndContext()
    {
        // Arrange: text in the off layer and in the on layer, in a document whose off layer prints
        using var document = OptionalContentTestFile.Open(
            "BT /F1 10 Tf 72 700 Td /OC /Off BDC (a) Tj EMC /OC /On BDC (b) Tj EMC ET",
            "<< /OCGs [10 0 R 11 0 R] /D << /OFF [11 0 R] /AS [<< /Event /Print /Category [/Print] /OCGs [11 0 R] >>] >> >>",
            ["<< /Type /OCG /Name (On) >>", "<< /Type /OCG /Name (Off) /Usage << /Print << /PrintState /ON >> >> >>"]);

        // Act: extract for viewing and for printing
        var viewing = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var printing = PdfTextExtractor.Extract(
            document.Pages[0],
            new PdfTextExtractionOptions { OptionalContent = PdfOptionalContentContext.ForPrint },
            TestContext.Current.CancellationToken);

        // Assert: hidden only when viewing
        Assert.Equal([true, false], viewing.Letters.Select(letter => letter.IsInHiddenOptionalContent).ToArray());
        Assert.Equal(PdfHiddenReason.OptionalContentHidden, viewing.Letters[0].HiddenReasons);
        Assert.Equal(1, viewing.HiddenGlyphCount);
        Assert.Equal([false, false], printing.Letters.Select(letter => letter.IsInHiddenOptionalContent).ToArray());
        Assert.Equal(0, printing.HiddenGlyphCount);
    }

    /// <summary>
    ///     Proves that a font size of zero hides the text for the reason ZeroSize.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ZeroFontSize_FlaggedZeroSize()
    {
        // Arrange: a glyph shown at font size 0 and one at 10
        using var document = Open("BT /F1 0 Tf 72 700 Td (a) Tj /F1 10 Tf (b) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the first is zero-sized
        Assert.Equal([PdfHiddenReason.ZeroSize, PdfHiddenReason.None], text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that a glyph hidden for several reasons is counted once in total and once for each reason, and that
    ///     visible text has no reasons and no counts.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_SeveralReasons_CountedOncePerReason()
    {
        // Arrange: a glyph in mode 3 inside the off layer, a glyph outside the crop box, and visible text
        using var document = Open(
            "BT /F1 10 Tf 72 100 Td 3 Tr /OC /Off BDC (a) Tj EMC 0 Tr 1 0 0 1 300 300 Tm (b) Tj 1 0 0 1 72 72 Tm (c) Tj ET",
            pageEntries: "/CropBox [0 0 200 200]");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a has two reasons, b one, c none; the total counts glyphs and the breakdown counts reasons
        Assert.Equal(PdfHiddenReason.InvisibleRenderMode | PdfHiddenReason.OptionalContentHidden, text.Letters[0].HiddenReasons);
        Assert.Equal(PdfHiddenReason.OutsideCropBox, text.Letters[1].HiddenReasons);
        Assert.Equal(PdfHiddenReason.None, text.Letters[2].HiddenReasons);
        Assert.False(text.Letters[2].IsHidden);
        Assert.Equal(2, text.HiddenGlyphCount);
        Assert.Equal(3, text.HiddenGlyphReasonCounts.Values.Sum());
        Assert.Equal(1, text.HiddenGlyphReasonCounts[PdfHiddenReason.InvisibleRenderMode]);
        Assert.Equal(1, text.HiddenGlyphReasonCounts[PdfHiddenReason.OptionalContentHidden]);
        Assert.Equal(1, text.HiddenGlyphReasonCounts[PdfHiddenReason.OutsideCropBox]);
    }

    /// <summary>
    ///     Proves that a page without hidden text has no reasons, no counts, and no issue in any mode.
    /// </summary>
    /// <param name="handling">The hidden text handling.</param>
    [Theory]
    [InlineData(PdfHiddenTextHandling.Include)]
    [InlineData(PdfHiddenTextHandling.Mark)]
    [InlineData(PdfHiddenTextHandling.Exclude)]
    public void PdfTextExtractor_Extract_VisibleText_NoReasonsOrIssues(PdfHiddenTextHandling handling)
    {
        // Arrange: visible text only
        using var document = Open("BT /F1 10 Tf 72 700 Td (visible) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { HiddenText = handling }, TestContext.Current.CancellationToken);

        // Assert: nothing hidden
        Assert.Equal("visible", text.Text);
        Assert.All(text.Letters, letter => Assert.Equal(PdfHiddenReason.None, letter.HiddenReasons));
        Assert.Equal(0, text.HiddenGlyphCount);
        Assert.Empty(text.HiddenGlyphReasonCounts);
        Assert.Empty(text.Issues);
    }

    /// <summary>
    ///     Proves that Mark keeps the hidden letters and adds one warning per page that counts them and names the text
    ///     layer when most glyphs are invisible.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_MarkWithTextLayer_IssueNamesOcrLayer()
    {
        // Arrange: three invisible glyphs and one visible one
        using var document = Open("BT /F1 10 Tf 72 700 Td 3 Tr (ocr ) Tj 0 Tr (v) Tj ET");

        // Act: extract in mark mode
        var text = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark }, TestContext.Current.CancellationToken);

        // Assert: all text is kept, and one warning with the count and reason breakdown
        Assert.Equal("ocr v", text.Text);
        var issue = Assert.Single(text.Issues);
        Assert.Equal(PdfExtractionIssueKind.HiddenText, issue.Kind);
        Assert.Equal(PdfExtractionIssueSeverity.Warning, issue.Severity);
        Assert.Equal(4, issue.Count);
        Assert.Equal(0, issue.PageIndex);
        Assert.Equal("page 1 contains 4 invisible characters (likely an OCR text layer)", issue.Message);
        Assert.Equal("4", issue.Context["InvisibleRenderMode"]);
        Assert.Equal("Mark", issue.Context["handling"]);
    }

    /// <summary>
    ///     Proves that Mark describes hidden text that is not mostly invisible by its reasons, in the singular for one
    ///     glyph.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_MarkWithOtherReasons_IssueListsReasons()
    {
        // Arrange: one glyph outside the crop box among visible ones
        using var document = Open("BT /F1 10 Tf 72 100 Td (abc) Tj 1 0 0 1 300 300 Tm (d) Tj ET", pageEntries: "/CropBox [0 0 200 200]");

        // Act: extract in mark mode
        var text = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark }, TestContext.Current.CancellationToken);

        // Assert: the reason, not the OCR wording
        var issue = Assert.Single(text.Issues);
        Assert.Equal("page 1 contains 1 hidden character (outside the crop box: 1)", issue.Message);
        Assert.Equal(1, issue.Count);
    }

    /// <summary>
    ///     Proves that Exclude leaves hidden letters out of the letters and the text, still counts them, and reports the
    ///     warning with the note that they were excluded.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_Exclude_HiddenLettersDroppedButCounted()
    {
        // Arrange: visible text around invisible text and text in the off layer
        using var document = Open("BT /F1 10 Tf 72 700 Td (A) Tj 3 Tr (xy) Tj 0 Tr (B) Tj /OC /Off BDC (z) Tj EMC (C) Tj ET");

        // Act: extract with hidden text excluded
        var text = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);

        // Assert: only visible letters, three glyphs counted, and the issue says they were excluded
        Assert.Equal("ABC", text.Text);
        Assert.Equal("ABC", string.Concat(text.Letters.Select(letter => letter.Text)));
        Assert.Equal(3, text.HiddenGlyphCount);
        var issue = Assert.Single(text.Issues);
        Assert.Equal(PdfExtractionIssueKind.HiddenText, issue.Kind);
        Assert.EndsWith("; they were excluded", issue.Message, StringComparison.Ordinal);
        Assert.Equal("Exclude", issue.Context["handling"]);
    }

    /// <summary>
    ///     Proves that excluded text is not charged to the text length limit, so a page whose hidden text alone would
    ///     exceed the limit is not truncated.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ExcludedText_NotChargedToTextLimit()
    {
        // Arrange: 50 invisible glyphs and two visible ones, with a limit of 5 code units
        using var document = Open($"BT /F1 10 Tf 72 700 Td 3 Tr ({new string('h', 50)}) Tj 0 Tr (ab) Tj ET");
        var limit = new PdfTextExtractionOptions { MaxTextLength = 5 };

        // Act: extract with the hidden text included and excluded
        var included = PdfTextExtractor.Extract(document.Pages[0], limit, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(document.Pages[0], limit with { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);

        // Assert: included runs into the limit; excluded keeps the visible text whole
        Assert.True(included.IsTruncated);
        Assert.False(excluded.IsTruncated);
        Assert.Equal("ab", excluded.Text);
        Assert.Equal(50, excluded.HiddenGlyphCount);
    }

    /// <summary>
    ///     Proves that glyphs dropped by <see cref="PdfTextExtractionOptions.IncludeInvisibleText"/> are not seen by the
    ///     hidden text accounting: they are not counted and give no issue.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_IncludeInvisibleTextFalse_DroppedBeforeCounting()
    {
        // Arrange: invisible text and visible text
        using var document = Open("BT /F1 10 Tf 72 700 Td 3 Tr (xy) Tj 0 Tr (v) Tj ET");
        var options = new PdfTextExtractionOptions { IncludeInvisibleText = false, HiddenText = PdfHiddenTextHandling.Mark };

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], options, TestContext.Current.CancellationToken);

        // Assert: the invisible glyphs were dropped before anything was counted
        Assert.Equal("v", text.Text);
        Assert.Equal(0, text.HiddenGlyphCount);
        Assert.Empty(text.Issues);
    }

    /// <summary>
    ///     Proves that replacement text of a marked-content sequence whose letters are excluded as hidden does not bring
    ///     the hidden text back, while it is applied when hidden text is included.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ExcludeWithActualText_ReplacementOfHiddenSpanNotWritten()
    {
        // Arrange: an invisible span with replacement text, an off-layer span with replacement text, and visible text
        using var document = Open(
            "BT /F1 10 Tf 72 700 Td /Span <</ActualText (secret )>> BDC 3 Tr (x) Tj 0 Tr EMC " +
            "/OC /Off BDC /Span <</ActualText (layer )>> BDC (y) Tj EMC EMC /Span <</ActualText (shown)>> BDC (v) Tj EMC ET");

        // Act: extract with hidden text included and excluded
        var included = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);

        // Assert: the replacements apply when included; only the visible one remains when excluded
        Assert.Equal("secret layer shown", included.Text);
        Assert.Equal("shown", excluded.Text);
    }

    /// <summary>
    ///     Proves that the replacement text of a span whose letters are all excluded as hidden is not charged to the
    ///     text length limit, so a large hidden replacement does not truncate the visible text after it.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ExcludeWithHiddenActualText_NotChargedToTextLimit()
    {
        // Arrange: an invisible span whose replacement text is 50 characters, an off-layer one, and two visible
        // letters, with a limit of 5 code units
        var huge = new string('h', 50);
        using var document = Open(
            $"BT /F1 10 Tf 72 700 Td /Span <</ActualText ({huge})>> BDC 3 Tr (x) Tj 0 Tr EMC " +
            $"/OC /Off BDC /Span <</ActualText ({huge})>> BDC (y) Tj EMC EMC (ab) Tj ET");
        var limit = new PdfTextExtractionOptions { MaxTextLength = 5 };

        // Act: extract with the hidden text included and excluded
        var included = PdfTextExtractor.Extract(document.Pages[0], limit, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(document.Pages[0], limit with { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);

        // Assert: included runs into the limit; excluded keeps the visible text whole
        Assert.True(included.IsTruncated);
        Assert.False(excluded.IsTruncated);
        Assert.Equal("ab", excluded.Text);
        Assert.Equal(2, excluded.HiddenGlyphCount);
    }

    /// <summary>
    ///     Proves that the extractor refuses a hidden text handling that is not a defined value.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Constructor_UndefinedHiddenTextHandling_ThrowsArgumentOutOfRangeException()
    {
        // Arrange: a page and options with an undefined handling
        using var document = Open("BT /F1 10 Tf 72 700 Td (a) Tj ET");
        var options = new PdfTextExtractionOptions { HiddenText = (PdfHiddenTextHandling)99 };

        // Act / Assert: refused by the constructor and by the static method
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextExtractor(document.Pages[0], options));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfTextExtractor.Extract(document.Pages[0], options, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that an extractor driven by a caller's own interpreter also reports hidden reasons: the flags come
    ///     from the interpreter's events.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_OwnInterpreter_HiddenReasonsReported()
    {
        // Arrange: text in the off layer and invisible text
        using var document = Open("BT /F1 10 Tf 72 700 Td /OC /Off BDC (a) Tj EMC 3 Tr (b) Tj ET");
        var page = document.Pages[0];
        var extractor = new PdfTextExtractor(page);

        // Act: run the page with an interpreter that skips nothing
        new PdfContentInterpreter(extractor).Run(page, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var text = extractor.GetResult();

        // Assert: both letters are hidden, for their own reasons
        Assert.Equal(
            [PdfHiddenReason.OptionalContentHidden, PdfHiddenReason.InvisibleRenderMode],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal(2, text.HiddenGlyphCount);
    }

    /// <summary>
    ///     Opens a one-page document with the standard layers, the test font, and optional further resources.
    /// </summary>
    /// <param name="content">The page's content.</param>
    /// <param name="extraResources">Further resource entries, such as an <c>/ExtGState</c>.</param>
    /// <param name="pageEntries">Further page entries, such as a crop box.</param>
    /// <returns>The opened document.</returns>
    private static PdfDocument Open(string content, string extraResources = "", string pageEntries = "") =>
        OptionalContentTestFile.Open(
            content,
            resources: $"{OptionalContentTestFile.StandardResources} {extraResources}",
            pageEntries: pageEntries);
}
