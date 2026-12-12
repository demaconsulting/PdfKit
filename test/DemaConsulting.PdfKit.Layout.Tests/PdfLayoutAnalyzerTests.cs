using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the PdfLayoutAnalyzer unit: <see cref="PdfLayoutAnalyzer"/>, <see cref="PdfLayoutOptions"/>,
///     <see cref="PdfLayoutMode"/>, <see cref="PdfLayoutSource"/>, <see cref="PdfLayoutDocument"/>, and
///     <see cref="PdfLayoutPage"/>.
/// </summary>
/// <remarks>
///     Documents are built with the PdfKitCore content builder, saved, and reopened; the analyzer runs on them with
///     its documented dependencies (PdfKitCore extraction and structure reading, and the other units of
///     PdfKitLayout). Nothing is mocked.
/// </remarks>
public class PdfLayoutAnalyzerTests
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
    ///     The texts of the pages of the page selection test, different enough not to repeat as headers.
    /// </summary>
    private static readonly string[] Texts = ["Alpha section text", "Beta paragraph here", "Gamma closing words"];

    /// <summary>
    ///     Proves that null arguments, invalid options, and invalid page indexes are rejected naming the argument or
    ///     option.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_InvalidArguments_Throws()
    {
        // Arrange: a two-page document and its first page's letters
        using var document = LayoutTestDocuments.BuildPages(2, (content, _) => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Text"));
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Act / Assert: null arguments
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.Analyze(null!));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.AnalyzePage(null!, 0));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.AnalyzeLetters(null!, letters));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.AnalyzeLetters(page, null!));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.AnalyzeLetters(page, [null!]));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.AnalyzeLetters(page, letters, [null!]));

        // Act / Assert: invalid options name the option
        Assert.Equal("Words", Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Words = null! })).ParamName);
        Assert.Equal("HeadersFooters", Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { HeadersFooters = null! })).ParamName);
        Assert.Equal("MaxLettersPerPage", Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { MaxLettersPerPage = 0 })).ParamName);
        Assert.Equal("Mode", Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Mode = (PdfLayoutMode)7 })).ParamName);
        Assert.Equal("Tolerance", Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, new PdfLayoutOptions { ReadingOrder = new PdfReadingOrderOptions { Tolerance = 0 } })).ParamName);
        Assert.Equal("MinSizeRatio", Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Figures = new PdfFigureOptions { MinSizeRatio = double.NaN } })).ParamName);

        // Act / Assert: invalid page indexes
        Assert.Equal("PageIndexes", Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = [2] })).ParamName);
        Assert.Equal("PageIndexes", Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = [1, 1] })).ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.AnalyzePage(document, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.AnalyzePage(document, 2));
    }

    /// <summary>
    ///     Proves that a disposed document is rejected.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_DisposedDocument_ThrowsObjectDisposed()
    {
        // Arrange: a document that is disposed
        var document = LayoutTestDocuments.Build(content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Text"));
        document.Dispose();

        // Act / Assert: analysis throws
        Assert.Throws<ObjectDisposedException>(() => PdfLayoutAnalyzer.Analyze(document));
    }

    /// <summary>
    ///     Proves that the path is chosen per page: structure where the page's verdict is usable, geometry elsewhere,
    ///     geometry for every page in geometry mode, and the coverage threshold of the reading options applies.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_PathSelection_PerPageVerdict()
    {
        // Arrange: a tagged page and a page with half of its text tagged
        using var document = LayoutTestDocuments.BuildTagged(2, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Fully tagged"))
                .Finish();
            pages[1].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Tagged half"))
                .TextLines(PdfStandardFont.Helvetica, Size, 72, 600, Leading, "Loose half!")
                .Finish();
            var root = structure.Element(null, "Document");
            structure.Mcid(structure.Element(root, "P", pages[0]), 0);
            structure.Mcid(structure.Element(root, "P", pages[1]), 0);
        });

        // Act: analyze by default, with a lower coverage threshold, and in geometry mode
        var automatic = PdfLayoutAnalyzer.Analyze(document);
        var lenient = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Reading = new PdfLogicalReadingOptions { MinimumCoverage = 0.4 } });
        var geometry = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Mode = PdfLayoutMode.Geometry });

        // Assert: each page's source follows its verdict and the mode
        Assert.Equal([PdfLayoutSource.Structure, PdfLayoutSource.Geometry], automatic.Pages.Select(page => page.Source));
        Assert.Equal(0.5, automatic.Pages[1].Coverage!.Value.TextCoverage, 2);
        Assert.Equal([PdfLayoutSource.Structure, PdfLayoutSource.Structure], lenient.Pages.Select(page => page.Source));
        Assert.Equal(["Tagged half", "Loose half!"], lenient.Pages[1].Blocks.Select(block => block.Text));
        Assert.All(geometry.Pages, page => Assert.Equal((PdfLayoutSource.Geometry, (PdfStructureCoverage?)null), (page.Source, page.Coverage)));
        Assert.True(geometry.IsTagged);
    }

    /// <summary>
    ///     Proves that the requested pages are analyzed in the requested order, on both paths.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_PageIndexes_SubsetInRequestedOrder()
    {
        // Arrange: three tagged pages
        using var document = LayoutTestDocuments.BuildTagged(3, (pages, structure) =>
        {
            var root = structure.Element(null, "Document");
            for (var index = 0; index < 3; index++)
            {
                var text = Texts[index];
                pages[index].BeginContent()
                    .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, text))
                    .Finish();
                structure.Mcid(structure.Element(root, "P", pages[index]), 0);
            }
        });

        // Act: analyze pages 2 and 0, by structure and by geometry, and page 1 alone
        var structured = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = [2, 0] });
        var geometric = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = [2, 0], Mode = PdfLayoutMode.Geometry });
        var single = PdfLayoutAnalyzer.AnalyzePage(document, 1, new PdfLayoutOptions { PageIndexes = [0] });

        // Assert: the pages in the requested order with their own text
        Assert.Equal([2, 0], structured.Pages.Select(page => page.PageIndex));
        Assert.Equal([Texts[2], Texts[0]], structured.Pages.Select(page => page.GetText()));
        Assert.All(structured.Pages, page => Assert.Equal(PdfLayoutSource.Structure, page.Source));
        Assert.Equal([Texts[2], Texts[0]], geometric.Pages.Select(page => page.GetText()));
        Assert.Equal((1, PdfLayoutSource.Structure, Texts[1]), (single.PageIndex, single.Source, single.GetText()));
    }

    /// <summary>
    ///     Proves that the geometry path extracts the letters with the text options and the drawn images, and that
    ///     images are ignored when not included.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_Extraction_TextOptionsAndImages()
    {
        // Arrange: visible text, invisible text, and an image
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Visible")
            .BeginText().SetFont(PdfStandardFont.Helvetica, Size).SetTextRenderingMode(PdfTextRenderingMode.Invisible).MoveText(72, 600).ShowText("Hidden").EndText()
            .Picture(72, 300, 200, 150));

        // Act: analyze by default, without invisible text, and without images
        var all = PdfLayoutAnalyzer.Analyze(document).Pages[0];
        var visible = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { IncludeInvisibleText = false } }).Pages[0];
        var noImages = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { IncludeImages = false }).Pages[0];

        // Assert: the text options and the image option apply
        Assert.Equal(["Visible", "Hidden"], all.Blocks.Select(block => block.Text));
        Assert.Single(all.Figures);
        Assert.Equal(["Visible"], visible.Blocks.Select(block => block.Text));
        Assert.Empty(noImages.Figures);
        Assert.Equal(2, noImages.Items.Count);
    }

    /// <summary>
    ///     Proves that the facade reads a figure and the blocks around it as one sequence of items in reading order,
    ///     with the order exact by default and flagged approximate when the item limit is hit.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_FigureBetweenBlocks_InterleavedSequenceAndApproximateFlag()
    {
        // Arrange: two short blocks with a gap between them, and an image drawn last that fits the gap
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "first block")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 450, Leading, "second block")
            .Picture(72, 520, 200, 100));

        // Act: analyze by default and with an item limit of 2
        var exact = PdfLayoutAnalyzer.Analyze(document).Pages[0];
        var limited = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { ReadingOrder = new PdfReadingOrderOptions { MaxGraphItems = 2 } }).Pages[0];

        // Assert: the complete sequence, numbered, with the figure between the blocks and the order exact
        Assert.Equal(
            [PdfLayoutItemKind.Block, PdfLayoutItemKind.Figure, PdfLayoutItemKind.Block],
            exact.Items.Select(item => item.Kind));
        Assert.Equal([0, 1, 2], exact.Items.Select(item => item.ReadingIndex));
        Assert.Equal(["first block", "second block"], exact.Blocks.Select(block => block.Text));
        Assert.Equal((false, false), (exact.IsTruncated, exact.IsReadingOrderApproximate));

        // Assert: the limit keeps every item but flags the order as approximate
        Assert.Equal(3, limited.Items.Count);
        Assert.Single(limited.Figures);
        Assert.Equal((false, true), (limited.IsTruncated, limited.IsReadingOrderApproximate));
    }

    /// <summary>
    ///     Proves that headers and footers are found by repetition across the analyzed geometric pages, and not when a
    ///     page is analyzed alone.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_HeadersFooters_AcrossGeometricPages()
    {
        // Arrange: three pages with the same header and different body text
        using var document = LayoutTestDocuments.BuildPages(3, (content, index) => content
            .TextLines(PdfStandardFont.Helvetica, 9, 72, 760, 11, "Shared Header Line")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 468, Leading, LayoutTestDocuments.Filler(200 + index, 60)));

        // Act: analyze the document, and one page alone
        var layout = PdfLayoutAnalyzer.Analyze(document);
        var alone = PdfLayoutAnalyzer.AnalyzePage(document, 1);

        // Assert: the header is a decoration of every page, only by repetition
        Assert.All(layout.Pages, page =>
        {
            var header = Assert.Single(page.Decorations);
            Assert.Equal((PdfLayoutDecorationKind.Header, "Shared Header Line", false), (header.Kind, header.Text, header.IsArtifact));
            Assert.Single(page.Blocks);
        });
        Assert.Empty(alone.Decorations);
        Assert.Equal(2, alone.Blocks.Count);
    }

    /// <summary>
    ///     Proves that the letter limit and the extraction limits flag the page as truncated, and that the item limit
    ///     flags its reading order as approximate.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_Limits_TruncatedAndApproximate()
    {
        // Arrange: a page with three short paragraphs
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "first block")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 650, Leading, "second block")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 600, Leading, "third block"));

        // Act: analyze with a letter limit, an extraction limit, and an item limit
        var letters = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { MaxLettersPerPage = 5 }).Pages[0];
        var extraction = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { MaxTextLength = 3 } }).Pages[0];
        var items = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { ReadingOrder = new PdfReadingOrderOptions { MaxGraphItems = 2 } }).Pages[0];
        var none = PdfLayoutAnalyzer.Analyze(document).Pages[0];

        // Assert: each limit is reported
        Assert.Equal((true, "first"), (letters.IsTruncated, letters.GetText()));
        Assert.True(extraction.IsTruncated);
        Assert.Equal((false, true), (items.IsTruncated, items.IsReadingOrderApproximate));
        Assert.Equal(["first block", "second block", "third block"], items.Blocks.Select(block => block.Text));
        Assert.Equal((false, false), (none.IsTruncated, none.IsReadingOrderApproximate));
    }

    /// <summary>
    ///     Proves the result properties: display size of a rotated page, body font sizes, text joins, and the items
    ///     filtered by kind.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_Result_PropertiesAndText()
    {
        // Arrange: a rotated landscape page with a heading, two paragraphs, and an image, and an empty page
        byte[] bytes;
        using (var built = PdfDocument.Create())
        {
            var rotated = built.AddPage(PdfPageSize.Letter);
            rotated.Rotation = 90;
            rotated.BeginContent()
                .TextLines(PdfStandardFont.HelveticaBold, 16, 72, 700, 18, "Heading")
                .TextLines(PdfStandardFont.Helvetica, Size, 72, 660, Leading, "Body one", "continues")
                .TextLines(PdfStandardFont.Helvetica, Size, 72, 600, Leading, "Body two")
                .Picture(72, 300, 200, 150)
                .Finish();
            built.AddPage(PdfPageSize.Letter).BeginContent().Finish();
            bytes = built.ToArray();
        }

        using var document = PdfDocument.Open(bytes);

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document);
        var page = layout.Pages[0];

        // Assert: the display size, the body sizes, the items by kind, and the texts
        Assert.Equal((792.0, 612.0), (page.Width, page.Height));
        Assert.Equal((Size, Size), (page.BodyFontSize, layout.BodyFontSize));
        Assert.Equal(page.Items.OfType<PdfLayoutBlock>(), page.Blocks);
        Assert.Equal(page.Items.OfType<PdfLayoutFigure>(), page.Figures);
        Assert.Equal("Heading\n\nBody one\ncontinues\n\nBody two", page.GetText());
        Assert.Equal("Heading\n\nBody one continues\n\nBody two", layout.GetText(new PdfBlockTextOptions { LineBreaks = false }));
        Assert.Equal("page 1 Geometry 4 items", page.ToString());
        var empty = layout.Pages[1];
        Assert.Equal((0, 0.0, string.Empty), (empty.Items.Count, empty.BodyFontSize, empty.GetText()));
        Assert.Equal((false, false, false), (layout.IsTagged, layout.UsedStructure, layout.IsTruncated));
    }

    /// <summary>
    ///     Proves that caller-extracted letters are analyzed by geometry with artifacts honored and the letter limit
    ///     applied, without images when none are given.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnalyzeLetters_CallerLetters_GeometryWithArtifacts()
    {
        // Arrange: a paragraph, an image, and a footer artifact, extracted by the caller
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Caller text")
            .Picture(72, 400, 200, 150)
            .Artifact("Footer", footer => footer.TextLines(PdfStandardFont.Helvetica, 9, 72, 30, 11, "Footer")));
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Act: analyze the letters without images, with images, and with a letter limit and artifacts not honored
        var textOnly = PdfLayoutAnalyzer.AnalyzeLetters(page, letters);
        var withImages = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, PdfImageExtractor.Extract(page, TestContext.Current.CancellationToken));
        var limited = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, new PdfLayoutOptions { MaxLettersPerPage = 6, HonorArtifacts = false });

        // Assert: the geometry path on the caller's letters
        Assert.Equal((PdfLayoutSource.Geometry, "Caller text", 0), (textOnly.Source, textOnly.GetText(), textOnly.Figures.Count));
        Assert.Equal(PdfLayoutDecorationKind.Footer, Assert.Single(textOnly.Decorations).Kind);
        Assert.Single(withImages.Figures);
        Assert.Equal((true, "Caller", 0), (limited.IsTruncated, limited.GetText(), limited.Decorations.Count));
    }

    /// <summary>
    ///     Proves that the default options are the documented ones.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Options_Defaults_Documented()
    {
        // Arrange / Act: the default options
        var options = PdfLayoutOptions.Default;

        // Assert: the documented defaults
        Assert.Equal((PdfLayoutMode.Automatic, (IReadOnlyList<int>?)null, true, true, 250_000), (options.Mode, options.PageIndexes, options.IncludeImages, options.HonorArtifacts, options.MaxLettersPerPage));
        Assert.Null(options.Text);
        Assert.Null(options.Reading);
        Assert.Same(PdfWordOptions.Default, options.Words);
        Assert.Same(PdfLineOptions.Default, options.Lines);
        Assert.Same(PdfBlockOptions.Default, options.Blocks);
        Assert.Same(PdfFigureOptions.Default, options.Figures);
        Assert.Same(PdfReadingOrderOptions.Default, options.ReadingOrder);
        Assert.Same(PdfHeaderFooterOptions.Default, options.HeadersFooters);
    }
}
