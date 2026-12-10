using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests for the PdfTextExtractor unit: <see cref="PdfTextExtractor"/>, <see cref="PdfLetter"/>,
///     <see cref="PdfPageText"/>, and <see cref="PdfTextExtractionOptions"/>.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="ExtractionTestFile"/>) whose content states the
///     case directly, and runs it through the extractor with its documented dependency, the content interpreter. The
///     test font has WinAnsiEncoding, a width of 500 for every code, and a descent and ascent of −200 and 800.
/// </remarks>
public class PdfTextExtractorTests
{
    /// <summary>
    ///     The page resources that define the test font as <c>/F1</c>.
    /// </summary>
    private const string FontResources = "/Font << /F1 5 0 R >>";

    /// <summary>
    ///     Proves that each shown glyph becomes a letter with its text, code, font, size, origin, end point, page-space
    ///     box, display-space box, rotation, and operation location, and that the plain text concatenates them.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ShownText_LettersWithGeometry()
    {
        // Arrange: "Hi" at 10 points at (72, 700) on an unrotated Letter page
        using var document = OpenWithTestFont("BT /F1 10 Tf 72 700 Td (Hi) Tj ET");

        // Act: extract the text
        var text = PdfTextExtractor.Extract(document.Pages[0]);

        // Assert: two letters 5 points wide, from the descent to the ascent, at the Tj operation (index 3)
        Assert.Equal("Hi", text.Text);
        Assert.Equal("Hi", text.ToString());
        Assert.Equal(2, text.Letters.Count);
        var first = text.Letters[0];
        Assert.Equal(("H", 72, "TestFont", 10.0, 10.0), (first.Text, first.Code, first.FontName, first.FontSize, first.PointSize));
        Assert.Equal((72.0, 700.0), first.Origin);
        Assert.Equal((77.0, 700.0), first.EndPoint);
        Assert.Equal(new PdfRectangle(72, 698, 77, 708), first.Bounds);
        Assert.Equal(first.Bounds, first.Quad.GetBounds());
        Assert.Equal(new PdfDisplayRectangle(72, 84, 5, 10), first.DisplayBounds);
        Assert.Equal(0, first.Rotation);
        Assert.Equal((3, 0, 1), (first.Location.OperationIndex, first.IndexInOperation, text.Letters[1].IndexInOperation));
        Assert.Equal(PdfContentScopeKind.Page, first.Location.Scope.Kind);
        Assert.Equal((77.0, 700.0), text.Letters[1].Origin);
        Assert.Equal("'H' [72 698 77 708]", first.ToString());
    }

    /// <summary>
    ///     Proves that letters report their colors, rendering mode, marked-content identifier, and the tags of the
    ///     sequences they lie in.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ColorsAndMarkedContent_Reported()
    {
        // Arrange: red fill and blue stroke, rendering mode 2, inside /P with MCID 5 and a nested /Span
        using var document = OpenWithTestFont(
            "/P <</MCID 5>> BDC /Span BMC 1 0 0 rg 0 0 1 RG BT /F1 10 Tf 2 Tr (A) Tj ET EMC EMC BT /F1 10 Tf (B) Tj ET");

        // Act: extract the text
        var letters = PdfTextExtractor.Extract(document.Pages[0]).Letters;

        // Assert: the first letter carries the state and sequences; the second lies in none
        var first = letters[0];
        Assert.Equal([1.0, 0.0, 0.0], first.FillColor.GetValues());
        Assert.Equal("DeviceRGB", first.FillColor.ColorSpaceName.Value);
        Assert.Equal([0.0, 0.0, 1.0], first.StrokeColor.GetValues());
        Assert.Equal(PdfTextRenderingMode.FillStroke, first.RenderingMode);
        Assert.Equal(5, first.Mcid);
        Assert.Equal(["P", "Span"], first.MarkedContentTags.Select(tag => tag.Value));
        Assert.Equal("Span", first.MarkedContent!.Tag.Value);
        Assert.Null(letters[1].Mcid);
        Assert.Empty(letters[1].MarkedContentTags);
    }

    /// <summary>
    ///     Proves that the outermost replacement-text span wins: its letters keep their own text and report the
    ///     outermost replacement and span number, and the plain text holds each replacement once in place of the
    ///     span's letters.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_NestedActualText_OutermostReplacesOnce()
    {
        // Arrange: an outer span "fi" holding a nested span and two glyphs, then text outside, then a second span
        // given in UTF-16BE
        using var document = OpenWithTestFont(
            "BT /F1 10 Tf /Span <</ActualText (fi)>> BDC /Span <</ActualText (x)>> BDC (f) Tj EMC (i) Tj EMC " +
            "( ) Tj /Span <</ActualText <FEFF00E9>>> BDC (e) Tj EMC ET");

        // Act: extract the text
        var text = PdfTextExtractor.Extract(document.Pages[0]);

        // Assert: each replacement once; letters keep their own text with the outermost replacement and span number
        Assert.Equal("fi \u00E9", text.Text);
        Assert.Equal(["f", "i", " ", "e"], text.Letters.Select(letter => letter.Text));
        Assert.Equal(["fi", "fi", null, "\u00E9"], text.Letters.Select(letter => letter.ActualText));
        Assert.Equal([0, 0, null, 1], text.Letters.Select(letter => letter.ActualTextSpan));
    }

    /// <summary>
    ///     Proves that a replacement-text span that shows no glyph gives its replacement where it ends, and that a
    ///     replacement that is not a string is ignored.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_EmptyAndInvalidActualText_EndOrIgnored()
    {
        // Arrange: an empty span, a glyph, and a span whose /ActualText is a number
        using var document = OpenWithTestFont(
            "/Span <</ActualText (-)>> BDC EMC BT /F1 10 Tf (a) Tj /Span <</ActualText 5>> BDC (b) Tj EMC ET");

        // Act: extract the text
        var text = PdfTextExtractor.Extract(document.Pages[0]);

        // Assert: the empty span's replacement, then the glyphs' own text
        Assert.Equal("-ab", text.Text);
        Assert.All(text.Letters, letter => Assert.Null(letter.ActualText));
    }

    /// <summary>
    ///     Proves that with replacement text not applied the plain text holds the letters' own text, while the letters
    ///     still report their span.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ApplyActualTextOff_LettersText()
    {
        // Arrange: a span around two glyphs and an empty span
        using var document = OpenWithTestFont("BT /F1 10 Tf /Span <</ActualText (X)>> BDC (ab) Tj EMC ET /Span <</ActualText (Y)>> BDC EMC");

        // Act: extract without applying replacement text
        var text = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { ApplyActualText = false });

        // Assert: the glyphs' own text only; the letters still report the span
        Assert.Equal("ab", text.Text);
        Assert.All(text.Letters, letter => Assert.Equal("X", letter.ActualText));
    }

    /// <summary>
    ///     Proves that a glyph without known text gives a letter with null text and the unmapped-character text in the
    ///     plain text, which an option can change or drop.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_UnmappedCode_ReplacementCharacterOrOption()
    {
        // Arrange: an Identity-H font without a ToUnicode map, showing CID 7 between two known glyphs
        using var document = ExtractionTestFile.Open(
            "BT /F1 10 Tf (a) Tj /F2 10 Tf <0007> Tj /F1 10 Tf (b) Tj ET",
            "/Font << /F1 5 0 R /F2 6 0 R >>",
            objects: builder => builder
                .Object(5, ExtractionTestFile.TestFont())
                .Object(6, "<< /Type /Font /Subtype /Type0 /BaseFont /CidFont /Encoding /Identity-H /DescendantFonts [7 0 R] >>")
                .Object(7, "<< /Type /Font /Subtype /CIDFontType2 /BaseFont /CidFont /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> >>"));

        // Act: extract with the default and with an empty unmapped-character text
        var page = document.Pages[0];
        var defaults = PdfTextExtractor.Extract(page);
        var dropped = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { UnmappedCharacter = string.Empty });

        // Assert: the letter has no text but its CID; the plain text has U+FFFD or nothing
        Assert.Equal("a\uFFFDb", defaults.Text);
        Assert.Equal("ab", dropped.Text);
        Assert.Null(defaults.Letters[1].Text);
        Assert.Equal((7, 7), (defaults.Letters[1].Code, defaults.Letters[1].Cid));
        Assert.Equal("CidFont", defaults.Letters[1].FontName);
    }

    /// <summary>
    ///     Proves that invisible text is extracted and flagged by default and left out when the options say so.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_InvisibleText_IncludedUnlessExcluded()
    {
        // Arrange: an invisible glyph, then a visible one
        using var document = OpenWithTestFont("BT /F1 10 Tf 3 Tr (a) Tj 0 Tr (b) Tj ET");
        var page = document.Pages[0];

        // Act: extract with and without invisible text
        var included = PdfTextExtractor.Extract(page);
        var excluded = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { IncludeInvisibleText = false });

        // Assert: both glyphs by default, the first flagged; only the visible one otherwise
        Assert.Equal("ab", included.Text);
        Assert.True(included.Letters[0].IsInvisible);
        Assert.False(included.Letters[1].IsInvisible);
        Assert.Equal("b", excluded.Text);
        Assert.Equal("b", Assert.Single(excluded.Letters).Text);
    }

    /// <summary>
    ///     Proves that letters on a rotated page and rotated text report their baseline direction and bounds in
    ///     display space, and that scaled text reports its size on the page.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_RotatedPageAndText_DisplayGeometry()
    {
        // Arrange: on a page rotated 90 degrees, upright text, then text turned a quarter turn counterclockwise and
        // scaled by 2
        using var document = OpenWithTestFont("BT /F1 10 Tf 100 200 Td (a) Tj 0 2 -2 0 300 400 Tm (b) Tj ET", pageEntries: "/Rotate 90");

        // Act: extract the text
        var letters = PdfTextExtractor.Extract(document.Pages[0]).Letters;

        // Assert: upright text runs down the rotated display; the turned text runs right; page-space boxes are mapped
        Assert.Equal(90, letters[0].Rotation, 9);
        Assert.Equal(new PdfDisplayRectangle(198, 100, 10, 5), letters[0].DisplayBounds);
        Assert.Equal(0, letters[1].Rotation, 9);
        Assert.Equal(20, letters[1].PointSize, 9);
        Assert.Equal(10, letters[1].FontSize);
    }

    /// <summary>
    ///     Proves that a glyph drawn by a form XObject is located in the form's scope, with the path from the page's
    ///     <c>Do</c> operation, and that a form drawn twice gives its letters twice.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_FormText_LocatedInFormScope()
    {
        // Arrange: a form showing "x" drawn twice at different places
        var form = PdfTestFileBuilder.Latin1("BT /F1 10 Tf (x) Tj ET");
        using var document = ExtractionTestFile.Open(
            "/Fm1 Do 1 0 0 1 50 0 cm /Fm1 Do",
            "/Font << /F1 5 0 R >> /XObject << /Fm1 6 0 R >>",
            objects: builder => builder
                .Object(5, ExtractionTestFile.TestFont())
                .Stream(6, "/Type /XObject /Subtype /Form /BBox [0 0 100 100]", form));

        // Act: extract the text
        var letters = PdfTextExtractor.Extract(document.Pages[0]).Letters;

        // Assert: two letters, each in a form scope invoked by its Do operation (indexes 0 and 2), at Tj (index 2)
        Assert.Equal(2, letters.Count);
        Assert.Equal(PdfContentScopeKind.Form, letters[0].Location.Scope.Kind);
        Assert.Equal([0, 2], letters[0].Location.GetPath());
        Assert.Equal([2, 2], letters[1].Location.GetPath());
        Assert.Equal(50, letters[1].Origin.X - letters[0].Origin.X, 9);
    }

    /// <summary>
    ///     Proves that a Type 3 glyph is a letter, while text shown inside its glyph procedure is not.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_Type3GlyphProcedureText_NotExtracted()
    {
        // Arrange: a Type 3 font whose glyph "a" draws text with the test font
        var procedure = PdfTestFileBuilder.Latin1("500 0 d0 BT /F1 100 Tf (z) Tj ET");
        using var document = ExtractionTestFile.Open(
            "BT /T3 10 Tf (a) Tj ET",
            "/Font << /T3 6 0 R >>",
            objects: builder => builder
                .Object(5, ExtractionTestFile.TestFont())
                .Object(6, "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 1000 1000] /FontMatrix [0.001 0 0 0.001 0 0] " +
                    "/CharProcs << /a 7 0 R >> /Encoding << /Type /Encoding /Differences [97 /a] >> /FirstChar 97 /LastChar 97 " +
                    "/Widths [500] /Resources << /Font << /F1 5 0 R >> >> >>")
                .Stream(7, string.Empty, procedure));

        // Act: extract the text
        var text = PdfTextExtractor.Extract(document.Pages[0]);

        // Assert: only the Type 3 glyph
        Assert.Equal("a", text.Text);
        Assert.Equal("a", Assert.Single(text.Letters).Text);
    }

    /// <summary>
    ///     Proves that replacement text inside a Type 3 glyph procedure is ignored, however often the glyph is drawn.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_Type3GlyphProcedureActualText_Ignored()
    {
        // Arrange: a Type 3 glyph "a" whose procedure marks its drawing with /ActualText (X), shown three times
        var procedure = PdfTestFileBuilder.Latin1("500 0 d0 /Span <</ActualText (X)>> BDC 0 0 500 500 re f EMC");
        using var document = ExtractionTestFile.Open(
            "BT /T3 10 Tf (aaa) Tj ET",
            "/Font << /T3 6 0 R >>",
            objects: builder => builder
                .Object(6, "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 1000 1000] /FontMatrix [0.001 0 0 0.001 0 0] " +
                    "/CharProcs << /a 7 0 R >> /Encoding << /Type /Encoding /Differences [97 /a] >> /FirstChar 97 /LastChar 97 " +
                    "/Widths [500] >>")
                .Stream(7, string.Empty, procedure));

        // Act: extract the text
        var text = PdfTextExtractor.Extract(document.Pages[0]);

        // Assert: the three Type 3 glyphs without any replacement text
        Assert.Equal("aaa", text.Text);
        Assert.Equal(3, text.Letters.Count);
        Assert.All(text.Letters, letter => Assert.Null(letter.ActualText));
    }

    /// <summary>
    ///     Proves that an extractor run with an interpreter of the caller's gives the same result as
    ///     <see cref="PdfTextExtractor.Extract"/>, and that the result is a snapshot.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_GetResult_OwnInterpreter_SnapshotOfRun()
    {
        // Arrange: a page with text and an extractor run by the caller's interpreter
        using var document = OpenWithTestFont("BT /F1 10 Tf (ab) Tj ET");
        var page = document.Pages[0];
        var extractor = new PdfTextExtractor(page);
        var before = extractor.GetResult();

        // Act: run the page and take the result
        new PdfContentInterpreter(extractor).Run(page);
        var after = extractor.GetResult();

        // Assert: nothing before the run; the same text as Extract after it
        Assert.Empty(before.Letters);
        Assert.Equal(string.Empty, before.Text);
        Assert.Equal(PdfTextExtractor.Extract(page).Text, after.Text);
        Assert.Equal(2, after.Letters.Count);

        // Assert: the letters cannot be changed through the list, which stays what the run gave
        var list = Assert.IsType<IList<PdfLetter>>(after.Letters, exactMatch: false);
        Assert.Throws<NotSupportedException>(() => list[0] = list[1]);
        Assert.Equal(2, extractor.GetResult().Letters.Count);
    }

    /// <summary>
    ///     Proves that the text length limit counts every letter's text, stops recording letters and text when the next
    ///     letter would exceed it, and marks the result truncated, while text within the limit is not marked.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_TextLengthLimit_TruncatedAndMarked()
    {
        // Arrange: ten glyphs of one code unit each
        using var document = OpenWithTestFont("BT /F1 10 Tf (abcdefghij) Tj ET");
        var page = document.Pages[0];

        // Act: extract with the default limit, with a limit of 4, and with a limit of 0
        var full = PdfTextExtractor.Extract(page);
        var limited = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { MaxTextLength = 4 });
        var none = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { MaxTextLength = 0 });

        // Assert: the default keeps everything; the limits keep the first letters only and mark the result truncated
        Assert.Equal(16_000_000, PdfTextExtractionOptions.Default.MaxTextLength);
        Assert.Equal(("abcdefghij", 10, false), (full.Text, full.Letters.Count, full.IsTruncated));
        Assert.Equal(("abcd", 4, true), (limited.Text, limited.Letters.Count, limited.IsTruncated));
        Assert.Equal((string.Empty, 0, true), (none.Text, none.Letters.Count, none.IsTruncated));
    }

    /// <summary>
    ///     Proves that replacement text repeated by many empty spans counts against the text length limit, so the text
    ///     stays bounded and is marked truncated.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_RepeatedActualText_BoundedByTextLengthLimit()
    {
        // Arrange: 100 empty spans, each with the replacement XYZ
        using var document = OpenWithTestFont(string.Concat(Enumerable.Repeat("/Span <</ActualText (XYZ)>> BDC EMC ", 100)));

        // Act: extract with a limit of 31 code units
        var text = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { MaxTextLength = 31 });

        // Assert: ten replacements fit; the eleventh would exceed the limit, so the text stops there
        Assert.Equal(string.Concat(Enumerable.Repeat("XYZ", 10)), text.Text);
        Assert.True(text.IsTruncated);
    }

    /// <summary>
    ///     Proves that a run stopped by an interpreter limit marks the extracted text truncated.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Run_InterpreterLimitReached_Truncated()
    {
        // Arrange: five glyphs and an extractor run by an interpreter with a glyph limit of 3
        using var document = OpenWithTestFont("BT /F1 10 Tf (abcde) Tj ET");
        var page = document.Pages[0];
        var extractor = new PdfTextExtractor(page);

        // Act: run the page
        new PdfContentInterpreter(extractor, new PdfInterpreterOptions { MaxGlyphs = 3 }).Run(page);
        var text = extractor.GetResult();

        // Assert: the three glyphs shown, marked truncated
        Assert.Equal(("abc", true), (text.Text, text.IsTruncated));
    }

    /// <summary>
    ///     Proves that the extractor asks the interpreter to stop once the text length limit is reached, so a run of
    ///     content that goes on long after it ends early, and that a run within the limit is not stopped.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Run_TextLengthLimit_StopsRun()
    {
        // Arrange: five glyphs followed by 1,000 unknown operators, and an extractor with a text limit of 3
        using var document = OpenWithTestFont("BT /F1 10 Tf (abcde) Tj ET " + string.Concat(Enumerable.Repeat("foo ", 1000)));
        var page = document.Pages[0];
        var limited = new PdfTextExtractor(page, new PdfTextExtractionOptions { MaxTextLength = 3 });
        var full = new PdfTextExtractor(page);

        // Act: run the page into each with an interpreter whose operation limit the unknown operators would exceed
        var options = new PdfInterpreterOptions { MaxOperations = 500 };
        new PdfContentInterpreter(limited, options).Run(page);
        new PdfContentInterpreter(full, options).Run(page);

        // Assert: the limited extractor asked to stop, so the run ended before the operation limit (its result is
        // truncated by the text limit alone); the other ran into the operation limit
        Assert.True(limited.IsStopRequested);
        Assert.Equal(("abc", true), (limited.GetResult().Text, limited.GetResult().IsTruncated));
        Assert.False(full.IsStopRequested);
        Assert.Equal(("abcde", true), (full.GetResult().Text, full.GetResult().IsTruncated));
    }

    /// <summary>
    ///     Proves that replacement text deep inside nested marked content, and glyphs under it, find their outermost
    ///     span, while sequences without replacement text nested deep do not open spans.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_DeepMarkedContent_OutermostSpanFound()
    {
        // Arrange: 200 sequences without replacement text, then a span with XY enclosing 100 more sequences and a
        // glyph, then a glyph outside the span
        var content = string.Concat(Enumerable.Repeat("/T BMC ", 200)) + "/Span <</ActualText (XY)>> BDC " +
                      string.Concat(Enumerable.Repeat("/T BMC ", 100)) + "BT /F1 10 Tf (a) Tj ET " +
                      string.Concat(Enumerable.Repeat("EMC ", 101)) + "BT /F1 10 Tf (b) Tj ET " +
                      string.Concat(Enumerable.Repeat("EMC ", 200));
        using var document = OpenWithTestFont(content);

        // Act: extract the text
        var text = PdfTextExtractor.Extract(document.Pages[0]);

        // Assert: the first glyph is replaced by XY, the second is its own text
        Assert.Equal("XYb", text.Text);
        Assert.Equal(("XY", 0), (text.Letters[0].ActualText, text.Letters[0].ActualTextSpan));
        Assert.Null(text.Letters[1].ActualText);
    }

    /// <summary>
    ///     Proves that the extractor refuses a null page, options whose unmapped-character text is null, and a negative
    ///     text length limit.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Constructor_InvalidArguments_Throw()
    {
        // Arrange: a page
        using var document = OpenWithTestFont(string.Empty);
        var page = document.Pages[0];

        // Act / Assert: null page and null unmapped-character text are refused
        Assert.Throws<ArgumentNullException>(() => new PdfTextExtractor(null!));
        Assert.Throws<ArgumentNullException>(() => PdfTextExtractor.Extract(null!));
        Assert.Throws<ArgumentException>(() => new PdfTextExtractor(page, new PdfTextExtractionOptions { UnmappedCharacter = null! }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextExtractor(page, new PdfTextExtractionOptions { MaxTextLength = -1 }));
    }

    /// <summary>
    ///     Opens a one-page document whose resources define the test font as <c>/F1</c>.
    /// </summary>
    /// <param name="content">The content-stream text.</param>
    /// <param name="pageEntries">Further page dictionary entries.</param>
    /// <returns>The document.</returns>
    private static PdfDocument OpenWithTestFont(string content, string pageEntries = "") =>
        ExtractionTestFile.Open(content, FontResources, pageEntries, builder => builder.Object(5, ExtractionTestFile.TestFont()));
}
