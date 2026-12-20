using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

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
[Collection(PredefinedCMapRegistry.CollectionName)]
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
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: two letters 5 points wide, from the descent to the ascent, at the Tj operation (index 3)
        Assert.Equal("Hi", text.Text);
        Assert.Equal("Hi", text.ToString());
        Assert.Equal(2, text.Letters.Count);
        var first = text.Letters[0];
        Assert.Equal(("H", 72, "TestFont", 10.0, 10.0), (first.Text, first.CharacterCode, first.FontName, first.FontSize, first.PointSize));
        Assert.Equal(new PdfPoint(72.0, 700.0), first.Origin);
        Assert.Equal(new PdfPoint(77.0, 700.0), first.EndPoint);
        Assert.Equal(new PdfRectangle(72, 698, 77, 708), first.Bounds);
        Assert.Equal(first.Bounds, first.Quad.GetBounds());
        Assert.Equal(new PdfDisplayRectangle(72, 84, 5, 10), first.DisplayBounds);
        Assert.Equal(0, first.Rotation);
        Assert.Equal((3, 0, 1), (first.Location.OperationIndex, first.IndexInOperation, text.Letters[1].IndexInOperation));
        Assert.Equal(PdfContentScopeKind.Page, first.Location.Scope.Kind);
        Assert.Equal(new PdfPoint(77.0, 700.0), text.Letters[1].Origin);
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
        var letters = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters;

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
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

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
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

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
        var text = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { ApplyActualText = false }, TestContext.Current.CancellationToken);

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
        var defaults = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var dropped = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { UnmappedCharacter = string.Empty }, TestContext.Current.CancellationToken);

        // Assert: the letter has no text but its CID; the plain text has U+FFFD or nothing
        Assert.Equal("a\uFFFDb", defaults.Text);
        Assert.Equal("ab", dropped.Text);
        Assert.Null(defaults.Letters[1].Text);
        Assert.Equal((7, 7), (defaults.Letters[1].CharacterCode, defaults.Letters[1].Cid));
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
        var included = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { IncludeInvisibleText = false }, TestContext.Current.CancellationToken);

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
        var letters = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters;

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
        var letters = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters;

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
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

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
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the three Type 3 glyphs without any replacement text
        Assert.Equal("aaa", text.Text);
        Assert.Equal(3, text.Letters.Count);
        Assert.All(text.Letters, letter => Assert.Null(letter.ActualText));
    }

    /// <summary>
    ///     Proves that an extractor run with an interpreter of the caller's gives the same result as
    ///     <see cref="PdfTextExtractor.Extract(PdfPage, PdfTextExtractionOptions, CancellationToken)"/>, and that the result is a snapshot.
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
        new PdfContentInterpreter(extractor).Run(page, cancellationToken: TestContext.Current.CancellationToken);
        var after = extractor.GetResult();

        // Assert: nothing before the run; the same text as Extract after it
        Assert.Empty(before.Letters);
        Assert.Equal(string.Empty, before.Text);
        Assert.Equal(PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Text, after.Text);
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
        var full = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var limited = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { MaxTextLength = 4 }, TestContext.Current.CancellationToken);
        var none = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { MaxTextLength = 0 }, TestContext.Current.CancellationToken);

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
        var text = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { MaxTextLength = 31 }, TestContext.Current.CancellationToken);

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
        new PdfContentInterpreter(extractor, new PdfInterpreterOptions { MaxGlyphs = 3 }).Run(page, cancellationToken: TestContext.Current.CancellationToken);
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
        new PdfContentInterpreter(limited, options).Run(page, cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(full, options).Run(page, cancellationToken: TestContext.Current.CancellationToken);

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
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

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
        Assert.Throws<ArgumentNullException>(() => PdfTextExtractor.Extract(null!, null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => new PdfTextExtractionOptions { UnmappedCharacter = null! });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextExtractionOptions { MaxTextLength = -1 });
        Assert.NotNull(new PdfTextExtractor(page, new PdfTextExtractionOptions { MaxTextLength = 0 }));
    }

    /// <summary>
    ///     Proves that the content defects the interpreter finds reach the page text as typed issues, each with the page
    ///     index and the operation it was found at, while the readable text is still extracted.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_MalformedContent_IssuesOnPageText()
    {
        // Arrange: text, then an unknown operator (operation 4), a Td with a name operand (operation 5), and a stray
        // closing parenthesis, which is a lexical defect
        using var document = OpenWithTestFont("BT /F1 10 Tf (Hi) Tj ET foo /X Td ) 1 0 0 rg");

        // Act: extract the text
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the text is intact, the page is not truncated, and every issue names page 0
        Assert.Equal("Hi", text.Text);
        Assert.False(text.IsTruncated);
        Assert.Equal(0, text.Statistics.UnmappedGlyphCount);
        Assert.All(text.Issues, issue => Assert.Equal(0, issue.PageIndex));

        // Assert: the unknown operator is an operation defect at operation 4, with its original kind as context
        var unknown = Assert.Single(text.Issues, issue => issue.Context.GetValueOrDefault("source") == nameof(PdfContentIssueKind.UnknownOperator));
        Assert.Equal((PdfIssueKind.ContentOperation, PdfIssueSeverity.Warning), (unknown.Kind, unknown.Severity));
        Assert.Equal(4, unknown.Location!.Value.OperationIndex);
        Assert.Equal(PdfContentScopeKind.Page, unknown.Location.Value.Scope.Kind);
        Assert.Contains("foo", unknown.Message, StringComparison.Ordinal);

        // Assert: the operand mismatch is an operation defect at operation 5, and the stray parenthesis a syntax defect
        var mismatch = Assert.Single(text.Issues, issue => issue.Context.GetValueOrDefault("source") == nameof(PdfContentIssueKind.OperandMismatch));
        Assert.Equal((PdfIssueKind.ContentOperation, 5), (mismatch.Kind, mismatch.Location!.Value.OperationIndex));
        Assert.Contains(text.Issues, issue => issue.Kind == PdfIssueKind.ContentSyntax && issue.Severity == PdfIssueSeverity.Warning);
    }

    /// <summary>
    ///     Proves that a font with defects gives one issue per warning, once per font and page, with the font's resource
    ///     name and base font name, no duplicate of the interpreter's summary, and that a shared interpreter, which loads
    ///     the font only on the first page, still reports the warnings on the second page.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_BrokenFont_WarningsOncePerFont()
    {
        // Arrange: a font whose /Widths holds names, shown three times on the page
        using var document = ExtractionTestFile.Open(
            "BT /F1 10 Tf (a) Tj (b) Tj /F1 10 Tf (c) Tj ET",
            FontResources,
            objects: builder => builder.Object(
                5,
                "<< /Type /Font /Subtype /Type1 /BaseFont /ABCDEF+Broken /Encoding /WinAnsiEncoding /FirstChar 0 /LastChar 1 /Widths [/a /b] >>"));
        var page = document.Pages[0];

        // Act: extract the page, and then the page twice with one shared interpreter, which caches the font
        var text = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var device = new ForwardingContentDevice();
        var interpreter = new PdfContentInterpreter(device);
        var first = new PdfTextExtractor(page);
        device.Target = first;
        interpreter.Run(page, cancellationToken: TestContext.Current.CancellationToken);
        var second = new PdfTextExtractor(page);
        device.Target = second;
        interpreter.Run(page, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: one font issue per warning of the font, in order, each once, with the font's names
        var font = text.Letters[0].Font;
        Assert.NotEmpty(font.Issues);
        var fontIssues = text.Issues.Where(issue => issue.Kind == PdfIssueKind.FontDefect).ToList();
        Assert.Equal(font.Issues.Select(issue => $"font F1 (ABCDEF+Broken): {issue.Message}"), fontIssues.Select(issue => issue.Message));
        Assert.All(fontIssues, issue =>
        {
            Assert.Equal(PdfIssueSeverity.Warning, issue.Severity);
            Assert.Equal(new PdfName("F1"), issue.FontResourceName);
            Assert.Equal("ABCDEF+Broken", issue.FontName);
            Assert.Equal(0, issue.PageIndex);
        });

        // Assert: the interpreter's summary of the font is not reported on top of them
        Assert.DoesNotContain(text.Issues, issue => issue.Context.GetValueOrDefault("source") == nameof(PdfContentIssueKind.FontError));

        // Assert: the second run of the shared interpreter did not load the font again, yet reports the same warnings
        Assert.Equal(fontIssues.Select(issue => issue.Message), first.GetResult().Issues.Select(issue => issue.Message));
        Assert.Equal(fontIssues.Select(issue => issue.Message), second.GetResult().Issues.Select(issue => issue.Message));
    }

    /// <summary>
    ///     Proves that a truncation by the text length limit is explained by one limit issue that names the limit and its
    ///     configured value, while text that fits has no issue.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_MaxTextLength_LimitIssueExplainsTruncation()
    {
        // Arrange: ten glyphs shown by the Tj operation (operation 2)
        using var document = OpenWithTestFont("BT /F1 10 Tf (abcdefghij) Tj ET");
        var page = document.Pages[0];

        // Act: extract with a limit of 4 and with the default limit
        var limited = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { MaxTextLength = 4 }, TestContext.Current.CancellationToken);
        var full = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: truncated, explained by one error that names the limit, its value, the page, and the glyph's operation
        Assert.True(limited.IsTruncated);
        var issue = Assert.Single(limited.Issues);
        Assert.Equal((PdfIssueKind.LimitReached, PdfIssueSeverity.Error, "MaxTextLength"), (issue.Kind, issue.Severity, issue.LimitName));
        Assert.Equal(4L, issue.LimitValue);
        Assert.Equal(0, issue.PageIndex);
        Assert.Equal(2, issue.Location!.Value.OperationIndex);

        // Assert: complete text carries no issue
        Assert.False(full.IsTruncated);
        Assert.Empty(full.Issues);
    }

    /// <summary>
    ///     Proves that a run stopped by an interpreter limit is explained by a limit issue that names the interpreter
    ///     option and its value, for the operation limit and for the glyph limit.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Run_InterpreterLimit_LimitIssueNamesLimit()
    {
        // Arrange: four operations showing five glyphs, run with an operation limit of 2 and with a glyph limit of 3
        using var document = OpenWithTestFont("BT /F1 10 Tf (abcde) Tj ET");
        var page = document.Pages[0];
        var byOperations = new PdfTextExtractor(page);
        var byGlyphs = new PdfTextExtractor(page);

        // Act: run the page into each extractor
        new PdfContentInterpreter(byOperations, new PdfInterpreterOptions { MaxOperations = 2 }).Run(page, cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(byGlyphs, new PdfInterpreterOptions { MaxGlyphs = 3 }).Run(page, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: each is truncated, explained by one limit error naming the option and the configured value
        var operations = byOperations.GetResult();
        Assert.True(operations.IsTruncated);
        var operationsIssue = Assert.Single(operations.Issues);
        Assert.Equal((PdfIssueKind.LimitReached, PdfIssueSeverity.Error, "MaxOperations"), (operationsIssue.Kind, operationsIssue.Severity, operationsIssue.LimitName));
        Assert.Equal(2L, operationsIssue.LimitValue);
        var glyphs = byGlyphs.GetResult();
        Assert.True(glyphs.IsTruncated);
        var glyphsIssue = Assert.Single(glyphs.Issues);
        Assert.Equal(("MaxGlyphs", 3L), (glyphsIssue.LimitName, glyphsIssue.LimitValue));
    }

    /// <summary>
    ///     Proves that glyphs of a CID font without a ToUnicode map are counted as unmapped, that the page reports one
    ///     issue for the font with the count and the reason, and that the letters tell mapped from unmapped glyphs.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_CidFontWithoutToUnicode_UnmappedCountAndIssue()
    {
        // Arrange: a known glyph, then three glyphs of an Identity-H font without ToUnicode (CIDs 7, 8, 9), then a
        // known glyph
        using var document = OpenWithCidFont("BT /F1 10 Tf (a) Tj /F2 10 Tf <000700080009> Tj /F1 10 Tf (b) Tj ET");

        // Act: extract the text
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: three unmapped glyphs, flagged on their letters only; the plain text holds placeholders
        Assert.Equal(3, text.Statistics.UnmappedGlyphCount);
        Assert.Equal([true, false, false, false, true], text.Letters.Select(letter => letter.HasUnicode));
        Assert.Equal("a\uFFFD\uFFFD\uFFFDb", text.Text);

        // Assert: one summary for the font, with the count, the font's names, the first glyph's location, and the reason
        var issue = Assert.Single(text.Issues);
        Assert.Equal((PdfIssueKind.UnmappedGlyphs, PdfIssueSeverity.Warning, 3), (issue.Kind, issue.Severity, issue.Count));
        Assert.Equal((new PdfName("F2"), "CidFont", 0), (issue.FontResourceName, issue.FontName, issue.PageIndex));
        Assert.Equal(4, issue.Location!.Value.OperationIndex);
        Assert.Equal("font F2 (CidFont): 3 glyphs had no Unicode mapping (CID font without ToUnicode)", issue.Message);
    }

    /// <summary>
    ///     Proves that a CID font whose predefined CMap is not available gives an unmapped issue that names the CMap and
    ///     its character collection, and that its letters have no CID.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_PredefinedCMapMissing_ReasonNamesCMap()
    {
        // Arrange: no provider of predefined CMaps is registered; one glyph of a font that uses the predefined CMap
        // UniJIS-UCS2-H of Adobe-Japan1
        PdfPredefinedCMaps.Reset();
        using var document = OpenWithCidFont("BT /F2 10 Tf <3042> Tj ET", "/UniJIS-UCS2-H", "Japan1");

        // Act: extract the text
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: one unmapped glyph without CID; the reason names the CMap and the character collection
        Assert.Equal(1, text.Statistics.UnmappedGlyphCount);
        Assert.Null(text.Letters[0].Cid);
        var issue = Assert.Single(text.Issues, issue => issue.Kind == PdfIssueKind.UnmappedGlyphs);
        Assert.Equal(1, issue.Count);
        Assert.Contains("1 glyph had no Unicode mapping", issue.Message, StringComparison.Ordinal);
        Assert.Contains("predefined CMap UniJIS-UCS2-H (character collection Adobe-Japan1) is not available; reference DemaConsulting.PdfKit.CJK", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an unmapped glyph whose text an applied replacement text supplies is not counted, and that it is
    ///     counted when replacement text is not applied.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ActualTextCoversUnmapped_NotCounted()
    {
        // Arrange: an unmapped glyph inside a span whose replacement is A
        using var document = OpenWithCidFont("BT /F2 10 Tf /Span <</ActualText (A)>> BDC <0007> Tj EMC ET");
        var page = document.Pages[0];

        // Act: extract with replacement text applied (the default) and not applied
        var applied = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var notApplied = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { ApplyActualText = false }, TestContext.Current.CancellationToken);

        // Assert: applied, the plain text holds A, nothing is unmapped, and the letter still has no Unicode of its own
        Assert.Equal("A", applied.Text);
        Assert.Equal(0, applied.Statistics.UnmappedGlyphCount);
        Assert.Empty(applied.Issues);
        Assert.False(applied.Letters[0].HasUnicode);

        // Assert: not applied, the plain text holds the placeholder and the glyph counts as unmapped
        Assert.Equal(1, notApplied.Statistics.UnmappedGlyphCount);
        Assert.Single(notApplied.Issues, issue => issue.Kind == PdfIssueKind.UnmappedGlyphs);
    }

    /// <summary>
    ///     Proves that the issue limit bounds the issues kept, adds one issue that says so without marking the text
    ///     truncated, and still keeps the limit issue that explains a stopped run.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_IssueLimit_StopsAddingAndNotTruncated()
    {
        // Arrange: ten unknown operators, one glyph; extractors with an issue limit of 3 and of 0
        using var document = OpenWithTestFont("BT /F1 10 Tf (a) Tj ET " + string.Concat(Enumerable.Repeat("foo ", 10)));
        var page = document.Pages[0];
        var none = new PdfTextExtractor(page, new PdfTextExtractionOptions { MaxIssues = 0 });

        // Act: extract with the limit of 3, and run into the extractor with no issue allowed and a stopping operation limit
        var limited = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { MaxIssues = 3 }, TestContext.Current.CancellationToken);
        new PdfContentInterpreter(none, new PdfInterpreterOptions { MaxOperations = 8 }).Run(page, cancellationToken: TestContext.Current.CancellationToken);
        var stopped = none.GetResult();

        // Assert: three issues kept, then one that names the budget; the text is complete
        Assert.Equal(1_000, PdfTextExtractionOptions.Default.MaxIssues);
        Assert.Equal(
            [.. Enumerable.Repeat(PdfIssueKind.ContentOperation, 3), PdfIssueKind.IssueLimitReached],
            limited.Issues.Select(issue => issue.Kind));
        var budget = limited.Issues[^1];
        Assert.Equal(("MaxIssues", 3L), (budget.LimitName, budget.LimitValue));
        Assert.False(limited.IsTruncated);
        Assert.Equal("a", limited.Text);

        // Assert: with no issues allowed, the limit that stopped the run is kept and the budget is named after it
        Assert.True(stopped.IsTruncated);
        Assert.Equal([PdfIssueKind.LimitReached, PdfIssueKind.IssueLimitReached], stopped.Issues.Select(issue => issue.Kind));
    }

    /// <summary>
    ///     Proves that a token that is already cancelled stops extraction before any event is delivered, by the static
    ///     method and by the interpreter run into an extractor.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_PreCancelledToken_ThrowsWithoutEvents()
    {
        // Arrange: a page with text, and a cancelled token
        using var document = OpenWithTestFont("BT /F1 10 Tf (Hi) Tj ET");
        var page = document.Pages[0];
        using var source = new CancellationTokenSource();
        source.Cancel();
        var device = new CancelAfterContentDevice(source, int.MaxValue);
        var extractor = new PdfTextExtractor(page);

        // Act / Assert: the static extraction throws, and so does a run into an extractor and into a counting device
        Assert.Throws<OperationCanceledException>(() => PdfTextExtractor.Extract(page, null, source.Token));
        Assert.Throws<OperationCanceledException>(() => new PdfContentInterpreter(extractor).Run(page, PdfMatrix.Identity, source.Token));
        Assert.Throws<OperationCanceledException>(() => new PdfContentInterpreter(device).Run(page, PdfMatrix.Identity, source.Token));

        // Assert: nothing was delivered or recorded
        Assert.Empty(extractor.GetResult().Letters);
        Assert.Equal((0, 0), (device.OperationCount, device.ContentEnded));
    }

    /// <summary>
    ///     Proves that a token cancelled from inside the run, by a device after a number of operations, ends a long run
    ///     within the polling interval, with its end-of-content event, and that a run that is not cancelled still completes.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_CancelledFromDeviceAfterNOperations_ThrowsOperationCanceled()
    {
        // Arrange: a page of 50,000 text-showing operations, and a device that cancels after 100 operations
        using var document = OpenWithTestFont("BT /F1 10 Tf " + string.Concat(Enumerable.Repeat("(a) Tj ", 50_000)) + "ET");
        var page = document.Pages[0];
        using var source = new CancellationTokenSource();
        var device = new CancelAfterContentDevice(source, 100);
        var interpreter = new PdfContentInterpreter(device);

        // Act: run the page with the token
        Assert.Throws<OperationCanceledException>(() => interpreter.Run(page, PdfMatrix.Identity, source.Token));

        // Assert: the run went on after the cancellation for at most one polling interval of operations, and the
        // page's scope was ended before the cancellation left the run
        Assert.InRange(device.OperationCount, 100, 100 + PdfContentInterpreter.CancellationCheckInterval);
        Assert.Equal(1, device.ContentEnded);

        // Act: run the same interpreter again without cancellation
        interpreter.Run(page, PdfMatrix.Identity, CancellationToken.None);

        // Assert: the interpreter was not left running, and the second run completed (its end-of-content event came)
        Assert.True(device.OperationCount > 50_000);
        Assert.Equal(2, device.ContentEnded);
    }

    /// <summary>
    ///     Proves that the issue type has no required context beyond kind, severity, and message, that its optional
    ///     context can be extended without a signature change, and that the enumeration values are explicit.
    /// </summary>
    [Fact]
    public void PdfIssue_Construct_OptionalContextDefaultsAndExtensible()
    {
        // Arrange / Act: an issue with required members only, and a copy with context
        var issue = new PdfIssue(PdfIssueKind.Other, PdfIssueSeverity.Information, "message");
        var copy = issue with
        {
            PageIndex = 2,
            Count = 5,
            Context = new Dictionary<string, string> { ["ocg"] = "Layer 1" },
        };

        // Assert: optional members are empty by default and the original is unchanged
        Assert.Equal(("message", null, null), (issue.Message, issue.PageIndex, issue.LimitName));
        Assert.Null(issue.Location);
        Assert.Null(issue.FontResourceName);
        Assert.Null(issue.ObjectId);
        Assert.Null(issue.Count);
        Assert.Empty(issue.Context);

        // Assert: the copy carries open-ended context next to the typed members
        Assert.Equal(("Layer 1", 2, 5), (copy.Context["ocg"], copy.PageIndex, copy.Count));

        // Assert: values are explicit and never renumbered
        Assert.Equal(0, (int)PdfIssueKind.Other);
        Assert.Equal(7, (int)PdfIssueKind.LimitReached);
        Assert.Equal(10, (int)PdfIssueKind.StructureDefect);
        Assert.Equal([0, 1, 2], [(int)PdfIssueSeverity.Information, (int)PdfIssueSeverity.Warning, (int)PdfIssueSeverity.Error]);
    }

    /// <summary>
    ///     Proves that the extractor refuses a negative issue limit.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Constructor_NegativeIssueLimit_Throws()
    {
        // Arrange: a page
        using var document = OpenWithTestFont(string.Empty);

        // Act / Assert: a negative issue limit is refused
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextExtractor(document.Pages[0], new PdfTextExtractionOptions { MaxIssues = -1 }));
    }

    /// <summary>
    ///     Proves issue #84 end to end: a symbolic TrueType font with no /Encoding, an empty ToUnicode CMap, an embedded
    ///     program with only a (1, 0) character map and a version 2.0 <c>post</c> table, and a /BaseFont hex string
    ///     extracts its text, with Unicode and glyph names on the letters and the decoded font name, and without the
    ///     unmapped-glyphs issue.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_SymbolicTrueTypeWithoutEncoding_TextFromProgramNames()
    {
        // Arrange: the program maps codes 0x20, 0x41, and 0x56 to space, A, and V, named through the post table
        var program = SyntheticFontBuilder.Font()
            .AddTable("cmap", SyntheticFontBuilder.Cmap((1, 0, SyntheticFontBuilder.Format0Subtable(
                [(0x20, SyntheticFontBuilder.SpaceGlyph), (0x41, SyntheticFontBuilder.AGlyph), (0x56, SyntheticFontBuilder.VGlyph)]))))
            .AddTable("post", SyntheticFontBuilder.PostFormat2([0, 36, 37, 57, 98, 142, 6, 61, 3]))
            .Build();
        var baseFont = Convert.ToHexString([0xFE, 0xFF, .. System.Text.Encoding.BigEndianUnicode.GetBytes("ABCDEF+Arial-BoldMT")]);
        using var document = ExtractionTestFile.Open(
            "BT /F1 10 Tf (A V) Tj ET",
            "/Font << /F1 5 0 R >>",
            objects: builder => builder
                .Object(5, $"<< /Type /Font /Subtype /TrueType /BaseFont <{baseFont}> /ToUnicode 6 0 R /FontDescriptor 7 0 R >>")
                .Stream(6, string.Empty, PdfTestFileBuilder.Latin1(
                    "/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <00> <ff> endcodespacerange " +
                    "0 beginbfchar endbfchar endcmap end end"))
                .Object(7, "<< /Type /FontDescriptor /FontName /Other /Flags 4 /FontFile2 8 0 R >>")
                .Stream(8, string.Empty, program));

        // Act: extract the text
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the text, and every letter with Unicode, its glyph name, and the decoded font name
        Assert.Equal("A V", text.Text);
        Assert.All(text.Letters, letter => Assert.True(letter.HasUnicode));
        Assert.Equal(["A", "space", "V"], text.Letters.Select(letter => letter.GlyphName));
        Assert.All(text.Letters, letter => Assert.Equal("ABCDEF+Arial-BoldMT", letter.FontName));
        Assert.Equal(0, text.Statistics.UnmappedGlyphCount);
        Assert.DoesNotContain(text.Issues, issue => issue.Kind == PdfIssueKind.UnmappedGlyphs);
    }

    /// <summary>
    ///     Opens a one-page document whose resources define the test font as <c>/F1</c>.
    /// </summary>
    /// <param name="content">The content-stream text.</param>
    /// <param name="pageEntries">Further page dictionary entries.</param>
    /// <returns>The document.</returns>
    private static PdfDocument OpenWithTestFont(string content, string pageEntries = "") =>
        ExtractionTestFile.Open(content, FontResources, pageEntries, builder => builder.Object(5, ExtractionTestFile.TestFont()));

    /// <summary>
    ///     Opens a one-page document that defines the test font as <c>/F1</c> and a CID font as <c>/F2</c> that has no
    ///     ToUnicode map.
    /// </summary>
    /// <param name="content">The content-stream text.</param>
    /// <param name="encoding">The CID font's encoding name, <c>/Identity-H</c> by default.</param>
    /// <param name="ordering">The ordering of the CID font's character collection (registry Adobe).</param>
    /// <returns>The document.</returns>
    private static PdfDocument OpenWithCidFont(string content, string encoding = "/Identity-H", string ordering = "Identity") =>
        ExtractionTestFile.Open(
            content,
            "/Font << /F1 5 0 R /F2 6 0 R >>",
            objects: builder => builder
                .Object(5, ExtractionTestFile.TestFont())
                .Object(6, $"<< /Type /Font /Subtype /Type0 /BaseFont /CidFont /Encoding {encoding} /DescendantFonts [7 0 R] >>")
                .Object(7, $"<< /Type /Font /Subtype /CIDFontType2 /BaseFont /CidFont /CIDSystemInfo << /Registry (Adobe) /Ordering ({ordering}) /Supplement 0 >> >>"));
}
