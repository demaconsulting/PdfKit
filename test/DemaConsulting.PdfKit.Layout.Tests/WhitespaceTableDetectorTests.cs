using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the whitespace table detection of the GeometricRegions unit: <see cref="WhitespaceTableDetector"/>
///     and <see cref="LineRow"/>, through the analyzer, on pages whose tables are set with aligned columns and no
///     ruling lines.
/// </summary>
/// <remarks>
///     The pages are synthetic documents built with the PdfKitCore content builder. Columns start at 72, 220, and 330
///     points, with text of 10 points and rows 14 points apart.
/// </remarks>
public class WhitespaceTableDetectorTests
{
    /// <summary>
    ///     The left edges of the columns of the test tables.
    /// </summary>
    private static readonly double[] Lefts = [72, 220, 330];

    /// <summary>
    ///     The texts of the test table.
    /// </summary>
    private static readonly string?[][] Texts =
    [
        ["Part", "Quantity", "Price"],
        ["Bolt", "12", "0.40"],
        ["Washer", "300", "0.05"],
        ["Nut", "8", "0.12"],
    ];

    /// <summary>
    ///     Proves that rows of short texts in aligned columns are one table with a confidence below the ruled tables'
    ///     ceiling, with a block per cell, and that the lines that follow it stay ordinary blocks.
    /// </summary>
    [Fact]
    public void WhitespaceTableDetector_Detect_AlignedColumns_Table()
    {
        // Act: a table and a paragraph under it
        var page = RegionTestPages.Analyze(content => content
            .Columns(700, 14, Lefts, Texts)
            .Paragraph(PdfStandardFont.Helvetica, RegionTestPages.Size, 72, 600, 400, 12, LayoutTestDocuments.Filler(1, 40)));

        // Assert: one table of four rows of three cells, the paragraph is not in it
        var table = Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions));
        Assert.Equal(PdfLayoutRegionSource.Geometric, table.Source);
        Assert.InRange(table.Confidence, 0.3, WhitespaceTableDetector.MaxConfidence);
        Assert.Equal((4, 4, 3), (table.Rows.Count, table.RowCount, table.ColumnCount));
        Assert.Equal(
            ["Part|Quantity|Price", "Bolt|12|0.40", "Washer|300|0.05", "Nut|8|0.12"],
            table.Rows.Select(row => string.Join('|', row.Cells.Select(cell => cell.Text))));
        Assert.Equal(12, table.ContentItems.Count);
        Assert.Equal(Enumerable.Range(0, 12), table.ContentItems.Select(item => item.ReadingIndex));
        Assert.Equal(13, page.Items.Count);
        Assert.Null(page.GetRegionOf(page.Items[^1]));
    }

    /// <summary>
    ///     Proves that a column of right-aligned numbers is recognized as aligned and raises the confidence above that of
    ///     the same table with ragged numbers.
    /// </summary>
    [Fact]
    public void WhitespaceTableDetector_Detect_RightAlignedNumbers_HigherConfidence()
    {
        // Arrange: three columns whose last holds numbers of different widths, aligned on their right edge, and the
        // same numbers aligned on their left edge
        var font = PdfStandardFont.Helvetica;
        string[] numbers = ["1.5", "22.25", "333.125", "4"];
        Action<PdfContentBuilder> Draw(bool isRightAligned) => content =>
        {
            content.Columns(700, 14, [72, 220], [["Part", "Kind"], ["Bolt", "steel"], ["Washer", "brass"], ["Nut", "steel"]]);
            for (var row = 0; row < numbers.Length; row++)
            {
                var left = isRightAligned ? 480 - font.MeasureWidth(numbers[row], RegionTestPages.Size) : 400;
                content.TextLines(font, RegionTestPages.Size, left, 700 - (row * 14.0), 12, numbers[row]);
            }
        };

        // Act
        var right = Assert.IsType<PdfLayoutTable>(Assert.Single(RegionTestPages.Analyze(Draw(true)).Regions));
        var left = Assert.IsType<PdfLayoutTable>(Assert.Single(RegionTestPages.Analyze(Draw(false)).Regions));

        // Assert: both are tables of three columns, and the right-aligned numbers add confidence
        Assert.Equal((4, 3), (right.RowCount, right.ColumnCount));
        Assert.Equal((4, 3), (left.RowCount, left.ColumnCount));
        Assert.True(right.Confidence > left.Confidence, $"{right.Confidence} <= {left.Confidence}");
    }

    /// <summary>
    ///     Proves that body text in columns (long lines), a justified paragraph, and a paragraph are not tables.
    /// </summary>
    [Fact]
    public void WhitespaceTableDetector_Detect_BodyTextColumns_NoTable()
    {
        // Act: three narrow columns of running text (eight words per line), then a wide paragraph
        var font = PdfStandardFont.Helvetica;
        var page = RegionTestPages.Analyze(content =>
        {
            foreach (var (left, seed) in new[] { (72.0, 1), (230.0, 2), (388.0, 3) })
            {
                content.Paragraph(font, RegionTestPages.Size, left, 700, 140, 12, LayoutTestDocuments.Filler(seed, 80));
            }

            content.Paragraph(font, RegionTestPages.Size, 72, 400, 450, 12, LayoutTestDocuments.Filler(4, 150));
        });

        // Assert: no region
        Assert.Empty(page.Regions);
    }

    /// <summary>
    ///     Proves that narrow columns of running text with short lines (three words each, starting in lower case as
    ///     the lines of a sentence do) are not a table, while the same shape with capitalized cells is.
    /// </summary>
    [Fact]
    public void WhitespaceTableDetector_Detect_NarrowProseColumns_NoTable()
    {
        // Act: three rows of three columns of three words each, as prose and as capitalized entries
        string?[][] prose =
        [
            ["the quick brown", "fox jumps over", "the lazy dog"],
            ["and then ran", "back to the", "old red barn"],
            ["where it slept", "until the next", "morning came"],
        ];
        string?[][] entries =
        [
            ["Red Steel Bolt", "Blue Brass Nut", "Green Iron Pin"],
            ["Tall Oak Desk", "Short Pine Shelf", "Wide Ash Table"],
            ["Soft Wool Rug", "Warm Silk Scarf", "Thin Cotton Sheet"],
        ];
        var asProse = RegionTestPages.Analyze(content => content.Columns(700, 14, Lefts, prose));
        var asEntries = RegionTestPages.Analyze(content => content.Columns(700, 14, Lefts, entries));

        // Assert: the prose is not a table; the capitalized cells are
        Assert.Empty(asProse.Regions);
        Assert.IsType<PdfLayoutTable>(Assert.Single(asEntries.Regions));
    }

    /// <summary>
    ///     Proves that two columns are a table only when the minimum number of columns allows it, and that the default
    ///     needs three.
    /// </summary>
    [Fact]
    public void WhitespaceTableDetector_Detect_TwoColumns_TableOnlyWhenAllowed()
    {
        // Arrange: four rows of two short texts
        string?[][] rows = [["Name", "Value"], ["alpha", "1"], ["beta", "2"], ["gamma", "3"]];
        void Draw(PdfContentBuilder content) => content.Columns(700, 14, [72, 250], rows);
        var allowed = new PdfLayoutOptions
        {
            RegionDetection = PdfLayoutRegionDetection.TaggedThenGeometric,
            GeometricRegions = new PdfGeometricRegionOptions { WhitespaceMinColumns = 2 },
        };

        // Act
        var byDefault = RegionTestPages.Analyze(Draw);
        var withTwo = RegionTestPages.Analyze(Draw, allowed);

        // Assert
        Assert.Empty(byDefault.Regions);
        Assert.Equal(2, Assert.IsType<PdfLayoutTable>(Assert.Single(withTwo.Regions)).ColumnCount);
    }

    /// <summary>
    ///     Proves that fewer rows than the minimum are not a table.
    /// </summary>
    [Fact]
    public void WhitespaceTableDetector_Detect_TwoRows_NoTable()
    {
        // Act: two rows of three columns
        var page = RegionTestPages.Analyze(content => content.Columns(700, 14, Lefts, Texts[..2]));

        // Assert: no region
        Assert.Empty(page.Regions);
    }

    /// <summary>
    ///     Proves that rows that are not evenly spaced are split where the spacing jumps, each part being a table when it
    ///     has enough rows.
    /// </summary>
    [Fact]
    public void WhitespaceTableDetector_Detect_SpacingJump_TwoTables()
    {
        // Arrange: three rows, a gap of 36 points (the spacing is 14), and three rows
        var page = RegionTestPages.Analyze(content => content
            .Columns(700, 14, Lefts, Texts[..3])
            .Columns(630, 14, Lefts, Texts[1..]));

        // Assert: two tables of three rows
        Assert.Equal(2, page.Regions.Count);
        Assert.All(page.Regions, region => Assert.Equal(3, Assert.IsType<PdfLayoutTable>(region).RowCount));
        Assert.Equal(["geometric/0/0", "geometric/0/1"], page.Regions.Select(region => region.StructurePath));
    }

    /// <summary>
    ///     Proves that a last row that breaks the column pattern (a wide cell across two columns) is left out and the
    ///     rows above it are still the table, with the stray row an ordinary block.
    /// </summary>
    [Fact]
    public void WhitespaceTableDetector_Detect_RaggedLastRow_TableWithoutIt()
    {
        // Act: a table whose last row has a note across the second and third columns
        var page = RegionTestPages.Analyze(content => content
            .Columns(700, 14, Lefts, Texts)
            .Columns(644, 14, [72, 220], [["Note", "applies to the quantity and price columns"]]));

        // Assert: four rows in the table, and the note row is outside it
        var table = Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions));
        Assert.Equal(4, table.RowCount);
        Assert.Equal(14, page.Items.Count);
        Assert.All(page.Items.Skip(12), item => Assert.Null(page.GetRegionOf(item)));
    }

    /// <summary>
    ///     Proves that columns whose cells do not share an edge are not a table.
    /// </summary>
    [Fact]
    public void WhitespaceTableDetector_Detect_RaggedColumns_NoTable()
    {
        // Act: the second column starts at a different place in every row, though it never reaches the third
        var page = RegionTestPages.Analyze(content =>
        {
            double[] shifts = [0, 30, 10, 45];
            for (var row = 0; row < Texts.Length; row++)
            {
                content.Columns(700 - (row * 14.0), 14, [72, 220 + shifts[row], 400 + (shifts[row] / 2)], [Texts[row]]);
            }
        });

        // Assert: no region
        Assert.Empty(page.Regions);
    }

    /// <summary>
    ///     Proves that the detection can be switched off.
    /// </summary>
    [Fact]
    public void WhitespaceTableDetector_Detect_Disabled_NoTable()
    {
        // Act
        var options = new PdfLayoutOptions
        {
            RegionDetection = PdfLayoutRegionDetection.TaggedThenGeometric,
            GeometricRegions = new PdfGeometricRegionOptions { DetectWhitespaceTables = false },
        };
        var page = RegionTestPages.Analyze(content => content.Columns(700, 14, Lefts, Texts), options);

        // Assert
        Assert.Empty(page.Regions);
    }

    /// <summary>
    ///     Proves that the rows of lines are formed by baseline and ordered from left to right, and that rotated lines are
    ///     left out.
    /// </summary>
    [Fact]
    public void LineRow_Build_SameBaseline_OneRowLeftToRight()
    {
        // Arrange: lines drawn right to left on two baselines, and a rotated line
        var lines = LayoutTestDocuments.Lines(content => content
            .TextLines(PdfStandardFont.Helvetica, RegionTestPages.Size, 300, 700, 12, "right")
            .TextLines(PdfStandardFont.Helvetica, RegionTestPages.Size, 72, 700, 12, "left")
            .TextLines(PdfStandardFont.Helvetica, RegionTestPages.Size, 72, 680, 12, "below")
            .BeginText().SetFont(PdfStandardFont.Helvetica, RegionTestPages.Size).SetTextMatrix(new PdfMatrix(0, 1, -1, 0, 500, 300)).ShowText("sideways").EndText());

        // Act
        var rows = LineRow.Build(lines);

        // Assert: two rows, top to bottom, each left to right
        Assert.Equal(2, rows.Count);
        Assert.Equal(["left", "right"], rows[0].Lines.Select(line => line.Text));
        Assert.Equal(["below"], rows[1].Lines.Select(line => line.Text));
    }
}
