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
    ///     Proves that a Type 3 glyph first shown where its procedure's paint cannot show (an empty clip, a clip that
    ///     excludes it, hidden optional content) is not remembered as drawing nothing: the same glyph shown later where
    ///     it can show is not hidden for drawing nothing.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_Type3GlyphFirstShownWhereHidden_LaterVisibleOccurrenceNotHidden()
    {
        // Arrange: glyph b (a filled square) shown inside an empty clip, then inside a clip far from it, then inside
        // hidden optional content, and finally in plain view
        using var document = OptionalContentTestFile.Open(
            "q 0 0 0 0 re W n BT /T3 10 Tf 72 700 Td (b) Tj ET Q q 0 0 10 10 re W n BT /T3 10 Tf 72 650 Td (b) Tj ET Q " +
            "/OC /Off BDC BT /T3 10 Tf 72 600 Td (b) Tj ET EMC BT /T3 10 Tf 72 550 Td (b) Tj ET",
            resources: "/Font << /F1 5 0 R /T3 6 0 R >> /Properties << /On 10 0 R /Off 11 0 R >>",
            more: AddType3);

        // Act: extract with the default options
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: no occurrence is hidden for drawing nothing, and the last one is not hidden at all
        Assert.Equal(4, text.Letters.Count);
        Assert.All(text.Letters, letter => Assert.Equal(PdfHiddenReasons.None, letter.HiddenReasons & PdfHiddenReasons.GlyphDrawsNothing));
        Assert.Equal(PdfHiddenReasons.None, text.Letters[3].HiddenReasons);
    }

    /// <summary>
    ///     Proves that a Type 3 glyph whose procedure shows a glyph whose text is a space, which can still be drawn, is
    ///     not hidden for drawing nothing, and that a glyph whose fill is a path of collinear points (a diagonal line,
    ///     which has no area) is.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_Type3InnerWhitespaceGlyphAndDiagonalFill_PaintOnlyWhenItCanShow()
    {
        // Arrange: glyph h (shows a space in the test font) and glyph g (fills a diagonal line)
        using var document = OpenType3("(hg) Tj");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: h is not hidden; g draws nothing
        Assert.Equal(
            [PdfHiddenReasons.None, PdfHiddenReasons.GlyphDrawsNothing],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that an empty glyph of an embedded TrueType font whose text is white space, a format character, or a
    ///     combining mark (non-spacing, spacing, or enclosing) is exempt from <see cref="PdfHiddenReasons.GlyphDrawsNothing"/>,
    ///     while an empty glyph of a letter is not.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_EmptyGlyphOfWhitespaceFormatOrCombiningMark_NotHidden()
    {
        // Arrange: a font whose every code maps to a glyph without data, with a ToUnicode map that gives A a combining
        // acute accent, B a spacing combining mark, C an enclosing circle, D a no-break space, and E a zero-width joiner;
        // F keeps its letter
        var program = SyntheticFontBuilder.GlyphFont(
                [
                    SyntheticFontBuilder.SimpleGlyph([(50, 0, true), (450, 0, true), (450, 700, true)]),
                    [],
                    SyntheticFontBuilder.SimpleGlyph([(50, 0, true), (450, 0, true), (450, 700, true), (50, 700, true)]),
                    [],
                    SyntheticFontBuilder.FillerGlyph(12),
                ])
            .AddTable("cmap", SyntheticFontBuilder.CmapFormat4(3, 1, [(0x41, 1), (0x42, 1), (0x43, 1), (0x44, 1), (0x45, 1), (0x46, 1)]))
            .Build();
        const string CMap = "/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <00> <FF> " +
                            "endcodespacerange 5 beginbfchar <41> <0301> <42> <0903> <43> <20DD> <44> <00A0> <45> <200D> endbfchar endcmap end end";
        using var document = ExtractionTestFile.Open(
            "BT /F2 12 Tf 72 700 Td (ABCDEF) Tj ET",
            "/Font << /F2 6 0 R >>",
            objects: builder => builder
                .Object(6, "<< /Type /Font /Subtype /TrueType /BaseFont /Synthetic /Encoding /WinAnsiEncoding /FirstChar 65 /LastChar 70 /ToUnicode 9 0 R " +
                    "/Widths [500 500 500 500 500 500] /FontDescriptor << /Type /FontDescriptor /FontName /Synthetic /Flags 32 /Ascent 800 /Descent -200 /FontFile2 8 0 R >> >>")
                .Stream(8, $"/Length1 {program.Length}", program)
                .Stream(9, string.Empty, PdfTestFileBuilder.Latin1(CMap)));

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only F, whose text is a letter, draws nothing
        Assert.Equal(6, text.Letters.Count);
        Assert.Equal(
            [PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.GlyphDrawsNothing],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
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
    ///     Proves that a Type 3 glyph that draws nothing inside an annotation appearance is handled late like one in the
    ///     page's content: when hidden text is excluded its letter, its text, and an annotation whose letters are all
    ///     excluded are taken out together, and when it is marked everything stays and the letter is marked.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_EmptyType3GlyphInAnnotationAppearance_LateExclusionKeepsTextInStep()
    {
        // Arrange: page text, a stamp that shows only the empty glyph a, a stamp that shows abba, and a stamp with text
        using var document = AppearanceTestFile.Open(
            "10 0 R 12 0 R 14 0 R",
            builder =>
            {
                AddType3(builder);
                Stamp(builder, 10, 600, "BT /T3 10 Tf 0 2 Td (a) Tj ET");
                Stamp(builder, 12, 580, "BT /T3 10 Tf 0 2 Td (abba) Tj ET");
                Stamp(builder, 14, 560, AppearanceTestFile.Text("Shown"));
            },
            "BT /F1 10 Tf 72 700 Td (Page) Tj ET");

        // Act: extract with annotation appearances, marking and excluding hidden text
        var marked = PdfTextExtractor.Extract(
            document.Pages[0],
            new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Stamps, HiddenText = PdfHiddenTextHandling.Mark },
            TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(
            document.Pages[0],
            new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Stamps, HiddenText = PdfHiddenTextHandling.Exclude },
            TestContext.Current.CancellationToken);

        // Assert: marking keeps all text and marks the three empty glyphs; excluding takes them out of the letters, the
        // plain text, and the annotation texts alike, and the stamp left without letters has no entry and no line
        Assert.Equal("Page\na\nabba\nShown", marked.Text);
        Assert.Equal(["a", "abba", "Shown"], marked.AnnotationTexts.Select(entry => entry.Text).ToArray());
        Assert.Equal(3, marked.Letters.Count(letter => letter.HiddenReasons == PdfHiddenReasons.GlyphDrawsNothing));
        Assert.Equal(3, marked.Statistics.HiddenGlyphCount);

        Assert.Equal("Page\nbb\nShown", excluded.Text);
        Assert.Equal(["bb", "Shown"], excluded.AnnotationTexts.Select(entry => entry.Text).ToArray());
        Assert.Equal(["bb", "Shown"], excluded.AnnotationTexts.Select(entry => string.Concat(excluded.Letters.Where(letter => letter.SourceAnnotation == entry.Annotation).Select(letter => letter.Text))).ToArray());
        Assert.Equal(11, excluded.Letters.Count);
        Assert.DoesNotContain(excluded.Letters, letter => letter.HiddenReasons != PdfHiddenReasons.None);
        Assert.Equal(3, excluded.Statistics.HiddenGlyphCount);
    }

    /// <summary>
    ///     Adds a stamp annotation, object <paramref name="number"/>, whose appearance, the next object, uses the Type 3
    ///     font of <see cref="AddType3"/> and the test font.
    /// </summary>
    /// <param name="builder">The file builder.</param>
    /// <param name="number">The object number of the annotation.</param>
    /// <param name="bottom">The bottom of its rectangle.</param>
    /// <param name="content">The content of the appearance.</param>
    private static void Stamp(PdfTestFileBuilder builder, int number, int bottom, string content) => builder
        .Object(number, $"<< /Type /Annot /Subtype /Stamp /Rect [100 {bottom} 200 {bottom + 12}] /AP << /N {number + 1} 0 R >> >>")
        .Stream(
            number + 1,
            "/Type /XObject /Subtype /Form /BBox [0 0 100 12] /Resources << /Font << /F1 5 0 R /T3 6 0 R >> >>",
            PdfTestFileBuilder.Latin1(content));

    /// <summary>
    ///     Opens a document that shows a string in a Type 3 font with eight glyph procedures (a to g and the space, see
    ///     <see cref="AddType3"/>), and the test font as an alternative.
    /// </summary>
    /// <param name="show">The show operation, for example <c>(abc) Tj</c>.</param>
    /// <returns>The opened document.</returns>
    private static PdfDocument OpenType3(string show) =>
        ExtractionTestFile.Open(
            $"BT /T3 10 Tf 72 700 Td {show} ET",
            "/Font << /T3 6 0 R >>",
            objects: builder =>
            {
                builder.Object(5, ExtractionTestFile.TestFont());
                AddType3(builder);
            });

    /// <summary>
    ///     Adds the Type 3 font, object 6, and its glyph procedures, objects 20 to 28: a (nothing), b (a filled square), c
    ///     (zero-area fills), d (a fill with alpha 0), e (a fill in an empty clip), f (a stroked line), the space
    ///     (nothing), g (a fill of a diagonal line, which has no area), and h (shows a space in the test font, which
    ///     paints in the font's own way).
    /// </summary>
    /// <param name="builder">The file builder.</param>
    private static void AddType3(PdfTestFileBuilder builder) => builder
        .Object(6, "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 1000 1000] /FontMatrix [0.001 0 0 0.001 0 0] " +
            "/CharProcs << /a 20 0 R /b 21 0 R /c 22 0 R /d 23 0 R /e 24 0 R /f 25 0 R /space 26 0 R /g 27 0 R /h 28 0 R >> " +
            "/Encoding << /Type /Encoding /Differences [32 /space 97 /a /b /c /d /e /f /g /h] >> /FirstChar 32 /LastChar 104 " +
            $"/Widths [{string.Join(' ', Enumerable.Repeat(500, 73))}] /Resources << /Font << /F1 5 0 R >> /ExtGState << /Z << /ca 0 >> >> >> >>")
        .Stream(20, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0"))
        .Stream(21, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0 0 0 500 500 re f"))
        .Stream(22, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0 0 0 0 0 re f 0 0 m 500 0 l f"))
        .Stream(23, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0 /Z gs 0 0 500 500 re f"))
        .Stream(24, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0 q 0 0 0 0 re W n 0 0 500 500 re f Q"))
        .Stream(25, string.Empty, PdfTestFileBuilder.Latin1("500 0 d1 0 0 m 500 500 l S"))
        .Stream(26, string.Empty, PdfTestFileBuilder.Latin1("250 0 d0"))
        .Stream(27, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0 0 0 m 500 500 l 250 250 l f"))
        .Stream(28, string.Empty, PdfTestFileBuilder.Latin1("500 0 d0 BT /F1 500 Tf ( ) Tj ET"));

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
