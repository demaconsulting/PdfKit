using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the BlockSegmenter unit: <see cref="BlockSegmenter"/>, <see cref="PdfLayoutBlock"/>,
///     <see cref="PdfLayoutItem"/>, <see cref="LayoutContentKey"/>, <see cref="PdfLayoutColumn"/>,
///     <see cref="PdfBlockOptions"/>, and <see cref="PdfBlockTextOptions"/>.
/// </summary>
/// <remarks>
///     Blocks are tested on lines grouped by the LineGrouper and WordGrouper units from letters of synthetic pages
///     built with the PdfKitCore content builder and projected by the LayoutGeometry unit, all documented
///     dependencies; text joining, hostile input, and option checks also use glyphs stated directly.
/// </remarks>
public class BlockSegmenterTests
{
    /// <summary>
    ///     The font size of the body text of the test pages.
    /// </summary>
    private const double Size = 10.0;

    /// <summary>
    ///     The distance between baselines of the body text of the test pages.
    /// </summary>
    private const double Leading = 12.0;

    /// <summary>
    ///     Proves that the lines of one paragraph form one block with its lines in order.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_ParagraphLines_OneBlock()
    {
        // Arrange / Act: one paragraph of several wrapped lines
        var lines = LayoutTestDocuments.Wrap(PdfStandardFont.Helvetica, Size, 300, LayoutTestDocuments.Filler(1, 60));
        var blocks = LayoutTestDocuments.Blocks(content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, lines));

        // Assert: one block holding every line in order
        var block = Assert.Single(blocks);
        Assert.Equal(lines, block.Lines.Select(line => line.Text));
        Assert.Equal(string.Join('\n', lines), block.Text);
        Assert.Equal(PdfLayoutItemKind.Block, block.Kind);
    }

    /// <summary>
    ///     Proves that extra space between two paragraphs separates them into two blocks.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_ParagraphGap_SeparateBlocks()
    {
        // Arrange / Act: two paragraphs with half a line of extra space between them
        var first = LayoutTestDocuments.Wrap(PdfStandardFont.Helvetica, Size, 300, "Alpha " + LayoutTestDocuments.Filler(2, 40));
        var blocks = LayoutTestDocuments.Blocks(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, first)
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700 - (first.Length * Leading) - 6, 300, Leading, "Bravo " + LayoutTestDocuments.Filler(3, 40)));

        // Assert: two blocks, top first
        Assert.Equal(2, blocks.Count);
        Assert.StartsWith("Alpha", blocks[0].Text, StringComparison.Ordinal);
        Assert.StartsWith("Bravo", blocks[1].Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a two-line paragraph followed by a paragraph gap is split even though its chain has one
    ///     distance only, using the page's ordinary line distance.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_ShortParagraphsWithGap_SeparateBlocks()
    {
        // Arrange / Act: a three-line paragraph, then two one-line paragraphs each after a gap of 8 points
        var blocks = LayoutTestDocuments.Blocks(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Alpha one two three four five", "six seven eight nine ten", "eleven twelve")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700 - (2 * Leading) - 20, Leading, "Bravo one two three four five")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700 - (2 * Leading) - 40, Leading, "Charlie one two three four five"));

        // Assert: three blocks
        Assert.Equal(["Alpha", "Bravo", "Charlie"], blocks.Select(block => block.Text.Split(' ')[0]));
    }

    /// <summary>
    ///     Proves that an indented first line after a short last line starts a new block even without extra space.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_IndentedParagraphStart_SeparateBlocks()
    {
        // Arrange / Act: two paragraphs set solid, the second's first line indented by 2 em
        var blocks = LayoutTestDocuments.Blocks(content => content
            .TextLines(
                PdfStandardFont.Helvetica,
                Size,
                72,
                700,
                Leading,
                "Alpha paragraph runs over a full line of text",
                "and continues on a second full line of text",
                "then ends short.")
            .TextLines(PdfStandardFont.Helvetica, Size, 92, 700 - (3 * Leading), Leading, "Bravo paragraph starts indented here")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700 - (4 * Leading), Leading, "and continues on a second full line of text"));

        // Assert: two blocks, split before the indented line
        Assert.Equal(2, blocks.Count);
        Assert.Equal(3, blocks[0].Lines.Count);
        Assert.StartsWith("Bravo", blocks[1].Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a heading in a larger font forms its own block, with its own font statistics.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_HeadingLargerFont_SeparateBlock()
    {
        // Arrange / Act: a 16-point bold heading directly above a 10-point paragraph
        var blocks = LayoutTestDocuments.Blocks(content => content
            .TextLines(PdfStandardFont.HelveticaBold, 16, 72, 720, 18, "Introduction")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 704, 300, Leading, LayoutTestDocuments.Filler(4, 40)));

        // Assert: the heading is a block of its own with the heading font
        Assert.Equal(2, blocks.Count);
        Assert.Equal("Introduction", blocks[0].Text);
        Assert.Equal(16.0, blocks[0].Font.FontSize, 1);
        Assert.True(blocks[0].Font.IsBold);
        Assert.Equal(Size, blocks[1].Font.FontSize, 1);
        Assert.False(blocks[1].Font.IsBold);
    }

    /// <summary>
    ///     Proves that tightly leaded lines (leading below the font size) still form one block.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_TightLeading_OneBlock()
    {
        // Arrange / Act: four lines of 10-point text with 9 points of leading
        var lines = LayoutTestDocuments.Wrap(PdfStandardFont.Helvetica, Size, 300, LayoutTestDocuments.Filler(5, 50));
        var blocks = LayoutTestDocuments.Blocks(content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, 9, lines));

        // Assert: one block
        Assert.Equal(lines.Length, Assert.Single(blocks).Lines.Count);
    }

    /// <summary>
    ///     Proves that two columns sharing baselines become one block per column, never a block across the gutter.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_TwoColumns_BlockPerColumn()
    {
        // Arrange / Act: two columns of wrapped text on the same baselines
        var blocks = LayoutTestDocuments.Blocks(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "Alpha " + LayoutTestDocuments.Filler(6, 60))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, "Bravo " + LayoutTestDocuments.Filler(7, 60)));

        // Assert: one block per column
        Assert.Equal(2, blocks.Count);
        Assert.Contains(blocks, block => block.Text.StartsWith("Alpha", StringComparison.Ordinal) && block.DisplayBounds.Right < 300);
        Assert.Contains(blocks, block => block.Text.StartsWith("Bravo", StringComparison.Ordinal) && block.DisplayBounds.X > 310);
    }

    /// <summary>
    ///     Proves that a full-width line set directly above two columns, in the same font, is not joined with either
    ///     column.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_FullWidthAboveColumns_SeparateBlocks()
    {
        // Arrange / Act: a full-width line, then two columns starting on the next baseline
        var blocks = LayoutTestDocuments.Blocks(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 712, Leading, "Title " + LayoutTestDocuments.Filler(8, 12))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "Alpha " + LayoutTestDocuments.Filler(9, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, "Bravo " + LayoutTestDocuments.Filler(10, 40)));

        // Assert: three blocks
        Assert.Equal(["Title", "Alpha", "Bravo"], blocks.Select(block => block.Text.Split(' ')[0]));
    }

    /// <summary>
    ///     Proves that a full-width line set directly below two columns is not joined with either column, even when
    ///     one column ends a line higher than the other.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_FullWidthBelowColumns_SeparateBlocks()
    {
        // Arrange / Act: a four-line and a three-line column, then a full-width line
        var blocks = LayoutTestDocuments.Blocks(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Alpha one two three", "four five six", "seven eight nine", "ten eleven twelve")
            .TextLines(PdfStandardFont.Helvetica, Size, 320, 700, Leading, "Bravo one two three", "four five six", "seven eight nine")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700 - (4 * Leading), Leading, "Middle " + LayoutTestDocuments.Filler(11, 12)));

        // Assert: the full-width line is a block of its own
        Assert.Equal(3, blocks.Count);
        Assert.Single(blocks, block => block.Text.StartsWith("Middle", StringComparison.Ordinal) && block.Lines.Count == 1);
        Assert.Single(blocks, block => block.Text.StartsWith("Alpha", StringComparison.Ordinal) && block.Lines.Count == 4);
    }

    /// <summary>
    ///     Proves that a block reports its letters, bounds, font statistics, line spacing, and direction.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_BlockProperties_FontSpacingAndLetters()
    {
        // Arrange / Act: a three-line paragraph in Times-Roman with 14 points of leading
        var blocks = LayoutTestDocuments.Blocks(content => content.TextLines(
            PdfStandardFont.TimesRoman, 11, 72, 700, 14, "first line of text", "second line of text", "third line"));

        // Assert: the block's properties
        var block = Assert.Single(blocks);
        Assert.Equal(14.0, block.LineSpacing!.Value, 3);
        Assert.Equal(0.0, block.Rotation);
        Assert.Equal("Times-Roman", block.Font.FontName);
        Assert.Equal(11.0, block.Font.FontSize, 1);
        Assert.Equal(block.Lines.Sum(line => line.Letters.Count), block.Letters.Count);
        Assert.Equal(72.0, block.DisplayBounds.X, 1);
        Assert.Equal(-1, block.ReadingIndex);
        Assert.Null(block.StructureType);
        Assert.Null(block.HeadingLevel);
        Assert.Null(block.StructureElement);
        Assert.Null(block.Column);
        Assert.Null(new PdfLayoutBlock([block.Lines[0]]).LineSpacing);
    }

    /// <summary>
    ///     Proves that text of different directions never shares a block.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_RotatedText_SeparateBlocksPerDirection()
    {
        // Arrange / Act: an upright paragraph and two lines running up the page beside it
        var blocks = LayoutTestDocuments.Blocks(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 300, Leading, LayoutTestDocuments.Filler(12, 30))
            .BeginText().SetFont(PdfStandardFont.Helvetica, Size)
            .SetTextMatrix(new PdfMatrix(0, 1, -1, 0, 500, 500)).ShowText("rotated first line")
            .SetTextMatrix(new PdfMatrix(0, 1, -1, 0, 512, 500)).ShowText("rotated second line")
            .EndText());

        // Assert: one upright block and one rotated block of two lines
        Assert.Equal(2, blocks.Count);
        var rotated = Assert.Single(blocks, block => Math.Abs(block.Rotation - 270) < 1e-9);
        Assert.Equal(2, rotated.Lines.Count);
        Assert.Single(blocks, block => Math.Abs(block.Rotation) < 1e-9);
    }

    /// <summary>
    ///     Proves that the same lines in any input order give the same blocks.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_ShuffledInput_SameBlocks()
    {
        // Arrange: the lines of a two-column page with a title, and the same lines shuffled
        var lines = LayoutTestDocuments.Lines(content => content
            .TextLines(PdfStandardFont.HelveticaBold, 14, 72, 730, 16, "Title of the page")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "Alpha " + LayoutTestDocuments.Filler(13, 50))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, "Bravo " + LayoutTestDocuments.Filler(14, 50)));
        var shuffled = lines.OrderBy(line => line.Text.GetHashCode(StringComparison.Ordinal) ^ 0x5A5A).ToList();

        // Act: segment both
        var first = BlockSegmenter.Segment(lines, PdfBlockOptions.Default, TestContext.Current.CancellationToken);
        var second = BlockSegmenter.Segment(shuffled, PdfBlockOptions.Default, TestContext.Current.CancellationToken);

        // Assert: the same blocks in the same order
        Assert.Equal(first.Select(block => block.Text), second.Select(block => block.Text));
    }

    /// <summary>
    ///     Proves that a table grid completes, accounts for every line once, and gives the same result twice.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_TableGrid_DeterministicAndComplete()
    {
        // Arrange: a ten-row, four-column grid of short cells
        static void Draw(PdfContentBuilder content)
        {
            for (var row = 0; row < 10; row++)
            {
                for (var column = 0; column < 4; column++)
                {
                    content.TextLines(PdfStandardFont.Helvetica, Size, 72 + (column * 120.0), 700 - (row * 14.0), Leading, $"cell {row}.{column}");
                }
            }
        }

        var lines = LayoutTestDocuments.Lines(Draw);

        // Act: segment twice
        var first = BlockSegmenter.Segment(lines, PdfBlockOptions.Default, TestContext.Current.CancellationToken);
        var second = BlockSegmenter.Segment(lines, PdfBlockOptions.Default, TestContext.Current.CancellationToken);

        // Assert: every line in exactly one block, and the same blocks both times
        Assert.Equal(lines.Count, first.Sum(block => block.Lines.Count));
        Assert.Equal(lines.Count, first.SelectMany(block => block.Lines).Distinct().Count());
        Assert.Equal(first.Select(block => block.Text), second.Select(block => block.Text));
        Assert.All(first, block => Assert.DoesNotContain(block.Lines, line => line.Text.Contains(".0", StringComparison.Ordinal) && line.Text.Contains(".1", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves that hostile lines (all at one point, extreme sizes) complete and every line lands in one block.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_HostileLines_CompleteAndBounded()
    {
        // Arrange: 2000 one-letter glyphs at one point, plus huge and tiny glyphs
        var glyphs = new List<LayoutGlyph>();
        for (var index = 0; index < 2000; index++)
        {
            glyphs.Add(TestGlyphs.At("x", 100, 100, index));
        }

        glyphs.Add(TestGlyphs.At("H", 0, 50_000, 2000, size: 90_000));
        glyphs.Add(TestGlyphs.At("t", 5, 5, 2001, size: 0.01));
        glyphs.Add(TestGlyphs.At("n", double.NaN, double.PositiveInfinity, 2002));
        var lines = LineGrouper.Group(WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken), PdfLineOptions.Default, TestContext.Current.CancellationToken);

        // Act: segment the lines
        var blocks = BlockSegmenter.Segment(lines, PdfBlockOptions.Default, TestContext.Current.CancellationToken);

        // Assert: every line is in exactly one block
        Assert.Equal(lines.Count, blocks.Sum(block => block.Lines.Count));
        Assert.Equal(glyphs.Count, blocks.Sum(block => block.Glyphs.Count));
    }

    /// <summary>
    ///     Proves that invalid options and arguments are rejected, naming the option.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_InvalidOptions_Throws()
    {
        // Arrange: no lines
        IReadOnlyList<PdfLayoutLine> none = [];

        // Act / Assert: each invalid value names its option; null arguments throw; no lines give no blocks
        Assert.Equal("MaxLineGap", Assert.Throws<ArgumentOutOfRangeException>(() => BlockSegmenter.Segment(none, new PdfBlockOptions { MaxLineGap = 0 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("MinHorizontalOverlap", Assert.Throws<ArgumentOutOfRangeException>(() => BlockSegmenter.Segment(none, new PdfBlockOptions { MinHorizontalOverlap = 1.5 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("FontSizeTolerance", Assert.Throws<ArgumentOutOfRangeException>(() => BlockSegmenter.Segment(none, new PdfBlockOptions { FontSizeTolerance = 1.0 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("ParagraphSpacing", Assert.Throws<ArgumentOutOfRangeException>(() => BlockSegmenter.Segment(none, new PdfBlockOptions { ParagraphSpacing = double.NaN }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("IndentRatio", Assert.Throws<ArgumentOutOfRangeException>(() => BlockSegmenter.Segment(none, new PdfBlockOptions { IndentRatio = -1 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("MinColumnGap", Assert.Throws<ArgumentOutOfRangeException>(() => BlockSegmenter.DetectColumns([], new PdfBlockOptions { MinColumnGap = 0 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("MaxColumnBlocks", Assert.Throws<ArgumentOutOfRangeException>(() => BlockSegmenter.DetectColumns([], new PdfBlockOptions { MaxColumnBlocks = 0 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Throws<ArgumentNullException>(() => BlockSegmenter.Segment(null!, PdfBlockOptions.Default, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => BlockSegmenter.Segment(none, null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => BlockSegmenter.Segment([null!], PdfBlockOptions.Default, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => BlockSegmenter.DetectColumns([null!], PdfBlockOptions.Default, TestContext.Current.CancellationToken));
        Assert.Empty(BlockSegmenter.Segment(none, PdfBlockOptions.Default, TestContext.Current.CancellationToken));
        Assert.Empty(BlockSegmenter.DetectColumns([], PdfBlockOptions.Default, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that a cancelled token stops the segmentation and the column detection: a token that is already
    ///     cancelled throws before any work, a token cancelled while the input is read throws instead of completing
    ///     (the segmentation polls every 256 lines, so the page has more), and a token that is not cancelled completes.
    /// </summary>
    [Fact]
    public void BlockSegmenter_Segment_CancelledToken_ThrowsOperationCanceled()
    {
        // Arrange: 300 lines of text with their blocks, a cancelled token, and lists that cancel a source while read
        var lines = LayoutTestDocuments.Lines(content => content.TextLines(PdfStandardFont.Helvetica, 8, 72, 780, 9, [.. Enumerable.Range(0, 300).Select(index => $"Line {index}")]));
        var blocks = BlockSegmenter.Segment(lines, PdfBlockOptions.Default, TestContext.Current.CancellationToken);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using var linesSource = new CancellationTokenSource();
        var cancelLinesOnRead = new CancelOnReadList<PdfLayoutLine>(lines, linesSource, 10);
        using var blocksSource = new CancellationTokenSource();
        var cancelBlocksOnRead = new CancelOnReadList<PdfLayoutBlock>(blocks, blocksSource, 1);

        // Act / Assert: the cancelled token throws for both methods
        Assert.Equal(300, lines.Count);
        Assert.ThrowsAny<OperationCanceledException>(() => BlockSegmenter.Segment(lines, PdfBlockOptions.Default, cancelled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => BlockSegmenter.DetectColumns(blocks, PdfBlockOptions.Default, cancelled.Token));

        // Act / Assert: the tokens cancelled while the lines and the blocks are read throw instead of completing
        Assert.ThrowsAny<OperationCanceledException>(() => BlockSegmenter.Segment(cancelLinesOnRead, PdfBlockOptions.Default, linesSource.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => BlockSegmenter.DetectColumns(cancelBlocksOnRead, PdfBlockOptions.Default, blocksSource.Token));

        // Assert: tokens that are not cancelled complete
        Assert.NotEmpty(blocks);
        Assert.NotNull(BlockSegmenter.DetectColumns(blocks, PdfBlockOptions.Default, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that the blocks of a two-column page with a title get columns 0 and 1 and the title none.
    /// </summary>
    [Fact]
    public void BlockSegmenter_DetectColumns_TwoColumnsWithTitle_TwoColumns()
    {
        // Arrange: a title over two columns of two paragraphs each
        var blocks = LayoutTestDocuments.Blocks(TwoColumnsWithTitle);

        // Act: detect the columns
        var columns = BlockSegmenter.DetectColumns(blocks, PdfBlockOptions.Default, TestContext.Current.CancellationToken);

        // Assert: two columns, the title in none, the paragraphs in theirs
        Assert.Equal(2, columns.Count);
        Assert.Equal([0, 1], columns.Select(column => column.Index));
        Assert.True(columns[0].DisplayBounds.Right < columns[1].DisplayBounds.X);
        Assert.Null(Assert.Single(blocks, block => block.Text.StartsWith("Title", StringComparison.Ordinal)).Column);
        Assert.All(blocks.Where(block => block.Text.StartsWith('A')), block => Assert.Equal(0, block.Column));
        Assert.All(blocks.Where(block => block.Text.StartsWith('B')), block => Assert.Equal(1, block.Column));
    }

    /// <summary>
    ///     Proves that a three-column page gives three columns, left to right.
    /// </summary>
    [Fact]
    public void BlockSegmenter_DetectColumns_ThreeColumns_ThreeColumns()
    {
        // Arrange: three columns of wrapped text
        var blocks = LayoutTestDocuments.Blocks(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 140, Leading, "Alpha " + LayoutTestDocuments.Filler(20, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 236, 700, 140, Leading, "Bravo " + LayoutTestDocuments.Filler(21, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 400, 700, 140, Leading, "Charlie " + LayoutTestDocuments.Filler(22, 40)));

        // Act: detect the columns
        var columns = BlockSegmenter.DetectColumns(blocks, PdfBlockOptions.Default, TestContext.Current.CancellationToken);

        // Assert: three columns, each block in its own
        Assert.Equal(3, columns.Count);
        Assert.Equal(0, Assert.Single(blocks, block => block.Text.StartsWith("Alpha", StringComparison.Ordinal)).Column);
        Assert.Equal(1, Assert.Single(blocks, block => block.Text.StartsWith("Bravo", StringComparison.Ordinal)).Column);
        Assert.Equal(2, Assert.Single(blocks, block => block.Text.StartsWith("Charlie", StringComparison.Ordinal)).Column);
    }

    /// <summary>
    ///     Proves that a single-column page with a heading gives one column holding every block.
    /// </summary>
    [Fact]
    public void BlockSegmenter_DetectColumns_SingleColumn_OneColumn()
    {
        // Arrange: a heading and two paragraphs
        var blocks = LayoutTestDocuments.Blocks(content => content
            .TextLines(PdfStandardFont.HelveticaBold, 16, 72, 730, 18, "Heading")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, LayoutTestDocuments.Filler(23, 60))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 640, 400, Leading, LayoutTestDocuments.Filler(24, 60)));

        // Act: detect the columns
        var columns = BlockSegmenter.DetectColumns(blocks, PdfBlockOptions.Default, TestContext.Current.CancellationToken);

        // Assert: one column with every block
        Assert.Single(columns);
        Assert.All(blocks, block => Assert.Equal(0, block.Column));
    }

    /// <summary>
    ///     Proves that a page with more blocks than the column limit gets no columns.
    /// </summary>
    [Fact]
    public void BlockSegmenter_DetectColumns_TooManyBlocks_NoColumns()
    {
        // Arrange: the blocks of a two-column page with a title
        var blocks = LayoutTestDocuments.Blocks(TwoColumnsWithTitle);

        // Act: detect columns with a limit below the block count
        var columns = BlockSegmenter.DetectColumns(blocks, new PdfBlockOptions { MaxColumnBlocks = 2 }, TestContext.Current.CancellationToken);

        // Assert: no columns and no block assigned
        Assert.Empty(columns);
        Assert.All(blocks, block => Assert.Null(block.Column));
    }

    /// <summary>
    ///     Proves that block text keeps line breaks by default and joins lines with spaces on request.
    /// </summary>
    [Fact]
    public void PdfLayoutBlock_GetText_LineBreaksOrJoined_AsRequested()
    {
        // Arrange: a three-line block
        var block = Assert.Single(LayoutTestDocuments.Blocks(content => content.TextLines(
            PdfStandardFont.Helvetica, Size, 72, 700, Leading, "the first line", "the second line", "the end")));

        // Act: get the text both ways
        var withBreaks = block.GetText(null);
        var joined = block.GetText(new PdfBlockTextOptions { LineBreaks = false });

        // Assert: line feeds or single spaces
        Assert.Equal("the first line\nthe second line\nthe end", withBreaks);
        Assert.Equal(withBreaks, block.Text);
        Assert.Equal(withBreaks, block.ToString());
        Assert.Equal("the first line the second line the end", joined);
    }

    /// <summary>
    ///     Proves that a hyphenated word broken across lines is joined without a space, its hyphen kept by default
    ///     and removed with de-hyphenation before a lowercase continuation only.
    /// </summary>
    [Fact]
    public void PdfLayoutBlock_GetText_HyphenatedLines_JoinedAndDehyphenated()
    {
        // Arrange: lines ending in hyphens before a lowercase and an uppercase continuation, and a dash after a space
        var block = Assert.Single(LayoutTestDocuments.Blocks(content => content.TextLines(
            PdfStandardFont.Helvetica, Size, 72, 700, Leading, "a long under-", "standing word and a well-", "Known name -", "next")));

        // Act: join without and with de-hyphenation
        var kept = block.GetText(new PdfBlockTextOptions { LineBreaks = false });
        var dehyphenated = block.GetText(new PdfBlockTextOptions { LineBreaks = false, Dehyphenate = true });
        var withBreaks = block.GetText(new PdfBlockTextOptions { Dehyphenate = true });

        // Assert: the hyphen is kept without a space, removed only before a lowercase letter, and a dash after a
        // space is joined with a space; with line breaks the lines stay as drawn
        Assert.Equal("a long under-standing word and a well-Known name - next", kept);
        Assert.Equal("a long understanding word and a well-Known name - next", dehyphenated);
        Assert.Equal("a long under-\nstanding word and a well-\nKnown name -\nnext", withBreaks);
    }

    /// <summary>
    ///     Proves that a soft hyphen at a line end is removed when lines are joined, without a space.
    /// </summary>
    [Fact]
    public void PdfLayoutBlock_GetText_SoftHyphen_RemovedWhenJoined()
    {
        // Arrange: a block of two lines, the first ending in a soft hyphen
        var glyphs = TestGlyphs.Run("hyphen\u00AD", 0, 10, 0);
        glyphs.AddRange(TestGlyphs.Run("ation done", 0, 22, 100));
        var block = Assert.Single(LayoutTestDocuments.BlocksOf(glyphs));

        // Act: join the lines
        var joined = block.GetText(new PdfBlockTextOptions { LineBreaks = false });

        // Assert: the word is joined without the soft hyphen
        Assert.Equal("hyphenation done", joined);
        Assert.Equal("hyphen\u00AD\nation done", block.Text);
    }

    /// <summary>
    ///     Proves that content keys order an image before the text whose first letter follows it, images among
    ///     themselves by rank, and text by its first letter.
    /// </summary>
    [Fact]
    public void LayoutContentKey_CompareTo_ImageBeforeTextAtSameSlot()
    {
        // Arrange: keys of text at letter 5, two images before letter 5, and text at letter 6
        var text5 = LayoutContentKey.ForText(5);
        var image0 = LayoutContentKey.ForImage(5, 0);
        var image1 = LayoutContentKey.ForImage(5, 1);
        var text6 = LayoutContentKey.ForText(6);

        // Act: sort them
        var sorted = new[] { text6, text5, image1, image0 }.Order().ToList();

        // Assert: images first by rank, then text by letter
        Assert.Equal([image0, image1, text5, text6], sorted);
        Assert.True(image0 < text5 && text5 > image1 && image1 <= text5 && text6 >= text5);
    }

    /// <summary>
    ///     Proves that numbering sets each item's reading index by position and content index by content key.
    /// </summary>
    [Fact]
    public void PdfLayoutItem_Number_ReadingAndContentIndexes()
    {
        // Arrange: three blocks whose content order is the reverse of the given order
        var blocks = LayoutTestDocuments.BlocksOf([
            .. TestGlyphs.Run("third", 0, 10, 20),
            .. TestGlyphs.Run("second", 0, 100, 10),
            .. TestGlyphs.Run("first", 0, 200, 0)]);

        // Act: number them in top-to-bottom order
        PdfLayoutItem.Number(blocks);

        // Assert: reading indexes follow the list, content indexes the drawing order
        Assert.Equal([0, 1, 2], blocks.Select(block => block.ReadingIndex));
        Assert.Equal([2, 1, 0], blocks.Select(block => block.ContentIndex));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutItem.Number(null!));
    }

    /// <summary>
    ///     Draws a title over two columns of two paragraphs each.
    /// </summary>
    /// <param name="content">The content builder.</param>
    private static void TwoColumnsWithTitle(PdfContentBuilder content) =>
        content
            .TextLines(PdfStandardFont.HelveticaBold, 18, 72, 740, 20, "Title of a two column page about layout analysis")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "A1 " + LayoutTestDocuments.Filler(15, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 560, 220, Leading, "A2 " + LayoutTestDocuments.Filler(16, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, "B1 " + LayoutTestDocuments.Filler(17, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 560, 220, Leading, "B2 " + LayoutTestDocuments.Filler(18, 40));
}
