using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Subsystem tests for the Extraction subsystem: the text and image extractors working together on whole pages.
/// </summary>
/// <remarks>
///     Pages are built with PdfKit's content builder, fonts, and images (Content, Fonts, and Images subsystems), saved,
///     and reopened (Document subsystem), or written by the independent <see cref="PdfTestFileBuilder"/>; the content
///     is run by the Interpretation subsystem. These are the subsystem's documented dependencies.
/// </remarks>
public class ExtractionSubsystemTests
{
    /// <summary>
    ///     The precision, in decimal places, of position comparisons that involve font metrics.
    /// </summary>
    private const int Precision = 6;

    /// <summary>
    ///     Proves that the Extraction subsystem reports the private use glyphs of a page, and normalizes its text on
    ///     request while the letters keep the text of their glyphs, with the page text, count, and issues agreeing.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_LigatureFontPage_NormalizedTextAndPrivateUseReported()
    {
        // Arrange: a page with a ligature, a private use glyph, and a decomposed letter, drawn twice
        using var document = ExtractionTestFile.OpenLigatureFont("BT /F 10 Tf (ABC) Tj (ABC) Tj ET");
        var page = document.Pages[0];

        // Act: extract with the defaults and with the ligatures expanded and normalization form C
        var raw = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var composed = PdfTextExtractor.Extract(
            page, new PdfTextExtractionOptions { ExpandLigatures = true, UnicodeNormalization = PdfUnicodeNormalization.NFC }, TestContext.Current.CancellationToken);

        // Assert: both glyph runs count, in one issue for the font; the letters are the same either way
        Assert.Equal(2, raw.Statistics.PrivateUseCount);
        Assert.Equal(2, Assert.Single(raw.Issues, issue => issue.Kind == PdfIssueKind.PrivateUseCharacters).Count);
        Assert.Equal(raw.Letters.Select(letter => letter.Text), composed.Letters.Select(letter => letter.Text));

        // Assert: the text is rewritten as asked
        Assert.Equal("\uFB01\uF0B7e\u0301\uFB01\uF0B7e\u0301", raw.Text);
        Assert.Equal("fi\uF0B7\u00E9fi\uF0B7\u00E9", composed.Text);
    }

    /// <summary>
    ///     Proves that the Extraction subsystem selects the letters under regions by an overlap rule on a page with
    ///     tilted text: a tilted quadrilateral selects exactly its letter, the axis-aligned bounds of that letter reach
    ///     the next, and a display-space region on a rotated page finds the letters the same way.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_RegionText_TiltedAndRotated_SelectedByRule()
    {
        // Arrange: two letters on a 45 degree baseline, and the same two on a page rotated by 90 degrees
        using var tilted = ExtractionTestFile.Open(
            "BT /F1 10 Tf 0.70710678 0.70710678 -0.70710678 0.70710678 200 200 Tm (AB) Tj ET",
            "/Font << /F1 5 0 R >>",
            objects: builder => builder.Object(5, ExtractionTestFile.TestFont()));
        using var rotated = ExtractionTestFile.Open(
            "BT /F1 10 Tf 100 200 Td (AB) Tj ET",
            "/Font << /F1 5 0 R >>",
            "/Rotate 90",
            builder => builder.Object(5, ExtractionTestFile.TestFont()));
        var tiltedText = PdfTextExtractor.Extract(tilted.Pages[0], null, TestContext.Current.CancellationToken);
        var rotatedText = PdfTextExtractor.Extract(rotated.Pages[0], null, TestContext.Current.CancellationToken);
        var a = tiltedText.Letters[0];

        // Act and Assert: the letter's own quadrilateral selects it alone by every rule; its bounds also reach B
        Assert.All(Enum.GetValues<PdfOverlapRule>(), rule => Assert.Equal("A", tiltedText.GetTextIn(a.Quad, rule)));
        Assert.Equal("AB", tiltedText.GetTextIn(a.Bounds, PdfOverlapRule.Any));
        Assert.Equal("A", tiltedText.GetTextIn(a.Bounds, PdfOverlapRule.Contained));

        // Assert: on the rotated page the display box of each letter finds that letter, and the text joins both
        Assert.Equal("B", rotatedText.GetTextIn(rotatedText.Letters[1].DisplayBounds));
        Assert.Equal("AB", rotatedText.GetTextIn([rotatedText.Letters[0].Quad, rotatedText.Letters[1].Quad]));
    }

    /// <summary>
    ///     Proves that the Extraction subsystem hides nothing from region text and keeps the other defaults: it
    ///     reports the text in a region of a page with letters that are hidden or from an annotation as they are.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_RegionText_HiddenLetters_StillSelected()
    {
        // Arrange: a visible letter and an invisible letter side by side
        using var document = ExtractionTestFile.Open(
            "BT /F1 10 Tf 100 700 Td (A) Tj 3 Tr (B) Tj ET",
            "/Font << /F1 5 0 R >>",
            objects: builder => builder.Object(5, ExtractionTestFile.TestFont()));
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Act: select both by a region
        var selected = text.GetLettersIn(new PdfRectangle(0, 0, 612, 792));

        // Assert: both are selected, and the hidden one still says why it is hidden
        Assert.Equal(["A", "B"], selected.Select(letter => letter.Text));
        Assert.Equal([PdfHiddenReasons.None, PdfHiddenReasons.InvisibleRenderMode], selected.Select(letter => letter.HiddenReasons));
    }

    /// <summary>
    ///     Proves that the Extraction subsystem tells a reader from a program what is hidden on a page: a scanned
    ///     page's invisible text layer, a clipped glyph, an off-layer glyph, and an off-crop-box glyph are flagged with
    ///     their reasons and counted, and the three handling modes keep, mark, or leave out the hidden letters, with
    ///     the text of the page unchanged by default.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_HiddenText_FlaggedCountedMarkedAndExcluded()
    {
        // Arrange: visible text, invisible text, a glyph clipped out, a glyph in the off layer, and one outside the crop box
        using var document = OptionalContentTestFile.Open(
            "BT /F1 10 Tf 72 100 Td (A) Tj 3 Tr (b) Tj 0 Tr ET q 0 0 10 10 re W n BT /F1 10 Tf 72 100 Td (c) Tj ET Q " +
            "BT /F1 10 Tf 72 100 Td /OC /Off BDC (d) Tj EMC 1 0 0 1 300 300 Tm (e) Tj 1 0 0 1 100 100 Tm (F) Tj ET",
            pageEntries: "/CropBox [0 0 200 200]");
        var page = document.Pages[0];

        // Act: extract with each handling
        var included = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var marked = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark }, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);

        // Assert: by default all text, each hidden letter with its own reason, and no issue
        Assert.Equal("AbcdeF", included.Text);
        Assert.Equal(
            [
                PdfHiddenReasons.None,
                PdfHiddenReasons.InvisibleRenderMode,
                PdfHiddenReasons.ClippedOut,
                PdfHiddenReasons.OptionalContentHidden,
                PdfHiddenReasons.OutsideCropBox,
                PdfHiddenReasons.None,
            ],
            included.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal(4, included.Statistics.HiddenGlyphCount);
        Assert.Equal(4, included.Statistics.HiddenGlyphReasonCounts.Count);
        Assert.Empty(included.Issues);

        // Assert: marking keeps the text and adds one warning with the count; excluding keeps only the visible text
        Assert.Equal("AbcdeF", marked.Text);
        var issue = Assert.Single(marked.Issues);
        Assert.Equal(PdfIssueKind.HiddenText, issue.Kind);
        Assert.Equal(4, issue.Count);
        Assert.Equal("AF", excluded.Text);
        Assert.Equal(4, excluded.Statistics.HiddenGlyphCount);
        Assert.Equal(PdfIssueKind.HiddenText, Assert.Single(excluded.Issues).Kind);
    }

    /// <summary>
    ///     Proves that the Extraction subsystem flags the images of a page that a reader does not see: one in the off
    ///     layer, one clipped out, one outside the crop box, and one with no area, and lists a visible one unflagged.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_HiddenImages_FlaggedByReason()
    {
        // Arrange: a visible image, the same image in the off layer, clipped out, outside the crop box, and flattened
        using var document = OptionalContentTestFile.Open(
            "q 50 0 0 50 10 10 cm /Im0 Do Q /OC /Off BDC q 50 0 0 50 10 10 cm /Im0 Do Q EMC " +
            "q 0 0 5 5 re W n 50 0 0 50 100 100 cm /Im0 Do Q q 50 0 0 50 300 300 cm /Im0 Do Q q 50 0 0 0 10 10 cm /Im0 Do Q",
            resources: "/Properties << /Off 11 0 R >> /XObject << /Im0 12 0 R >>",
            pageEntries: "/CropBox [0 0 200 200]",
            more: builder => builder.Stream(12, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [0]));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: each image has its own reason
        Assert.Equal(
            [
                PdfHiddenReasons.None,
                PdfHiddenReasons.OptionalContentHidden,
                PdfHiddenReasons.ClippedOut,
                PdfHiddenReasons.OutsideCropBox,
                PdfHiddenReasons.ZeroSize,
            ],
            images.Select(image => image.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that the Extraction subsystem evaluates blend modes and measures squeezed text: white text under
    ///     Multiply, black text under Screen, and white text crossed by a hairline are the color of the page; text under a
    ///     blend mode that is not known is flagged as not evaluated (undetermined, not hidden); and 10 Tz text is below a
    ///     minimum of 3 points.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_BlendModesAndSqueezedText_ReasonsReported()
    {
        // Arrange: visible text, white text under Multiply, black text under Screen, white text under a hairline, text
        // under /Bogus, and 10 Tz text
        using var document = OptionalContentTestFile.Open(
            "BT /F1 12 Tf 72 700 Td (A) Tj ET /Mul gs BT 1 g /F1 12 Tf 72 650 Td (m) Tj ET /Scr gs BT 0 g /F1 12 Tf 72 600 Td (s) Tj ET " +
            "/Nor gs 0 G 0.5 w 60 555 m 200 555 l S BT 1 g /F1 12 Tf 72 550 Td (h) Tj ET " +
            "/Bog gs BT 0 g /F1 12 Tf 72 500 Td (u) Tj ET /Nor gs BT 0 g /F1 12 Tf 10 Tz 72 450 Td (PAYLOAD) Tj ET",
            resources: OptionalContentTestFile.StandardResources +
                " /ExtGState << /Mul << /BM /Multiply >> /Scr << /BM /Screen >> /Nor << /BM /Normal >> /Bog << /BM /Bogus >> >>");
        var page = document.Pages[0];

        // Act: extract with a minimum visible size of 3 points, and with the Exclude handling
        var options = new PdfTextExtractionOptions { MinimumVisibleFontSize = 3.0 };
        var text = PdfTextExtractor.Extract(page, options, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude, MinimumVisibleFontSize = 3.0 }, TestContext.Current.CancellationToken);

        // Assert: each letter has its reason, the squeezed text is below the minimum size, and nothing else is flagged
        Assert.Equal("A" + "m" + "s" + "h" + "u" + "PAYLOAD", text.Text);
        Assert.Equal(
            [
                PdfHiddenReasons.None,
                PdfHiddenReasons.SameColorAsBackground,
                PdfHiddenReasons.SameColorAsBackground,
                PdfHiddenReasons.SameColorAsBackground,
                PdfHiddenReasons.BlendModeUnevaluated,
            ],
            text.Letters.Take(5).Select(letter => letter.HiddenReasons).ToArray());
        Assert.All(text.Letters.Skip(5), letter => Assert.Equal(PdfHiddenReasons.BelowMinimumSize, letter.HiddenReasons));

        // Assert: the unevaluated glyph is undetermined, not hidden, so it is counted apart
        Assert.False(text.Letters[4].IsHidden);
        Assert.True(text.Letters[4].IsVisibilityUndetermined);
        Assert.Equal(10, text.Statistics.HiddenGlyphCount);
        Assert.Equal(1, text.Statistics.UndeterminedGlyphCount);
        Assert.Equal(1, text.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.BlendModeUnevaluated]);

        // Assert: Exclude leaves the visible and the undetermined text
        Assert.Equal("Au", excluded.Text);
    }

    /// <summary>
    ///     Proves that the Extraction subsystem flags the text and images a person cannot see although they are painted:
    ///     white text on the white page, text under a later opaque rectangle, text below a point, soft-masked text
    ///     (undetermined, not hidden), and an
    ///     image under a later opaque rectangle, and that Exclude leaves the definitely hidden text out of the letters and
    ///     the text while the visible text, a partly clipped letter, soft-masked text, and text on a dark band stay.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_HiddenHeuristics_FlaggedCountedMarkedAndExcluded()
    {
        // Arrange: visible text, white text, covered text, tiny text, soft-masked text, a letter half outside the crop box,
        // white text on a black band, and an image drawn before an opaque rectangle
        using var document = OptionalContentTestFile.Open(
            "BT /F1 10 Tf 72 700 Td (A) Tj ET BT /F1 10 Tf 1 g 72 650 Td (w) Tj ET 0 g BT /F1 10 Tf 72 600 Td (c) Tj ET 1 g 60 590 40 30 re f " +
            "0 g BT /F1 0.5 Tf 72 550 Td (t) Tj ET q /Mask gs BT /F1 10 Tf 72 500 Td (s) Tj ET Q " +
            "BT /F1 10 Tf 0 g 198 450 Td (p) Tj ET 0 g 50 390 100 30 re f BT /F1 10 Tf 1 g 72 400 Td (B) Tj ET " +
            "q 50 0 0 50 100 100 cm /Im0 Do Q 0.5 g 90 90 70 70 re f",
            resources: OptionalContentTestFile.StandardResources +
                " /XObject << /Im0 12 0 R >> /ExtGState << /Mask << /SMask << /Type /Mask /S /Alpha /G 13 0 R >> >> >>",
            pageEntries: "/CropBox [0 0 200 800]",
            more: builder => builder
                .Stream(12, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [0])
                .Stream(13, "/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Group << /S /Transparency >>", PdfTestFileBuilder.Latin1("1 g 0 0 612 792 re f")));
        var page = document.Pages[0];

        // Act: extract with each handling and list the images
        var included = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var marked = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark }, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);
        var images = PdfImageExtractor.Extract(page, null, TestContext.Current.CancellationToken);

        // Assert: by default all text, each flagged letter with its heuristic reason, partly visible p and band text B not
        // hidden, and no issue
        Assert.Equal("A w c t s p B", string.Join(' ', included.Text.AsEnumerable()));
        Assert.Equal(
            [
                PdfHiddenReasons.None,
                PdfHiddenReasons.SameColorAsBackground,
                PdfHiddenReasons.Occluded,
                PdfHiddenReasons.BelowMinimumSize,
                PdfHiddenReasons.SoftMasked,
                PdfHiddenReasons.None,
                PdfHiddenReasons.None,
            ],
            included.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal(0.4, included.Letters[5].VisibleFraction, 6);
        Assert.Equal(3, included.Statistics.HiddenGlyphCount);
        Assert.Equal(1, included.Statistics.UndeterminedGlyphCount);
        Assert.Equal(1, included.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.SoftMasked]);
        Assert.Empty(included.Issues);

        // Assert: marking adds the warning that names the hidden reasons (the soft-masked glyph is undetermined, not hidden);
        // excluding keeps the visible and the soft-masked text
        Assert.Equal(included.Text, marked.Text);
        Assert.Equal(
            "page 1 contains 3 hidden characters (same color as the background: 1, covered by later content: 1, below the minimum size: 1)",
            Assert.Single(marked.Issues).Message);
        Assert.Equal("AspB", excluded.Text);
        Assert.Equal(3, excluded.Statistics.HiddenGlyphCount);
        Assert.Equal(1, excluded.Statistics.UndeterminedGlyphCount);

        // Assert: the image under the later rectangle is occluded
        Assert.Equal(PdfHiddenReasons.Occluded, Assert.Single(images).HiddenReasons);
    }

    /// <summary>
    ///     Proves that a damaged page with a CID font that has no ToUnicode map reports its defects, the unmapped glyphs
    ///     of the font, and its image defects, from the text and the image extractors, in the same terms.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_MalformedPage_IssuesAndUnmappedReported()
    {
        // Arrange: a page with a known glyph, three glyphs of an Identity-H font without ToUnicode, an unknown operator,
        // and an image the resources do not define
        using var document = ExtractionTestFile.Open(
            "BT /F1 10 Tf (a) Tj /F2 10 Tf <000700080009> Tj ET foo /Missing Do",
            "/Font << /F1 5 0 R /F2 6 0 R >>",
            objects: builder => builder
                .Object(5, ExtractionTestFile.TestFont())
                .Object(6, "<< /Type /Font /Subtype /Type0 /BaseFont /CidFont /Encoding /Identity-H /DescendantFonts [7 0 R] >>")
                .Object(7, "<< /Type /Font /Subtype /CIDFontType2 /BaseFont /CidFont /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> >>"));
        var page = document.Pages[0];
        var images = new PdfImageExtractor(page);

        // Act: extract the text, and list the images with an interpreter of its own
        var text = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(images).Run(page, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: the text pass reports the unmapped glyphs of the font, the unknown operator, and the missing resource
        Assert.Equal(3, text.Statistics.UnmappedGlyphCount);
        Assert.Equal(
            [PdfIssueKind.ContentOperation, PdfIssueKind.MissingResource, PdfIssueKind.UnmappedGlyphs],
            text.Issues.Select(issue => issue.Kind));

        // Assert: the image pass describes the same content defects the same way, and has no font issues
        Assert.Equal(
            text.Issues.Where(issue => issue.Kind != PdfIssueKind.UnmappedGlyphs).Select(issue => (issue.Kind, issue.Message, issue.PageIndex)),
            images.Issues.Select(issue => (issue.Kind, issue.Message, issue.PageIndex)));
        Assert.Empty(images.GetResult());
    }

    /// <summary>
    ///     Proves that cancellation reaches the extractors through the interpreter: a token that is already cancelled
    ///     stops both, and a token cancelled from the device after a number of operations ends the extraction of a long
    ///     page within the polling interval, leaving the extractor with a fraction of the page.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_Cancellation_TextAndImages()
    {
        // Arrange: a page of 10,000 text-showing operations, a cancelled token, and a device that forwards to a text
        // extractor and cancels after 200 operations
        using var document = ExtractionTestFile.Open(
            "BT /F1 10 Tf " + string.Concat(Enumerable.Repeat("(a) Tj ", 10_000)) + "ET",
            "/Font << /F1 5 0 R >>",
            objects: builder => builder.Object(5, ExtractionTestFile.TestFont()));
        var page = document.Pages[0];
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using var source = new CancellationTokenSource();
        var device = new ForwardingContentDevice(source, 200);
        var extractor = new PdfTextExtractor(page);
        device.Target = extractor;

        // Act / Assert: both extractors refuse a cancelled token
        Assert.Throws<OperationCanceledException>(() => PdfTextExtractor.Extract(page, null, cancelled.Token));
        Assert.Throws<OperationCanceledException>(() => PdfImageExtractor.Extract(page, null, cancelled.Token));

        // Act: run the page into the extractor, which the device cancels after 200 operations
        Assert.Throws<OperationCanceledException>(() => new PdfContentInterpreter(device).Run(page, PdfMatrix.Identity, source.Token));

        // Assert: the run ended within the polling interval, and the extractor holds only what was shown before
        Assert.InRange(device.OperationCount, 200, 200 + PdfContentInterpreter.CancellationCheckInterval);
        Assert.InRange(extractor.GetResult().Letters.Count, 198, 200 + PdfContentInterpreter.CancellationCheckInterval);
    }

    /// <summary>
    ///     Proves that a page with text in a standard font and an embedded subset font, a PNG image with transparency,
    ///     and a JPEG image gives its letters, its plain text in content order without inserted spaces, and its images
    ///     with their masks and data.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_BuiltPage_TextAndImages()
    {
        // Arrange: Helvetica "Hello", Open Sans "Gr\u00FC\u00DFe", a 2 by 1 RGBA image, and a JPEG, saved and reopened
        var openSans = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var jpeg = TestJpegBuilder.Create(4, 4, 3);
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Hello").EndText()
            .BeginText().SetFont(openSans, 12).MoveText(72, 680).ShowText("Gr\u00FC\u00DFe").EndText()
            .DrawImage(PdfImage.FromPixels([255, 0, 0, 255, 0, 0, 255, 128], 2, 1, PdfPixelFormat.Rgba32), 72, 500, 100, 50)
            .DrawImage(PdfImage.FromJpeg(jpeg), 200, 500, 40, 40)
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var page = document.Pages[0];

        // Act: extract the text and list the images
        var text = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var images = PdfImageExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the text in content order with no space between the two lines; Helvetica's H is 0.722 em wide
        Assert.Equal("HelloGr\u00FC\u00DFe", text.Text);
        Assert.Equal(10, text.Letters.Count);
        Assert.Equal("Helvetica", text.Letters[0].FontName);
        Assert.Equal(72 + (0.722 * 12), text.Letters[1].Origin.X, Precision);
        Assert.EndsWith("+OpenSans-Regular", text.Letters[5].FontName, StringComparison.Ordinal);
        Assert.NotNull(text.Letters[5].GlyphId);
        Assert.Equal(680, text.Letters[5].Origin.Y, Precision);

        // Assert: the transparent image's soft mask, and the JPEG's bytes with DCTDecode left to apply
        Assert.Equal(2, images.Count);
        Assert.Equal(new PdfRectangle(72, 500, 172, 550), images[0].Bounds);
        Assert.NotNull(images[0].SoftMask);
        Assert.Equal(["DCTDecode"], images[1].Filters.Select(filter => filter.Value));
        Assert.Equal(jpeg, images[1].Decode().Data.ToArray());
    }

    /// <summary>
    ///     Proves that the images of a built, saved, and reopened page are exported as files when their compressed data
    ///     needs no decoding and are refused with their reason otherwise.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_ImageExport_BuiltImages_FilesOrReasons()
    {
        // Arrange: a PNG, a JPEG, a pixel image (Flate without predictor), and a pixel image with an alpha channel
        var png = TestPngWriter.Write(5, 4, 0, 8, TestPngWriter.CreatePattern(5, 4, 1, 8));
        var jpeg = TestJpegBuilder.Create(4, 4, 3);
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .DrawImage(PdfImage.FromPng(png), 10, 10, 50, 40)
            .DrawImage(PdfImage.FromJpeg(jpeg), 100, 10, 40, 40)
            .DrawImage(PdfImage.FromPixels([1, 2, 3], 1, 1, PdfPixelFormat.Rgb24), 200, 10, 40, 40)
            .DrawImage(PdfImage.FromPixels([255, 0, 0, 255, 0, 0, 255, 128], 2, 1, PdfPixelFormat.Rgba32), 300, 10, 40, 40)
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Act
        var results = images.Select(image => (Ok: image.TryExportFile(out var file, out var reason, TestContext.Current.CancellationToken), File: file, Reason: reason)).ToArray();

        // Assert: the PNG and the JPEG with the original data inside; the others with the reason a decoder is needed
        Assert.True(results[0].Ok);
        Assert.Equal(TestPngWriter.ReadImageData(png), TestPngWriter.ReadImageData(results[0].File!.Data.ToArray()));
        Assert.True(results[1].Ok);
        Assert.Equal(jpeg, results[1].File!.Data.ToArray());
        Assert.Equal((false, PdfErrorCodes.ExportNeedsDecode), (results[2].Ok, results[2].Reason));
        Assert.Equal((false, PdfErrorCodes.ExportSoftMask), (results[3].Ok, results[3].Reason));
    }

    /// <summary>
    ///     Proves that a shaped glyph run whose glyphs do not map back to its text extracts as the run's text once,
    ///     while each glyph keeps its own letter, position, and the run's replacement text.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_GlyphRunWithActualText_ReplacementOnce()
    {
        // Arrange: "AV" as one ligature glyph, then "A" with a combining dieresis as two glyphs, saved and reopened
        const string Shaped = "AVA\u0308";
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var run = new PdfGlyphRun(
            [SyntheticFontBuilder.ZGlyph, SyntheticFontBuilder.AGlyph, SyntheticFontBuilder.DieresisGlyph],
            Shaped,
            [0, 2, 2],
            [550, 600, 0],
            [default, default, new PdfPoint(-450, 80)]);
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4).BeginContent()
            .BeginText().SetFont(font, 12).MoveText(72, 700).ShowGlyphs(run).EndText().Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: extract the text
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the run's text once; three letters, all in one replacement span, advancing along the baseline
        Assert.Equal(Shaped, text.Text);
        Assert.Equal(3, text.Letters.Count);
        Assert.All(text.Letters, letter => Assert.Equal((Shaped, 0), (letter.ActualText, letter.ActualTextSpan!.Value)));
        Assert.Equal(72 + (0.55 * 12), text.Letters[1].Origin.X, Precision);
    }

    /// <summary>
    ///     Proves that letters and images on a rotated, cropped page report display-space bounds and directions
    ///     consistent with the page's display transformation.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_RotatedCroppedPage_DisplaySpaceConsistent()
    {
        // Arrange: a page rotated 270 degrees with an offset crop box, showing text and an image
        using var built = PdfDocument.Create();
        var builtPage = built.AddPage(PdfPageSize.Letter);
        builtPage.CropBox = new PdfRectangle(50, 100, 550, 700);
        builtPage.Rotation = 270;
        builtPage.BeginContent()
            .BeginText().SetFont(PdfStandardFont.Courier, 10).MoveText(100, 600).ShowText("R").EndText()
            .DrawImage(PdfImage.FromPixels([0, 0, 0], 1, 1, PdfPixelFormat.Rgb24), 300, 200, 60, 30)
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var page = document.Pages[0];

        // Act: extract the text and list the images
        var letter = Assert.Single(PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters);
        var image = Assert.Single(PdfImageExtractor.Extract(page, null, TestContext.Current.CancellationToken));

        // Assert: upright text runs up the display (270 degrees); bounds are the display images of page-space bounds:
        // display x = 700 - y and display y = 550 - x
        Assert.Equal(270, letter.Rotation, Precision);
        Assert.Equal(page.ToDisplay(letter.Quad), letter.DisplayBounds);
        Assert.Equal(new PdfDisplayRectangle(470, 190, 30, 60), image.DisplayBounds);
        Assert.Equal((600.0, 500.0), (page.DisplayWidth, page.DisplayHeight));
    }

    /// <summary>
    ///     Proves that text and images inside a form drawn twice are extracted at each draw in the form's scope, that
    ///     invisible text and inline images of another producer's content are extracted, and that an undrawn image is
    ///     listed on request.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_ForeignFormsAndInlineImages_ExtractedPerDraw()
    {
        // Arrange: a form with text and an image, drawn twice; invisible text; an inline image; an undrawn image
        var form = PdfTestFileBuilder.Latin1("BT /F1 10 Tf (f) Tj ET q 10 0 0 10 0 0 cm /Im0 Do Q");
        var content = "/Fm1 Do 1 0 0 1 100 0 cm /Fm1 Do BT /F1 10 Tf 3 Tr (i) Tj ET BI /W 1 /H 1 /CS /G /BPC 8 ID \u0080 EI";
        using var document = ExtractionTestFile.Open(
            content,
            "/Font << /F1 5 0 R >> /XObject << /Fm1 6 0 R /Im1 8 0 R >>",
            objects: builder => builder
                .Object(5, ExtractionTestFile.TestFont())
                .Stream(6, "/Type /XObject /Subtype /Form /BBox [0 0 50 50] /Resources << /Font << /F1 5 0 R >> /XObject << /Im0 7 0 R >> >>", form)
                .Stream(7, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [0x40])
                .Stream(8, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [0x80]));
        var page = document.Pages[0];

        // Act: extract the text and list every image
        var text = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var images = PdfImageExtractor.Extract(page, new PdfImageExtractionOptions { IncludeUndrawnImages = true }, TestContext.Current.CancellationToken);

        // Assert: the form's text twice and the invisible text; the form's image twice, the inline image, and the
        // undrawn image
        Assert.Equal("ffi", text.Text);
        Assert.Equal([PdfContentScopeKind.Form, PdfContentScopeKind.Form, PdfContentScopeKind.Page], text.Letters.Select(letter => letter.Location.Scope.Kind));
        Assert.True(text.Letters[2].IsInvisible);
        Assert.Equal(100, text.Letters[1].Origin.X - text.Letters[0].Origin.X, Precision);
        Assert.Equal(
            [(PdfPageImageSource.XObject, true), (PdfPageImageSource.XObject, true), (PdfPageImageSource.Inline, true), (PdfPageImageSource.XObject, false)],
            images.Select(image => (image.Source, image.IsDrawn)));
        Assert.Equal("Im1", images[3].ResourceName!.Value);

        // Assert: each image carries the resources of the content it came from: the form's own for the form's image,
        // the page's for the inline image and the undrawn image
        Assert.NotSame(page.Resources, images[0].Resources);
        Assert.Same(images[0].Resources, images[1].Resources);
        Assert.Same(page.Resources, images[2].Resources);
        Assert.Same(page.Resources, images[3].Resources);
    }

    /// <summary>
    ///     Proves that a small hostile file — a fan-out of forms whose leaf shows text through a ToUnicode CMap mapping
    ///     each code to 1,000 characters, gives a long replacement text with no letters, and paints an image — is
    ///     extracted with the default limits: each letter's text cut to 256 characters, the text bounded by the default
    ///     text length limit and marked truncated, and the image list bounded by the default image limit.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_HostileRepeatedText_DefaultLimitsBound()
    {
        // Arrange: the page draws F1 ten times, F1 draws F2 ten times, F2 draws the leaf ten times, which is 1,000 leaf runs, and
        // the leaf shows 100 glyphs whose code maps to 1,000 Bs, an empty span with 2,000 Xs, and paints an image 101
        // times (101,000 images)
        var drawTen = (string name) => PdfTestFileBuilder.Latin1(string.Concat(Enumerable.Repeat($"/{name} Do ", 10)));
        var cmap = "/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <00> <FF> " +
                   $"endcodespacerange 1 beginbfchar <41> <{string.Concat(Enumerable.Repeat("0042", 1_000))}> endbfchar endcmap end end";
        var leaf = $"BT /F 1 Tf ({new string('A', 100)}) Tj ET /Span /P0 BDC EMC " + string.Concat(Enumerable.Repeat("/Im Do ", 101));
        const string Form = "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources 5 0 R";
        using var document = ExtractionTestFile.Open(
            drawTen("F1"),
            "/XObject << /F1 6 0 R >> /Font << /F 10 0 R >>",
            objects: builder => builder
                .Object(5, $"<< /XObject << /F1 6 0 R /F2 7 0 R /L 8 0 R /Im 9 0 R >> /Font << /F 10 0 R >> " +
                           $"/Properties << /P0 << /ActualText ({new string('X', 2_000)}) >> >> >>")
                .Stream(6, Form, drawTen("F2"))
                .Stream(7, Form, drawTen("L"))
                .Stream(8, Form, PdfTestFileBuilder.Latin1(leaf))
                .Stream(9, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ImageMask true", [0x80])
                .Object(10, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /ToUnicode 11 0 R >>")
                .Stream(11, string.Empty, PdfTestFileBuilder.Latin1(cmap)));
        var page = document.Pages[0];

        // Act: extract the text and list the images with the default options
        var text = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var images = PdfImageExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: every letter's text cut to 256 Bs; the text truncated near the default limit of 16,000,000
        var limit = PdfTextExtractionOptions.Default.MaxTextLength;
        Assert.True(text.IsTruncated);
        Assert.All(text.Letters, letter => Assert.Equal(256, letter.Text!.Length));
        Assert.InRange(text.Text.Length, limit - 2_000, limit);
        Assert.Contains(new string('X', 2_000), text.Text, StringComparison.Ordinal);

        // Assert: the image list stopped at the default image limit
        Assert.Equal(PdfInterpreterOptions.Default.MaxImages, images.Count);
    }

    /// <summary>
    ///     Proves that a small hostile file — a fan-out of forms whose leaf paints an image XObject with a long filter
    ///     chain 50 times and an inline image with 1,003 parameters 50 times (through a second form for 49 of them) — is
    ///     listed with the default limits, the parameters of each image read once and shared by all its draws, and the
    ///     long chain refused when decoded.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_HostileImageFanOut_ParametersShared()
    {
        // Arrange: the page draws F1 ten times, F1 draws F2 ten times, F2 draws the leaf ten times, which is 1,000 leaf runs, and
        // the leaf paints image 9, whose /Filter names 1,000 filters, and an inline image of 1,003 parameters, 50
        // times each (100,000 images, the default limit)
        var drawTen = (string name) => PdfTestFileBuilder.Latin1(string.Concat(Enumerable.Repeat($"/{name} Do ", 10)));
        var entries = string.Concat(Enumerable.Range(0, 1000).Select(index => $"/K{index} {index} "));
        var leaf = string.Concat(Enumerable.Repeat("/Im Do ", 50)) + $"BI /W 1 /H 1 /IM true {entries}ID \u0080 EI " +
                   string.Concat(Enumerable.Repeat("/L2 Do ", 49));
        const string Form = "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources 5 0 R";
        using var document = ExtractionTestFile.Open(
            drawTen("F1"),
            "/XObject << /F1 6 0 R >>",
            objects: builder => builder
                .Object(5, "<< /XObject << /F1 6 0 R /F2 7 0 R /L 8 0 R /L2 10 0 R /Im 9 0 R >> >>")
                .Stream(6, Form, drawTen("F2"))
                .Stream(7, Form, drawTen("L"))
                .Stream(8, Form, PdfTestFileBuilder.Latin1(leaf))
                .Stream(9, $"/Type /XObject /Subtype /Image /Width 1 /Height 1 /ImageMask true /Filter [{string.Concat(Enumerable.Repeat("/AHx ", 1000))}]", PdfTestFileBuilder.Latin1("80>"))
                .Stream(10, Form, PdfTestFileBuilder.Latin1($"BI /W 1 /H 1 /IM true {entries}ID \u0080 EI")));
        var page = document.Pages[0];

        // Act: list the images with the default options
        var images = PdfImageExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: 50,000 draws of the XObject sharing one filter list, refused when decoded; 50,000 inline draws
        // sharing the parameters of the two inline image operations
        var xObjects = images.Where(image => image.Source == PdfPageImageSource.XObject).ToList();
        var inline = images.Where(image => image.Source == PdfPageImageSource.Inline).ToList();
        Assert.Equal(PdfInterpreterOptions.Default.MaxImages, images.Count);
        Assert.Equal((50_000, 50_000), (xObjects.Count, inline.Count));
        Assert.Single(xObjects.Select(image => image.Filters).Distinct(ReferenceEqualityComparer.Instance));
        Assert.Throws<PdfFormatException>(() => xObjects[0].Decode());
        Assert.Equal(2, inline.Select(image => image.Dictionary).Distinct(ReferenceEqualityComparer.Instance).Count());
        Assert.All(inline, image => Assert.Equal(1003, image.Dictionary.Count));
    }

    /// <summary>
    ///     Proves that the Extraction subsystem extracts annotation text only on request: a filled form is read as
    ///     before by default, and with widgets selected the appearance text is tagged letter by letter, the value of a
    ///     widget without an appearance is reported from the form, and a hidden annotation is skipped.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_AnnotationText_FilledForm_OptInTaggedLetters()
    {
        // Arrange: page text, a text field with an appearance, a field without one, and a hidden field
        using var document = AppearanceTestFile.Open(
            "10 0 R 12 0 R 13 0 R",
            builder =>
            {
                builder.Object(10, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (name) /V (Ann Lee) /Rect [100 600 200 612] /AP << /N 11 0 R >> >>");
                AppearanceTestFile.Form(builder, 11, "[0 0 100 12]", AppearanceTestFile.Text("AnnLee"));
                builder.Object(12, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (city) /V (Oslo) /Rect [100 580 200 592] >>");
                builder.Object(13, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (secret) /V (x) /F 2 /Rect [100 560 200 572] >>");
            },
            "BT /F1 10 Tf 72 700 Td (Form) Tj ET",
            "/AcroForm << /Fields [10 0 R 12 0 R 13 0 R] >>");
        var page = document.Pages[0];

        // Act: extract by default and with widgets selected
        var plain = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var filled = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Widgets }, TestContext.Current.CancellationToken);

        // Assert: the default is the page alone
        Assert.Equal("Form", plain.Text);
        Assert.Empty(plain.AnnotationTexts);

        // Assert: the appearance letters are tagged, the value without an appearance has no letters, the hidden field is counted
        Assert.Equal("Form\nAnnLee\nOslo", filled.Text);
        Assert.Equal(["name", "city"], filled.AnnotationTexts.Select(entry => entry.FieldName).ToArray());
        Assert.Equal(
            [PdfAnnotationTextSource.Appearance, PdfAnnotationTextSource.FormValue],
            filled.AnnotationTexts.Select(entry => entry.Source).ToArray());
        Assert.Equal(6, filled.Letters.Count(letter => letter.SourceFieldName == "name"));
        Assert.Equal(10, filled.Letters.Count);
        Assert.Equal(1, Assert.Single(filled.Issues).Count);
    }

    /// <summary>
    ///     Proves that the Extraction subsystem gives the typed image parameters: a CMYK JPEG's inverted decode array
    ///     is returned as stored with four components and an intent, and an image with a decode array of the wrong
    ///     length is listed without it and reported once as an image defect with the page.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_ImageParameters_DecodeComponentsAndIntent_TypedAndInvalidReported()
    {
        // Arrange: an inverted CMYK image with an intent, and an RGB image with only two decode values
        var data = new byte[] { 0, 0, 0, 0 };
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R >>",
            objects: builder => builder
                .Stream(5, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceCMYK /Decode [1 0 1 0 1 0 1 0] /Intent /Saturation", data)
                .Stream(6, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceRGB /Decode [0 1]", data));

        // Act: list the images through the extractor and read its issues
        var extractor = new PdfImageExtractor(document.Pages[0]);
        new PdfContentInterpreter(extractor).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
        var images = extractor.GetResult();

        // Assert: the CMYK image's parameters as stored
        Assert.Equal([1.0, 0, 1, 0, 1, 0, 1, 0], images[0].DecodeArray);
        Assert.Equal((4, "Saturation"), (images[0].ComponentCount, images[0].Intent!.Value));

        // Assert: the RGB image is listed without the unusable array, which is reported once for the page
        Assert.Null(images[1].DecodeArray);
        Assert.Equal(3, images[1].ComponentCount);
        var issue = Assert.Single(extractor.Issues);
        Assert.Equal((PdfIssueKind.ImageDefect, 0), (issue.Kind, issue.PageIndex));
    }

    /// <summary>
    ///     Proves that the Extraction subsystem gives the typed image model: an indexed image over an ICC based space
    ///     with its palette, and an image with a soft mask and a stencil mask image, read through the page's resources.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_ImageModel_ColorSpaceAndMasks_Typed()
    {
        // Arrange: an indexed image whose base is a named space of the page, and an RGB image with a soft mask that has
        // a matte
        var data = new byte[] { 0, 0, 0 };
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do",
            "/ColorSpace << /Cs0 [/ICCBased 20 0 R] >> /XObject << /Im0 5 0 R /Im1 6 0 R >>",
            objects: builder => builder
                .Stream(5, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace [/Indexed /Cs0 1 <000000FFFFFF>]", [1])
                .Stream(6, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceRGB /SMask 7 0 R", data)
                .Stream(7, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceGray /Matte [0 0 0]", [255])
                .Stream(20, "/N 3", data));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the indexed palette over the ICC based space the page's resources name
        var indexed = Assert.IsType<PdfIndexedColorSpace>(images[0].ColorSpace);
        Assert.Equal(1, indexed.HighValue);
        Assert.Equal(new byte[] { 0, 0, 0, 255, 255, 255 }, indexed.Lookup.ToArray());
        Assert.Equal(3, Assert.IsType<PdfIccBasedColorSpace>(indexed.Base).N);

        // Assert: the soft mask is an image of its own with its matte, which the image itself does not have
        var soft = images[1].SoftMaskImage!;
        Assert.Equal((1, 1), (soft.Width, soft.Height));
        Assert.Equal([0.0, 0, 0], soft.Matte);
        Assert.Null(images[1].Matte);
    }

    /// <summary>
    ///     Proves that the Extraction subsystem gives the tint transform of a separation image as a typed function and
    ///     converts the samples of a separation, an indexed, and an ICC-based image to their alternate spaces.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_SeparationIndexedAndIccImages_ConvertedToAlternate()
    {
        // Arrange: a separation image (tint to CMYK by an exponential function), an indexed RGB image, and an
        // ICC-based image, drawn on one page
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R /Im2 7 0 R >>",
            objects: builder => builder
                .Stream(5, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace [/Separation /Spot /DeviceCMYK << /FunctionType 2 /Domain [0 1] /C0 [0 0 0 0] /C1 [0 1 0.5 0] /N 1 >>]", [128])
                .Stream(6, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace [/Indexed /DeviceRGB 1 <FF0000 0000FF>]", [1])
                .Stream(7, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace [/ICCBased 20 0 R]", [1, 2, 3])
                .Stream(20, "/N 3", [0]));

        // Act: list the images and convert one sample of each
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var separation = Assert.IsType<PdfSeparationColorSpace>(images[0].ColorSpace);
        var cmyk = new double[images[0].ColorSpace!.AlternateComponentCount!.Value];
        var rgb = new double[3];
        var icc = new double[3];

        // Assert: the typed function and the converted samples
        Assert.Equal(2, separation.TintTransform!.FunctionType);
        Assert.True(images[0].ColorSpace!.TryToAlternate([0.5], cmyk));
        Assert.Equal([0.0, 0.5, 0.25, 0.0], cmyk);
        Assert.True(images[1].ColorSpace!.TryToAlternate([1.0], rgb));
        Assert.Equal([0.0, 0.0, 1.0], rgb);
        Assert.True(images[2].ColorSpace!.TryToAlternate([0.1, 0.2, 0.3], icc));
        Assert.Equal([0.1, 0.2, 0.3], icc);
    }

    /// <summary>
    ///     Proves that a page written by PdfKit's own content builder, with running header, footer, watermark, layout
    ///     and background artifacts, is read back by kind: each kind's text is separate, the body alone has no page
    ///     furniture, a region on the header band composes with the kinds, and the default text is all of it.
    /// </summary>
    [Fact]
    public void ExtractionSubsystem_ContentKinds_HeaderFooterWatermarkPage_SeparatedByKind()
    {
        // Arrange: a saved and reopened page whose writer tags each piece with the artifact it is
        using var built = PdfDocument.Create();
        var content = built.AddPage(PdfPageSize.Letter).BeginContent();
        using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Header))
        {
            DrawLine(content, 72, 760, "Annual Report");
        }

        DrawLine(content, 72, 600, "Body paragraph");
        using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Watermark))
        {
            DrawLine(content, 200, 400, "DRAFT");
        }

        using (content.Artifact(PdfArtifactType.Layout))
        {
            DrawLine(content, 400, 300, "Margin note");
        }

        using (content.Artifact(PdfArtifactType.Background))
        {
            DrawLine(content, 72, 200, "Texture");
        }

        using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Footer))
        {
            DrawLine(content, 72, 30, "Page 1");
        }

        content.Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var page = document.Pages[0];

        // Act: extract everything, the body only, and the footer and header together
        var all = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var body = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Body }, TestContext.Current.CancellationToken);
        var furniture = PdfTextExtractor.Extract(
            page, new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Header | PdfContentKinds.Footer }, TestContext.Current.CancellationToken);

        // Assert: the default text is all of it in content order, as it always was
        Assert.Equal("Annual ReportBody paragraphDRAFTMargin noteTexturePage 1", all.Text);

        // Assert: each kind has its own text, and the restricted extractions hold only their kinds
        Assert.Equal("Annual Report", all.GetText(PdfContentKinds.Header));
        Assert.Equal("DRAFT", all.GetText(PdfContentKinds.Watermark));
        Assert.Equal("Margin note", all.GetText(PdfContentKinds.Layout));
        Assert.Equal("Texture", all.GetText(PdfContentKinds.Background));
        Assert.Equal("Page 1", all.GetText(PdfContentKinds.Footer));
        Assert.Equal("Body paragraph", body.Text);
        Assert.Equal("Annual ReportPage 1", furniture.Text);
        Assert.All(all.Letters.Where(letter => letter.ContentKind != PdfContentKinds.Body), letter => Assert.Contains(new PdfName("Artifact"), letter.MarkedContentTags));

        // Assert: the header band of the displayed page (the top 60 points) composes with the kinds
        var band = new PdfDisplayRectangle(0, 0, 612, 60);
        Assert.Equal("Annual Report", all.GetTextIn(band));
        Assert.Equal(string.Empty, body.GetTextIn(band));
    }

    /// <summary>
    ///     Draws a line of text in Helvetica.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="x">The x coordinate of the text origin.</param>
    /// <param name="y">The y coordinate of the text origin.</param>
    /// <param name="text">The text.</param>
    private static void DrawLine(PdfContentBuilder content, double x, double y, string text) =>
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(x, y).ShowText(text).EndText();
}
