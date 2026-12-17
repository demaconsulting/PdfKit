using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for the structured regions of tagged pages: tables with rows, cells, spans, and header flags, tables
///     that continue across pages, and lists with labels, bodies, and nested lists.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     Proves that a tagged table is reported as one region with its caption, header row, spans from the table
    ///     attributes and from an attribute class, header scope and identifiers, and grid columns, without changing the
    ///     page's items.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Regions_TaggedTable_RowsCellsSpansAndHeaders()
    {
        // Arrange: a table with a caption, a header row of two TH cells (one with a column scope and an identifier), a
        // body whose first cell spans two rows (by an attribute class), a cell that names its header, and a last row
        // whose only cell spans both columns
        using var built = PdfDocument.Create();
        var structure = built.StructureBuilder;
        structure.DefineClass("Tall", new PdfName("Table"), new Dictionary<PdfName, PdfObject> { [new PdfName("RowSpan")] = new PdfInteger(2) });
        var content = built.AddPage(PdfPageSize.A4).BeginContent();
        using (var table = structure.BeginElement(PdfStandardStructureType.Table))
        {
            table.TableSummary = "Sales by region";
            using (var caption = table.BeginChild(PdfStandardStructureType.Caption))
            using (content.Tag(caption))
            {
                Text(content, 72, 780, "Sales");
            }

            using (var head = table.BeginChild(PdfStandardStructureType.THead))
            using (var row = head.BeginChild(PdfStandardStructureType.TR))
            {
                Cell(content, row, PdfStandardStructureType.TH, 72, 740, "Region", cell =>
                {
                    cell.Id = "h-region";
                    cell.TableScope = PdfStructureTableScope.Column;
                });
                Cell(content, row, PdfStandardStructureType.TH, 200, 740, "Q1", cell => cell.Id = "h-q1");
            }

            using var body = table.BeginChild(PdfStandardStructureType.TBody);
            using (var row = body.BeginChild(PdfStandardStructureType.TR))
            {
                Cell(content, row, PdfStandardStructureType.TD, 72, 700, "North", cell => cell.AddClass("Tall"));
                Cell(content, row, PdfStandardStructureType.TD, 200, 700, "10", cell => cell.SetTableHeaders(["h-q1"]));
            }

            using (var row = body.BeginChild(PdfStandardStructureType.TR))
            {
                Cell(content, row, PdfStandardStructureType.TD, 200, 680, "20");
            }

            using var last = body.BeginChild(PdfStandardStructureType.TR);
            Cell(content, last, PdfStandardStructureType.TD, 72, 660, "Total", cell => cell.SetCellSpan(1, 2));
        }

        content.Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: analyze with regions (the default), without them, and by geometry
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var without = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { StructuredRegions = false }, TestContext.Current.CancellationToken);
        var geometry = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Mode = PdfLayoutMode.Geometry }, TestContext.Current.CancellationToken);

        // Assert: one table region whose items are all the page's items, in reading order, and the items are unchanged
        var page = Assert.Single(layout.Pages);
        Assert.Equal(PdfLayoutSource.Structure, page.Source);
        var table1 = Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions));
        Assert.Equal(PdfLayoutRegionKind.Table, table1.Kind);
        Assert.Equal(["Sales", "Region", "Q1", "North", "10", "20", "Total"], page.Blocks.Select(block => block.Text));
        Assert.Equal(page.Items, table1.ContentItems);
        Assert.Equal(0, table1.FirstItemIndex);
        Assert.All(page.Items, item => Assert.Same(table1, page.GetRegionOf(item)));
        Assert.Equal(without.Pages[0].Blocks.Select(block => block.Text), page.Blocks.Select(block => block.Text));
        Assert.Equal((0, 0), (table1.FirstPageIndex, table1.LastPageIndex));
        Assert.NotNull(table1.StructureElementId);
        Assert.False(string.IsNullOrEmpty(table1.StructurePath));

        // Assert: the caption, the summary, and the shape of the table
        Assert.Equal(("Sales", "Sales by region"), (table1.CaptionText, table1.Summary));
        Assert.Equal("Sales", Assert.Single(table1.CaptionBlocks).Text);
        Assert.Equal(PdfLayoutSource.Structure, table1.CaptionSource);
        Assert.Equal((4, 4, 2), (table1.Rows.Count, table1.RowCount, table1.ColumnCount));
        Assert.Equal([0, 1, 2, 3], table1.Rows.Select(row => row.Index));
        Assert.Equal(["THead", "TBody", "TBody", "TBody"], table1.Rows.Select(row => row.Section!.Value));
        Assert.Equal([true, false, false, false], table1.Rows.Select(row => row.IsHeader));

        // Assert: header cells with scope and identifier
        var head1 = table1.Rows[0].Cells;
        Assert.Equal(["Region", "Q1"], head1.Select(cell => cell.Text));
        Assert.All(head1, cell => Assert.True(cell is { IsHeaderCell: true, IsInHead: true, IsHeader: true }));
        Assert.Equal(("Column", "h-region", "h-q1"), (head1[0].Scope!.Value, head1[0].Id, head1[1].Id));
        Assert.Null(head1[1].Scope);

        // Assert: the tall cell (class attributes) pushes the next row's cell right, headers are named, the last cell spans
        var north = table1.Rows[1].Cells[0];
        Assert.Equal(("North", 0, 2, 1, false), (north.Text, north.Column, north.RowSpan, north.ColSpan, north.IsHeader));
        Assert.Equal(["h-q1"], table1.Rows[1].Cells[1].HeaderIds);
        Assert.Same(head1[1], table1.FindCellById("h-q1"));
        Assert.Null(table1.FindCellById("missing"));
        var twenty = Assert.Single(table1.Rows[2].Cells);
        Assert.Equal(("20", 1), (twenty.Text, twenty.Column));
        var total = Assert.Single(table1.Rows[3].Cells);
        Assert.Equal(("Total", 0, 1, 2), (total.Text, total.Column, total.RowSpan, total.ColSpan));
        Assert.Equal([72.0, 200.0], table1.Rows[1].Cells.Select(cell => Math.Round(cell.DisplayBounds!.Value.X)));
        Assert.Equal("table 4 rows of 4 (2 columns)", table1.ToString());
        Assert.Equal("Total", total.ToString());
        Assert.Equal("row 3 (1 cells)", table1.Rows[3].ToString());
        Assert.True(table1.DisplayBounds.Y < table1.Rows[0].DisplayBounds!.Value.Y + 1 && table1.DisplayBounds.Bottom > table1.Rows[3].DisplayBounds!.Value.Y);
        Assert.Throws<ArgumentNullException>(() => table1.FindCellById(null!));
        Assert.Throws<ArgumentNullException>(() => page.GetRegionOf(null!));

        // Assert: no regions when switched off or on a page laid out by geometry
        Assert.Empty(without.Pages[0].Regions);
        Assert.Empty(geometry.Pages[0].Regions);
        Assert.Null(without.Pages[0].GetRegionOf(without.Pages[0].Items[0]));
    }

    /// <summary>
    ///     Proves that a table that continues on a second page is reported on each page with that page's rows, the same
    ///     element identifier and path, and the position of each row in the whole table, so the parts can be joined.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Regions_TableAcrossTwoPages_JoinedByElementIdentity()
    {
        // Arrange: one table with two rows on the first page and one on the second
        using var built = PdfDocument.Create();
        var structure = built.StructureBuilder;
        var contents = new[] { built.AddPage(PdfPageSize.A4).BeginContent(), built.AddPage(PdfPageSize.A4).BeginContent() };
        using (var table = structure.BeginElement(PdfStandardStructureType.Table))
        {
            var rows = new[] { (0, 700.0, "Row 1"), (0, 680.0, "Row 2"), (1, 700.0, "Row 3") };
            foreach (var (pageIndex, y, label) in rows)
            {
                using var row = table.BeginChild(PdfStandardStructureType.TR);
                Cell(contents[pageIndex], row, PdfStandardStructureType.TD, 72, y, label);
                Cell(contents[pageIndex], row, PdfStandardStructureType.TD, 200, y, label + " value");
            }
        }

        foreach (var content in contents)
        {
            content.Finish();
        }

        using var document = PdfDocument.Open(built.ToArray());

        // Act: analyze the whole document, and the second page alone
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var alone = PdfLayoutAnalyzer.AnalyzePage(document, 1, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: each page has its own rows of the same table
        var first = Assert.IsType<PdfLayoutTable>(Assert.Single(layout.Pages[0].Regions));
        var second = Assert.IsType<PdfLayoutTable>(Assert.Single(layout.Pages[1].Regions));
        Assert.Equal(["Row 1", "Row 2"], first.Rows.Select(row => row.Cells[0].Text));
        Assert.Equal(["Row 3"], second.Rows.Select(row => row.Cells[0].Text));
        Assert.Equal([0, 1], first.Rows.Select(row => row.Index));
        Assert.Equal([2], second.Rows.Select(row => row.Index));
        Assert.Equal((3, 3), (first.RowCount, second.RowCount));

        // Assert: the parts carry the same identity and page range, also when the page is analyzed alone
        Assert.NotNull(first.StructureElementId);
        Assert.Equal(first.StructureElementId, second.StructureElementId);
        Assert.Equal(first.StructurePath, second.StructurePath);
        Assert.Equal((0, 1, 0, 1), (first.FirstPageIndex, first.LastPageIndex, second.FirstPageIndex, second.LastPageIndex));
        var single = Assert.IsType<PdfLayoutTable>(Assert.Single(alone.Regions));
        Assert.Equal((first.StructureElementId, first.StructurePath), (single.StructureElementId, single.StructurePath));
        // Assert: a page analyzed alone reads only its own part of the structure, so positions count what that reading holds
        Assert.Equal(("Row 3", 1, 1), (Assert.Single(single.Rows).Cells[0].Text, single.RowCount, single.FirstPageIndex));
    }

    /// <summary>
    ///     Proves that a list is reported with labels and bodies, its numbering, and a nested list inside the second
    ///     item, whose text is not part of that item's body.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Regions_NestedList_LabelsBodiesAndNestedRegion()
    {
        // Arrange: a decimal list of two items; the second has a paragraph body and a bulleted list of two items
        using var built = PdfDocument.Create();
        var structure = built.StructureBuilder;
        var content = built.AddPage(PdfPageSize.A4).BeginContent();
        using (var list = structure.BeginElement(PdfStandardStructureType.L))
        {
            list.ListNumbering = PdfStructureListNumbering.Decimal;
            using (var item = list.BeginChild(PdfStandardStructureType.LI))
            {
                Part(content, item, PdfStandardStructureType.Lbl, 72, 700, "1.");
                Part(content, item, PdfStandardStructureType.LBody, 100, 700, "First");
            }

            using (var item = list.BeginChild(PdfStandardStructureType.LI))
            {
                Part(content, item, PdfStandardStructureType.Lbl, 72, 680, "2.");
                using var body = item.BeginChild(PdfStandardStructureType.LBody);
                Part(content, body, PdfStandardStructureType.P, 100, 680, "Second");
                using var nested = body.BeginChild(PdfStandardStructureType.L);
                nested.ListNumbering = PdfStructureListNumbering.Disc;
                foreach (var (y, text) in new[] { (660.0, "Sub a"), (640.0, "Sub b") })
                {
                    using var subItem = nested.BeginChild(PdfStandardStructureType.LI);
                    Part(content, subItem, PdfStandardStructureType.Lbl, 100, y, "-");
                    Part(content, subItem, PdfStandardStructureType.LBody, 120, y, text);
                }
            }
        }

        content.Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: analyze the document
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages);

        // Assert: one outer list with all eight blocks, in reading order, and its numbering
        var list1 = Assert.IsType<PdfLayoutList>(Assert.Single(page.Regions));
        Assert.Equal(PdfLayoutRegionKind.List, list1.Kind);
        Assert.Equal(["1.", "First", "2.", "Second", "-", "Sub a", "-", "Sub b"], page.Blocks.Select(block => block.Text));
        Assert.Equal(page.Items, list1.ContentItems);
        Assert.Equal(("Decimal", 2, 2), (list1.ListNumbering.Value, list1.ListItems.Count, list1.ItemCount));
        Assert.All(page.Items, item => Assert.Same(list1, page.GetRegionOf(item)));

        // Assert: the first item has a label and a body only
        var first = list1.ListItems[0];
        Assert.Equal(("1.", "First", "1. First"), (first.LabelText, first.BodyText, first.ToString()));
        Assert.Empty(first.Regions);
        Assert.Equal(0, first.Index);

        // Assert: the second item's body is its paragraph; the nested list is its region and not part of the body
        var second = list1.ListItems[1];
        Assert.Equal(("2.", "Second"), (second.LabelText, second.BodyText));
        Assert.Equal(["Second"], second.BodyBlocks.Select(block => block.Text));
        Assert.Equal(["P"], second.BodyItems.Select(item => item.StructureType!.Value));
        var nestedList = Assert.IsType<PdfLayoutList>(Assert.Single(second.Regions));
        Assert.Equal(("Disc", 2), (nestedList.ListNumbering.Value, nestedList.ListItems.Count));
        Assert.Equal([("-", "Sub a"), ("-", "Sub b")], nestedList.ListItems.Select(item => (item.LabelText!, item.BodyText)));
        Assert.Equal([0, 1], nestedList.ListItems.Select(item => item.Index));
        Assert.Equal(4, nestedList.ContentItems.Count);
        Assert.True(second.DisplayBounds.Bottom > nestedList.DisplayBounds.Y);
        Assert.Equal("list 2 items of 2 (Decimal)", list1.ToString());
    }

    /// <summary>
    ///     Proves that a list inside a table cell is the cell's region, that its items are in the table's items but not
    ///     in the cell's own, and that a list written without list item elements (a nestedList list directly in a list)
    ///     becomes an item of its own.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Regions_ListInTableCellAndListInList_NestedRegions()
    {
        // Arrange: a table whose cell has a paragraph and a list, and a list that holds a list directly
        using var built = PdfDocument.Create();
        var structure = built.StructureBuilder;
        var content = built.AddPage(PdfPageSize.A4).BeginContent();
        using (var table = structure.BeginElement(PdfStandardStructureType.Table))
        {
            using var row = table.BeginChild(PdfStandardStructureType.TR);
            using var cell = row.BeginChild(PdfStandardStructureType.TD);
            Part(content, cell, PdfStandardStructureType.P, 72, 700, "Intro");
            using var inner = cell.BeginChild(PdfStandardStructureType.L);
            using var item = inner.BeginChild(PdfStandardStructureType.LI);
            Part(content, item, PdfStandardStructureType.LBody, 72, 680, "In cell");
        }

        using (var outer = structure.BeginElement(PdfStandardStructureType.L))
        {
            using (var item = outer.BeginChild(PdfStandardStructureType.LI))
            {
                Part(content, item, PdfStandardStructureType.LBody, 72, 600, "Top");
            }

            using var direct = outer.BeginChild(PdfStandardStructureType.L);
            using var directItem = direct.BeginChild(PdfStandardStructureType.LI);
            Part(content, directItem, PdfStandardStructureType.LBody, 90, 580, "Direct");
        }

        content.Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: analyze the document
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages);

        // Assert: two outer regions in reading order, a table and a list
        Assert.Equal([PdfLayoutRegionKind.Table, PdfLayoutRegionKind.List], page.Regions.Select(region => region.Kind));
        Assert.True(page.Regions[0].FirstItemIndex < page.Regions[1].FirstItemIndex);

        // Assert: the cell's own content is the paragraph; the list is its region and still in the table's items
        var table1 = Assert.IsType<PdfLayoutTable>(page.Regions[0]);
        var cell1 = Assert.Single(Assert.Single(table1.Rows).Cells);
        Assert.Equal("Intro", cell1.Text);
        var inner1 = Assert.IsType<PdfLayoutList>(Assert.Single(cell1.Regions));
        Assert.Equal("In cell", Assert.Single(inner1.ListItems).BodyText);
        Assert.Equal(["Intro", "In cell"], table1.ContentItems.OfType<PdfLayoutBlock>().Select(block => block.Text));
        Assert.Same(table1, page.GetRegionOf(inner1.ContentItems[0]));
        Assert.True(cell1.DisplayBounds!.Value.Bottom >= inner1.DisplayBounds.Bottom);

        // Assert: the list written directly in a list is an item with no label and no body, holding the nestedList list
        var outer1 = Assert.IsType<PdfLayoutList>(page.Regions[1]);
        Assert.Equal((2, 2), (outer1.ListItems.Count, outer1.ItemCount));
        Assert.Equal(("Top", null), (outer1.ListItems[0].BodyText, outer1.ListItems[0].LabelText));
        var holder = outer1.ListItems[1];
        Assert.Equal((string.Empty, null), (holder.BodyText, holder.LabelText));
        Assert.Equal("Direct", Assert.Single(Assert.IsType<PdfLayoutList>(Assert.Single(holder.Regions)).ListItems).BodyText);
    }

    /// <summary>
    ///     Proves that a table and a list written with the structure builder the way its documentation shows (a document
    ///     element, a head and body section, labels and bodies) are reported by the default options and by the tagged and
    ///     geometric mode, and that the geometric-only mode and the switch of the structured regions leave the regions
    ///     empty while the blocks are still read.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Regions_BuilderTableAndList_ReportedUnlessGeometricOnlyOrSwitchedOff()
    {
        // Arrange: a tagged table of three rows and two columns, with a header row, and a decimal list of two items
        using var document = PdfDocument.Create();
        BuildTableAndList(document);
        var token = TestContext.Current.CancellationToken;

        // Act: analyze with the defaults, with tagged and geometric regions, with geometric regions only, and with the
        // tagged regions switched off
        var byDefault = PdfLayoutAnalyzer.AnalyzePage(document, 0, null, token);
        var both = PdfLayoutAnalyzer.AnalyzePage(document, 0, new PdfLayoutOptions { RegionDetection = PdfLayoutRegionDetection.TaggedThenGeometric }, token);
        var geometricOnly = PdfLayoutAnalyzer.AnalyzePage(document, 0, new PdfLayoutOptions { RegionDetection = PdfLayoutRegionDetection.Geometric }, token);
        var switchedOff = PdfLayoutAnalyzer.AnalyzePage(document, 0, new PdfLayoutOptions { StructuredRegions = false }, token);

        // Assert: the default page is laid out from its tags and reports the table with its rows and cells ...
        Assert.Equal(PdfLayoutSource.Structure, byDefault.Source);
        Assert.Equal(2, byDefault.Regions.Count);
        var table = Assert.IsType<PdfLayoutTable>(byDefault.Regions[0]);
        Assert.Equal((3, 2, PdfLayoutSource.Structure, 1.0), (table.RowCount, table.ColumnCount, table.Source, table.Confidence));
        Assert.Equal([true, false, false], table.Rows.Select(row => row.IsHeader));
        Assert.Equal(["Item|Quantity", "Bolts|120", "Nuts|80"], table.Rows.Select(row => string.Join('|', row.Cells.Select(cell => cell.Text))));
        Assert.Equal([0, 1], table.Rows[1].Cells.Select(cell => cell.Column));

        // Assert: ... and the list with its numbering, labels, and bodies
        var list = Assert.IsType<PdfLayoutList>(byDefault.Regions[1]);
        Assert.Equal(("Decimal", 2), (list.ListNumbering.Value, list.ItemCount));
        Assert.Equal(["1.", "2."], list.ListItems.Select(item => item.LabelText));
        Assert.Equal(["Check the parts", "Count the parts"], list.ListItems.Select(item => item.BodyText));

        // Assert: the mode that adds geometric regions reports the same regions
        Assert.Equal(PdfLayoutSource.Structure, both.Source);
        Assert.Equal([PdfLayoutRegionKind.Table, PdfLayoutRegionKind.List], both.Regions.Select(region => region.Kind));

        // Assert: the geometric-only mode and the switch report none, and the blocks are read the same way
        Assert.Equal(PdfLayoutSource.Structure, geometricOnly.Source);
        Assert.Empty(geometricOnly.Regions);
        Assert.Empty(switchedOff.Regions);
        Assert.Equal(10, byDefault.Blocks.Count);
        Assert.Equal(byDefault.Blocks.Select(block => block.Text), geometricOnly.Blocks.Select(block => block.Text));
    }

    /// <summary>
    ///     Proves that a page whose tags cover little of its text, and a page analyzed by geometry, are laid out by
    ///     geometry and report no tagged region, although the table is tagged.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Regions_TagsCoverLittleOfThePage_GeometryPageHasNoTaggedRegions()
    {
        // Arrange: a tagged table of one row and a long paragraph that no element tags
        using var untagged = PdfDocument.Create();
        var structure = untagged.StructureBuilder;
        var content = untagged.AddPage(PdfPageSize.Letter).BeginContent();
        var root = structure.BeginElement(PdfStandardStructureType.Document);
        var table = structure.BeginElement(PdfStandardStructureType.Table, root);
        var row = structure.BeginElement(PdfStandardStructureType.TR, table);
        foreach (var (text, x) in new[] { ("A", 72.0), ("B", 200.0) })
        {
            var cell = structure.BeginElement(PdfStandardStructureType.TD, row);
            using (content.Tag(cell))
            {
                Text(content, x, 700, text);
            }

            cell.End();
        }

        row.End();
        table.End();
        root.End();
        Text(content, 72, 600, "This paragraph is not tagged by any element of the structure, so the tags cover only a small part of the page.");
        content.Finish();

        // Arrange: a page that is fully tagged, analyzed by geometry
        using var tagged = PdfDocument.Create();
        BuildTableAndList(tagged);
        var token = TestContext.Current.CancellationToken;

        // Act
        var partly = PdfLayoutAnalyzer.AnalyzePage(untagged, 0, null, token);
        var forced = PdfLayoutAnalyzer.AnalyzePage(tagged, 0, new PdfLayoutOptions { Mode = PdfLayoutMode.Geometry }, token);

        // Assert: both are laid out by geometry and have no tagged region
        Assert.Equal(PdfLayoutSource.Geometry, partly.Source);
        Assert.Empty(partly.Regions);
        Assert.Equal(PdfLayoutSource.Geometry, forced.Source);
        Assert.Empty(forced.Regions);
    }

    /// <summary>
    ///     Proves that an element between a table and its rows is not looked through, and that text tagged on a row
    ///     instead of on its cells gives no cell: the table is reported without rows or cells, and the blocks are read.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Regions_ShapeTheReaderDoesNotKnow_TableWithoutRowsOrCells()
    {
        // Arrange: a first table whose row is inside a Div, and a second whose text is tagged on the row itself
        using var document = PdfDocument.Create();
        var structure = document.StructureBuilder;
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();
        var root = structure.BeginElement(PdfStandardStructureType.Document);
        var inDiv = structure.BeginElement(PdfStandardStructureType.Table, root);
        var div = structure.BeginElement(PdfStandardStructureType.Div, inDiv);
        var divRow = structure.BeginElement(PdfStandardStructureType.TR, div);
        var divCell = structure.BeginElement(PdfStandardStructureType.TD, divRow);
        using (content.Tag(divCell))
        {
            Text(content, 72, 700, "In a div");
        }

        divCell.End();
        divRow.End();
        div.End();
        inDiv.End();
        var onRow = structure.BeginElement(PdfStandardStructureType.Table, root);
        var tagRow = structure.BeginElement(PdfStandardStructureType.TR, onRow);
        using (content.Tag(tagRow))
        {
            Text(content, 72, 600, "On a row");
        }

        tagRow.End();
        onRow.End();
        root.End();
        content.Finish();

        // Act
        var page = PdfLayoutAnalyzer.AnalyzePage(document, 0, null, TestContext.Current.CancellationToken);

        // Assert: both tables are regions of the page, the first without rows, the second with a row without cells
        Assert.Equal(PdfLayoutSource.Structure, page.Source);
        Assert.Equal(2, page.Regions.Count);
        var first = Assert.IsType<PdfLayoutTable>(page.Regions[0]);
        Assert.Empty(first.Rows);
        var second = Assert.IsType<PdfLayoutTable>(page.Regions[1]);
        Assert.Empty(Assert.Single(second.Rows).Cells);
        Assert.Equal(["In a div", "On a row"], page.Blocks.Select(block => block.Text));
    }

    /// <summary>
    ///     Writes a tagged page with a table of a header row and two data rows, and a decimal list of two items, with the
    ///     structure builder as the documentation shows.
    /// </summary>
    /// <param name="document">The document to add the page to.</param>
    private static void BuildTableAndList(PdfDocument document)
    {
        var structure = document.StructureBuilder;
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();
        var root = structure.BeginElement(PdfStandardStructureType.Document);

        // The table: a head section and a body section, each with rows of cells whose text is tagged
        var table = structure.BeginElement(PdfStandardStructureType.Table, root);
        string[][] rows = [["Item", "Quantity"], ["Bolts", "120"], ["Nuts", "80"]];
        for (var r = 0; r < rows.Length; r++)
        {
            var section = structure.BeginElement(r == 0 ? PdfStandardStructureType.THead : PdfStandardStructureType.TBody, table);
            var row = structure.BeginElement(PdfStandardStructureType.TR, section);
            for (var c = 0; c < 2; c++)
            {
                var cell = structure.BeginElement(r == 0 ? PdfStandardStructureType.TH : PdfStandardStructureType.TD, row);
                using (content.Tag(cell))
                {
                    Text(content, 72 + (c * 150), 700 - (r * 20), rows[r][c]);
                }

                cell.End();
            }

            row.End();
            section.End();
        }

        table.End();

        // The list: items with a label and a body whose text is tagged
        var list = structure.BeginElement(PdfStandardStructureType.L, root);
        list.ListNumbering = PdfStructureListNumbering.Decimal;
        string[] bodies = ["Check the parts", "Count the parts"];
        for (var i = 0; i < bodies.Length; i++)
        {
            var item = structure.BeginElement(PdfStandardStructureType.LI, list);
            var label = structure.BeginElement(PdfStandardStructureType.Lbl, item);
            using (content.Tag(label))
            {
                Text(content, 72, 600 - (i * 20), $"{i + 1}.");
            }

            label.End();
            var body = structure.BeginElement(PdfStandardStructureType.LBody, item);
            using (content.Tag(body))
            {
                Text(content, 90, 600 - (i * 20), bodies[i]);
            }

            body.End();
            item.End();
        }

        list.End();
        root.End();
        content.Finish();
    }

    /// <summary>
    ///     Draws the text of a table cell and tags it with a new cell element of a row.
    /// </summary>
    /// <param name="content">The content builder of the page.</param>
    /// <param name="row">The row element.</param>
    /// <param name="type">The cell type, <c>TH</c> or <c>TD</c>.</param>
    /// <param name="x">The horizontal position.</param>
    /// <param name="y">The vertical position.</param>
    /// <param name="text">The text.</param>
    /// <param name="setup">Sets attributes of the cell element, or null.</param>
    private static void Cell(
        PdfContentBuilder content,
        PdfStructureElementBuilder row,
        PdfStandardStructureType type,
        double x,
        double y,
        string text,
        Action<PdfStructureElementBuilder>? setup = null)
    {
        using var cell = row.BeginChild(type);
        setup?.Invoke(cell);
        using (content.Tag(cell))
        {
            Text(content, x, y, text);
        }
    }

    /// <summary>
    ///     Draws a line of text and tags it with a new child element of a parent.
    /// </summary>
    /// <param name="content">The content builder of the page.</param>
    /// <param name="parent">The parent element.</param>
    /// <param name="type">The child type.</param>
    /// <param name="x">The horizontal position.</param>
    /// <param name="y">The vertical position.</param>
    /// <param name="text">The text.</param>
    private static void Part(PdfContentBuilder content, PdfStructureElementBuilder parent, PdfStandardStructureType type, double x, double y, string text) =>
        Cell(content, parent, type, x, y, text);
}
