using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the ruled table detection of the GeometricRegions unit: <see cref="RulingCollector"/> and
///     <see cref="RuledTableDetector"/>, through the analyzer, on pages whose tables are drawn with lines, rectangles,
///     and thin filled rectangles.
/// </summary>
/// <remarks>
///     The pages are synthetic documents built with the PdfKitCore content builder, so the paths and letters come from
///     the real extraction. Grids are 612 by 792 point pages with a 72 point margin and text of 10 points.
/// </remarks>
public class RuledTableDetectorTests
{
    /// <summary>
    ///     The column widths of the test grids.
    /// </summary>
    private static readonly double[] Columns = [120, 80, 80];

    /// <summary>
    ///     The row heights of the test grids.
    /// </summary>
    private static readonly double[] Rows = [20, 20, 20];

    /// <summary>
    ///     The texts of the test grid.
    /// </summary>
    private static readonly string?[][] Texts =
    [
        ["Name", "Qty", "Price"],
        ["Bolt", "12", "0.40"],
        ["Washer", "30", "0.05"],
    ];

    /// <summary>
    ///     Proves that a grid of stroked lines is one table with its rows, cells, texts, and a confidence below 1, and
    ///     that the cells are blocks of the page that are consecutive in reading order, row by row.
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_StrokedLines_TableWithRowsAndCells()
    {
        // Act: analyze a ruled grid with a paragraph above and below it
        var page = RegionTestPages.Analyze(content => content
            .TextLines(PdfStandardFont.Helvetica, RegionTestPages.Size, 72, 740, 12, "A paragraph before the table")
            .Lines(72, 700, Columns, Rows)
            .CellTexts(72, 700, Columns, Rows, Texts)
            .TextLines(PdfStandardFont.Helvetica, RegionTestPages.Size, 72, 620, 12, "A paragraph after the table"));

        // Assert: one geometric table with three rows of three cells
        var table = Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions));
        Assert.Equal(PdfLayoutSource.Geometry, table.Source);
        Assert.InRange(table.Confidence, 0.5, 0.95);
        Assert.Null(table.StructureElement);
        Assert.Null(table.StructureElementId);
        Assert.Equal("geometric/0/0", table.StructurePath);
        Assert.Equal((3, 3, 3), (table.Rows.Count, table.RowCount, table.ColumnCount));
        Assert.Equal(
            ["Name|Qty|Price", "Bolt|12|0.40", "Washer|30|0.05"],
            table.Rows.Select(row => string.Join('|', row.Cells.Select(cell => cell.Text))));
        Assert.Equal([0, 1, 2], table.Rows.Select(row => row.Index));
        Assert.All(table.Rows.SelectMany(row => row.Cells), cell => Assert.Null(cell.StructureElement));
        Assert.Equal([0, 1, 2], table.Rows[1].Cells.Select(cell => cell.Column));

        // Assert: the nine cell blocks are among the items, consecutive and in row order, between the paragraphs
        Assert.Equal(11, page.Items.Count);
        Assert.Equal("A paragraph before the table", page.Blocks[0].Text);
        Assert.Equal(1, table.FirstItemIndex);
        Assert.Equal(Enumerable.Range(1, 9), table.ContentItems.Select(item => item.ReadingIndex));
        Assert.Equal("A paragraph after the table", page.Blocks[^1].Text);
        Assert.Null(page.GetRegionOf(page.Blocks[0]));
        Assert.Same(table, page.GetRegionOf(page.Blocks[4]));
        Assert.Equal(PdfLayoutSource.Geometry, page.Source);
    }

    /// <summary>
    ///     Proves that the words of a nested grid that is not a table (text in one cell only) stay in the cell of the
    ///     outer table that holds them.
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_RejectedNestedGrid_WordsStayInOuterTable()
    {
        // Act: a grid whose first cell holds a small 2x2 box with text in one of its cells
        double[] columns = [200, 80, 80];
        double[] rows = [60, 20, 20];
        var page = RegionTestPages.Analyze(content => content
            .Lines(72, 700, columns, rows)
            .CellTexts(72, 700, columns, rows, Texts)
            .Lines(80, 695, [40, 40], [15, 15])
            .CellTexts(80, 695, [40, 40], [15, 15], [["Hi", null], [null, null]]));

        // Assert: one table, whose first cell holds both the word of the box and its own text
        var table = Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions));
        Assert.Equal((3, 3), (table.RowCount, table.ColumnCount));
        var first = table.Rows[0].Cells[0].Text;
        Assert.Contains("Hi", first, StringComparison.Ordinal);
        Assert.Contains("Name", first, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a page-sized border with a cross is not a table, while the same shape of a smaller size is.
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_PageBorderWithCross_NoTable()
    {
        // Act: a border near the page edge with an interior vertical and horizontal rule and text in two cells, and a
        // small box of the same shape and texts
        var border = RegionTestPages.Analyze(content => content
            .SetLineWidth(0.5)
            .Rectangle(36, 36, 540, 720).Stroke()
            .MoveTo(300, 36).LineTo(300, 756).Stroke()
            .MoveTo(36, 400).LineTo(576, 400).Stroke()
            .TextLines(PdfStandardFont.Helvetica, RegionTestPages.Size, 100, 600, 12, "Left")
            .TextLines(PdfStandardFont.Helvetica, RegionTestPages.Size, 400, 600, 12, "Right"));
        var small = RegionTestPages.Analyze(content => content
            .SetLineWidth(0.5)
            .Rectangle(72, 600, 200, 100).Stroke()
            .MoveTo(172, 600).LineTo(172, 700).Stroke()
            .MoveTo(72, 650).LineTo(272, 650).Stroke()
            .TextLines(PdfStandardFont.Helvetica, RegionTestPages.Size, 80, 670, 12, "Left")
            .TextLines(PdfStandardFont.Helvetica, RegionTestPages.Size, 180, 670, 12, "Right"));

        // Assert: the page border is no table; the small box is
        Assert.Empty(border.Regions);
        Assert.IsType<PdfLayoutTable>(Assert.Single(small.Regions));
    }

    /// <summary>
    ///     Proves that a grid drawn as stroked rectangles (every shared edge drawn twice) and a grid drawn as thin
    ///     filled rectangles are the same table as a grid of lines.
    /// </summary>
    /// <param name="style">How the grid is drawn: <c>rectangles</c> or <c>bars</c>.</param>
    [Theory]
    [InlineData("rectangles")]
    [InlineData("bars")]
    public void RuledTableDetector_Detect_RectanglesAndBars_SameTable(string style)
    {
        // Act: analyze a grid drawn by rectangles or by thin filled bars
        var page = RegionTestPages.Analyze(content =>
        {
            _ = style == "bars" ? content.Bars(72, 700, Columns, Rows) : content.Rectangles(72, 700, Columns, Rows);
            content.CellTexts(72, 700, Columns, Rows, Texts);
        });

        // Assert: the same table
        var table = Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions));
        Assert.Equal((3, 3), (table.RowCount, table.ColumnCount));
        Assert.Equal("Washer", table.Rows[2].Cells[0].Text);
    }

    /// <summary>
    ///     Proves that a header cell with no ruling between it and its empty neighbors spans their columns, while the
    ///     cells with text stay apart.
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_MissingRuling_HeaderSpansEmptyColumns()
    {
        // Arrange: the vertical lines are drawn per row, and the header row has none inside it
        double[] columns = [100, 100, 100];
        double[] rows = [20, 20, 20];
        var page = RegionTestPages.Analyze(content =>
        {
            content.SetLineWidth(0.5);
            foreach (var y in new[] { 700.0, 680, 660, 640 })
            {
                content.MoveTo(72, y).LineTo(372, y).Stroke();
            }

            // Outer sides for every row, inner lines only below the header row
            content.MoveTo(72, 700).LineTo(72, 640).Stroke().MoveTo(372, 700).LineTo(372, 640).Stroke();
            content.MoveTo(172, 680).LineTo(172, 640).Stroke().MoveTo(272, 680).LineTo(272, 640).Stroke();
            content.CellTexts(72, 700, columns, rows, [["Measurements", null, null], ["One", "Two", "Three"], ["1", "2", "3"]]);
        });

        // Assert: the header is one cell that spans three columns, above two rows of three cells
        var table = Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions));
        var header = Assert.Single(table.Rows[0].Cells);
        Assert.Equal(("Measurements", 0, 3, 1), (header.Text, header.Column, header.ColSpan, header.RowSpan));
        Assert.Equal(3, table.Rows[1].Cells.Count);
        Assert.Equal(3, table.ColumnCount);
    }

    /// <summary>
    ///     Proves that rows with no content at all are not reported, and that empty cells are kept in rows that have
    ///     content.
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_EmptyRowAndCells_RowSkippedCellsKept()
    {
        // Act: a grid whose second row is empty and whose last row has an empty cell
        var page = RegionTestPages.Analyze(content => content
            .Lines(72, 700, Columns, Rows)
            .CellTexts(72, 700, Columns, Rows, [["Name", "Qty", "Price"], [], ["Washer", null, "0.05"]]));

        // Assert: two rows with content, three cells in the last
        var table = Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions));
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal(["Washer", string.Empty, "0.05"], table.Rows[1].Cells.Select(cell => cell.Text));
        Assert.Null(table.Rows[1].Cells[1].DisplayBounds);
        Assert.Empty(table.Rows[1].Cells[1].Items);
    }

    /// <summary>
    ///     Proves that a bold first row above rows that are not bold is the header row.
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_BoldFirstRow_HeaderRow()
    {
        // Act: a grid whose first row is set in bold
        var page = RegionTestPages.Analyze(content =>
        {
            content.Lines(72, 700, Columns, Rows);
            content.CellTexts(72, 700, Columns, Rows, [[], ["Bolt", "12", "0.40"], ["Washer", "30", "0.05"]]);
            var y = 700.0 - 20 + 4;
            var x = 72.0;
            foreach (var (text, width) in new[] { ("Name", 120.0), ("Qty", 80), ("Price", 80) })
            {
                content.TextLines(PdfStandardFont.HelveticaBold, RegionTestPages.Size, x + 4, y, 12, text);
                x += width;
            }
        });

        // Assert: the first row is the header
        var table = Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions));
        Assert.True(table.Rows[0].IsHeader);
        Assert.All(table.Rows[0].Cells, cell => Assert.True(cell.IsHeader));
        Assert.False(table.Rows[1].IsHeader);
    }

    /// <summary>
    ///     Proves that a box, a box with one divider, and a grid with text in one cell only are not tables.
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_BoxesAndEmptyGrids_NoTable()
    {
        // Act: a callout box with text, a box divided in two, and an empty grid
        var page = RegionTestPages.Analyze(content => content
            .Lines(72, 700, [200], [40])
            .TextLines(PdfStandardFont.Helvetica, RegionTestPages.Size, 76, 680, 12, "A note in a box", "on two lines")
            .Lines(72, 600, [100, 100], [40])
            .TextLines(PdfStandardFont.Helvetica, RegionTestPages.Size, 76, 580, 12, "Left", "Right")
            .Lines(72, 500, Columns, Rows)
            .TextLines(PdfStandardFont.Helvetica, RegionTestPages.Size, 76, 480, 12, "Only one cell"));

        // Assert: no region, and the text is in ordinary blocks
        Assert.Empty(page.Regions);
        Assert.NotEmpty(page.Blocks);
    }

    /// <summary>
    ///     Proves that a ruling too short to bound a cell and slanted lines are ignored, so a table with decoration
    ///     around it is still the one table.
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_TicksAndSlantedLines_Ignored()
    {
        // Act: a grid with a slanted line across it, curved decoration, and short ticks beside it
        var page = RegionTestPages.Analyze(content =>
        {
            content.Lines(72, 700, Columns, Rows).CellTexts(72, 700, Columns, Rows, Texts);
            content.MoveTo(72, 700).LineTo(352, 640).Stroke();
            content.MoveTo(400, 700).LineTo(403, 700).Stroke().MoveTo(400, 690).LineTo(403, 690).Stroke();
            content.MoveTo(450, 700).CurveTo(460, 720, 470, 680, 480, 700).Stroke();
        });

        // Assert: the table is found as before
        var table = Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions));
        Assert.Equal((3, 3), (table.RowCount, table.ColumnCount));
    }

    /// <summary>
    ///     Proves that the table detection can be switched off and that ruled tables are not searched for when only
    ///     the other detections are on.
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_RuledTablesOff_NoRuledTable()
    {
        // Act: a ruled grid with ruled tables off (the text is too sparse for a whitespace table)
        var options = new PdfLayoutOptions
        {
            RegionDetection = PdfLayoutRegionDetection.TaggedThenGeometric,
            GeometricRegions = new PdfGeometricRegionOptions { DetectRuledTables = false, DetectWhitespaceTables = false },
        };
        var page = RegionTestPages.Analyze(content => content.Lines(72, 700, Columns, Rows).CellTexts(72, 700, Columns, Rows, Texts), options);

        // Assert: no region
        Assert.Empty(page.Regions);
    }

    /// <summary>
    ///     Proves that a page with more ruling candidates than the limit reports the limit and still analyzes, and that
    ///     a grid with more cells than the limit is skipped with the limit reported.
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_LimitsReached_IssuesReported()
    {
        // Act: the ruling limit is below the lines of the grid, and then the cell limit is below its cells
        var few = RegionTestPages.Analyze(
            content => content.Lines(72, 700, Columns, Rows).CellTexts(72, 700, Columns, Rows, Texts),
            new PdfLayoutOptions { RegionDetection = PdfLayoutRegionDetection.Geometric, GeometricRegions = new PdfGeometricRegionOptions { MaxRulings = 3, DetectWhitespaceTables = false } });
        var small = RegionTestPages.Analyze(
            content => content.Lines(72, 700, Columns, Rows).CellTexts(72, 700, Columns, Rows, Texts),
            new PdfLayoutOptions { RegionDetection = PdfLayoutRegionDetection.Geometric, GeometricRegions = new PdfGeometricRegionOptions { MaxGridCells = 4, DetectWhitespaceTables = false } });

        // Assert: no table, and each page names its limit
        Assert.Empty(few.Regions);
        Assert.Contains(few.Issues, issue => issue.Kind == PdfIssueKind.LimitReached && issue.LimitName == "MaxRulings" && issue.LimitValue == 3);
        Assert.Empty(small.Regions);
        Assert.Contains(small.Issues, issue => issue.Kind == PdfIssueKind.LimitReached && issue.LimitName == "MaxGridCells" && issue.LimitValue == 4);
    }

    /// <summary>
    ///     Proves that the table limit bounds the grids made, not only the grids kept: with more separate grids on the
    ///     page than the limit, exactly the limit's worth become tables and the page reports the limit.
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_BeyondTableLimit_StopsAndReportsLimit()
    {
        // Act: 72 separate grids of 2 by 2 cells, each with text in two cells, on a 8 by 9 layout
        double[] columns = [30, 30];
        double[] rows = [14, 14];
        var page = RegionTestPages.Analyze(
            content =>
            {
                for (var column = 0; column < 8; column++)
                {
                    for (var row = 0; row < 9; row++)
                    {
                        var left = 20.0 + (column * 70.0);
                        var top = 770.0 - (row * 80.0);
                        content.Lines(left, top, columns, rows).CellTexts(left, top, columns, rows, [["A", "B"], [null, null]]);
                    }
                }
            },
            new PdfLayoutOptions { RegionDetection = PdfLayoutRegionDetection.Geometric, GeometricRegions = new PdfGeometricRegionOptions { DetectWhitespaceTables = false, DetectLists = false } });

        // Assert: the limit's worth of tables, and an issue that names the limit and its value
        Assert.Equal(RuledTableDetector.MaxTables, page.Regions.OfType<PdfLayoutTable>().Count());
        Assert.Contains(
            page.Issues,
            issue => issue.Kind == PdfIssueKind.LimitReached && issue.LimitName == RuledTableDetector.TableLimitName && issue.LimitValue == RuledTableDetector.MaxTables);
    }

    /// <summary>
    ///     Proves that exactly as many grids as the table limit are not reported as a limit.
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_AtTableLimit_NoLimitReported()
    {
        // Arrange: exactly as many separate grids as the limit, of 3 by 3 lines each
        var horizontal = new List<Ruling>();
        var vertical = new List<Ruling>();
        double[] positions = [0.0, 20.0, 40.0];
        for (var index = 0; index < RuledTableDetector.MaxTables; index++)
        {
            var offset = index * 100.0;
            horizontal.AddRange(positions.Select(position => new Ruling(position + 5.0, offset, offset + 40.0, 0.5, false)));
            vertical.AddRange(positions.Select(position => new Ruling(offset + position, 5.0, 45.0, 0.5, false)));
        }

        // Act
        var result = RuledTableDetector.Detect(new PageRulings(horizontal, vertical, false), [], 10.0, new PdfGeometricRegionOptions(), TestContext.Current.CancellationToken);

        // Assert: no limit
        Assert.Null(result.LimitName);
    }

    /// <summary>
    ///     Proves that the crossing tests of a dense page are bounded: thousands of long horizontal and vertical lines
    ///     that all cross are cut off at the intersection limit and reported, instead of testing every pair.
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_DenseRulings_IntersectionTestsBounded()
    {
        // Arrange: 3 000 horizontal and 3 000 vertical lines, each crossing every line of the other direction (9 million pairs)
        var horizontal = Enumerable.Range(0, 3000).Select(index => new Ruling(10.0 + (index * 3.0), 0, 10_000, 0.5, false)).ToList();
        var vertical = Enumerable.Range(0, 3000).Select(index => new Ruling(10.0 + (index * 3.0), 0, 10_000, 0.5, false)).ToList();
        var options = new PdfGeometricRegionOptions { MaxRulings = 20_000, MaxGridCells = 1000 };

        // Act
        var result = RuledTableDetector.Detect(new PageRulings(horizontal, vertical, false), [], 10.0, options, TestContext.Current.CancellationToken);

        // Assert: the work was cut off at the limit and the grid was never built
        Assert.Equal(RuledTableDetector.IntersectionLimitName, result.LimitName);
        Assert.Empty(result.Tables);
    }

    /// <summary>
    ///     Proves that ruling candidates beyond the collector's limit are dropped and flagged.
    /// </summary>
    [Fact]
    public void RulingCollector_Collect_BeyondLimit_Truncated()
    {
        // Arrange: a page with 50 horizontal lines
        using var document = LayoutTestDocuments.Build(content =>
        {
            for (var index = 0; index < 50; index++)
            {
                content.MoveTo(72, 700 - (index * 5.0)).LineTo(300, 700 - (index * 5.0)).Stroke();
            }
        });

        // Act
        var all = RulingCollector.Collect(document.Pages[0], 1000, null, TestContext.Current.CancellationToken);
        var cut = RulingCollector.Collect(document.Pages[0], 10, null, TestContext.Current.CancellationToken);

        // Assert: all lines, or the first ten and the flag
        Assert.Equal((50, 0, false), (all.Horizontal.Count, all.Vertical.Count, all.IsTruncated));
        Assert.Equal((10, true), (cut.Horizontal.Count, cut.IsTruncated));
    }

    /// <summary>
    ///     Proves that rulings are reported in display space whatever the page rotation, and that stroke width, thin
    ///     filled rectangles, and rectangle edges are measured.
    /// </summary>
    [Fact]
    public void RulingCollector_Collect_RectangleStrokeAndBar_DisplaySpaceRulings()
    {
        // Arrange: a stroked rectangle 2 points wide and a thin filled bar
        using var document = LayoutTestDocuments.Build(content =>
        {
            content.SetLineWidth(2).Rectangle(100, 600, 50, 30).Stroke();
            content.Rectangle(100, 500, 80, 1).Fill();
            content.Rectangle(100, 400, 80, 40).Fill();
        });

        // Act
        var rulings = RulingCollector.Collect(document.Pages[0], 1000, null, TestContext.Current.CancellationToken);

        // Assert: two horizontal and two vertical edges of the rectangle, and one filled bar; the large fill is no ruling
        Assert.Equal(3, rulings.Horizontal.Count);
        Assert.Equal(2, rulings.Vertical.Count);
        Assert.Equal(2, rulings.Horizontal.Count(ruling => !ruling.IsFilled && Math.Abs(ruling.Thickness - 2.0) < 1e-9));
        var bar = Assert.Single(rulings.Horizontal, ruling => ruling.IsFilled);
        Assert.Equal((100.0, 180.0, 1.0), (bar.Start, bar.End, bar.Thickness));
        Assert.Equal(document.Pages[0].ToDisplay(0, 500.5).Y, bar.Position, 3);
    }

    /// <summary>
    ///     Proves that the thickness of a filled ruling is decided by <see cref="PdfGeometricRegionOptions.MaxRulingThicknessRatio"/>
    ///     times the body font size, not by a fixed cap: bars 8 points thick (beyond 6 points) are the lines of a table
    ///     with a 30-point body font, and are not when the option is lowered to the thickness (8 points exceeds 0.2 times 30).
    /// </summary>
    [Fact]
    public void RuledTableDetector_Detect_ThickBarsWithLargeFont_RatioDecidesThickness()
    {
        // Arrange: a grid of 8-point thick filled bars with 30-point text, drawn by hand
        double[] columns = [200, 150, 150];
        double[] rows = [60, 60, 60];
        string[][] texts = [["Name", "Qty", "Price"], ["Bolt", "12", "0.40"], ["Nut", "30", "0.05"]];
        void Draw(PdfContentBuilder content)
        {
            const double left = 72;
            const double top = 700;
            var (right, bottom) = (left + columns.Sum(), top - rows.Sum());
            var y = top;
            for (var row = 0; row <= rows.Length; row++)
            {
                content.Rectangle(left, y - 4, right - left, 8).Fill();
                y -= row < rows.Length ? rows[row] : 0.0;
            }

            var x = left;
            for (var column = 0; column <= columns.Length; column++)
            {
                content.Rectangle(x - 4, bottom, 8, top - bottom).Fill();
                x += column < columns.Length ? columns[column] : 0.0;
            }

            y = top;
            for (var row = 0; row < rows.Length; row++)
            {
                x = left;
                for (var column = 0; column < columns.Length; column++)
                {
                    content.TextLines(PdfStandardFont.Helvetica, 30, x + 12, y - rows[row] + 18, 36, texts[row][column]);
                    x += columns[column];
                }

                y -= rows[row];
            }
        }

        static PdfLayoutOptions Ruled(double ratio) => new()
        {
            RegionDetection = PdfLayoutRegionDetection.TaggedThenGeometric,
            GeometricRegions = new PdfGeometricRegionOptions { MaxRulingThicknessRatio = ratio, DetectWhitespaceTables = false, DetectLists = false },
        };

        // Act: analyze with the default ratio (0.3 of 30 points is 9) and with a ratio below the thickness (0.2 is 6)
        var accepted = RegionTestPages.Analyze(Draw, Ruled(0.3));
        var rejected = RegionTestPages.Analyze(Draw, Ruled(0.2));

        // Assert: the thick bars are the table's lines only when the option accepts them
        var table = Assert.IsType<PdfLayoutTable>(Assert.Single(accepted.Regions));
        Assert.Equal((3, 3), (table.RowCount, table.ColumnCount));
        Assert.Empty(rejected.Regions);
    }
}
