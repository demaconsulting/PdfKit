using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests of <see cref="PdfHiddenReasons.GlyphDrawsNothing"/> of the PdfTextExtractor unit: Type 3 glyphs whose
///     glyph procedure paints nothing visible, and glyphs of embedded TrueType and CFF fonts whose outline is empty,
///     with white space exempt.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="ExtractionTestFile"/>) whose fonts are Type 3 fonts
///     with hand-written glyph procedures, or embedded TrueType and CFF programs built by
///     <see cref="SyntheticFontBuilder"/>.
/// </remarks>
public class PdfTextExtractorGlyphHiddenTests
{
    /// <summary>
    ///     Proves that Type 3 glyphs whose procedure paints nothing visible are hidden for drawing nothing: no paint
    ///     operator, a fill without area, a fully transparent fill, and a fill inside an empty clip; that glyphs that
    ///     paint (a fill, a stroke) are not; and that a space whose procedure paints nothing is exempt.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_Type3GlyphsThatPaintNothing_GlyphDrawsNothing()
    {
        // Arrange: glyphs a (nothing), b (a filled square), c (zero-area fills), d (a fill with alpha 0), e (a fill in an
        // empty clip), f (a stroked line), and a space (nothing), shown in one string
        using var document = OpenType3("(abcdef ) Tj");

        // Act: extract with the default options
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a, c, d, and e draw nothing; b, f, and the space are not hidden
        Assert.Equal("abcdef ", text.Text);
        Assert.Equal(
            [
                PdfHiddenReasons.GlyphDrawsNothing,
                PdfHiddenReasons.None,
                PdfHiddenReasons.GlyphDrawsNothing,
                PdfHiddenReasons.GlyphDrawsNothing,
                PdfHiddenReasons.GlyphDrawsNothing,
                PdfHiddenReasons.None,
                PdfHiddenReasons.None,
            ],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal(4, text.Statistics.HiddenGlyphCount);
        Assert.Equal(4, text.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.GlyphDrawsNothing]);
    }

    /// <summary>
    ///     Proves that a Type 3 glyph is remembered per font and glyph: every occurrence of a glyph that paints nothing is
    ///     hidden, also the first, which is known only after its procedure ran, and that hidden text is excluded and
    ///     marked as for the other reasons.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_RepeatedEmptyType3Glyph_EveryOccurrenceHidden()
    {
        // Arrange: the empty glyph a twice around two b glyphs
        using var document = OpenType3("(abba) Tj");

        // Act: extract keeping, marking, and excluding hidden text
        var kept = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var marked = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark }, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);

        // Assert: both a glyphs are hidden in every handling; excluding leaves bb; marking adds the hidden-text issue that
        // names the reason
        Assert.Equal(
            [PdfHiddenReasons.GlyphDrawsNothing, PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.GlyphDrawsNothing],
            kept.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal("abba", kept.Text);
        Assert.Equal("bb", excluded.Text);
        Assert.Equal(2, excluded.Letters.Count);
        var issue = Assert.Single(marked.Issues, candidate => candidate.Kind == PdfIssueKind.HiddenText);
        Assert.Equal(2, issue.Count);
        Assert.Contains("glyph draws nothing: 2", issue.Message, StringComparison.Ordinal);
        Assert.Equal("abba", marked.Text);
    }

    /// <summary>
    ///     Proves that text shown by a Type 3 glyph procedure, an image it paints, and a shading it paints count as
    ///     painting, so such glyphs are not hidden, and that an invisible rendering mode is its own reason.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_Type3GlyphsThatPaintTextImageShading_NotHidden()
    {
        // Arrange: glyphs t (shows text), i (paints a one-sample image), s (paints a shading), and a glyph drawn in
        // rendering mode 3, whose procedure does not run
        using var document = ExtractionTestFile.Open(
            "BT /T3 10 Tf 72 700 Td (tis) Tj 3 Tr (b) Tj ET",
            "/Font << /T3 6 0 R >>",
            objects: builder => builder
                .Object(5, ExtractionTestFile.TestFont())
                .Object(6, "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 1000 1000] /FontMatrix [0.001 0 0 0.001 0 0] " +
                    "/CharProcs << /t 7 0 R /i 8 0 R /s 9 0 R /b 7 0 R >> /Encoding << /Type /Encoding /Differences [98 /b 105 /i 115 /s 116 /t] >> " +
                    "/FirstChar 98 /LastChar 116 /Widths [" + string.Join(' ', Enumerable.Repeat(500, 19)) + "] " +
                    "/Resources << /Font << /F1 5 0 R >> /XObject << /Im 10 0 R >> /Shading << /Sh << /ShadingType 2 /ColorSpace /DeviceGray /Coords [0 0 1000 0] /Function << /FunctionType 2 /Domain [0 1] /N 1 /C0 [0] /C1 [1] >> >> >> >> >>")
                .Stream(7, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0 BT /F1 500 Tf (z) Tj ET"))
                .Stream(8, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0 q 500 0 0 500 0 0 cm /Im Do Q"))
                .Stream(9, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0 /Sh sh"))
                .Stream(10, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [0]));

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: t, i, and s paint; b is hidden for its rendering mode only
        Assert.Equal(
            [PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.InvisibleRenderMode],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that glyphs of an embedded TrueType font whose outline is empty (no glyph data, or a header with no
    ///     contours) are hidden for drawing nothing, that a glyph with an outline is not, and that a space, whose glyph
    ///     is empty too, is exempt.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_EmptyTrueTypeGlyph_GlyphDrawsNothing()
    {
        // Arrange: a font whose glyph for A has no data, for B has an outline, for the space has no data, and for C is only
        // a header without contours
        var program = SyntheticFontBuilder.GlyphFont(
                [
                    SyntheticFontBuilder.SimpleGlyph([(50, 0, true), (450, 0, true), (450, 700, true)]),
                    [],
                    SyntheticFontBuilder.SimpleGlyph([(50, 0, true), (450, 0, true), (450, 700, true), (50, 700, true)]),
                    [],
                    SyntheticFontBuilder.FillerGlyph(12),
                ])
            .AddTable("cmap", SyntheticFontBuilder.CmapFormat4(3, 1, [(0x41, 1), (0x42, 2), (0x20, 3), (0x43, 4)]))
            .Build();
        using var document = OpenEmbedded(
            "BT /F2 12 Tf 72 700 Td (AB C) Tj ET",
            "<< /Type /Font /Subtype /TrueType /BaseFont /Synthetic /Encoding /WinAnsiEncoding /FirstChar 32 /LastChar 67 " +
            $"/Widths [{string.Join(' ', Enumerable.Repeat(500, 36))}] /FontDescriptor << /Type /FontDescriptor /FontName /Synthetic /Flags 32 /Ascent 800 /Descent -200 /FontFile2 8 0 R >> >>",
            8,
            $"/Length1 {program.Length}",
            program);

        // Act: extract with the default options
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: A and C draw nothing; B has an outline; the space is exempt
        Assert.Equal("AB C", text.Text);
        Assert.Equal(
            [PdfHiddenReasons.GlyphDrawsNothing, PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.GlyphDrawsNothing],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that a glyph of an embedded CFF font whose charstring has no line or curve (only the end operator) is
    ///     hidden for drawing nothing.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_EmptyCffGlyph_GlyphDrawsNothing()
    {
        // Arrange: a bare CFF program of two glyphs (.notdef and A) whose charstrings are only endchar
        var program = SyntheticFontBuilder.CffProgram(2, charset: SyntheticFontBuilder.CffCharsetFormat0(34));
        using var document = OpenEmbedded(
            "BT /F2 12 Tf 72 700 Td (A) Tj ET",
            "<< /Type /Font /Subtype /Type1 /BaseFont /SyntheticCff /Encoding /WinAnsiEncoding /FirstChar 65 /LastChar 65 /Widths [500] " +
            "/FontDescriptor << /Type /FontDescriptor /FontName /SyntheticCff /Flags 32 /Ascent 800 /Descent -200 /FontFile3 8 0 R >> >>",
            8,
            "/Subtype /Type1C",
            program);

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the glyph is empty
        Assert.Equal(PdfHiddenReasons.GlyphDrawsNothing, Assert.Single(text.Letters).HiddenReasons);
    }

    /// <summary>
    ///     Opens a document that shows a string in a Type 3 font with seven glyph procedures (a to f and the space), and
    ///     the test font as an alternative.
    /// </summary>
    /// <param name="show">The show operation, for example <c>(abc) Tj</c>.</param>
    /// <returns>The opened document.</returns>
    private static PdfDocument OpenType3(string show) =>
        ExtractionTestFile.Open(
            $"BT /T3 10 Tf 72 700 Td {show} ET",
            "/Font << /T3 6 0 R >>",
            objects: builder => builder
                .Object(6, "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 1000 1000] /FontMatrix [0.001 0 0 0.001 0 0] " +
                    "/CharProcs << /a 7 0 R /b 8 0 R /c 9 0 R /d 10 0 R /e 11 0 R /f 12 0 R /space 13 0 R >> " +
                    "/Encoding << /Type /Encoding /Differences [32 /space 97 /a /b /c /d /e /f] >> /FirstChar 32 /LastChar 102 " +
                    $"/Widths [{string.Join(' ', Enumerable.Repeat(500, 71))}] /Resources << /ExtGState << /Z << /ca 0 >> >> >> >>")
                .Stream(7, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0"))
                .Stream(8, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0 0 0 500 500 re f"))
                .Stream(9, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0 0 0 0 0 re f 0 0 m 500 0 l f"))
                .Stream(10, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0 /Z gs 0 0 500 500 re f"))
                .Stream(11, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0 q 0 0 0 0 re W n 0 0 500 500 re f Q"))
                .Stream(12, string.Empty, PdfTestFileBuilder.Latin1("500 0 d1 0 0 m 500 500 l S"))
                .Stream(13, string.Empty, PdfTestFileBuilder.Latin1("250 0 d0")));

    /// <summary>
    ///     Opens a document that shows text in an embedded font that the font dictionary describes.
    /// </summary>
    /// <param name="content">The page's content.</param>
    /// <param name="font">The font dictionary, object 6.</param>
    /// <param name="programObject">The object number of the font program stream.</param>
    /// <param name="programEntries">The entries of the program stream's dictionary.</param>
    /// <param name="program">The font program bytes.</param>
    /// <returns>The opened document.</returns>
    private static PdfDocument OpenEmbedded(string content, string font, int programObject, string programEntries, byte[] program) =>
        ExtractionTestFile.Open(
            content,
            "/Font << /F2 6 0 R >>",
            objects: builder => builder.Object(6, font).Stream(programObject, programEntries, program));
}
