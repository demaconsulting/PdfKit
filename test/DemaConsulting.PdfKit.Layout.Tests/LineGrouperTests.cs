using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the LineGrouper unit: <see cref="LineGrouper"/>, <see cref="PdfLayoutLine"/>, and
///     <see cref="PdfLineOptions"/>.
/// </summary>
/// <remarks>
///     Lines are tested on words grouped by the WordGrouper unit from letters of synthetic pages built with the
///     PdfKitCore content builder and projected by the LayoutGeometry unit, all documented dependencies; ordering,
///     text joining, and option checks are also tested with words built from glyphs stated directly.
/// </remarks>
public class LineGrouperTests
{
    /// <summary>
    ///     Proves that the lines of a paragraph become one line each, ordered top to bottom, with their words' text
    ///     joined by single spaces.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_ParagraphLines_OneLinePerBaseline()
    {
        // Arrange / Act: three lines of 10-point text with 12 points of leading
        var lines = LayoutTestDocuments.Lines(content => content.TextLines(
            PdfStandardFont.TimesRoman, 10, 72, 700, 12, "The first line of text", "the second line", "and the last"));

        // Assert: three lines in order
        Assert.Equal(["The first line of text", "the second line", "and the last"], lines.Select(line => line.Text));
        Assert.True(lines[0].DisplayBounds.Bottom <= lines[1].DisplayBounds.Y + 1);
    }

    /// <summary>
    ///     Proves that tightly leaded lines (leading smaller than the font size) are still separate lines.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_TightLeading_SeparateLines()
    {
        // Arrange / Act: two lines of 10-point text with 8 points of leading
        var lines = LayoutTestDocuments.Lines(content => content.TextLines(
            PdfStandardFont.Helvetica, 10, 72, 700, 8, "upper line", "lower line"));

        // Assert: two lines
        Assert.Equal(["upper line", "lower line"], lines.Select(line => line.Text));
    }

    /// <summary>
    ///     Proves that text of two columns on the same baseline becomes two lines, split at the gutter.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_TwoColumnsSameBaseline_TwoLines()
    {
        // Arrange / Act: a left and a right column line on one baseline, 3 em apart
        var lines = LayoutTestDocuments.Lines(content => content
            .TextLines(PdfStandardFont.Helvetica, 10, 72, 700, 12, "left column text")
            .TextLines(PdfStandardFont.Helvetica, 10, 72 + PdfStandardFont.Helvetica.MeasureWidth("left column text", 10) + 30, 700, 12, "right column text"));

        // Assert: one line per column, left first
        Assert.Equal(["left column text", "right column text"], lines.Select(line => line.Text));
    }

    /// <summary>
    ///     Proves that a narrow gap between words (justified text) does not split a line.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_WideWordGap_StaysOneLine()
    {
        // Arrange / Act: words with 5 points (0.5 em) of extra word spacing at 10 points
        var lines = LayoutTestDocuments.Lines(content => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10).SetWordSpacing(5).MoveText(72, 700)
            .ShowText("widely spaced justified words")
            .EndText());

        // Assert: one line
        Assert.Equal("widely spaced justified words", Assert.Single(lines).Text);
    }

    /// <summary>
    ///     Proves that a smaller raised word (a superscript) and a smaller lowered word (a subscript) stay in their line.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_SuperscriptAndSubscript_SameLine()
    {
        // Arrange / Act: "E = mc" with a raised 6-point "2", and "H" with a lowered 6-point "2" and "O"
        var lines = LayoutTestDocuments.Lines(content => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10).MoveText(72, 700)
            .ShowText("E = mc")
            .SetFont(PdfStandardFont.Helvetica, 6).SetTextRise(4).ShowText("2")
            .SetFont(PdfStandardFont.Helvetica, 10).SetTextRise(0).ShowText(" and H")
            .SetFont(PdfStandardFont.Helvetica, 6).SetTextRise(-2).ShowText("2")
            .SetFont(PdfStandardFont.Helvetica, 10).SetTextRise(0).ShowText("O")
            .EndText());

        // Assert: one line; the raised and lowered digits are words of their own, joined without a space
        var line = Assert.Single(lines);
        Assert.Contains(line.Words, word => word.Text == "2" && Math.Abs(word.FontSize - 6) < 1e-9);
        Assert.Equal("E = mc2 and H2O", line.Text);
    }

    /// <summary>
    ///     Proves that a drop capital spanning three lines joins one of them without pulling the lines together.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_DropCapital_LinesStayApart()
    {
        // Arrange / Act: a 36-point "T" on the third baseline beside three 10-point lines
        var lines = LayoutTestDocuments.Lines(content => content
            .TextLines(PdfStandardFont.Helvetica, 36, 72, 676, 12, "T")
            .TextLines(PdfStandardFont.Helvetica, 10, 100, 700, 12, "first body line", "second body line", "third body line"));

        // Assert: three lines, each holding the words of one body line only
        Assert.Equal(3, lines.Count);
        Assert.EndsWith("first body line", lines[0].Text, StringComparison.Ordinal);
        Assert.EndsWith("second body line", lines[1].Text, StringComparison.Ordinal);
        Assert.EndsWith("third body line", lines[2].Text, StringComparison.Ordinal);
        Assert.Single(lines, line => line.Words.Any(word => word.Text == "T"));
    }

    /// <summary>
    ///     Proves that words are ordered along the baseline whatever order the content draws them in.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_ContentOutOfOrder_WordsAlongBaseline()
    {
        // Arrange / Act: the second word is drawn before the first
        var lines = LayoutTestDocuments.Lines(content => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10)
            .SetTextMatrix(new PdfMatrix(1, 0, 0, 1, 92, 700)).ShowText("second")
            .SetTextMatrix(new PdfMatrix(1, 0, 0, 1, 72, 700)).ShowText("first")
            .EndText());

        // Assert: the words in reading order
        var line = Assert.Single(lines);
        Assert.Equal("first second", line.Text);
        Assert.Equal(["first", "second"], line.Words.Select(word => word.Text));
    }

    /// <summary>
    ///     Proves that rotated text forms lines of its own direction, read in its writing direction, separate from
    ///     upright text it crosses.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_RotatedText_SeparateLinesPerDirection()
    {
        // Arrange / Act: an upright line and a line running up the page across it
        var lines = LayoutTestDocuments.Lines(content => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10)
            .SetTextMatrix(new PdfMatrix(1, 0, 0, 1, 72, 400)).ShowText("upright words here")
            .SetTextMatrix(new PdfMatrix(0, 1, -1, 0, 120, 350)).ShowText("rotated words here")
            .EndText());

        // Assert: one line per direction
        Assert.Equal([("upright words here", 0.0), ("rotated words here", 270.0)], lines.Select(line => (line.Text, line.Rotation)));
    }

    /// <summary>
    ///     Proves that a line reports its letters, bounds, direction, and font statistics.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_LineProperties_LettersBoundsAndFont()
    {
        // Arrange / Act: one line with a bold word and two regular words
        var lines = LayoutTestDocuments.Lines(content => content
            .BeginText().MoveText(72, 700)
            .SetFont(PdfStandardFont.HelveticaBold, 10).ShowText("Note: ")
            .SetFont(PdfStandardFont.Helvetica, 10).ShowText("read this")
            .EndText());

        // Assert: all letters including spaces, bounds over the words, and the dominant font
        var line = Assert.Single(lines);
        Assert.Equal(15, line.Letters.Count);
        Assert.Equal(72, line.DisplayBounds.X, 6);
        Assert.Equal(line.Words[^1].DisplayBounds.Right, line.DisplayBounds.Right, 6);
        Assert.Equal(0, line.Rotation);
        Assert.Equal(("Helvetica", 10.0, 13), (line.Font.FontName, line.Font.FontSize, line.Font.LetterCount));
        Assert.Equal(5.0 / 13.0, line.Font.BoldRatio, 9);
        Assert.Equal("Note: read this", line.ToString());
    }

    /// <summary>
    ///     Proves that words without text add no extra spaces to the line text.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_EmptyWords_NoDoubledSpaces()
    {
        // Arrange: "a", a word whose text is replaced by an earlier span (empty), and "b"
        LayoutGlyph[] glyphs =
        [
            TestGlyphs.At("a", 0, 100, 0, actualText: "a", actualTextSpan: 0),
            TestGlyphs.At("x", 10, 100, 1, actualText: "a", actualTextSpan: 0),
            TestGlyphs.At("b", 20, 100, 2),
        ];
        var words = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);

        // Act: group the words into lines
        var lines = LineGrouper.Group(words, PdfLineOptions.Default, TestContext.Current.CancellationToken);

        // Assert: three words, single spaces
        var line = Assert.Single(lines);
        Assert.Equal(3, line.Words.Count);
        Assert.Equal("a b", line.Text);
    }

    /// <summary>
    ///     Proves that the result does not depend on the order of the input list: shuffled words give the same lines.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_ShuffledInput_SameLines()
    {
        // Arrange: words of four lines in two columns, and the same words shuffled
        var glyphs = TestGlyphs.Run("one two three", 0, 100, 0);
        glyphs.AddRange(TestGlyphs.Run("four five", 0, 112, 20));
        glyphs.AddRange(TestGlyphs.Run("six seven", 200, 100, 40));
        glyphs.AddRange(TestGlyphs.Run("eight", 200, 112, 60));
        var words = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);
        var random = new Random(42);
        var shuffled = words.OrderBy(_ => random.Next()).ToList();

        // Act: group both lists
        var first = LineGrouper.Group(words, PdfLineOptions.Default, TestContext.Current.CancellationToken);
        var second = LineGrouper.Group(shuffled, PdfLineOptions.Default, TestContext.Current.CancellationToken);

        // Assert: identical lines, top to bottom and left to right
        Assert.Equal(["one two three", "six seven", "four five", "eight"], first.Select(line => line.Text));
        Assert.Equal(first.Select(line => line.Text), second.Select(line => line.Text));
    }

    /// <summary>
    ///     Proves that unusable options and arguments are rejected with the name of the offending option or argument.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_InvalidOptions_Throws()
    {
        // Arrange: options each with one value out of range
        var defaults = PdfLineOptions.Default;
        (PdfLineOptions Options, string Name)[] invalid =
        [
            (defaults with { VerticalOverlap = 0 }, nameof(PdfLineOptions.VerticalOverlap)),
            (defaults with { VerticalOverlap = 1.5 }, nameof(PdfLineOptions.VerticalOverlap)),
            (defaults with { MaxWordGap = double.NaN }, nameof(PdfLineOptions.MaxWordGap)),
        ];

        // Act / Assert: each is rejected with the option's name
        foreach (var (options, name) in invalid)
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => LineGrouper.Group([], options, TestContext.Current.CancellationToken));
            Assert.Equal(name, error.ParamName);
        }

        // Act / Assert: null arguments
        Assert.Throws<ArgumentNullException>(() => LineGrouper.Group(null!, defaults, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => LineGrouper.Group([], null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => LineGrouper.Group([null!], defaults, TestContext.Current.CancellationToken));
        Assert.Empty(LineGrouper.Group([], defaults, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that a smaller raised word is classified as a superscript and a smaller lowered word as a subscript,
    ///     while the text of the line does not change.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_RaisedAndLoweredSmallWords_SuperscriptAndSubscript()
    {
        // Arrange / Act: "E = mc" with a raised 6-point "2", and "H" with a lowered 6-point "2" and "O"
        var lines = LayoutTestDocuments.Lines(content => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10).MoveText(72, 700)
            .ShowText("E = mc")
            .SetFont(PdfStandardFont.Helvetica, 6).SetTextRise(4).ShowText("2")
            .SetFont(PdfStandardFont.Helvetica, 10).SetTextRise(0).ShowText(" and H")
            .SetFont(PdfStandardFont.Helvetica, 6).SetTextRise(-2).ShowText("2")
            .SetFont(PdfStandardFont.Helvetica, 10).SetTextRise(0).ShowText("O")
            .EndText());

        // Assert: the raised digit is a superscript, the lowered digit a subscript, every other word is not shifted
        var words = Assert.Single(lines).Words;
        Assert.Equal(
            [PdfBaselineShift.Superscript, PdfBaselineShift.Subscript],
            words.Where(word => word.BaselineShift != PdfBaselineShift.None).Select(word => word.BaselineShift));
        Assert.Equal(["2", "2"], words.Where(word => word.BaselineShift != PdfBaselineShift.None).Select(word => word.Text));
        Assert.Equal("E = mc2 and H2O", lines[0].Text);
    }

    /// <summary>
    ///     Proves that a word of the same size as its line is never a script, however far it is raised, and that a
    ///     word that is only slightly smaller is not one either.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_SameSizeOrSlightlySmallerRaisedWord_NoShift()
    {
        // Arrange / Act: a 10-point word raised 4 points, and a 9-point word (0.9 of the size) raised 4 points
        var lines = LayoutTestDocuments.Lines(content => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10).MoveText(72, 700)
            .ShowText("base text ")
            .SetTextRise(4).ShowText("raised")
            .SetTextRise(0).ShowText(" more text ")
            .SetFont(PdfStandardFont.Helvetica, 9).SetTextRise(4).ShowText("nearly")
            .EndText());

        // Assert: the words are in one line and none is a script
        var line = Assert.Single(lines);
        Assert.Contains(line.Words, word => word.Text == "raised");
        Assert.All(line.Words, word => Assert.Equal(PdfBaselineShift.None, word.BaselineShift));
    }

    /// <summary>
    ///     Proves that a line made only of small text is its own reference (a footnote line has no scripts) and that
    ///     a word that is smaller but not shifted far enough is not a script.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_SmallTextLineAndSmallShift_NoShift()
    {
        // Arrange / Act: a 7-point footnote line, and a line with a 6-point word raised only 1 point
        var footnote = LayoutTestDocuments.Lines(content => content.TextLines(PdfStandardFont.Helvetica, 7, 72, 700, 9, "1 A footnote line"));
        var nudged = LayoutTestDocuments.Lines(content => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10).MoveText(72, 700)
            .ShowText("body ")
            .SetFont(PdfStandardFont.Helvetica, 6).SetTextRise(1).ShowText("small")
            .EndText());

        // Assert: no script in either line
        Assert.All(Assert.Single(footnote).Words, word => Assert.Equal(PdfBaselineShift.None, word.BaselineShift));
        Assert.All(Assert.Single(nudged).Words, word => Assert.Equal(PdfBaselineShift.None, word.BaselineShift));
    }

    /// <summary>
    ///     Proves that the script thresholds and the switch are options: a stricter size ratio or shift ratio removes
    ///     the classification, and turning the detection off reports no shift for any word.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_ScriptOptions_ChangeClassification()
    {
        // Arrange: a 6-point digit raised 4 points on a 10-point line, grouped into words once
        var words = LayoutTestDocuments.Words(content => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10).MoveText(72, 700)
            .ShowText("mc")
            .SetFont(PdfStandardFont.Helvetica, 6).SetTextRise(4).ShowText("2")
            .EndText());
        var defaults = PdfLineOptions.Default;

        // Act: group the same words with the defaults, a size ratio below the digit's (0.6), a shift ratio above its (0.5), and the switch off
        var byDefault = LineGrouper.Group(words, defaults, TestContext.Current.CancellationToken);
        var shiftsDefault = byDefault[0].Words.Select(word => word.BaselineShift).ToList();
        var smallRatio = LineGrouper.Group(words, defaults with { ScriptMaxSizeRatio = 0.5 }, TestContext.Current.CancellationToken);
        var shiftsSmallRatio = smallRatio[0].Words.Select(word => word.BaselineShift).ToList();
        var largeShift = LineGrouper.Group(words, defaults with { ScriptMinShiftRatio = 0.5 }, TestContext.Current.CancellationToken);
        var shiftsLargeShift = largeShift[0].Words.Select(word => word.BaselineShift).ToList();
        var off = LineGrouper.Group(words, defaults with { DetectBaselineShift = false }, TestContext.Current.CancellationToken);
        var shiftsOff = off[0].Words.Select(word => word.BaselineShift).ToList();

        // Assert: the digit is a superscript only with the default thresholds
        Assert.Equal([PdfBaselineShift.None, PdfBaselineShift.Superscript], shiftsDefault);
        Assert.All(shiftsSmallRatio, shift => Assert.Equal(PdfBaselineShift.None, shift));
        Assert.All(shiftsLargeShift, shift => Assert.Equal(PdfBaselineShift.None, shift));
        Assert.All(shiftsOff, shift => Assert.Equal(PdfBaselineShift.None, shift));

        // Assert: the thresholds are documented defaults and are validated
        Assert.Equal((true, 0.85, 0.15), (defaults.DetectBaselineShift, defaults.ScriptMaxSizeRatio, defaults.ScriptMinShiftRatio));
        (PdfLineOptions Options, string Name)[] invalid =
        [
            (defaults with { ScriptMaxSizeRatio = 0 }, nameof(PdfLineOptions.ScriptMaxSizeRatio)),
            (defaults with { ScriptMaxSizeRatio = 1 }, nameof(PdfLineOptions.ScriptMaxSizeRatio)),
            (defaults with { ScriptMinShiftRatio = double.NaN }, nameof(PdfLineOptions.ScriptMinShiftRatio)),
            (defaults with { ScriptMinShiftRatio = 1 }, nameof(PdfLineOptions.ScriptMinShiftRatio)),
        ];
        foreach (var (options, name) in invalid)
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => LineGrouper.Group([], options, TestContext.Current.CancellationToken));
            Assert.Equal(name, error.ParamName);
        }
    }

    /// <summary>
    ///     Proves that scripts are found in text that runs up the page, where the baseline offset is across the
    ///     rotated direction.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_RotatedLine_ScriptClassified()
    {
        // Arrange / Act: the line of the first script test, drawn rotated a quarter turn counterclockwise
        var lines = LayoutTestDocuments.Lines(content => content
            .Transform(PdfMatrix.Translation(300, 300)).Rotate(90)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10).MoveText(0, 0)
            .ShowText("E = mc")
            .SetFont(PdfStandardFont.Helvetica, 6).SetTextRise(4).ShowText("2")
            .SetFont(PdfStandardFont.Helvetica, 10).SetTextRise(0).ShowText(" and H")
            .SetFont(PdfStandardFont.Helvetica, 6).SetTextRise(-2).ShowText("2")
            .EndText());

        // Assert: the rotated line has a superscript and a subscript
        var line = Assert.Single(lines);
        Assert.Equal(270, line.Rotation);
        Assert.Equal(
            [PdfBaselineShift.Superscript, PdfBaselineShift.Subscript],
            line.Words.Where(word => word.BaselineShift != PdfBaselineShift.None).Select(word => word.BaselineShift));
    }

    /// <summary>
    ///     Proves that a cancelled token stops the grouping: a token that is already cancelled throws before any
    ///     work, a token cancelled while the words are read throws instead of completing, and a token that is not
    ///     cancelled gives the same lines as no token.
    /// </summary>
    [Fact]
    public void LineGrouper_Group_CancelledToken_ThrowsOperationCanceled()
    {
        // Arrange: the words of two lines, a cancelled token, and a list that cancels a source at its third word
        var words = LayoutTestDocuments.Words(content => content.TextLines(PdfStandardFont.Helvetica, 10, 72, 700, 12, "First line of text", "second line here"));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using var source = new CancellationTokenSource();
        var cancelOnRead = new CancelOnReadList<PdfLayoutWord>(words, source, 3);

        // Act / Assert: the cancelled token throws, and so does the token cancelled while the words were read
        Assert.ThrowsAny<OperationCanceledException>(() => LineGrouper.Group(words, PdfLineOptions.Default, cancelled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => LineGrouper.Group(cancelOnRead, PdfLineOptions.Default, source.Token));
        Assert.True(cancelOnRead.Reads >= 3);

        // Assert: a token that is not cancelled completes with the lines
        Assert.Equal(
            ["First line of text", "second line here"],
            LineGrouper.Group(words, PdfLineOptions.Default, TestContext.Current.CancellationToken).Select(line => line.Text));
    }
}
