using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for the geometric regions of untagged pages: that the default changes nothing, how the region
///     detection modes treat tagged and untagged pages, the options and their checks, and the analysis of letters
///     extracted by the caller.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     Proves that the default options report no geometric region and give the items exactly as an explicit
    ///     <see cref="PdfLayoutRegionDetection.Tagged"/> does, on a page with a ruled table, a table of aligned columns,
    ///     and a list.
    /// </summary>
    [Fact]
    public void PdfKitLayout_GeometricRegions_Default_NoRegionsAndItemsUnchanged()
    {
        // Arrange: a page that holds each kind of region
        using var document = LayoutTestDocuments.Build(DrawEveryRegion);

        // Act
        var byDefault = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);
        var tagged = Assert.Single(PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { RegionDetection = PdfLayoutRegionDetection.Tagged }, TestContext.Current.CancellationToken).Pages);
        var geometric = Assert.Single(PdfLayoutAnalyzer.Analyze(document, RegionTestPages.Geometric, TestContext.Current.CancellationToken).Pages);

        // Assert: no region by default, and nothing but the explicit option changes the items; the detection finds all three
        Assert.Equal(PdfLayoutRegionDetection.Tagged, PdfLayoutOptions.Default.RegionDetection);
        Assert.Empty(byDefault.Regions);
        Assert.Empty(tagged.Regions);
        Assert.Equal(byDefault.Blocks.Select(block => block.Text), tagged.Blocks.Select(block => block.Text));
        Assert.Equal(3, geometric.Regions.Count);
        Assert.Equal(
            [PdfLayoutRegionKind.Table, PdfLayoutRegionKind.Table, PdfLayoutRegionKind.List],
            geometric.Regions.Select(region => region.Kind).Order());
        Assert.All(geometric.Regions, region => Assert.Equal(PdfLayoutSource.Geometry, region.Source));
        Assert.All(geometric.Regions, region => Assert.InRange(region.Confidence, 0.3, 0.95));
        Assert.Equal(geometric.Regions.OrderBy(region => region.FirstItemIndex), geometric.Regions);
    }

    /// <summary>
    ///     Proves that a tagged page keeps its tagged regions (source tagged, confidence 1) in the default and in the mode
    ///     that adds geometric regions, that the geometric mode reports none for it, and that forcing the geometry path
    ///     detects the table by geometry.
    /// </summary>
    [Fact]
    public void PdfKitLayout_GeometricRegions_TaggedPage_RegionSourceAndMode()
    {
        // Arrange: a tagged page with a table of three cells in a row and a ruled grid
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            var content = pages[0].BeginContent();
            double[] columns = [120, 80, 80];
            double[] rows = [20, 20, 20];
            content.Lines(72, 700, columns, rows);
            for (var row = 0; row < 3; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    var (x, y) = (72 + (column * 100.0), 700 - (row * 20.0) - 16);
                    content.Tagged("TD", (row * 3) + column, c => c.TextLines(PdfStandardFont.Helvetica, 10, x + 4, y, 12, $"r{row}c{column}"));
                }
            }

            content.Finish();
            var root = structure.Element(null, "Sect", pages[0]);
            var table = structure.Element(root, "Table", pages[0]);
            for (var row = 0; row < 3; row++)
            {
                var tableRow = structure.Element(table, "TR");
                for (var column = 0; column < 3; column++)
                {
                    structure.Mcid(structure.Element(tableRow, "TD"), (row * 3) + column);
                }
            }
        });

        // Act
        var byDefault = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);
        var both = Assert.Single(PdfLayoutAnalyzer.Analyze(document, RegionTestPages.Geometric, TestContext.Current.CancellationToken).Pages);
        var onlyGeometric = Assert.Single(PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { RegionDetection = PdfLayoutRegionDetection.Geometric }, TestContext.Current.CancellationToken).Pages);
        var forced = Assert.Single(PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Mode = PdfLayoutMode.Geometry, RegionDetection = PdfLayoutRegionDetection.Geometric }, TestContext.Current.CancellationToken).Pages);

        // Assert: the tagged region is the same with and without the geometric detection, with confidence 1
        foreach (var page in new[] { byDefault, both })
        {
            Assert.Equal(PdfLayoutSource.Structure, page.Source);
            var tagged = Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions));
            Assert.Equal((PdfLayoutSource.Structure, 1.0), (tagged.Source, tagged.Confidence));
            Assert.NotNull(tagged.StructureElement);
            Assert.Equal(9, tagged.ContentItems.Count);
        }

        // Assert: the geometric mode reports no tagged region, and the forced geometry path finds the grid
        Assert.Empty(onlyGeometric.Regions);
        Assert.Equal(PdfLayoutSource.Geometry, forced.Source);
        var detected = Assert.IsType<PdfLayoutTable>(Assert.Single(forced.Regions));
        Assert.Equal((PdfLayoutSource.Geometry, 3, 3), (detected.Source, detected.RowCount, detected.ColumnCount));
        Assert.Equal("r1c2", detected.Rows[1].Cells[2].Text);
    }

    /// <summary>
    ///     Proves that the layout of letters the caller extracted reads the page's paths too, so a ruled table is found.
    /// </summary>
    [Fact]
    public void PdfKitLayout_GeometricRegions_AnalyzeLetters_RuledTableFound()
    {
        // Arrange: a ruled table, and its letters extracted apart
        using var document = LayoutTestDocuments.Build(content => content.RuledTable(0, 700));
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken).Letters;

        // Act
        var layout = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, RegionTestPages.Geometric, TestContext.Current.CancellationToken);
        var plain = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((3, 3), (Assert.IsType<PdfLayoutTable>(Assert.Single(layout.Regions)).RowCount, layout.Regions[0].ContentItems.Count / 3));
        Assert.Empty(plain.Regions);
    }

    /// <summary>
    ///     Proves that invalid region options are reported by name, and that the checks apply to every threshold.
    /// </summary>
    /// <param name="option">The name of the option that is set to an invalid value.</param>
    [Theory]
    [InlineData("RulingToleranceRatio")]
    [InlineData("MaxRulings")]
    [InlineData("MaxGridCells")]
    [InlineData("MinRuledRows")]
    [InlineData("MinRuledFraction")]
    [InlineData("WhitespaceMinRows")]
    [InlineData("WhitespaceMinColumns")]
    [InlineData("MaxCellWords")]
    [InlineData("MaxMeanCellWords")]
    [InlineData("MaxRowSpacingVariation")]
    [InlineData("MinAlignedFraction")]
    [InlineData("MinListItems")]
    [InlineData("MaxListItemSpacingRatio")]
    [InlineData("MaxRulingThicknessRatio")]
    [InlineData("MinRulingLengthRatio")]
    [InlineData("MinRuledColumns")]
    [InlineData("MaxRowSpacingRatio")]
    [InlineData("AlignmentToleranceRatio")]
    [InlineData("MaxListLineSpacingRatio")]
    [InlineData("RegionDetection")]
    public void PdfKitLayout_GeometricRegions_InvalidOptions_Throw(string option)
    {
        // Arrange: one option out of its range
        var geometric = PdfGeometricRegionOptions.Default;
        var options = new PdfLayoutOptions();
        switch (option)
        {
            case "RulingToleranceRatio": geometric = geometric with { RulingToleranceRatio = 0 }; break;
            case "MaxRulings": geometric = geometric with { MaxRulings = 0 }; break;
            case "MaxGridCells": geometric = geometric with { MaxGridCells = 0 }; break;
            case "MinRuledRows": geometric = geometric with { MinRuledRows = 0 }; break;
            case "MinRuledFraction": geometric = geometric with { MinRuledFraction = 1.5 }; break;
            case "WhitespaceMinRows": geometric = geometric with { WhitespaceMinRows = 1 }; break;
            case "WhitespaceMinColumns": geometric = geometric with { WhitespaceMinColumns = 1 }; break;
            case "MaxCellWords": geometric = geometric with { MaxCellWords = 0 }; break;
            case "MaxMeanCellWords": geometric = geometric with { MaxMeanCellWords = double.NaN }; break;
            case "MaxRowSpacingVariation": geometric = geometric with { MaxRowSpacingVariation = 0.5 }; break;
            case "MinAlignedFraction": geometric = geometric with { MinAlignedFraction = 0 }; break;
            case "MinListItems": geometric = geometric with { MinListItems = 1 }; break;
            case "MaxListItemSpacingRatio": geometric = geometric with { MaxListItemSpacingRatio = double.PositiveInfinity }; break;
            case "MaxRulingThicknessRatio": geometric = geometric with { MaxRulingThicknessRatio = -1 }; break;
            case "MinRulingLengthRatio": geometric = geometric with { MinRulingLengthRatio = 0 }; break;
            case "MinRuledColumns": geometric = geometric with { MinRuledColumns = 0 }; break;
            case "MaxRowSpacingRatio": geometric = geometric with { MaxRowSpacingRatio = double.NaN }; break;
            case "AlignmentToleranceRatio": geometric = geometric with { AlignmentToleranceRatio = 0 }; break;
            case "MaxListLineSpacingRatio": geometric = geometric with { MaxListLineSpacingRatio = -0.5 }; break;
            default: options = options with { RegionDetection = (PdfLayoutRegionDetection)99 }; break;
        }

        using var document = LayoutTestDocuments.Build(content => content.TextLines(PdfStandardFont.Helvetica, 10, 72, 700, 12, "text"));

        // Act / Assert: the analysis rejects the option by name, whatever the detection mode
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, options with { GeometricRegions = geometric }, TestContext.Current.CancellationToken));
        Assert.Equal(option, thrown.ParamName);
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { GeometricRegions = null! }, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that the pass that reads the paths of a page stops for a cancelled token.
    /// </summary>
    [Fact]
    public void PdfKitLayout_GeometricRegions_CancelledToken_Throws()
    {
        // Arrange: a document with a ruled table and a token that is already cancelled
        using var document = LayoutTestDocuments.Build(content => content.RuledTable(0, 700));
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert
        Assert.Throws<OperationCanceledException>(() => PdfLayoutAnalyzer.Analyze(document, RegionTestPages.Geometric, source.Token));
        Assert.Throws<OperationCanceledException>(() => RulingCollector.Collect(document.Pages[0], 100, null, source.Token));
    }

    /// <summary>
    ///     Proves what a text must look like to be a geometric list: lines of one kind of label, set apart from the text
    ///     and no further apart than the spacing limit give a list with the confidence of a regular list; mixed labels,
    ///     lines further apart than the limit, and a label glued to its text do not, and raising the limit finds the list
    ///     the default misses.
    /// </summary>
    [Fact]
    public void PdfKitLayout_GeometricRegions_ListInputContract_LabelsKindSpacingAndSeparation()
    {
        // Arrange: three numbered lines 18 points apart (1.5 times the 12 point font), the same lines 40 points apart
        // (3.3 times), a bullet followed by numbers 40 points apart as a reader might draw it, and labels glued to text
        string[] steps = ["Open the file", "Read the pages", "Close the file"];
        var spacedLoosely = new PdfLayoutOptions { RegionDetection = PdfLayoutRegionDetection.TaggedThenGeometric, GeometricRegions = PdfGeometricRegionOptions.Default with { MaxListItemSpacingRatio = 4.0 } };

        // Act
        var regular = RegionTestPages.Analyze(content => ListLines(content, 12, 18, ["1.", "2.", "3."], steps));
        var spread = RegionTestPages.Analyze(content => ListLines(content, 12, 40, ["1.", "2.", "3."], steps));
        var raised = RegionTestPages.Analyze(content => ListLines(content, 12, 40, ["1.", "2.", "3."], steps), spacedLoosely);
        var mixed = RegionTestPages.Analyze(content => ListLines(content, 11, 40, ["\u2022", "2.", "3."], steps));
        var mixedRaised = RegionTestPages.Analyze(content => ListLines(content, 11, 40, ["\u2022", "2.", "3."], steps), spacedLoosely);
        var glued = RegionTestPages.Analyze(content => ListLines(content, 12, 18, ["1.", "2.", "3."], steps, glue: true));

        // Assert: the regular numbered lines are a list of the highest confidence a list has
        var list = Assert.IsType<PdfLayoutList>(Assert.Single(regular.Regions));
        Assert.Equal((PdfLayoutSource.Geometry, "Decimal", 3), (list.Source, list.ListNumbering.Value, list.ItemCount));
        Assert.Equal(0.9, list.Confidence, 6);
        Assert.Equal(["1.", "2.", "3."], list.ListItems.Select(item => item.LabelText));
        Assert.Equal(steps, list.ListItems.Select(item => item.BodyText));

        // Assert: lines further apart than the limit are no list until the limit is raised
        Assert.Empty(spread.Regions);
        Assert.Equal(3, Assert.IsType<PdfLayoutList>(Assert.Single(raised.Regions)).ItemCount);

        // Assert: a bullet and numbers are not one list, so the bullet alone is not a list; with the spacing raised the
        // numbers are a list of two items
        Assert.Empty(mixed.Regions);
        Assert.Equal(["2.", "3."], Assert.IsType<PdfLayoutList>(Assert.Single(mixedRaised.Regions)).ListItems.Select(item => item.LabelText));

        // Assert: a label glued to its text is one word and no label
        Assert.Empty(glued.Regions);
    }

    /// <summary>
    ///     Draws lines of 'label text', one per item, at one left edge.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="size">The font size.</param>
    /// <param name="spacing">The distance between the baselines.</param>
    /// <param name="labels">The labels.</param>
    /// <param name="texts">The texts.</param>
    /// <param name="glue">Whether the label and the text are one word.</param>
    private static void ListLines(PdfContentBuilder content, double size, double spacing, string[] labels, string[] texts, bool glue = false)
    {
        for (var index = 0; index < labels.Length; index++)
        {
            var line = glue ? labels[index] + texts[index] : $"{labels[index]} {texts[index]}";
            content.BeginText().SetFont(PdfStandardFont.Helvetica, size).MoveText(72, 700 - (index * spacing)).ShowText(line).EndText();
        }
    }

    /// <summary>
    ///     Draws a page with a ruled table, a table of aligned columns, and a bulleted list, far enough apart to be
    ///     three regions.
    /// </summary>
    /// <param name="content">The content builder.</param>
    private static void DrawEveryRegion(PdfContentBuilder content) => content
        .RuledTable(0, 740)
        .Columns(600, 14, [72, 220, 330], [["Part", "Quantity", "Price"], ["Bolt", "12", "0.40"], ["Washer", "300", "0.05"], ["Nut", "8", "0.12"]])
        .TextLines(PdfStandardFont.Helvetica, 10, 72, 450, 12, "\u2022 First point", "\u2022 Second point", "\u2022 Third point");
}
