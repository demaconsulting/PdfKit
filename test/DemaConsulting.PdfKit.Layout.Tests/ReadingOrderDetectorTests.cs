using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the ReadingOrderDetector unit: <see cref="ReadingOrderDetector"/>, <see cref="IntervalRelations"/>,
///     <see cref="IntervalRelation"/>, and <see cref="PdfReadingOrderOptions"/>.
/// </summary>
/// <remarks>
///     Reading order is tested on blocks segmented by the BlockSegmenter unit and figures found by the FigureDetector
///     unit on synthetic pages built with the PdfKitCore content builder (text and real drawn images), all documented
///     dependencies, and on region figures stated directly for cycles, limits, and frames.
/// </remarks>
public class ReadingOrderDetectorTests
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
    ///     Proves that each of Allen's thirteen relations is recognized, exactly one per pair, and that swapping the
    ///     intervals gives the inverse relation.
    /// </summary>
    [Fact]
    public void IntervalRelations_Of_AllThirteenCases_ExactlyOne()
    {
        // Arrange: one pair of intervals per relation, with a tolerance of 1
        var cases = new (double A0, double A1, double B0, double B1, IntervalRelation Expected)[]
        {
            (0, 10, 20, 30, IntervalRelation.Precedes),
            (0, 10, 10.5, 30, IntervalRelation.Meets),
            (0, 10, 5, 30, IntervalRelation.Overlaps),
            (0, 10, 0.5, 30, IntervalRelation.Starts),
            (5, 10, 0, 30, IntervalRelation.During),
            (20, 30, 0, 30.5, IntervalRelation.Finishes),
            (0, 30, 0.5, 29.5, IntervalRelation.EqualTo),
            (0, 30, 20, 30, IntervalRelation.FinishedBy),
            (0, 30, 5, 10, IntervalRelation.Contains),
            (0, 30, 0, 10, IntervalRelation.StartedBy),
            (5, 30, 0, 10, IntervalRelation.OverlappedBy),
            (10.5, 30, 0, 10, IntervalRelation.MetBy),
            (20, 30, 0, 10, IntervalRelation.PrecededBy),
        };

        // Act / Assert: each case gives its relation, and the swapped case its inverse
        foreach (var (a0, a1, b0, b1, expected) in cases)
        {
            Assert.Equal(expected, IntervalRelations.Of(a0, a1, b0, b1, 1.0));
            Assert.Equal(IntervalRelations.Inverse(expected), IntervalRelations.Of(b0, b1, a0, a1, 1.0));
        }

        Assert.Equal(13, cases.Select(entry => entry.Expected).Distinct().Count());
    }

    /// <summary>
    ///     Proves that the relations stay inverse-consistent for many pairs, including short intervals, reversed
    ///     ends, NaN values, and a hostile tolerance.
    /// </summary>
    [Fact]
    public void IntervalRelations_Of_ManyPairs_InverseConsistent()
    {
        // Arrange: a deterministic generator of interval ends on a coarse grid, so ends often coincide
        var random = new Random(1234);
        double Next() => random.Next(0, 40) / 2.0;

        // Act / Assert: swapping the intervals always gives the inverse relation
        for (var index = 0; index < 5000; index++)
        {
            var (a0, a1, b0, b1, tolerance) = (Next(), Next(), Next(), Next(), random.Next(0, 4) / 2.0);
            Assert.Equal(IntervalRelations.Inverse(IntervalRelations.Of(a0, a1, b0, b1, tolerance)), IntervalRelations.Of(b0, b1, a0, a1, tolerance));
        }

        Assert.Equal(IntervalRelation.EqualTo, IntervalRelations.Of(double.NaN, double.NaN, 0, 0, double.NaN));
        Assert.Equal(IntervalRelation.Precedes, IntervalRelations.Of(10, 0, 20, 30, -5));
        Assert.True(IntervalRelations.IsBefore(IntervalRelation.Overlaps) && !IntervalRelations.IsBefore(IntervalRelation.During));
        Assert.True(IntervalRelations.IsApart(IntervalRelation.MetBy) && !IntervalRelations.IsApart(IntervalRelation.Overlaps));
    }

    /// <summary>
    ///     Proves that the paragraphs of a single column are read top to bottom whatever order the content draws them in.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_SingleColumn_TopToBottom()
    {
        // Arrange / Act: three paragraphs drawn bottom first
        var page = LayoutTestDocuments.Analyze(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 500, 400, Leading, "Charlie " + LayoutTestDocuments.Filler(30, 30))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 600, 400, Leading, "Bravo " + LayoutTestDocuments.Filler(31, 30))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, "Alpha " + LayoutTestDocuments.Filler(32, 30)));

        // Assert: top to bottom, numbered in reading and content order
        Assert.Equal(["Alpha", "Bravo", "Charlie"], page.Labels);
        Assert.Equal([0, 1, 2], page.Items.Select(item => item.ReadingIndex));
        Assert.Equal([2, 1, 0], page.Items.Select(item => item.ContentIndex));
        Assert.False(page.IsApproximate);
    }

    /// <summary>
    ///     Proves that a two-column page is read column by column even when the content draws the right column first.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_TwoColumns_ColumnByColumn()
    {
        // Arrange / Act: two columns of two paragraphs, the right column drawn first
        var page = LayoutTestDocuments.Analyze(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, "B1 " + LayoutTestDocuments.Filler(33, 30))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 580, 220, Leading, "B2 " + LayoutTestDocuments.Filler(34, 30))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "A1 " + LayoutTestDocuments.Filler(35, 30))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 580, 220, Leading, "A2 " + LayoutTestDocuments.Filler(36, 30)));

        // Assert: the left column, then the right column
        Assert.Equal(["A1", "A2", "B1", "B2"], page.Labels);
    }

    /// <summary>
    ///     Proves that a three-column page is read column by column, left to right.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_ThreeColumns_ColumnByColumn()
    {
        // Arrange / Act: three columns of two paragraphs, drawn row by row
        var page = LayoutTestDocuments.Analyze(content =>
        {
            for (var row = 0; row < 2; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    var label = $"{(char)('A' + column)}{row + 1} ";
                    content.Paragraph(PdfStandardFont.Helvetica, Size, 72 + (column * 164.0), 700 - (row * 120.0), 140, Leading, label + LayoutTestDocuments.Filler(40 + (row * 3) + column, 20));
                }
            }
        });

        // Assert: column by column
        Assert.Equal(["A1", "A2", "B1", "B2", "C1", "C2"], page.Labels);
    }

    /// <summary>
    ///     Proves that a page with a title, two columns, a full-width middle paragraph, and two more columns is read
    ///     band by band, each band column by column.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_TitleColumnsAndFullWidthMiddle_BandsInOrder()
    {
        // Arrange / Act: the page drawn in a scrambled content order
        var page = LayoutTestDocuments.Analyze(content => DrawBands(content, ["B2", "Middle", "A1", "Title", "B1", "A2"]));

        // Assert: title, upper band, middle, lower band
        Assert.Equal(["Title", "A1", "B1", "Middle", "A2", "B2"], page.Labels);
    }

    /// <summary>
    ///     Proves that the same layout drawn in different content orders gives the same reading order.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_SameLayoutDifferentContentOrder_SameOrder()
    {
        // Arrange / Act: the banded page drawn in two content orders
        var first = LayoutTestDocuments.Analyze(content => DrawBands(content, ["Title", "A1", "B1", "Middle", "A2", "B2"]));
        var second = LayoutTestDocuments.Analyze(content => DrawBands(content, ["A2", "B1", "Title", "B2", "A1", "Middle"]));

        // Assert: the same reading order
        Assert.Equal(first.Labels, second.Labels);
    }

    /// <summary>
    ///     Proves that items the geometry does not order (one inside the other) follow the content order.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_UnrelatedItems_ContentOrderBreaksTies()
    {
        // Arrange: two equal regions, the second drawn first
        var first = Region(100, 100, 200, 100, 5);
        var second = Region(100, 100, 200, 100, 2);

        // Act: order them
        var (items, isApproximate) = ReadingOrderDetector.Order([first, second], PdfReadingOrderOptions.Default, TestContext.Current.CancellationToken);

        // Assert: content order decides
        Assert.Equal([second, first], items);
        Assert.False(isApproximate);
    }

    /// <summary>
    ///     Proves that a cycle of relations still gives a complete, deterministic order.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_CycleOfFour_CompletesDeterministically()
    {
        // Arrange: four regions whose relations form the cycle A → B → C → D → A
        var a = Region(60, 0, 20, 10, 0);
        var b = Region(10, 20, 60, 10, 1);
        var c = Region(0, 40, 20, 10, 2);
        var d = Region(35, 20, 15, 10, 3);

        // Act: order them in two input orders
        var (first, _) = ReadingOrderDetector.Order([a, b, c, d], PdfReadingOrderOptions.Default, TestContext.Current.CancellationToken);
        var (second, _) = ReadingOrderDetector.Order([d, c, b, a], PdfReadingOrderOptions.Default, TestContext.Current.CancellationToken);

        // Assert: the cycle is broken at the topmost item and the order is complete and identical
        Assert.Equal([a, b, c, d], first);
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that a page with more items than the graph limit is ordered approximately by rows and flagged.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_ManyItems_ApproximateAndFlagged()
    {
        // Arrange: four regions in two rows, drawn in reverse
        var regions = new[]
        {
            Region(300, 200, 100, 50, 0),
            Region(100, 200, 100, 50, 1),
            Region(300, 100, 100, 50, 2),
            Region(100, 100, 100, 50, 3),
        };

        // Act: order them with a limit of two items
        var (items, isApproximate) = ReadingOrderDetector.Order(regions, new PdfReadingOrderOptions { MaxGraphItems = 2 }, TestContext.Current.CancellationToken);

        // Assert: rows top to bottom, each left to right, flagged
        Assert.True(isApproximate);
        Assert.Equal([regions[3], regions[2], regions[1], regions[0]], items);
        Assert.Equal([0, 1, 2, 3], items.Select(item => item.ReadingIndex));
    }

    /// <summary>
    ///     Proves that the reading frame follows the dominant text direction, so a page of text running down is read
    ///     line after line from right to left in display space.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_RotatedPage_ReadsInTextFrame()
    {
        // Arrange: two paragraphs of text running down the page, the second further along the line progression
        var frame = TextFrame.FromAngle(90);
        var blocks = LayoutTestDocuments.BlocksOf([
            .. TestGlyphs.Run("second paragraph", 0, 60, 0, frame: frame),
            .. TestGlyphs.Run("first paragraph", 0, 10, 100, frame: frame)]);

        // Act: order the blocks
        var (items, _) = ReadingOrderDetector.Order(blocks, PdfReadingOrderOptions.Default, TestContext.Current.CancellationToken);

        // Assert: the first paragraph (rightmost in display space) comes first
        Assert.Equal(TextFrame.FromAngle(90), ReadingOrderDetector.ReadingFrame(blocks));
        Assert.Equal(["first paragraph", "second paragraph"], items.Select(item => ((PdfLayoutBlock)item).Text));
    }

    /// <summary>
    ///     Proves that an image between two paragraphs of one column is read between them, although the content draws
    ///     it last.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_ImageBetweenParagraphs_FigureBetween()
    {
        // Arrange / Act: two paragraphs with an image between them, the image drawn last
        var page = LayoutTestDocuments.Analyze(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, "Alpha " + LayoutTestDocuments.Filler(50, 30))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 520, 400, Leading, "Bravo " + LayoutTestDocuments.Filler(51, 30))
            .Picture(72, 550, 200, 100));

        // Assert: paragraph, figure, paragraph
        Assert.Equal(["Alpha", "[figure]", "Bravo"], page.Labels);
        Assert.Equal(PdfLayoutItemKind.Figure, page.Items[1].Kind);
    }

    /// <summary>
    ///     Proves that an image at the top of the second column is read after the first column and before the text
    ///     below it in its column.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_ImageInSecondColumn_ReadWithItsColumn()
    {
        // Arrange / Act: a left column paragraph, and in the right column an image above a paragraph
        var page = LayoutTestDocuments.Analyze(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "Alpha " + LayoutTestDocuments.Filler(52, 60))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 580, 220, Leading, "Bravo " + LayoutTestDocuments.Filler(53, 30))
            .Picture(320, 600, 220, 110));

        // Assert: the left column, then the image, then the text below it
        Assert.Equal(["Alpha", "[figure]", "Bravo"], page.Labels);
    }

    /// <summary>
    ///     Proves that a full-width figure between two bands of columns separates the bands like a full-width
    ///     paragraph.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_FullWidthFigureBetweenColumnBands_SeparatesBands()
    {
        // Arrange / Act: two columns, a full-width image, two more columns
        var page = LayoutTestDocuments.Analyze(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 300, 220, Leading, "A2 " + LayoutTestDocuments.Filler(54, 30))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 300, 220, Leading, "B2 " + LayoutTestDocuments.Filler(55, 30))
            .Picture(72, 360, 468, 200)
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "A1 " + LayoutTestDocuments.Filler(56, 30))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, "B1 " + LayoutTestDocuments.Filler(57, 30)));

        // Assert: upper band, figure, lower band
        Assert.Equal(["A1", "B1", "[figure]", "A2", "B2"], page.Labels);
    }

    /// <summary>
    ///     Proves that a text label lying on a figure causes no cycle: it is read with the figure in content order,
    ///     and the paragraphs around the figure keep their places.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_LabelOnFigure_NoCycleContentOrder()
    {
        // Arrange / Act: a paragraph, an image with a label drawn on it, and a paragraph below
        var page = LayoutTestDocuments.Analyze(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, "Alpha " + LayoutTestDocuments.Filler(58, 30))
            .Picture(72, 450, 300, 180)
            .TextLines(PdfStandardFont.Helvetica, Size, 150, 540, Leading, "Label")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 420, 400, Leading, "Bravo " + LayoutTestDocuments.Filler(59, 30)));

        // Assert: the label follows the figure it lies on
        Assert.Equal(["Alpha", "[figure]", "Label", "Bravo"], page.Labels);
    }

    /// <summary>
    ///     Proves that decorative and background images take no place in the reading order and do not disturb it.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_DecorativeAndBackgroundImages_Ignored()
    {
        // Arrange / Act: a full-page background, small bullets, and two columns
        var page = LayoutTestDocuments.Analyze(content => content
            .Picture(0, 0, 612, 792)
            .Picture(60, 692, 6, 6)
            .Picture(308, 692, 6, 6)
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, "Bravo " + LayoutTestDocuments.Filler(60, 30))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "Alpha " + LayoutTestDocuments.Filler(61, 30)));

        // Assert: only the text, column by column
        Assert.Empty(page.Figures);
        Assert.Equal(["Alpha", "Bravo"], page.Labels);
    }

    /// <summary>
    ///     Proves that invalid options and arguments are rejected, naming the option.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_InvalidOptions_Throws()
    {
        // Arrange: no items
        IReadOnlyList<PdfLayoutItem> none = [];

        // Act / Assert: each invalid value names its option; null arguments throw; no items give an empty order
        Assert.Equal("Tolerance", Assert.Throws<ArgumentOutOfRangeException>(() => ReadingOrderDetector.Order(none, new PdfReadingOrderOptions { Tolerance = 0 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("MaxGraphItems", Assert.Throws<ArgumentOutOfRangeException>(() => ReadingOrderDetector.Order(none, new PdfReadingOrderOptions { MaxGraphItems = 0 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Throws<ArgumentNullException>(() => ReadingOrderDetector.Order(null!, PdfReadingOrderOptions.Default, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => ReadingOrderDetector.Order(none, null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => ReadingOrderDetector.Order([null!], PdfReadingOrderOptions.Default, TestContext.Current.CancellationToken));
        Assert.Empty(ReadingOrderDetector.Order(none, PdfReadingOrderOptions.Default, TestContext.Current.CancellationToken).Items);
    }

    /// <summary>
    ///     Creates a figure region with a display box and a content position, for tests of the order alone.
    /// </summary>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="contentSlot">The content position.</param>
    /// <returns>The region.</returns>
    private static PdfLayoutFigure Region(double x, double y, double width, double height, int contentSlot) =>
        new(new PdfDisplayRectangle(x, y, width, height), null, LayoutContentKey.ForImage(contentSlot, 0));

    /// <summary>
    ///     Draws a page with a title, two columns, a full-width middle paragraph, and two more columns, in a given
    ///     content order.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="order">The labels of the parts in the order they are drawn.</param>
    private static void DrawBands(PdfContentBuilder content, string[] order)
    {
        foreach (var label in order)
        {
            _ = label switch
            {
                "Title" => content.TextLines(PdfStandardFont.HelveticaBold, 18, 72, 740, 20, "Title of the banded test page with columns"),
                "A1" => content.Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "A1 " + LayoutTestDocuments.Filler(62, 25)),
                "B1" => content.Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, "B1 " + LayoutTestDocuments.Filler(63, 25)),
                "Middle" => content.Paragraph(PdfStandardFont.Helvetica, Size, 72, 600, 468, Leading, "Middle " + LayoutTestDocuments.Filler(64, 40)),
                "A2" => content.Paragraph(PdfStandardFont.Helvetica, Size, 72, 530, 220, Leading, "A2 " + LayoutTestDocuments.Filler(65, 25)),
                _ => content.Paragraph(PdfStandardFont.Helvetica, Size, 320, 530, 220, Leading, "B2 " + LayoutTestDocuments.Filler(66, 25)),
            };
        }
    }

    /// <summary>
    ///     Proves that a cancelled token stops the ordering: a token that is already cancelled throws before any
    ///     work, a token cancelled while the items are read throws instead of completing, and a token that is not
    ///     cancelled
    ///     orders the items.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_CancelledToken_ThrowsOperationCanceled()
    {
        // Arrange: the blocks of three separate paragraphs, a cancelled token, and a list that cancels at its second item
        var items = LayoutTestDocuments.Analyze(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "First block")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 500, Leading, "Second block")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 300, Leading, "Third block")).Items;
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using var source = new CancellationTokenSource();
        var cancelOnRead = new CancelOnReadList<PdfLayoutItem>(items, source, 2);

        // Act / Assert: the cancelled token throws, and so does the token cancelled while the items were read
        Assert.Equal(3, items.Count);
        Assert.ThrowsAny<OperationCanceledException>(() => ReadingOrderDetector.Order(items, PdfReadingOrderOptions.Default, cancelled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => ReadingOrderDetector.Order(cancelOnRead, PdfReadingOrderOptions.Default, source.Token));

        // Assert: a token that is not cancelled orders the items
        var (ordered, isApproximate) = ReadingOrderDetector.Order(items, PdfReadingOrderOptions.Default, TestContext.Current.CancellationToken);
        Assert.Equal(["First block", "Second block", "Third block"], ordered.OfType<PdfLayoutBlock>().Select(block => block.Text));
        Assert.False(isApproximate);
    }

    /// <summary>
    ///     Proves that the approximate ordering of a page beyond the item limit honors the token: a token that is
    ///     already cancelled throws, a token cancelled while the items are sorted throws before the sort ends, and a
    ///     token that is not cancelled orders the items by their content keys.
    /// </summary>
    [Fact]
    public void ReadingOrderDetector_Order_ApproximatePath_CancelledWhileSorting()
    {
        // Arrange: 2,000 regions at one place, so the sort compares their content keys, a cancelled token, and a list
        // that cancels once the items have been measured and the sort has begun
        PdfLayoutItem[] regions = [.. Enumerable.Range(0, 2_000).Select(slot => Region(10, 10, 20, 20, slot))];
        var options = new PdfReadingOrderOptions { MaxGraphItems = 2 };
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using var source = new CancellationTokenSource();
        var cancelOnRead = new CancelOnReadList<PdfLayoutItem>(regions, source, (3 * regions.Length) + 10);

        // Act / Assert: both tokens throw the standard cancellation
        Assert.Throws<OperationCanceledException>(() => ReadingOrderDetector.Order(regions, options, cancelled.Token));
        Assert.Throws<OperationCanceledException>(() => ReadingOrderDetector.Order(cancelOnRead, options, source.Token));

        // Assert: the sort stopped soon after the cancellation instead of running to its end
        Assert.InRange(cancelOnRead.Reads, (3 * regions.Length) + 10, (3 * regions.Length) + 3_000);

        // Assert: a token that is not cancelled gives the approximate order, by content key
        var (ordered, isApproximate) = ReadingOrderDetector.Order(regions, options, TestContext.Current.CancellationToken);
        Assert.True(isApproximate);
        Assert.Equal(Enumerable.Range(0, regions.Length), ordered.Select(item => item.ContentKey.Slot));
    }
}
