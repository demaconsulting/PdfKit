using DemaConsulting.PdfKit.Layout.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the StructureLayout unit: <see cref="StructureLayout"/>, <see cref="StructurePage"/>, and
///     <see cref="LayoutSettings"/>.
/// </summary>
/// <remarks>
///     Tagged pages are built with the PdfKitCore content builder and an adapted structure builder, saved, reopened,
///     and read with <see cref="PdfLogicalStructure"/> (artifacts included), the unit's documented PdfKitCore
///     dependency; grouping and ordering come from the geometric units of PdfKitLayout, also documented dependencies.
/// </remarks>
public class StructureLayoutTests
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
    ///     Proves that a paragraph with an inline span is one block whose lines follow the logical order, even when
    ///     the second part is drawn above the first.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_ParagraphWithInlineSpan_OneBlockInLogicalOrder()
    {
        // Arrange: a P of "Second part" (drawn lower) then a Span of "comes first" drawn above it, listed in that
        // order
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("Span", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "comes after"))
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 688, Leading, "Logical start"))
                .Finish();
            var paragraph = structure.Element(null, "P", pages[0]);
            structure.Mcid(paragraph, 0);
            structure.Mcid(structure.Element(paragraph, "Span"), 1);
        });

        // Act: lay out the page
        var page = Layout(document);

        // Assert: one P block, read in logical order
        var block = Assert.IsType<PdfLayoutBlock>(Assert.Single(page.Items));
        Assert.Equal("Logical start\ncomes after", block.Text);
        Assert.Equal("P", block.StructureType!.Value);
        Assert.Equal(0, block.ReadingIndex);
        Assert.False(page.IsTruncated);
    }

    /// <summary>
    ///     Proves that a paragraph-like element with block-level children (a table cell holding paragraphs) is walked
    ///     as a container, its paragraphs becoming blocks of their own.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_CellWithParagraphs_ParagraphBlocks()
    {
        // Arrange: a TD holding two P elements
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "First paragraph"))
                .Tagged("P", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 660, Leading, "Second paragraph"))
                .Finish();
            var cell = structure.Element(structure.Element(structure.Element(null, "Table", pages[0]), "TR"), "TD");
            structure.Mcid(structure.Element(cell, "P"), 0);
            structure.Mcid(structure.Element(cell, "P"), 1);
        });

        // Act: lay out the page
        var page = Layout(document);

        // Assert: two P blocks, the cell being a container
        Assert.Equal(["First paragraph", "Second paragraph"], page.Items.OfType<PdfLayoutBlock>().Select(block => block.Text));
        Assert.All(page.Items, item => Assert.Equal("P", item.StructureType!.Value));
    }

    /// <summary>
    ///     Proves that text directly under a container becomes one block per contiguous run, with the container's type,
    ///     around the container's child elements.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_ContainerText_RunsWithContainerType()
    {
        // Arrange: a Div with text, a child P, and more text
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("Div", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Loose text one"))
                .Tagged("P", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 660, Leading, "A paragraph"))
                .Tagged("Div", 2, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 620, Leading, "Loose text two"))
                .Finish();
            var division = structure.Element(null, "Div", pages[0]);
            structure.Mcid(division, 0);
            structure.Mcid(structure.Element(division, "P"), 1);
            structure.Mcid(division, 2);
        });

        // Act: lay out the page
        var page = Layout(document);

        // Assert: Div run, P, Div run
        Assert.Equal(
            [("Div", "Loose text one"), ("P", "A paragraph"), ("Div", "Loose text two")],
            page.Items.OfType<PdfLayoutBlock>().Select(block => (block.StructureType!.Value, block.Text)));
    }

    /// <summary>
    ///     Proves that a figure element becomes a figure with its image, alternate description, text, and letters; an
    ///     image under a paragraph becomes a figure after its block; and images are ignored when not included.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_FiguresAndImages_FiguresWithDescriptions()
    {
        // Arrange: a Figure with an image and a label, and a P with an inline image
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("Figure", 0, content => content.Picture(72, 500, 200, 150).TextLines(PdfStandardFont.Helvetica, 8, 80, 510, 10, "Axis"))
                .Tagged("P", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 450, Leading, "Text with an icon").Picture(200, 446, 30, 30))
                .Finish();
            var root = structure.Element(null, "Document", pages[0]);
            structure.Mcid(structure.Element(root, "Figure", entries: new PdfDictionary { ["Alt"] = PdfString.FromText("A chart") }), 0);
            structure.Mcid(structure.Element(root, "P"), 1);
        });

        // Act: lay out the page with and without images
        var page = Layout(document);
        var textOnly = Layout(document, settings: new LayoutSettings { IncludeImages = false });

        // Assert: the figure, the paragraph, and its image as a figure after it
        Assert.Equal([PdfLayoutItemKind.Figure, PdfLayoutItemKind.Block, PdfLayoutItemKind.Figure], page.Items.Select(item => item.Kind));
        var figure = Assert.IsType<PdfLayoutFigure>(page.Items[0]);
        Assert.Equal(("Figure", "A chart", "Axis"), (figure.StructureType!.Value, figure.AlternateDescription, figure.Text));
        Assert.NotNull(figure.Image);
        Assert.Equal(4, figure.Letters.Count);
        Assert.Equal((72.0, 792.0 - 650.0, 200.0), (figure.DisplayBounds.X, figure.DisplayBounds.Y, figure.DisplayBounds.Width));
        var icon = Assert.IsType<PdfLayoutFigure>(page.Items[2]);
        Assert.Equal(("P", 30.0), (icon.StructureType!.Value, icon.DisplayBounds.Width));
        Assert.Same(page.Items[1].StructureElement, icon.StructureElement);

        // Assert: without images the figure keeps its label only, and the icon is gone
        Assert.Equal([PdfLayoutItemKind.Figure, PdfLayoutItemKind.Block], textOnly.Items.Select(item => item.Kind));
        Assert.Null(((PdfLayoutFigure)textOnly.Items[0]).Image);
    }

    /// <summary>
    ///     Proves that images of different figures that sit in the same slot among the letters get distinct, ordered
    ///     page-wide content keys, rather than each figure ranking its own images from 0.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_ImagesInSeparateFigures_DistinctPageWideKeys()
    {
        // Arrange: two Figure elements, each with one image, and no letters between them
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("Figure", 0, content => content.Picture(72, 500, 100, 100))
                .Tagged("Figure", 1, content => content.Picture(300, 500, 100, 100))
                .Finish();
            var root = structure.Element(null, "Document", pages[0]);
            structure.Mcid(structure.Element(root, "Figure"), 0);
            structure.Mcid(structure.Element(root, "Figure"), 1);
        });

        // Act: lay out the page
        var page = Layout(document);

        // Assert: two figures whose keys differ, with the earlier drawn image ranked first
        var figures = page.Items.OfType<PdfLayoutFigure>().OrderBy(figure => figure.DisplayBounds.X).ToList();
        Assert.Equal(2, figures.Count);
        Assert.NotEqual(figures[0].ContentKey, figures[1].ContentKey);
        Assert.True(figures[0].ContentKey < figures[1].ContentKey);
        Assert.Equal((0, 1), (figures[0].ContentKey.Rank, figures[1].ContentKey.Rank));
    }

    /// <summary>
    ///     Proves that items carry the standard type of a role-mapped element, its heading level, and the element, and
    ///     that an element of an unknown type keeps its own type.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_Types_StandardTypeHeadingLevelAndElement()
    {
        // Arrange: a custom "Heading" type role-mapped to H2 and an unknown "Remark" type
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("Heading", 0, content => content.TextLines(PdfStandardFont.HelveticaBold, 14, 72, 720, 16, "Methods"))
                .Tagged("Remark", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 690, Leading, "A remark"))
                .Finish();
            structure.Root["RoleMap"] = new PdfDictionary { ["Heading"] = new PdfName("H2") };
            var root = structure.Element(null, "Document", pages[0]);
            structure.Mcid(structure.Element(root, "Heading"), 0);
            structure.Mcid(structure.Element(root, "Remark"), 1);
        });

        // Act: lay out the page
        var page = Layout(document);

        // Assert: H2 with level 2 and its element, and the remark under its own type
        var heading = page.Items[0];
        Assert.Equal(("H2", 2), (heading.StructureType!.Value, heading.HeadingLevel));
        Assert.Equal("Heading", heading.StructureElement!.Type.Value);
        Assert.Equal(("Remark", (int?)null), (page.Items[1].StructureType!.Value, page.Items[1].HeadingLevel));
        Assert.Equal(StructureLayout.StructureRole.Block, StructureLayout.RoleOf(heading.StructureElement));
        Assert.Equal(StructureLayout.StructureRole.Container, StructureLayout.RoleOf(page.Items[1].StructureElement!));
    }

    /// <summary>
    ///     Proves that the items follow the logical order, not the content order, while their content indexes follow
    ///     the content order.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_ContentDrawnBackwards_LogicalOrder()
    {
        // Arrange: three paragraphs listed A, B, C and drawn C, B, A
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("P", 2, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 300, Leading, "C"))
                .Tagged("P", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "B"))
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 500, Leading, "A"))
                .Finish();
            var root = structure.Element(null, "Document", pages[0]);
            for (var mcid = 0; mcid < 3; mcid++)
            {
                structure.Mcid(structure.Element(root, "P"), mcid);
            }
        });

        // Act: lay out the page
        var page = Layout(document);

        // Assert: logical order, content indexes reversed
        Assert.Equal(["A", "B", "C"], page.Items.OfType<PdfLayoutBlock>().Select(block => block.Text));
        Assert.Equal([0, 1, 2], page.Items.Select(item => item.ReadingIndex));
        Assert.Equal([2, 1, 0], page.Items.Select(item => item.ContentIndex));
    }

    /// <summary>
    ///     Proves that the content the structure misses is grouped and ordered by geometry and appended after the
    ///     structured items.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_UnreferencedContent_AppendedInGeometricOrder()
    {
        // Arrange: a tagged paragraph, then untagged text in two columns drawn right first, and an untagged image
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 300, Leading, "Tagged"))
                .TextLines(PdfStandardFont.Helvetica, Size, 320, 700, Leading, "Right column")
                .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Left column")
                .Picture(72, 450, 200, 150)
                .Finish();
            structure.Mcid(structure.Element(null, "P", pages[0]), 0);
        });

        // Act: lay out the page
        var page = Layout(document);

        // Assert: the tagged paragraph, then the missed content in reading order, without structure types
        Assert.Equal(["Tagged", "Left column", "FIGURE", "Right column"], page.Items.Select(item => (item as PdfLayoutBlock)?.Text ?? "FIGURE"));
        Assert.All(page.Items.Skip(1), item => Assert.Null(item.StructureType));
        Assert.Equal([0, 1, 2, 3], page.Items.Select(item => item.ReadingIndex));
    }

    /// <summary>
    ///     Proves that artifacts become decorations when honored and missed content otherwise.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_Artifacts_DecorationsOrMissedContent()
    {
        // Arrange: a tagged paragraph and a header artifact
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Artifact("Header", content => content.TextLines(PdfStandardFont.Helvetica, 9, 72, 760, 11, "Running head"))
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Body"))
                .Finish();
            structure.Mcid(structure.Element(null, "P", pages[0]), 0);
        });

        // Act: lay out the page honoring artifacts and not
        var honored = Layout(document);
        var ignored = Layout(document, settings: new LayoutSettings { HonorArtifacts = false });

        // Assert: a header decoration, or a missed block after the body
        var decoration = Assert.Single(honored.Decorations);
        Assert.Equal((PdfLayoutDecorationKind.Header, "Running head", true), (decoration.Kind, decoration.Text, decoration.IsArtifact));
        Assert.Equal(["Body"], honored.Items.OfType<PdfLayoutBlock>().Select(block => block.Text));
        Assert.Empty(ignored.Decorations);
        Assert.Equal(["Body", "Running head"], ignored.Items.OfType<PdfLayoutBlock>().Select(block => block.Text));
    }

    /// <summary>
    ///     Proves that an element with content on two pages contributes on each page only the content of that page.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_ElementAcrossPages_ContentOfEachPage()
    {
        // Arrange: one P continued from the first page onto the second, and a heading on the second page
        using var document = LayoutTestDocuments.BuildTagged(2, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 100, Leading, "Starts here"))
                .Finish();
            pages[1].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 740, Leading, "ends here"))
                .Tagged("H1", 1, content => content.TextLines(PdfStandardFont.HelveticaBold, 18, 72, 700, 20, "Next"))
                .Finish();
            var root = structure.Element(null, "Document");
            var paragraph = structure.Element(root, "P");
            structure.Mcr(paragraph, 0, pages[0]).Mcr(paragraph, 0, pages[1]);
            structure.Mcr(structure.Element(root, "H1"), 1, pages[1]);
        });

        // Act: lay out both pages from one reading
        var structure = PdfLogicalStructure.Read(document, new PdfLogicalReadingOptions { IncludeArtifacts = true }, TestContext.Current.CancellationToken);
        var layout = new StructureLayout(structure.Elements, new LayoutSettings());
        var first = layout.Layout(document.Pages[0], structure.Pages[0], TestContext.Current.CancellationToken);
        var second = layout.Layout(document.Pages[1], structure.Pages[1], TestContext.Current.CancellationToken);

        // Assert: each page holds its part of the paragraph only
        Assert.Equal(["Starts here"], first.Items.OfType<PdfLayoutBlock>().Select(block => block.Text));
        Assert.Equal(["ends here", "Next"], second.Items.OfType<PdfLayoutBlock>().Select(block => block.Text));
        Assert.Same(first.Items[0].StructureElement, second.Items[0].StructureElement);
    }

    /// <summary>
    ///     Proves that only the first letters in content order up to the limit are analyzed and the page is flagged.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_LetterLimit_FirstLettersKeptAndFlagged()
    {
        // Arrange: two tagged paragraphs of ten letters each, the second listed first
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "monitoring"))
                .Tagged("P", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 650, Leading, "background"))
                .Finish();
            var root = structure.Element(null, "Document", pages[0]);
            structure.Mcid(structure.Element(root, "P"), 1);
            structure.Mcid(structure.Element(root, "P"), 0);
        });

        // Act: lay out the page with a limit of 12 letters
        var page = Layout(document, settings: new LayoutSettings { MaxLetters = 12 });

        // Assert: the first 12 letters in content order, the page flagged
        Assert.True(page.IsTruncated);
        Assert.Equal(["ba", "monitoring"], page.Items.OfType<PdfLayoutBlock>().Select(block => block.Text));
    }

    /// <summary>
    ///     Proves that letters given in any order are put back into content order by their location, each once.
    /// </summary>
    [Fact]
    public void StructureLayout_InContentOrder_ShuffledLetters_ContentOrder()
    {
        // Arrange: the letters of two text operations, shuffled and with a duplicate
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "abc")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 600, Leading, "de"));
        var letters = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters;
        PdfLetter[] shuffled = [letters[4], letters[1], letters[3], letters[0], letters[2], letters[1]];

        // Act: put them in content order
        var ordered = StructureLayout.InContentOrder(shuffled, TestContext.Current.CancellationToken);

        // Assert: the extraction order, each letter once
        Assert.Equal(letters, ordered);
        Assert.True(StructureLayout.ComparePaths([1, 2], [1, 2, 0]) < 0);
        Assert.True(StructureLayout.ComparePaths([2], [1, 5]) > 0);
        Assert.Equal(0, StructureLayout.ComparePaths([3, 4], [3, 4]));
    }

    /// <summary>
    ///     Proves that laying out the same page twice gives the same items.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_SamePageTwice_IdenticalItems()
    {
        // Arrange: the tagged article of the system tests
        using var document = PdfKitLayoutTests.BuildTaggedArticle();

        // Act: lay out the page twice
        var first = Layout(document);
        var second = Layout(document);

        // Assert: the same items in the same order
        Assert.Equal(Describe(first), Describe(second));
    }

    /// <summary>
    ///     Proves that null arguments and a logical page of another page are rejected.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_InvalidArguments_Throws()
    {
        // Arrange: a two-page tagged document read with artifacts
        using var document = LayoutTestDocuments.BuildTagged(2, (pages, structure) =>
        {
            pages[0].BeginContent().Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "One")).Finish();
            pages[1].BeginContent().Finish();
            structure.Mcid(structure.Element(null, "P", pages[0]), 0);
        });
        var structure = PdfLogicalStructure.Read(document, new PdfLogicalReadingOptions { IncludeArtifacts = true }, TestContext.Current.CancellationToken);
        var layout = new StructureLayout(structure.Elements, new LayoutSettings());

        // Act / Assert: each invalid argument throws
        Assert.Throws<ArgumentNullException>(() => new StructureLayout(null!, new LayoutSettings()));
        Assert.Throws<ArgumentNullException>(() => new StructureLayout(structure.Elements, null!));
        Assert.Throws<ArgumentNullException>(() => new StructureLayout([null!], new LayoutSettings()));
        Assert.Throws<ArgumentNullException>(() => layout.Layout(null!, structure.Pages[0], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => layout.Layout(document.Pages[0], null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => layout.Layout(document.Pages[0], structure.Pages[1], TestContext.Current.CancellationToken));
        Assert.Empty(layout.Layout(document.Pages[1], structure.Pages[1], TestContext.Current.CancellationToken).Items);
    }

    /// <summary>
    ///     Proves that tables and lists become regions that group the page's items by their structure elements
    ///     (rows, cells, list items, labels, and bodies), and that no region is built when the setting is off.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_Regions_TableAndListGroupItems_OffBySetting()
    {
        // Arrange: a table of one row with two cells, then a list of one item with a label and a body
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("TD", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Left"))
                .Tagged("TD", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 200, 700, Leading, "Right"))
                .Tagged("Lbl", 2, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 600, Leading, "1."))
                .Tagged("LBody", 3, content => content.TextLines(PdfStandardFont.Helvetica, Size, 100, 600, Leading, "Item"))
                .Finish();
            var row = structure.Element(structure.Element(null, "Table", pages[0]), "TR");
            structure.Mcid(structure.Element(row, "TD"), 0);
            structure.Mcid(structure.Element(row, "TD"), 1);
            var item = structure.Element(structure.Element(null, "L", pages[0]), "LI");
            structure.Mcid(structure.Element(item, "Lbl"), 2);
            structure.Mcid(structure.Element(item, "LBody"), 3);
        });

        // Act: lay out the page with regions (the default) and without
        var page = Layout(document);
        var without = Layout(document, settings: new LayoutSettings { StructuredRegions = false });

        // Assert: the table's cells and the list's label and body, in reading order, with the items grouped under them
        Assert.Equal([PdfLayoutRegionKind.Table, PdfLayoutRegionKind.List], page.Regions!.Select(region => region.Kind));
        var table = Assert.IsType<PdfLayoutTable>(page.Regions![0]);
        Assert.Equal(["Left", "Right"], Assert.Single(table.Rows).Cells.Select(cell => cell.Text));
        var item1 = Assert.Single(Assert.IsType<PdfLayoutList>(page.Regions[1]).ListItems);
        Assert.Equal(("1.", "Item"), (item1.LabelText, item1.BodyText));
        Assert.Equal([0, 2], page.Regions.Select(region => region.FirstItemIndex));

        // Assert: the items are the same without regions, and none are built
        Assert.Empty(without.Regions!);
        Assert.Equal(page.Items.Count, without.Items.Count);
    }

    /// <summary>
    ///     Proves that tables nested deeper than the nesting limit stay readable: the levels below the limit are
    ///     reported as plain content of the last region, never as regions, and the walk does not recurse.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_Regions_DeepTableNesting_CutAtLimit()
    {
        // Arrange: tables nested in the cell of the table above, twelve levels deep, with text at the bottom
        const int Levels = 12;
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Deep"))
                .Finish();
            var cell = structure.Element(null, "Table", pages[0]);
            for (var level = 0; level < Levels; level++)
            {
                cell = structure.Element(structure.Element(structure.Element(cell, "TR"), "TD"), "Table");
            }

            structure.Mcid(structure.Element(cell, "P"), 0);
        });

        // Act: lay out the page
        var page = Layout(document);

        // Assert: one outermost table, regions nested at most the documented number of levels, the text still an item
        var depth = 0;
        PdfLayoutRegion? region = Assert.Single(page.Regions!);
        while (region is PdfLayoutTable table)
        {
            depth++;
            region = table.Rows.SelectMany(row => row.Cells).SelectMany(cell => cell.Regions).FirstOrDefault();
        }

        Assert.Equal(StructureRegions.MaxNesting, depth);
        Assert.Equal("Deep", Assert.Single(page.Items.OfType<PdfLayoutBlock>()).Text);
    }

    /// <summary>
    ///     Proves that a table row without any content is neither counted in <see cref="PdfLayoutTable.RowCount"/> nor
    ///     numbered by <see cref="PdfLayoutTableRow.Index"/>, while its cells still take their place in the grid.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_Regions_TableWithEmptyRow_RowCountAndIndexExcludeIt()
    {
        // Arrange: a table of three rows: one with text, one whose cell has no content, and one with text
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("TD", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "First"))
                .Tagged("TD", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 650, Leading, "Last"))
                .Finish();
            var table = structure.Element(null, "Table", pages[0]);
            structure.Mcid(structure.Element(structure.Element(table, "TR"), "TD"), 0);
            structure.Element(structure.Element(table, "TR"), "TD");
            structure.Mcid(structure.Element(structure.Element(table, "TR"), "TD"), 1);
        });

        // Act: lay out the page
        var page = Layout(document);

        // Assert: two rows with content, numbered 0 and 1, and counted as two
        var table1 = Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions!));
        Assert.Equal(["First", "Last"], table1.Rows.Select(row => row.Cells[0].Text));
        Assert.Equal([0, 1], table1.Rows.Select(row => row.Index));
        Assert.Equal(2, table1.RowCount);
    }

    /// <summary>
    ///     Proves that a table's grid and flags are built from the structure: a header row in a head section, a cell that
    ///     spans two rows (from its attributes) pushing the next row's cell right, a cell spanning two columns, and the
    ///     header flags of the cells.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_Regions_TableSpansHeadersAndSections_GridAndFlags()
    {
        // Arrange: THead with two TH; a body row whose first TD spans two rows; a row of one TD; a row of a TD spanning two
        // columns
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("TH", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 740, Leading, "Region"))
                .Tagged("TH", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 200, 740, Leading, "Q1"))
                .Tagged("TD", 2, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "North"))
                .Tagged("TD", 3, content => content.TextLines(PdfStandardFont.Helvetica, Size, 200, 700, Leading, "10"))
                .Tagged("TD", 4, content => content.TextLines(PdfStandardFont.Helvetica, Size, 200, 680, Leading, "20"))
                .Tagged("TD", 5, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 660, Leading, "Total"))
                .Finish();
            var table = structure.Element(null, "Table", pages[0]);
            var head = structure.Element(structure.Element(table, "THead"), "TR");
            structure.Mcid(structure.Element(head, "TH"), 0);
            structure.Mcid(structure.Element(head, "TH"), 1);
            var body = structure.Element(table, "TBody");
            var first = structure.Element(body, "TR");
            structure.Mcid(structure.Element(first, "TD", entries: new PdfDictionary { ["A"] = new PdfDictionary { ["O"] = new PdfName("Table"), ["RowSpan"] = new PdfInteger(2) } }), 2);
            structure.Mcid(structure.Element(first, "TD"), 3);
            structure.Mcid(structure.Element(structure.Element(body, "TR"), "TD"), 4);
            structure.Mcid(structure.Element(structure.Element(body, "TR"), "TD", entries: new PdfDictionary { ["A"] = new PdfDictionary { ["O"] = new PdfName("Table"), ["ColSpan"] = new PdfInteger(2) } }), 5);
        });

        // Act: lay out the page
        var page = Layout(document);

        // Assert: four rows of two columns, in sections, with the head row flagged
        var table1 = Assert.IsType<PdfLayoutTable>(Assert.Single(page.Regions!));
        Assert.Equal((4, 4, 2), (table1.Rows.Count, table1.RowCount, table1.ColumnCount));
        Assert.Equal(["THead", "TBody", "TBody", "TBody"], table1.Rows.Select(row => row.Section!.Value));
        Assert.Equal([true, false, false, false], table1.Rows.Select(row => row.IsHeader));
        Assert.All(table1.Rows[0].Cells, cell => Assert.True(cell is { IsHeaderCell: true, IsInHead: true }));

        // Assert: the tall cell pushes the next row's cell to column 1; the last cell spans both columns
        var north = table1.Rows[1].Cells[0];
        Assert.Equal(("North", 0, 2, 1), (north.Text, north.Column, north.RowSpan, north.ColSpan));
        var twenty = Assert.Single(table1.Rows[2].Cells);
        Assert.Equal(("20", 1), (twenty.Text, twenty.Column));
        var total = Assert.Single(table1.Rows[3].Cells);
        Assert.Equal(("Total", 0, 1, 2), (total.Text, total.Column, total.RowSpan, total.ColSpan));
    }

    /// <summary>
    ///     Proves that a table that continues on a second page is reported on each page with that page's rows, the same
    ///     element, and the position of each row in the whole table.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_Regions_TableAcrossPages_RowIndexesInWholeTable()
    {
        // Arrange: one table with two rows on the first page and one on the second
        using var document = LayoutTestDocuments.BuildTagged(2, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("TD", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Row 1"))
                .Tagged("TD", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 680, Leading, "Row 2"))
                .Finish();
            pages[1].BeginContent()
                .Tagged("TD", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Row 3"))
                .Finish();
            var table = structure.Element(null, "Table");
            structure.Mcid(structure.Element(structure.Element(table, "TR", pages[0]), "TD"), 0);
            structure.Mcid(structure.Element(structure.Element(table, "TR", pages[0]), "TD"), 1);
            structure.Mcid(structure.Element(structure.Element(table, "TR", pages[1]), "TD"), 0);
        });

        // Act: lay out both pages
        var first = Assert.IsType<PdfLayoutTable>(Assert.Single(Layout(document, 0).Regions!));
        var second = Assert.IsType<PdfLayoutTable>(Assert.Single(Layout(document, 1).Regions!));

        // Assert: each page has its rows, numbered in the whole table, of the same element and page range
        Assert.Equal(["Row 1", "Row 2"], first.Rows.Select(row => row.Cells[0].Text));
        Assert.Equal(["Row 3"], second.Rows.Select(row => row.Cells[0].Text));
        Assert.Equal([0, 1], first.Rows.Select(row => row.Index));
        Assert.Equal([2], second.Rows.Select(row => row.Index));
        Assert.Equal((3, 3), (first.RowCount, second.RowCount));
        Assert.Equal(first.StructureElementId, second.StructureElementId);
        Assert.Equal((0, 1, 0, 1), (first.FirstPageIndex, first.LastPageIndex, second.FirstPageIndex, second.LastPageIndex));
    }

    /// <summary>
    ///     Proves that a list is reported with labels and bodies and that a list nested in the body of an item is a
    ///     region of that item, whose text is not part of the item's body.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_Regions_NestedList_LabelsBodiesAndNestedRegion()
    {
        // Arrange: a list of two items; the second has a nested list of one item
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("Lbl", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "1."))
                .Tagged("LBody", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 100, 700, Leading, "First"))
                .Tagged("Lbl", 2, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 680, Leading, "2."))
                .Tagged("P", 3, content => content.TextLines(PdfStandardFont.Helvetica, Size, 100, 680, Leading, "Second"))
                .Tagged("Lbl", 4, content => content.TextLines(PdfStandardFont.Helvetica, Size, 120, 660, Leading, "-"))
                .Tagged("LBody", 5, content => content.TextLines(PdfStandardFont.Helvetica, Size, 140, 660, Leading, "Nested"))
                .Finish();
            var list = structure.Element(null, "L", pages[0]);
            var one = structure.Element(list, "LI");
            structure.Mcid(structure.Element(one, "Lbl"), 0);
            structure.Mcid(structure.Element(one, "LBody"), 1);
            var two = structure.Element(list, "LI");
            structure.Mcid(structure.Element(two, "Lbl"), 2);
            var body = structure.Element(two, "LBody");
            structure.Mcid(structure.Element(body, "P"), 3);
            var nested = structure.Element(structure.Element(body, "L"), "LI");
            structure.Mcid(structure.Element(nested, "Lbl"), 4);
            structure.Mcid(structure.Element(nested, "LBody"), 5);
        });

        // Act: lay out the page
        var page = Layout(document);

        // Assert: one list of two items with their labels and bodies, in order
        var list1 = Assert.IsType<PdfLayoutList>(Assert.Single(page.Regions!));
        Assert.Equal((2, 2), (list1.ListItems.Count, list1.ItemCount));
        Assert.Equal([("1.", "First"), ("2.", "Second")], list1.ListItems.Select(item => (item.LabelText, item.BodyText)));
        Assert.Equal([0, 1], list1.ListItems.Select(item => item.Index));

        // Assert: the nested list is a region of the second item, with its own label and body
        Assert.Empty(list1.ListItems[0].Regions);
        var nestedList = Assert.IsType<PdfLayoutList>(Assert.Single(list1.ListItems[1].Regions));
        var nestedItem = Assert.Single(nestedList.ListItems);
        Assert.Equal(("-", "Nested"), (nestedItem.LabelText, nestedItem.BodyText));
    }

    /// <summary>
    ///     Lays out one page of a tagged document from its logical structure, read with artifacts.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="pageIndex">The index of the page.</param>
    /// <param name="settings">The settings, or null for the defaults.</param>
    /// <returns>The structure page.</returns>
    private static StructurePage Layout(PdfDocument document, int pageIndex = 0, LayoutSettings? settings = null)
    {
        var structure = PdfLogicalStructure.Read(document, new PdfLogicalReadingOptions { IncludeArtifacts = true });
        return new StructureLayout(structure.Elements, settings ?? new LayoutSettings()).Layout(document.Pages[pageIndex], structure.Pages[pageIndex]);
    }

    /// <summary>
    ///     Proves that a cancelled token stops the construction and the page layout: a token that is already
    ///     cancelled throws from both before any work, a token cancelled while the elements are read throws instead of
    ///     completing, and a token that is not cancelled lays the page out.
    /// </summary>
    [Fact]
    public void StructureLayout_Layout_CancelledToken_ThrowsOperationCanceled()
    {
        // Arrange: a tagged page, its logical structure, a cancelled token, and a list of roots that cancels at its first read
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Some tagged text"))
                .Finish();
            structure.Mcid(structure.Element(null, "P", pages[0]), 0);
        });
        var logical = PdfLogicalStructure.Read(document, new PdfLogicalReadingOptions { IncludeArtifacts = true }, TestContext.Current.CancellationToken);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using var source = new CancellationTokenSource();
        var cancelOnRead = new CancelOnReadList<PdfLogicalElement>(logical.Elements, source, 1);
        var layout = new StructureLayout(logical.Elements, new LayoutSettings(), TestContext.Current.CancellationToken);

        // Act / Assert: the cancelled token throws from the constructor and from the layout
        Assert.ThrowsAny<OperationCanceledException>(() => new StructureLayout(logical.Elements, new LayoutSettings(), cancelled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => layout.Layout(document.Pages[0], logical.Pages[0], cancelled.Token));

        // Act / Assert: the token cancelled while the roots were read throws from the constructor
        Assert.ThrowsAny<OperationCanceledException>(() => new StructureLayout(cancelOnRead, new LayoutSettings(), source.Token));

        // Assert: a token that is not cancelled lays the page out
        Assert.Equal("Some tagged text", Assert.IsType<PdfLayoutBlock>(Assert.Single(layout.Layout(document.Pages[0], logical.Pages[0], TestContext.Current.CancellationToken).Items)).Text);
    }

    /// <summary>
    ///     Proves that the layout knows the pages each indirect element has content on, for attributing structure tree
    ///     issues to pages, and says when the letter limit cut a page.
    /// </summary>
    [Fact]
    public void StructureLayout_PagesOf_ElementObjects_PagesWithContent()
    {
        // Arrange: a document with a P on page 0 and a P on page 1, and a P with no content
        using var document = LayoutTestDocuments.BuildTagged(2, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Page one text"))
                .Finish();
            pages[1].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Page two text"))
                .Finish();
            structure.Mcid(structure.Element(null, "P", pages[0]), 0);
            structure.Mcid(structure.Element(null, "P", pages[1]), 0);
            structure.Element(null, "P");
        });
        var logical = PdfLogicalStructure.Read(document, new PdfLogicalReadingOptions { IncludeArtifacts = true }, TestContext.Current.CancellationToken);
        var (first, second, empty) = (logical.Elements[0].Element.ObjectId!.Value, logical.Elements[1].Element.ObjectId!.Value, logical.Elements[2].Element.ObjectId!.Value);

        // Act: construct the layout with a letter limit, and lay out the first page
        var layout = new StructureLayout(logical.Elements, new LayoutSettings { MaxLetters = 5 }, TestContext.Current.CancellationToken);
        var page = layout.Layout(document.Pages[0], logical.Pages[0], TestContext.Current.CancellationToken);

        // Assert: each element object knows its pages, and an unknown or empty one has none
        Assert.Equal([0], layout.PagesOf(first));
        Assert.Equal([1], layout.PagesOf(second));
        Assert.Empty(layout.PagesOf(empty));
        Assert.Empty(layout.PagesOf(new PdfObjectId(9_999, 0)));

        // Assert: the letter limit cut the page and says so
        Assert.True(page.IsTruncated);
        Assert.True(page.IsLetterLimitReached);
    }

    /// <summary>
    ///     Describes the items and decorations of a structure page, to compare two results.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>One entry per item and decoration.</returns>
    private static List<string> Describe(StructurePage page) =>
        [
            .. page.Items.Select(item => $"{item.ReadingIndex} {item.ContentIndex} {item.Kind} {item.StructureType} {(item as PdfLayoutBlock)?.Text}"),
            .. page.Decorations.Select(decoration => $"{decoration.Kind} {decoration.Text}"),
        ];

    /// <summary>
    ///     Proves that putting letters into content order honors the token: a token that is already cancelled throws,
    ///     and a token cancelled while the letters are read stops the ordering long before the end of a large input.
    /// </summary>
    [Fact]
    public void StructureLayout_InContentOrder_CancelledToken_ThrowsOperationCanceled()
    {
        // Arrange: a large list made of the same letters again and again, a cancelled token, and a list that cancels
        // at its 300th letter
        using var document = LayoutTestDocuments.Build(content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "abc"));
        var letters = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters;
        PdfLetter[] many = [.. Enumerable.Range(0, 5_000).Select(index => letters[index % letters.Count])];
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using var source = new CancellationTokenSource();
        var cancelOnRead = new CancelOnReadList<PdfLetter>(many, source, 300);

        // Act / Assert: both tokens throw the standard cancellation, the second long before the end of the input
        Assert.Throws<OperationCanceledException>(() => StructureLayout.InContentOrder(many, cancelled.Token));
        Assert.Throws<OperationCanceledException>(() => StructureLayout.InContentOrder(cancelOnRead, source.Token));
        Assert.InRange(cancelOnRead.Reads, 300, 600);
    }
}
