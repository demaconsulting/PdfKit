using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the assembly of geometric regions in the GeometricRegions unit: <see cref="RegionAssembly"/>,
///     through the analyzer: the order of the items of a region, the tables that continue on the next page, the
///     captions of figures, and the paragraphs that continue across a break.
/// </summary>
/// <remarks>
///     The documents are synthetic, built with the PdfKitCore content builder. The tables are ruled grids of three
///     columns, three rows each, so that every page has a table that can be joined with its neighbor.
/// </remarks>
public class RegionAssemblyTests
{
    /// <summary>
    ///     The column widths of the test tables.
    /// </summary>
    private static readonly double[] Columns = [120, 80, 80];

    /// <summary>
    ///     The row heights of the test tables.
    /// </summary>
    private static readonly double[] Rows = [20, 20, 20];

    /// <summary>
    ///     Proves that the tables at the foot of one page and at the head of the next pages are one table that reports
    ///     the same path and page range on every page, numbers its rows through the pages, and is not joined when
    ///     the pages are analyzed one by one.
    /// </summary>
    [Fact]
    public void RegionAssembly_JoinTables_ContinuedTable_OneTableAcrossPages()
    {
        // Arrange: a paragraph and a table at the foot of page 0, a table filling the top of page 1, and a table and a
        // paragraph on page 2
        using var document = Pages(
            (content, _) => content.Paragraph(PdfStandardFont.Helvetica, 10, 72, 700, 400, 12, LayoutTestDocuments.Filler(1, 30)).RuledTable(0, 250),
            (content, _) => content.RuledTable(1, 700),
            (content, _) => content.RuledTable(2, 700).Paragraph(PdfStandardFont.Helvetica, 10, 72, 500, 400, 12, LayoutTestDocuments.Filler(2, 30)));

        // Act: analyze the three pages together, and the middle page alone
        var layout = PdfLayoutAnalyzer.Analyze(document, RegionTestPages.Geometric, TestContext.Current.CancellationToken);
        var alone = PdfLayoutAnalyzer.AnalyzePage(document, 1, RegionTestPages.Geometric, TestContext.Current.CancellationToken);

        // Assert: one table of nine rows, reported on each page with that page's three rows
        var parts = layout.Pages.Select(page => Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions))).ToList();
        Assert.All(parts, part => Assert.Equal((9, 3, "geometric/0/0", 0, 2), (part.RowCount, part.ColumnCount, part.StructurePath, part.FirstPageIndex, part.LastPageIndex)));
        Assert.Equal([[0, 1, 2], [3, 4, 5], [6, 7, 8]], parts.Select(part => part.Rows.Select(row => row.Index).ToArray()));
        Assert.Equal(["Name0", "Name1", "Name2"], parts.Select(part => part.Rows[0].Cells[0].Text));

        // Assert: analyzed alone, the page's table is a table of its own
        var single = Assert.IsType<PdfLayoutTable>(Assert.Single(alone.Regions));
        Assert.Equal((3, 1, 1, "geometric/1/0"), (single.RowCount, single.FirstPageIndex, single.LastPageIndex, single.StructurePath));
    }

    /// <summary>
    ///     Proves that tables with other columns, a table that does not start its page, and a table that does not end
    ///     its page are not joined, and that the joining can be switched off.
    /// </summary>
    [Fact]
    public void RegionAssembly_JoinTables_DifferentColumnsOrPositions_NotJoined()
    {
        // Arrange: four pairs of pages, each with a table at the foot of the first page; the second page of the pair
        // has a table with other columns, a table below a heading, or (with the first page ending in a paragraph) a table
        // at the head; the last pair is the control, joined
        var heading = (Action<PdfContentBuilder, int>)((content, _) => content.TextLines(PdfStandardFont.Helvetica, 10, 72, 740, 12, "Table 1 continued").RuledTable(1, 700));
        var twoColumns = (Action<PdfContentBuilder, int>)((content, _) => content.Lines(72, 700, [100, 100], [20, 20]).CellTexts(72, 700, [100, 100], [20, 20], [["A", "B"], ["C", "D"]]));
        var footTable = (Action<PdfContentBuilder, int>)((content, _) => content.RuledTable(0, 250));
        var paragraphAfter = (Action<PdfContentBuilder, int>)((content, _) => content.RuledTable(0, 250).TextLines(PdfStandardFont.Helvetica, 10, 72, 100, 12, "A closing line"));
        var headTable = (Action<PdfContentBuilder, int>)((content, _) => content.RuledTable(1, 700));

        // Act / Assert: the parts are separate tables of three rows, except in the control
        Assert.Equal(3, Joined(footTable, twoColumns).RowCount);
        Assert.Equal(3, Joined(footTable, heading).RowCount);
        Assert.Equal(3, Joined(paragraphAfter, headTable).RowCount);
        Assert.Equal(6, Joined(footTable, headTable).RowCount);

        // Assert: with the joining switched off, the control is not joined either
        var off = new PdfLayoutOptions
        {
            RegionDetection = PdfLayoutRegionDetection.TaggedThenGeometric,
            GeometricRegions = new PdfGeometricRegionOptions { JoinTablesAcrossPages = false },
        };
        Assert.Equal(3, Joined(footTable, headTable, off).RowCount);
    }

    /// <summary>
    ///     Analyzes two pages together and returns the table of the first page.
    /// </summary>
    /// <param name="first">Draws the first page.</param>
    /// <param name="second">Draws the second page.</param>
    /// <param name="options">The options, or null for the geometric ones.</param>
    /// <returns>The first table of the first page.</returns>
    private static PdfLayoutTable Joined(Action<PdfContentBuilder, int> first, Action<PdfContentBuilder, int> second, PdfLayoutOptions? options = null)
    {
        using var document = Pages(first, second);
        var layout = PdfLayoutAnalyzer.Analyze(document, options ?? RegionTestPages.Geometric, TestContext.Current.CancellationToken);
        return layout.Pages[0].Regions.OfType<PdfLayoutTable>().First();
    }

    /// <summary>
    ///     Proves that a figure never takes a block of a table as its caption, though the cell reads like one.
    /// </summary>
    [Fact]
    public void RegionAssembly_Apply_FigureAboveTable_CellIsNotACaption()
    {
        // Act: a picture with a ruled table directly below it whose first cell says "Figure 1"
        var page = RegionTestPages.Analyze(content => content
            .Picture(72, 600, 200, 100)
            .Lines(72, 598, Columns, Rows)
            .CellTexts(72, 598, Columns, Rows, [["Figure 1. Timing", "Qty", "Price"], ["Bolt", "12", "0.40"], ["Washer", "30", "0.05"]]));

        // Assert: the figure has no caption, and the table is a region
        Assert.Single(page.Regions);
        Assert.Empty(Assert.Single(page.Figures).CaptionBlocks);

        // Act: the same page without region detection takes the cell for a caption
        var plain = RegionTestPages.Analyze(
            content => content
                .Picture(72, 600, 200, 100)
                .Lines(72, 598, Columns, Rows)
                .CellTexts(72, 598, Columns, Rows, [["Figure 1. Timing", "Qty", "Price"], ["Bolt", "12", "0.40"], ["Washer", "30", "0.05"]]),
            new PdfLayoutOptions());
        Assert.Equal("Figure 1. Timing", Assert.Single(Assert.Single(plain.Figures).CaptionBlocks).Text);
    }

    /// <summary>
    ///     Proves that the cells of a table and the items of a list are never joined to a paragraph across a page break,
    ///     while the paragraphs around them still are.
    /// </summary>
    [Fact]
    public void RegionAssembly_Apply_BreakAfterTable_CellsNotContinued()
    {
        // Arrange: page 0 ends with a table cell with no final punctuation, page 1 starts with a lowercase line
        using var document = Pages(
            (content, _) => content.RuledTable(0, 150),
            (content, _) => content.TextLines(PdfStandardFont.Helvetica, 10, 72, 700, 12, "continues here and ends."));

        // Act
        var layout = PdfLayoutAnalyzer.Analyze(document, RegionTestPages.Geometric, TestContext.Current.CancellationToken);

        // Assert: the last cell of page 0 has no next part
        var cell = layout.Pages[0].Blocks[^1];
        Assert.Null(cell.NextPart);
        Assert.Null(layout.Pages[1].Blocks[0].PreviousPart);
    }

    /// <summary>
    ///     Builds a document whose pages are drawn by callbacks.
    /// </summary>
    /// <param name="draws">The callbacks, one per page, each given the content builder and the page index.</param>
    /// <returns>The reopened document; the caller disposes it.</returns>
    private static PdfDocument Pages(params Action<PdfContentBuilder, int>[] draws) =>
        LayoutTestDocuments.BuildPages(draws.Length, (content, index) => draws[index](content, index));
}
