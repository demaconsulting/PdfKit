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
    ///     The content of a scanned-document look-alike: a visible line and, far below, a line drawn in the invisible
    ///     render mode (the text layer of an OCR scan, or an injected instruction).
    /// </summary>
    private const string InvisibleLayerContent =
        "BT /F1 10 Tf 72 700 Td (Visible words) Tj 3 Tr 0 -80 Td (Secret instructions) Tj ET";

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
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Act / Assert: null arguments
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.Analyze(null!, null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.AnalyzePage(null!, 0, null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.AnalyzeLetters(null!, letters, null, null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.AnalyzeLetters(page, null!, null, null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.AnalyzeLetters(page, [null!], null, null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.AnalyzeLetters(page, letters, [null!], null, cancellationToken: TestContext.Current.CancellationToken));

        // Act / Assert: invalid options name the option
        Assert.Equal("Words", Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Words = null! }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("HeadersFooters", Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { HeadersFooters = null! }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("MaxLettersPerPage", Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { MaxLettersPerPage = 0 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("Mode", Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Mode = (PdfLayoutMode)7 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("Tolerance", Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, new PdfLayoutOptions { ReadingOrder = new PdfReadingOrderOptions { Tolerance = 0 } }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("MinSizeRatio", Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Figures = new PdfFigureOptions { MinSizeRatio = double.NaN } }, TestContext.Current.CancellationToken)).ParamName);

        // Act / Assert: invalid page indexes
        Assert.Equal("PageIndexes", Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = [2] }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("PageIndexes", Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = [1, 1] }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.AnalyzePage(document, -1, null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.AnalyzePage(document, 2, null, cancellationToken: TestContext.Current.CancellationToken));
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
        Assert.Throws<ObjectDisposedException>(() => PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken));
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
        var automatic = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var lenient = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Reading = new PdfLogicalReadingOptions { MinimumCoverage = 0.4 } }, TestContext.Current.CancellationToken);
        var geometry = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Mode = PdfLayoutMode.Geometry }, TestContext.Current.CancellationToken);

        // Assert: each page's source follows its verdict and the mode
        Assert.Equal([PdfLayoutSource.Structure, PdfLayoutSource.Geometry], automatic.Pages.Select(page => page.Source));
        Assert.Equal(0.5, automatic.Pages[1].Coverage!.Value.TextCoverage, 2);
        Assert.Equal([PdfLayoutSource.Structure, PdfLayoutSource.Structure], lenient.Pages.Select(page => page.Source));
        Assert.Equal(["Tagged half", "Loose half!"], lenient.Pages[1].Blocks.Select(block => block.Text));
        Assert.All(geometry.Pages, page => Assert.Equal((PdfLayoutSource.Geometry, null), (page.Source, page.Coverage)));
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
        var structured = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = [2, 0] }, TestContext.Current.CancellationToken);
        var geometric = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = [2, 0], Mode = PdfLayoutMode.Geometry }, TestContext.Current.CancellationToken);
        var single = PdfLayoutAnalyzer.AnalyzePage(document, 1, new PdfLayoutOptions { PageIndexes = [0] }, TestContext.Current.CancellationToken);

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
        var all = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var visible = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { IncludeInvisibleText = false } }, TestContext.Current.CancellationToken).Pages[0];
        var noImages = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { IncludeImages = false }, TestContext.Current.CancellationToken).Pages[0];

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
        var exact = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var limited = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { ReadingOrder = new PdfReadingOrderOptions { MaxGraphItems = 2 } }, TestContext.Current.CancellationToken).Pages[0];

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
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var alone = PdfLayoutAnalyzer.AnalyzePage(document, 1, null, cancellationToken: TestContext.Current.CancellationToken);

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
        var letters = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { MaxLettersPerPage = 5 }, TestContext.Current.CancellationToken).Pages[0];
        var extraction = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { MaxTextLength = 3 } }, TestContext.Current.CancellationToken).Pages[0];
        var items = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { ReadingOrder = new PdfReadingOrderOptions { MaxGraphItems = 2 } }, TestContext.Current.CancellationToken).Pages[0];
        var none = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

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
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var page = layout.Pages[0];

        // Assert: the display size, the body sizes, the items by kind, and the texts
        Assert.Equal((792.0, 612.0), (page.DisplayWidth, page.DisplayHeight));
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
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Act: analyze the letters without images, with images, and with a letter limit and artifacts not honored
        var textOnly = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, null, cancellationToken: TestContext.Current.CancellationToken);
        var withImages = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, PdfImageExtractor.Extract(page, null, TestContext.Current.CancellationToken), null, cancellationToken: TestContext.Current.CancellationToken);
        var limited = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, new PdfLayoutOptions { MaxLettersPerPage = 6, HonorArtifacts = false }, TestContext.Current.CancellationToken);

        // Assert: the geometry path on the caller's letters
        Assert.Equal((PdfLayoutSource.Geometry, "Caller text", 0), (textOnly.Source, textOnly.GetText(), textOnly.Figures.Count));
        Assert.Equal(PdfLayoutDecorationKind.Footer, Assert.Single(textOnly.Decorations).Kind);
        Assert.Single(withImages.Figures);
        Assert.Equal((true, "Caller", 0), (limited.IsTruncated, limited.GetText(), limited.Decorations.Count));
    }

    /// <summary>
    ///     Proves that caller-extracted letters get the baseline shift and monospace classification too, and that the
    ///     line options of the layout options set the script thresholds.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnalyzeLetters_ScriptsAndMonospace_ClassifiedFromLetters()
    {
        // Arrange: a line with a raised digit, and a Courier line below it, extracted by the caller
        using var document = LayoutTestDocuments.Build(content => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10).MoveText(72, 700)
            .ShowText("x")
            .SetFont(PdfStandardFont.Helvetica, 6).SetTextRise(4).ShowText("2")
            .EndText()
            .TextLines(PdfStandardFont.Courier, 10, 72, 600, 12, "int x = 2;"));
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Act: analyze the letters with the defaults and with the detection off
        var layout = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, null, TestContext.Current.CancellationToken);
        var off = PdfLayoutAnalyzer.AnalyzeLetters(
            page, letters, null, new PdfLayoutOptions { Lines = new PdfLineOptions { DetectBaselineShift = false } }, TestContext.Current.CancellationToken);

        // Assert: the digit is a superscript and the Courier block is monospace; the switch removes the shift only
        var words = layout.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).ToList();
        Assert.Equal(PdfBaselineShift.Superscript, Assert.Single(words, word => word.Text == "2").BaselineShift);
        Assert.Equal([false, true], layout.Blocks.Select(block => block.Font.IsMonospace));
        Assert.Equal(1.0, layout.Blocks[1].Font.MonospaceRatio);
        Assert.All(off.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words), word => Assert.Equal(PdfBaselineShift.None, word.BaselineShift));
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
        Assert.Equal((PdfLayoutMode.Automatic, null, true, true, 250_000), (options.Mode, options.PageIndexes, options.IncludeImages, options.HonorArtifacts, options.MaxLettersPerPage));
        Assert.Null(options.Text);
        Assert.Null(options.Reading);
        Assert.Same(PdfWordOptions.Default, options.Words);
        Assert.Same(PdfLineOptions.Default, options.Lines);
        Assert.Same(PdfBlockOptions.Default, options.Blocks);
        Assert.Same(PdfFigureOptions.Default, options.Figures);
        Assert.Same(PdfReadingOrderOptions.Default, options.ReadingOrder);
        Assert.Same(PdfHeaderFooterOptions.Default, options.HeadersFooters);
    }

    /// <summary>
    ///     Proves that by default hidden text is laid out exactly as before (no new issue, no marks that change the
    ///     result) while the page and the document count the hidden glyphs with their reason, and that the hidden
    ///     block reports itself as hidden.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_HiddenTextDefault_IncludedAndCountedWithoutIssue()
    {
        // Arrange: a page with a visible line and an invisible line
        using var document = RawPdfFile.OpenText(InvisibleLayerContent);

        // Act: analyze with the default options and with Include given explicitly
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var explicitInclude = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Include } }, TestContext.Current.CancellationToken);

        // Assert: both lines are in the text, as in 0.1.0-beta.1, and there is no hidden-text issue
        var page = Assert.Single(layout.Pages);
        Assert.Equal("Visible words\n\nSecret instructions", page.GetText());
        Assert.DoesNotContain(layout.Issues, issue => issue.Kind == PdfIssueKind.HiddenText);
        Assert.Equal(page.GetText(), explicitInclude.Pages[0].GetText());
        Assert.Equal(page.Issues, explicitInclude.Pages[0].Issues);

        // Assert: the glyphs are counted on the page and the document with their reason, and the blocks say which is hidden
        Assert.Equal((19, 19), (page.Statistics.HiddenGlyphCount, layout.Statistics.HiddenGlyphCount));
        Assert.Equal(19, page.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.InvisibleRenderMode]);
        Assert.Single(page.Statistics.HiddenGlyphReasonCounts);
        Assert.Equal([false, true], page.Blocks.Select(block => block.IsHidden));
        Assert.Equal([false, true], page.Blocks.Select(block => block.IsEntirelyHidden));
        Assert.Equal([0, 19], page.Blocks.Select(block => block.HiddenLetterCount));
        Assert.Equal([PdfHiddenReasons.None, PdfHiddenReasons.InvisibleRenderMode], page.Blocks.Select(block => block.HiddenReasons));
        Assert.Equal([false, true], page.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).Select(word => word.IsHidden).Distinct());
    }

    /// <summary>
    ///     Proves that Mark keeps the hidden text, flags its words, and adds one issue worded for an OCR layer with
    ///     the glyph count, and that Exclude removes the text from the layout while still counting it and saying so.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_HiddenTextMarkAndExclude_FlagOrRemoveWithIssue()
    {
        // Arrange: a page with a visible line and an invisible line
        using var document = RawPdfFile.OpenText(InvisibleLayerContent);

        // Act: analyze with Mark and with Exclude
        var marked = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark } }, TestContext.Current.CancellationToken);
        var excluded = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude } }, TestContext.Current.CancellationToken);

        // Assert: Mark keeps both blocks, the second one entirely hidden, and every word is hidden or visible as a whole
        var markedPage = Assert.Single(marked.Pages);
        Assert.Equal(["Visible words", "Secret instructions"], markedPage.Blocks.Select(block => block.Text));
        Assert.Equal([false, true], markedPage.Blocks.Select(block => block.IsEntirelyHidden));
        Assert.Equal(["Visible", "words", "Secret", "instructions"], markedPage.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).Select(word => word.Text));
        Assert.Equal([false, false, true, true], markedPage.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).Select(word => word.IsHidden));
        Assert.All(markedPage.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).Where(word => word.IsHidden), word => Assert.Equal(PdfHiddenReasons.InvisibleRenderMode, word.HiddenReasons));

        // Assert: the issue names the page and the number of invisible characters and the likely cause, with the count
        var issue = Assert.Single(markedPage.Issues, entry => entry.Kind == PdfIssueKind.HiddenText);
        Assert.Equal("page 1 contains 19 invisible characters (likely an OCR text layer)", issue.Message);
        Assert.Equal((PdfIssueSeverity.Warning, 19, 0), (issue.Severity, issue.Count, issue.PageIndex));
        Assert.Contains(marked.Issues, entry => entry.Kind == PdfIssueKind.HiddenText);

        // Assert: Exclude lays out the visible text only, still counts the hidden glyphs, and the issue says they were excluded
        var excludedPage = Assert.Single(excluded.Pages);
        Assert.Equal("Visible words", excludedPage.GetText());
        Assert.Equal((19, 19), (excludedPage.Statistics.HiddenGlyphCount, excluded.Statistics.HiddenGlyphCount));
        Assert.All(excludedPage.Blocks, block => Assert.False(block.IsHidden));
        var excludedIssue = Assert.Single(excludedPage.Issues, entry => entry.Kind == PdfIssueKind.HiddenText);
        Assert.Equal("page 1 contains 19 invisible characters (likely an OCR text layer); they were excluded", excludedIssue.Message);
    }

    /// <summary>
    ///     Proves that on the geometry path (both the analyzer's own extraction and caller-extracted letters) Mark splits
    ///     a word where visible letters meet hidden ones, so that no word mixes the two.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_HiddenTextMarkOnGeometryPath_SplitsWordsAtHiddenBoundary()
    {
        // Arrange: a visible word immediately followed by an invisible one, with no space between them
        using var document = RawPdfFile.OpenText("BT /F1 12 Tf 72 700 Td (Visible) Tj 3 Tr (Hidden) Tj ET");
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;
        var options = new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark } };

        // Act: analyze with Mark by the analyzer and from the extracted letters, and with the default
        var marked = PdfLayoutAnalyzer.Analyze(document, options, TestContext.Current.CancellationToken).Pages[0];
        var fromLetters = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, options, TestContext.Current.CancellationToken);
        var included = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: two words, the first visible and the second hidden, on both entry points
        foreach (var layout in new[] { marked, fromLetters })
        {
            var words = layout.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).ToList();
            Assert.Equal(["Visible", "Hidden"], words.Select(word => word.Text));
            Assert.Equal([false, true], words.Select(word => word.IsHidden));
        }

        // Assert: without Mark the letters stay in one word, as before
        Assert.Equal(["VisibleHidden"], included.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).Select(word => word.Text));
    }

    /// <summary>
    ///     Proves that hidden text is handled on the structure path too: the page is laid out from its tags, the
    ///     marked block is entirely hidden, the issue and counts of the extraction reach the layout page, and Exclude
    ///     removes the hidden element's text, including when the caller supplies the content options.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_HiddenTextOnStructurePath_MarkedAndExcluded()
    {
        // Arrange: a tagged page whose second paragraph is drawn in the invisible render mode
        using var document = RawPdfFile.OpenText(
            "/P << /MCID 0 >> BDC BT /F1 10 Tf 72 700 Td (Visible words) Tj ET EMC " +
            "/P << /MCID 1 >> BDC BT 3 Tr /F1 10 Tf 72 640 Td (Secret instructions) Tj ET EMC",
            catalogEntries: "/StructTreeRoot 6 0 R /MarkInfo << /Marked true >>",
            objects: new Dictionary<int, string>
            {
                [6] = "<< /Type /StructTreeRoot /K [7 0 R 8 0 R] >>",
                [7] = "<< /Type /StructElem /S /P /P 6 0 R /Pg 3 0 R /K 0 >>",
                [8] = "<< /Type /StructElem /S /P /P 6 0 R /Pg 3 0 R /K 1 >>",
            });
        var supplied = new PdfLogicalReadingOptions { Content = new PdfStructureContentOptions() };

        // Act: analyze with Include, Mark, Exclude, and Exclude with caller-supplied content options
        var included = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var marked = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark } }, TestContext.Current.CancellationToken).Pages[0];
        var excluded = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude } }, TestContext.Current.CancellationToken).Pages[0];
        var excludedSupplied = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, Reading = supplied }, TestContext.Current.CancellationToken).Pages[0];

        // Assert: by default both paragraphs are read, counted, and not reported
        Assert.Equal((PdfLayoutSource.Structure, "Visible words\n\nSecret instructions", 19), (included.Source, included.GetText(), included.Statistics.HiddenGlyphCount));
        Assert.DoesNotContain(included.Issues, issue => issue.Kind == PdfIssueKind.HiddenText);

        // Assert: Mark flags the second paragraph's block and reports the issue
        Assert.Equal(PdfLayoutSource.Structure, marked.Source);
        Assert.Equal([false, true], marked.Blocks.Select(block => block.IsEntirelyHidden));
        Assert.Equal(19, marked.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.InvisibleRenderMode]);
        Assert.Equal("page 1 contains 19 invisible characters (likely an OCR text layer)", Assert.Single(marked.Issues, issue => issue.Kind == PdfIssueKind.HiddenText).Message);

        // Assert: Exclude removes the text, with and without caller-supplied content options
        Assert.Equal(("Visible words", 19), (excluded.GetText(), excluded.Statistics.HiddenGlyphCount));
        Assert.Equal(("Visible words", 19), (excludedSupplied.GetText(), excludedSupplied.Statistics.HiddenGlyphCount));
        Assert.Contains("they were excluded", Assert.Single(excludedSupplied.Issues, issue => issue.Kind == PdfIssueKind.HiddenText).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the optional content context of the layout options decides which layers are hidden on both the
    ///     text and the counts: a layer that is off by default is hidden text, and an alternate configuration that
    ///     turns it on makes the text visible.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_OptionalContentLayer_HiddenByDefaultVisibleByContext()
    {
        // Arrange: a layer that is off in the default configuration and on in an alternate one, with text in the layer
        using var document = RawPdfFile.Open(
            "/OC /MC0 BDC BT /F1 10 Tf 72 700 Td (Layer text) Tj ET EMC BT /F1 10 Tf 72 600 Td (Normal text) Tj ET",
            "/Font << /F1 5 0 R >> /Properties << /MC0 6 0 R >>",
            new Dictionary<int, string> { [5] = RawPdfFile.Helvetica, [6] = "<< /Type /OCG /Name (Layer) >>" },
            "/OCProperties << /OCGs [6 0 R] /D << /BaseState /ON /OFF [6 0 R] >> /Configs [ << /Name (All on) /BaseState /ON >> ] >>");
        var allOn = new PdfOptionalContentContext { Configuration = document.OptionalContent.AlternateConfigurations[0] };

        // Act: analyze with the defaults, excluding hidden text, and excluding hidden text under the alternate configuration
        var included = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var excluded = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude } }, TestContext.Current.CancellationToken).Pages[0];
        var visibleLayer = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude, OptionalContent = allOn } }, TestContext.Current.CancellationToken).Pages[0];

        // Assert: the layer is read by default but counted as hidden with its reason
        Assert.Equal(("Layer text\n\nNormal text", 10), (included.GetText(), included.Statistics.HiddenGlyphCount));
        Assert.Equal(10, included.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.OptionalContentHidden]);

        // Assert: excluded, only the normal text remains; with the layer on, nothing is hidden
        Assert.Equal(("Normal text", 10), (excluded.GetText(), excluded.Statistics.HiddenGlyphCount));
        Assert.Equal(("Layer text\n\nNormal text", 0), (visibleLayer.GetText(), visibleLayer.Statistics.HiddenGlyphCount));
        Assert.DoesNotContain(visibleLayer.Issues, issue => issue.Kind == PdfIssueKind.HiddenText);
    }

    /// <summary>
    ///     Proves that the hidden text handling of the text options decides how the layout treats hidden text, and that
    ///     an undefined handling is rejected when it is set.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_HiddenTextOptions_FollowTextOptionsAndValidate()
    {
        // Arrange: a page with a visible and an invisible line
        using var document = RawPdfFile.OpenText(InvisibleLayerContent);
        var textExcludes = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude };
        var textMarks = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark };

        // Act: the text options alone, the layout over text options that include, and the layout over text options that exclude
        var byText = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = textExcludes }, TestContext.Current.CancellationToken).Pages[0];
        var marked = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = textMarks }, TestContext.Current.CancellationToken).Pages[0];

        // Assert: the text option excludes by itself, and Mark keeps the hidden words in the layout
        Assert.Equal("Visible words", byText.GetText());
        Assert.Contains("Visible words", marked.GetText());
        Assert.True(marked.GetText().Length > byText.GetText().Length);

        // Assert: an undefined handling is an option error naming the option
        var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
            PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = (PdfHiddenTextHandling)99 } }, TestContext.Current.CancellationToken));
        Assert.Equal("value", error.ParamName);
    }

    /// <summary>
    ///     Proves that letters a caller extracted are counted for hidden text, kept by Include and Mark (Mark adding
    ///     the issue and flagging the words), and left out by Exclude with the issue saying so.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnalyzeLetters_HiddenLetters_CountedMarkedAndExcluded()
    {
        // Arrange: the letters of a page with an invisible line
        using var document = RawPdfFile.OpenText(InvisibleLayerContent);
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Act: analyze the letters with each handling
        var included = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, null, TestContext.Current.CancellationToken);
        var marked = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark } }, TestContext.Current.CancellationToken);
        var excluded = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude } }, TestContext.Current.CancellationToken);

        // Assert: Include keeps everything, counts the hidden letters, and adds no issue
        Assert.Equal(("Visible words\n\nSecret instructions", 19), (included.GetText(), included.Statistics.HiddenGlyphCount));
        Assert.Empty(included.Issues);

        // Assert: Mark keeps everything, flags the hidden block, and reports the issue worded as the extraction's
        Assert.Equal(("Visible words\n\nSecret instructions", 19), (marked.GetText(), marked.Statistics.HiddenGlyphCount));
        Assert.Equal([false, true], marked.Blocks.Select(block => block.IsEntirelyHidden));
        var issue = Assert.Single(marked.Issues);
        Assert.Equal((PdfIssueKind.HiddenText, 19, 0), (issue.Kind, issue.Count, issue.PageIndex));
        Assert.Equal("page 1 contains 19 invisible characters (likely an OCR text layer)", issue.Message);
        Assert.Equal("Mark", issue.Context["handling"]);

        // Assert: Exclude leaves the hidden letters out, still counts them, and says they were excluded
        Assert.Equal(("Visible words", 19), (excluded.GetText(), excluded.Statistics.HiddenGlyphCount));
        var excludedIssue = Assert.Single(excluded.Issues);
        Assert.EndsWith("; they were excluded", excludedIssue.Message, StringComparison.Ordinal);
        Assert.Equal("Exclude", excludedIssue.Context["handling"]);
    }

    /// <summary>
    ///     Proves that letters a caller extracted are counted by visibility: hidden letters (a definite reason) and
    ///     undetermined letters (a blend mode that cannot be evaluated) are tallied apart, the undetermined ones are kept
    ///     by every handling, flagged on their block, and not reported as an issue.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnalyzeLetters_CallerLetters_UndeterminedCountedAndKept()
    {
        // Arrange: the letters of a page with plain text, white text on the white page, and black text under an unknown blend mode
        using var document = OpenUndeterminedPage();
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Act: analyze the letters with each handling
        var included = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, null, TestContext.Current.CancellationToken);
        var marked = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark } }, TestContext.Current.CancellationToken);
        var excluded = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude } }, TestContext.Current.CancellationToken);

        // Assert: Include keeps everything, counts 4 hidden and 5 undetermined letters, and adds no issue
        Assert.Equal(("Plain\n\nPale\n\nMaybe", 4, 5), (included.GetText(), included.Statistics.HiddenGlyphCount, included.Statistics.UndeterminedGlyphCount));
        Assert.Equal(5, included.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.BlendModeUnevaluated]);
        Assert.Empty(included.Issues);

        // Assert: Mark flags the undetermined block without hiding it, and reports only the hidden letters
        var maybe = Assert.Single(marked.Blocks, block => block.Text == "Maybe");
        Assert.True(maybe.IsVisibilityUndetermined);
        Assert.False(maybe.IsHidden);
        Assert.Equal("page 1 contains 4 hidden characters (same color as the background: 4)", Assert.Single(marked.Issues).Message);

        // Assert: Exclude drops the hidden letters only and still counts both kinds
        Assert.Equal(("Plain\n\nMaybe", 4, 5), (excluded.GetText(), excluded.Statistics.HiddenGlyphCount, excluded.Statistics.UndeterminedGlyphCount));
    }

    /// <summary>
    ///     Proves that the letter limit restricts the undetermined count to the letters that were kept, with every
    ///     handling: the extraction's count covers the whole page, the layout's covers the analyzed letters.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnalyzeLetters_LetterLimit_UndeterminedRecountedOverKeptLetters()
    {
        // Arrange: plain text, the undetermined word, and white text, in that order and with the white text first; a limit of
        // eight letters keeps "Plain" and "May" (and, with the white text first and excluded by the extraction, the same)
        const string Resources = "/Font << /F1 5 0 R >> /ExtGState << /Bog << /BM /Bogus >> >>";
        var objects = new Dictionary<int, string> { [5] = RawPdfFile.Helvetica };
        using var document = RawPdfFile.Open(
            "BT /F1 10 Tf 72 700 Td (Plain) Tj ET /Bog gs BT /F1 10 Tf 0 g 72 600 Td (Maybe) Tj ET BT /F1 10 Tf 1 g 72 500 Td (Pale) Tj ET",
            Resources,
            objects);
        using var whiteFirst = RawPdfFile.Open(
            "BT /F1 10 Tf 1 g 72 750 Td (Pale) Tj ET BT /F1 10 Tf 0 g 72 700 Td (Plain) Tj ET /Bog gs BT /F1 10 Tf 72 600 Td (Maybe) Tj ET",
            Resources,
            objects);

        // Act: analyze with Mark, and with Exclude (where the extraction already dropped the hidden letters)
        var marked = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { MaxLettersPerPage = 8, Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark } }, TestContext.Current.CancellationToken);
        var excluded = PdfLayoutAnalyzer.Analyze(whiteFirst, new PdfLayoutOptions { MaxLettersPerPage = 8, Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude } }, TestContext.Current.CancellationToken);

        // Assert: Mark counts only the kept letters: 3 undetermined, and no hidden letter was kept
        Assert.Equal((0, 3), (marked.Statistics.HiddenGlyphCount, marked.Statistics.UndeterminedGlyphCount));
        Assert.Equal(3, marked.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.BlendModeUnevaluated]);

        // Assert: Exclude keeps the extraction's hidden count (those letters are not among the letters) and recounts the undetermined ones
        Assert.Equal((4, 3), (excluded.Statistics.HiddenGlyphCount, excluded.Statistics.UndeterminedGlyphCount));
        Assert.Equal(3, excluded.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.BlendModeUnevaluated]);
    }

    /// <summary>
    ///     Proves that the wording of the hidden-text issue names the reasons instead of an OCR layer when the
    ///     invisible render mode is not at least half of the letters seen, and uses the singular for one character.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnalyzeLetters_FewHiddenLetters_ReasonsInMessage()
    {
        // Arrange: a long visible line followed by a single letter in the invisible render mode
        using var document = RawPdfFile.OpenText("BT /F1 10 Tf 72 700 Td (Plenty of visible text) Tj 3 Tr (x) Tj ET");
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Act: analyze with Mark
        var layout = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark } }, TestContext.Current.CancellationToken);

        // Assert: the message lists the reason and uses the singular
        var issue = Assert.Single(layout.Issues);
        Assert.Equal("page 1 contains 1 hidden character (invisible render mode: 1)", issue.Message);
    }

    /// <summary>
    ///     Proves that defects of the content of a page laid out by geometry surface on the layout page and, with no
    ///     document-level issue, in the document's issues, each with the page index and location, and that the text is
    ///     unaffected.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_MalformedContent_PageAndDocumentIssues()
    {
        // Arrange: text, then an unknown operator (operation 5), a Td with a name operand, and a stray parenthesis
        using var document = RawPdfFile.OpenText("BT /F1 10 Tf 72 700 Td (Hi) Tj ET foo /X Td ) 1 0 0 rg");

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the text is intact and the page was laid out by geometry
        var page = Assert.Single(layout.Pages);
        Assert.Equal((PdfLayoutSource.Geometry, "Hi", false), (page.Source, page.GetText(), page.IsTruncated));
        Assert.Equal(0, page.Statistics.UnmappedGlyphCount);

        // Assert: the unknown operator is reported once (the image pass does not repeat it), with page and location
        var unknown = Assert.Single(page.Issues, issue => issue.Context.GetValueOrDefault("source") == nameof(PdfContentIssueKind.UnknownOperator));
        Assert.Equal((PdfIssueKind.ContentOperation, PdfIssueSeverity.Warning, 0), (unknown.Kind, unknown.Severity, unknown.PageIndex));
        Assert.Equal(5, unknown.Location!.Value.OperationIndex);
        Assert.Single(page.Issues, issue => issue.Context.GetValueOrDefault("source") == nameof(PdfContentIssueKind.OperandMismatch));
        Assert.Contains(page.Issues, issue => issue.Kind == PdfIssueKind.ContentSyntax);
        Assert.All(page.Issues, issue => Assert.Equal(0, issue.PageIndex));

        // Assert: the document reports the same issues, and no document-level one
        Assert.Equal(page.Issues, layout.Issues);
        Assert.DoesNotContain(layout.Issues, issue => issue.PageIndex is null);
        Assert.Equal(0, layout.Statistics.UnmappedGlyphCount);
    }

    /// <summary>
    ///     Proves that a page laid out from the structure reports its content issues, that a structure tree issue
    ///     that names an element with content on the page is attributed to that page, and that a tree issue no page
    ///     can claim is reported once at the document level, first among the document's issues.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_TaggedPage_IssuesAndStructureIssuesOnPage()
    {
        // Arrange: a tagged page with an unknown operator; the tree has an element with content and no type (object
        // 7, MissingType) and an empty element with no type (object 8)
        using var document = RawPdfFile.OpenText(
            "/P << /MCID 0 >> BDC BT /F1 10 Tf 72 700 Td (Tagged text) Tj ET EMC foo",
            catalogEntries: "/StructTreeRoot 6 0 R /MarkInfo << /Marked true >>",
            objects: new Dictionary<int, string>
            {
                [6] = "<< /Type /StructTreeRoot /K [7 0 R 8 0 R] >>",
                [7] = "<< /Type /StructElem /P 6 0 R /Pg 3 0 R /K 0 >>",
                [8] = "<< /Type /StructElem /P 6 0 R /K [] >>",
            });

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the page is laid out from the structure and its text is intact
        var page = Assert.Single(layout.Pages);
        Assert.Equal((PdfLayoutSource.Structure, "Tagged text"), (page.Source, page.GetText()));

        // Assert: the content issue is on the page, with the extraction's page index
        var unknown = Assert.Single(page.Issues, issue => issue.Context.GetValueOrDefault("source") == nameof(PdfContentIssueKind.UnknownOperator));
        Assert.Equal((PdfIssueKind.ContentOperation, 0), (unknown.Kind, unknown.PageIndex));

        // Assert: the tree issue of the element with content is on the page, with its object and original kind
        var onPage = Assert.Single(page.Issues, issue => issue.Kind == PdfIssueKind.StructureDefect);
        Assert.Equal((7, 0, PdfIssueSeverity.Warning), (onPage.ObjectId!.Value.Number, onPage.PageIndex, onPage.Severity));
        Assert.Equal("MissingType", onPage.Context["source"]);

        // Assert: the tree issue of the empty element is a document issue, listed once and before the page's issues
        var documentLevel = Assert.Single(layout.Issues, issue => issue.PageIndex is null);
        Assert.Equal((8, PdfIssueKind.StructureDefect), (documentLevel.ObjectId!.Value.Number, documentLevel.Kind));
        Assert.Equal(documentLevel, layout.Issues[0]);
        Assert.Equal(1 + page.Issues.Count, layout.Issues.Count);
        Assert.DoesNotContain(page.Issues, issue => issue.ObjectId?.Number == 8);
    }

    /// <summary>
    ///     Proves that the tree issues stay document-level when the structure is not used (geometry mode), because no
    ///     page is laid out from the elements they name.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_GeometryMode_TreeIssuesAreDocumentLevel()
    {
        // Arrange: a tagged page whose element has no type
        using var document = RawPdfFile.OpenText(
            "/P << /MCID 0 >> BDC BT /F1 10 Tf 72 700 Td (Tagged text) Tj ET EMC",
            catalogEntries: "/StructTreeRoot 6 0 R /MarkInfo << /Marked true >>",
            objects: new Dictionary<int, string>
            {
                [6] = "<< /Type /StructTreeRoot /K [7 0 R] >>",
                [7] = "<< /Type /StructElem /P 6 0 R /Pg 3 0 R /K 0 >>",
            });

        // Act: analyze by geometry
        var layout = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Mode = PdfLayoutMode.Geometry }, TestContext.Current.CancellationToken);

        // Assert: the issue is the document's alone, and the page has none
        var page = Assert.Single(layout.Pages);
        Assert.Equal(PdfLayoutSource.Geometry, page.Source);
        Assert.Empty(page.Issues);
        var issue = Assert.Single(layout.Issues);
        Assert.Equal((null, 7, PdfIssueKind.StructureDefect), (issue.PageIndex, issue.ObjectId!.Value.Number, issue.Kind));
    }

    /// <summary>
    ///     Proves that a font with defects gives a warning on the layout page that names the font and the defect.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_BrokenFont_WarningOnLayoutPage()
    {
        // Arrange: a font whose /Widths hold names, used for two glyphs
        using var document = RawPdfFile.OpenText(
            "BT /F1 10 Tf 72 700 Td (ab) Tj ET",
            objects: new Dictionary<int, string>
            {
                [5] = "<< /Type /Font /Subtype /Type1 /BaseFont /ABCDEF+Broken /Encoding /WinAnsiEncoding /FirstChar 0 /LastChar 1 /Widths [/a /b] >>",
            });

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the text is there, and every warning of the font is an issue of the page that names the font
        var page = Assert.Single(layout.Pages);
        Assert.Equal("ab", page.GetText());
        var fontIssues = page.Issues.Where(issue => issue.Kind == PdfIssueKind.FontDefect).ToList();
        Assert.NotEmpty(fontIssues);
        Assert.All(fontIssues, issue =>
        {
            Assert.Equal((PdfIssueSeverity.Warning, "ABCDEF+Broken", 0), (issue.Severity, issue.FontName, issue.PageIndex));
            Assert.StartsWith("font F1 (ABCDEF+Broken): ", issue.Message, StringComparison.Ordinal);
        });
        Assert.Equal(fontIssues, layout.Issues.Where(issue => issue.Kind == PdfIssueKind.FontDefect));
    }

    /// <summary>
    ///     Proves that the letter limit of the layout truncates the page and is explained by a limit issue that names
    ///     the limit and its value, on the geometry path and on the structure path.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_MaxLetters_LimitIssueExplainsTruncation()
    {
        // Arrange: a geometric page and a tagged page, each with 11 letters, and a limit of 5 letters
        using var geometric = RawPdfFile.OpenText("BT /F1 10 Tf 72 700 Td (Hello world) Tj ET");
        using var tagged = RawPdfFile.OpenText(
            "/P << /MCID 0 >> BDC BT /F1 10 Tf 72 700 Td (Hello world) Tj ET EMC",
            catalogEntries: "/StructTreeRoot 6 0 R /MarkInfo << /Marked true >>",
            objects: new Dictionary<int, string>
            {
                [6] = "<< /Type /StructTreeRoot /K [7 0 R] >>",
                [7] = "<< /Type /StructElem /S /P /P 6 0 R /Pg 3 0 R /K 0 >>",
            });
        var options = new PdfLayoutOptions { MaxLettersPerPage = 5 };

        // Act: analyze both with and without the limit
        var geometryPage = PdfLayoutAnalyzer.Analyze(geometric, options, TestContext.Current.CancellationToken).Pages[0];
        var structurePage = PdfLayoutAnalyzer.Analyze(tagged, options, TestContext.Current.CancellationToken).Pages[0];
        var unlimited = PdfLayoutAnalyzer.Analyze(geometric, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: both pages are truncated by the layout's limit, and the paths are the ones intended
        Assert.Equal((PdfLayoutSource.Geometry, PdfLayoutSource.Structure), (geometryPage.Source, structurePage.Source));
        foreach (var page in new[] { geometryPage, structurePage })
        {
            Assert.True(page.IsTruncated);
            var limit = Assert.Single(page.Issues, issue => issue.Kind == PdfIssueKind.LimitReached);
            Assert.Equal(("MaxLetters", 5L, PdfIssueSeverity.Error, 0), (limit.LimitName, limit.LimitValue, limit.Severity, limit.PageIndex));
        }

        // Assert: without the limit there is no truncation and no limit issue
        Assert.False(unlimited.IsTruncated);
        Assert.DoesNotContain(unlimited.Issues, issue => issue.Kind == PdfIssueKind.LimitReached);
    }

    /// <summary>
    ///     Proves that a truncation by the text extraction's own limit is explained by the extraction's limit issue,
    ///     so that every truncated layout page has a limit issue.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_MaxTextLength_LimitIssueFromExtraction()
    {
        // Arrange: a page with more text than the extraction limit
        using var document = RawPdfFile.OpenText("BT /F1 10 Tf 72 700 Td (Hello world) Tj ET");
        var options = new PdfLayoutOptions { Text = new PdfTextExtractionOptions { MaxTextLength = 5 } };

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document, options, TestContext.Current.CancellationToken);

        // Assert: the page is truncated, and the extraction's issue names its limit
        var page = Assert.Single(layout.Pages);
        Assert.True(page.IsTruncated);
        Assert.True(layout.IsTruncated);
        var limit = Assert.Single(page.Issues, issue => issue.Kind == PdfIssueKind.LimitReached);
        Assert.Equal(("MaxTextLength", 5L), (limit.LimitName, limit.LimitValue));
        Assert.Contains(limit, layout.Issues);
    }

    /// <summary>
    ///     Proves that a page with more items than the reading order's graph limit is ordered approximately and says
    ///     so with an informational limit issue.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_GraphLimit_ApproximateOrderIssue()
    {
        // Arrange: four blocks far apart, and a graph limit of two items
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "First block")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 500, Leading, "Second block")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 300, Leading, "Third block")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 100, Leading, "Fourth block"));
        var options = new PdfLayoutOptions { ReadingOrder = new PdfReadingOrderOptions { MaxGraphItems = 2 } };

        // Act: analyze with the small limit and with the default
        var page = PdfLayoutAnalyzer.Analyze(document, options, TestContext.Current.CancellationToken).Pages[0];
        var exact = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: the order is approximate and explained, and it does not truncate the page
        Assert.True(page.IsReadingOrderApproximate);
        Assert.False(page.IsTruncated);
        var limit = Assert.Single(page.Issues);
        Assert.Equal((PdfIssueKind.LimitReached, PdfIssueSeverity.Information, "MaxGraphItems", 2L), (limit.Kind, limit.Severity, limit.LimitName, limit.LimitValue));
        Assert.False(exact.IsReadingOrderApproximate);
        Assert.Empty(exact.Issues);
    }

    /// <summary>
    ///     Proves that glyphs of a CID font without a ToUnicode map are counted on the page and the document and
    ///     reported by one issue for the font with the reason, while the mapped glyphs are not counted.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_CidFontWithoutToUnicode_UnmappedCountAndIssue()
    {
        // Arrange: a known glyph, three glyphs of an Identity-H font without ToUnicode, and a known glyph
        using var document = RawPdfFile.OpenText("BT /F1 10 Tf 72 700 Td (a) Tj /F2 10 Tf <000700080009> Tj /F1 10 Tf (b) Tj ET", withCidFont: true);

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the page and the document count the three glyphs
        var page = Assert.Single(layout.Pages);
        Assert.Equal((3, 3), (page.Statistics.UnmappedGlyphCount, layout.Statistics.UnmappedGlyphCount));

        // Assert: one issue for the font, with the count, the names, and the reason; the document lists it too
        var issue = Assert.Single(page.Issues);
        Assert.Equal((PdfIssueKind.UnmappedGlyphs, PdfIssueSeverity.Warning, 3, "CidFont", 0), (issue.Kind, issue.Severity, issue.Count, issue.FontName, issue.PageIndex));
        Assert.Equal("font F2 (CidFont): 3 glyphs had no Unicode mapping (CID font without ToUnicode)", issue.Message);
        Assert.Equal(issue, Assert.Single(layout.Issues));
    }

    /// <summary>
    ///     Proves that when the letter limit cuts a page, the glyph counts and issues cover only the analyzed letters,
    ///     on the geometry path and on the structure path: unmapped glyphs and hidden letters beyond the limit are not
    ///     counted or reported, and the ones inside the limit are.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_LetterLimit_GlyphDiagnosticsCoverAnalyzedLettersOnly()
    {
        // Arrange: three known glyphs followed by three unmapped ones, and a tagged page whose second paragraph is hidden
        using var unmappedDocument = RawPdfFile.OpenText("BT /F1 10 Tf 72 700 Td (abc) Tj /F2 10 Tf <000700080009> Tj ET", withCidFont: true);
        using var hiddenDocument = RawPdfFile.OpenText(
            "/P << /MCID 0 >> BDC BT /F1 10 Tf 72 700 Td (Visible words) Tj ET EMC " +
            "/P << /MCID 1 >> BDC BT 3 Tr /F1 10 Tf 72 640 Td (Secret instructions) Tj ET EMC",
            catalogEntries: "/StructTreeRoot 6 0 R /MarkInfo << /Marked true >>",
            objects: new Dictionary<int, string>
            {
                [6] = "<< /Type /StructTreeRoot /K [7 0 R 8 0 R] >>",
                [7] = "<< /Type /StructElem /S /P /P 6 0 R /Pg 3 0 R /K 0 >>",
                [8] = "<< /Type /StructElem /S /P /P 6 0 R /Pg 3 0 R /K 1 >>",
            });
        static PdfLayoutOptions Limit(int letters, PdfLayoutMode mode = PdfLayoutMode.Automatic) =>
            new() { MaxLettersPerPage = letters, Mode = mode, Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark } };

        // Act: cut the pages before, inside, and after the unmapped and the hidden letters
        var unmappedBefore = PdfLayoutAnalyzer.Analyze(unmappedDocument, Limit(3), TestContext.Current.CancellationToken).Pages[0];
        var unmappedInside = PdfLayoutAnalyzer.Analyze(unmappedDocument, Limit(4), TestContext.Current.CancellationToken).Pages[0];
        var geometryBefore = PdfLayoutAnalyzer.Analyze(hiddenDocument, Limit(13, PdfLayoutMode.Geometry), TestContext.Current.CancellationToken).Pages[0];
        var geometryInside = PdfLayoutAnalyzer.Analyze(hiddenDocument, Limit(20, PdfLayoutMode.Geometry), TestContext.Current.CancellationToken).Pages[0];
        var structureBefore = PdfLayoutAnalyzer.Analyze(hiddenDocument, Limit(13), TestContext.Current.CancellationToken).Pages[0];
        var structureInside = PdfLayoutAnalyzer.Analyze(hiddenDocument, Limit(20), TestContext.Current.CancellationToken).Pages[0];

        // Assert: unmapped glyphs beyond the limit are neither counted nor reported
        Assert.Equal((true, 0), (unmappedBefore.IsTruncated, unmappedBefore.Statistics.UnmappedGlyphCount));
        Assert.DoesNotContain(unmappedBefore.Issues, issue => issue.Kind == PdfIssueKind.UnmappedGlyphs);
        Assert.Contains(unmappedBefore.Issues, issue => issue.LimitName == "MaxLetters");
        Assert.Equal(1, unmappedInside.Statistics.UnmappedGlyphCount);
        Assert.Equal(1, Assert.Single(unmappedInside.Issues, issue => issue.Kind == PdfIssueKind.UnmappedGlyphs).Count);

        // Assert: hidden letters beyond the limit are neither counted nor reported, on both paths
        Assert.Equal((PdfLayoutSource.Geometry, PdfLayoutSource.Structure), (geometryBefore.Source, structureBefore.Source));
        foreach (var page in new[] { geometryBefore, structureBefore })
        {
            Assert.Equal(0, page.Statistics.HiddenGlyphCount);
            Assert.Empty(page.Statistics.HiddenGlyphReasonCounts);
            Assert.DoesNotContain(page.Issues, issue => issue.Kind == PdfIssueKind.HiddenText);
            Assert.NotEqual(PdfLayoutContentKind.OcrLayer, page.ContentKind);
        }

        // Assert: hidden letters inside the limit are counted and reported with their own count
        foreach (var page in new[] { geometryInside, structureInside })
        {
            Assert.Equal(7, page.Statistics.HiddenGlyphCount);
            Assert.Equal(7, page.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.InvisibleRenderMode]);
            Assert.Equal(7, Assert.Single(page.Issues, issue => issue.Kind == PdfIssueKind.HiddenText).Count);
        }
    }

    /// <summary>
    ///     Proves that for caller-extracted letters the unmapped glyphs are counted from the letters and reported by
    ///     one issue per font, with no content or font issues, and that a letter the applied replacement text covers is
    ///     not counted.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnalyzeLetters_UnmappedLetters_CountAndIssuePerFont()
    {
        // Arrange: letters of a known font and a CID font without ToUnicode (three unmapped), and an unknown operator
        // the analysis of letters cannot see
        using var document = RawPdfFile.OpenText("BT /F1 10 Tf 72 700 Td (a) Tj /F2 10 Tf <000700080009> Tj ET foo", withCidFont: true);
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;
        using var coveredDocument = RawPdfFile.OpenText("/Span << /ActualText (xyz) >> BDC BT /F2 10 Tf 72 700 Td <000700080009> Tj ET EMC", withCidFont: true);
        var covered = PdfTextExtractor.Extract(coveredDocument.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Act: analyze the letters, and the letters whose text a replacement supplies, with and without applying it
        var layout = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, null, TestContext.Current.CancellationToken);
        var coveredLayout = PdfLayoutAnalyzer.AnalyzeLetters(page, covered, null, null, cancellationToken: TestContext.Current.CancellationToken);
        var uncoveredLayout = PdfLayoutAnalyzer.AnalyzeLetters(page, covered, null, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { ApplyActualText = false } }, TestContext.Current.CancellationToken);

        // Assert: three letters are unmapped, with one issue for the font and none for the defect
        Assert.Equal(3, layout.Statistics.UnmappedGlyphCount);
        var issue = Assert.Single(layout.Issues);
        Assert.Equal((PdfIssueKind.UnmappedGlyphs, 3, "CidFont", 0), (issue.Kind, issue.Count, issue.FontName, issue.PageIndex));
        Assert.Contains("ToUnicode", issue.Message, StringComparison.Ordinal);

        // Assert: replacement text covers the letters when it is applied
        Assert.Equal((0, 3), (coveredLayout.Statistics.UnmappedGlyphCount, uncoveredLayout.Statistics.UnmappedGlyphCount));
        Assert.Empty(coveredLayout.Issues);
    }

    /// <summary>
    ///     Proves that letters beyond the letter limit of caller-extracted letters are explained by a limit issue.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnalyzeLetters_MaxLetters_LimitIssue()
    {
        // Arrange: eleven letters and a limit of five
        using var document = RawPdfFile.OpenText("BT /F1 10 Tf 72 700 Td (Hello world) Tj ET");
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Act: analyze the letters with the limit
        var layout = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, new PdfLayoutOptions { MaxLettersPerPage = 5 }, TestContext.Current.CancellationToken);

        // Assert: the page is truncated and the issue names the limit
        Assert.True(layout.IsTruncated);
        var limit = Assert.Single(layout.Issues);
        Assert.Equal((PdfIssueKind.LimitReached, "MaxLetters", 5L), (limit.Kind, limit.LimitName, limit.LimitValue));
    }

    /// <summary>
    ///     Proves that the document lists its document-level issues first and then the issues of each page in page
    ///     order, and sums the pages' statistics, the hidden glyphs per reason included.
    /// </summary>
    [Fact]
    public void PdfLayoutDocument_Issues_DocumentLevelFirstThenPagesInOrder()
    {
        // Arrange: two pages with issues and unmapped counts, and one document-level issue
        var documentIssue = new PdfIssue(PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, "document");
        var first = new PdfIssue(PdfIssueKind.UnmappedGlyphs, PdfIssueSeverity.Warning, "first") { PageIndex = 0 };
        var second = new PdfIssue(PdfIssueKind.FontDefect, PdfIssueSeverity.Warning, "second") { PageIndex = 1 };
        var third = new PdfIssue(PdfIssueKind.LimitReached, PdfIssueSeverity.Error, "third") { PageIndex = 1 };
        var pages = new[]
        {
            new PdfLayoutPage([]) { PageIndex = 0, Issues = [first], Statistics = new PdfTextStatistics { UnmappedGlyphCount = 2, HiddenGlyphCount = 1, HiddenGlyphReasonCounts = new Dictionary<PdfHiddenReasons, int> { [PdfHiddenReasons.Transparent] = 1 }, UndeterminedGlyphCount = 2, UndeterminedGlyphReasonCounts = new Dictionary<PdfHiddenReasons, int> { [PdfHiddenReasons.SoftMasked] = 2 } } },
            new PdfLayoutPage([]) { PageIndex = 1, Issues = [second, third], Statistics = new PdfTextStatistics { UnmappedGlyphCount = 5, PrivateUseCount = 3, HiddenGlyphCount = 4, HiddenGlyphReasonCounts = new Dictionary<PdfHiddenReasons, int> { [PdfHiddenReasons.Transparent] = 2, [PdfHiddenReasons.ZeroSize] = 4 }, UndeterminedGlyphCount = 3, UndeterminedGlyphReasonCounts = new Dictionary<PdfHiddenReasons, int> { [PdfHiddenReasons.SoftMasked] = 1, [PdfHiddenReasons.BackdropUnknown] = 2 } }, IsTruncated = true },
        };

        // Act: build the document with and without document-level issues
        var document = new PdfLayoutDocument(pages, [documentIssue]);
        var plain = new PdfLayoutDocument(pages);

        // Assert: document issues come first, then each page's in page order, and the counts add up
        Assert.Equal([documentIssue, first, second, third], document.Issues);
        Assert.Equal([first, second, third], plain.Issues);
        Assert.Equal((7, 7), (document.Statistics.UnmappedGlyphCount, plain.Statistics.UnmappedGlyphCount));
        Assert.Equal((3, 5), (document.Statistics.PrivateUseCount, document.Statistics.HiddenGlyphCount));
        Assert.Equal(3, document.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.Transparent]);
        Assert.Equal(4, document.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.ZeroSize]);
        Assert.Equal((5, 5), (document.Statistics.UndeterminedGlyphCount, plain.Statistics.UndeterminedGlyphCount));
        Assert.Equal(3, document.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.SoftMasked]);
        Assert.Equal(2, document.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.BackdropUnknown]);
        Assert.Equal(PdfTextStatistics.Empty, new PdfLayoutPage([]).Statistics);
        Assert.Contains(document.Issues, issue => issue.Kind == PdfIssueKind.LimitReached && document.IsTruncated);
    }

    /// <summary>
    ///     Proves that a token that is already cancelled makes every analysis method throw before any work, without
    ///     returning a partial result, and that the same document analyzes normally afterwards.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_PreCancelledToken_Throws()
    {
        // Arrange: a document with a page of text and its letters, and a cancelled token
        using var document = RawPdfFile.OpenText("BT /F1 10 Tf 72 700 Td (Hello world) Tj ET");
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert: every overload that takes a token throws OperationCanceledException
        Assert.ThrowsAny<OperationCanceledException>(() => PdfLayoutAnalyzer.Analyze(document, null, source.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => PdfLayoutAnalyzer.AnalyzePage(document, 0, null, source.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, null, source.Token));

        // Act / Assert: argument validation still comes first, and the document is usable afterwards
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.Analyze(null!, null, source.Token));
        Assert.Equal("Hello world", PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).GetText());
    }

    /// <summary>
    ///     Proves that a token cancelled while the analysis runs is noticed: the analysis reads its input, the token is
    ///     cancelled at a chosen read, and the analysis throws instead of completing, deterministically and without
    ///     any timing.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Analyze_TokenCancelledDuringAnalysis_Throws()
    {
        // Arrange: a document, its letters, and lists that cancel the source while the analysis reads them
        using var document = RawPdfFile.OpenText("BT /F1 10 Tf 72 700 Td (Hello world) Tj ET");
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;
        using var lettersSource = new CancellationTokenSource();
        var cancelLettersOnRead = new CancelOnReadList<PdfLetter>(letters, lettersSource, 3);
        using var pagesSource = new CancellationTokenSource();
        var cancelPagesOnRead = new CancelOnReadList<int>([0], pagesSource, 1);

        // Act / Assert: the letters are read, the source is cancelled at the third letter, and the analysis throws
        Assert.ThrowsAny<OperationCanceledException>(() => PdfLayoutAnalyzer.AnalyzeLetters(page, cancelLettersOnRead, null, null, lettersSource.Token));
        Assert.True(cancelLettersOnRead.Reads >= 3);

        // Act / Assert: the same for the page list of a whole-document analysis
        Assert.ThrowsAny<OperationCanceledException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = cancelPagesOnRead }, pagesSource.Token));
    }

    /// <summary>
    ///     Proves that the default options leave the layout of a page with a filled form field exactly as it is
    ///     without the annotation: the same text, blocks, bounds, issues, truncation, and counts, and no annotation
    ///     text, whether the options are the default, explicit, or the form is absent.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnnotationAppearances_DefaultNone_Unchanged()
    {
        // Arrange: the same page content with a filled widget and without any annotation
        using var withWidget = FilledFormDocument();
        using var without = RawPdfFile.OpenText(AnnotationTestFile.HeadingContent);

        // Act: analyze both with the default options, and the first with None given explicitly
        var plain = PdfLayoutAnalyzer.Analyze(without, null, TestContext.Current.CancellationToken).Pages[0];
        var byDefault = PdfLayoutAnalyzer.Analyze(withWidget, null, TestContext.Current.CancellationToken).Pages[0];
        var explicitNone = PdfLayoutAnalyzer.Analyze(withWidget, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.None } }, TestContext.Current.CancellationToken).Pages[0];

        // Assert: the page is what it is without the annotation, field for field
        foreach (var page in new[] { byDefault, explicitNone })
        {
            Assert.Empty(page.AnnotationTexts);
            Assert.Equal(plain.GetText(), page.GetText());
            Assert.Equal(plain.Items.Select(item => (item.Kind, item.DisplayBounds)), page.Items.Select(item => (item.Kind, item.DisplayBounds)));
            Assert.Equal(plain.Decorations.Count, page.Decorations.Count);
            Assert.Equal(plain.Issues, page.Issues);
            Assert.Equal(
                (plain.IsTruncated, plain.Statistics.UnmappedGlyphCount, plain.Statistics.HiddenGlyphCount, plain.Source, plain.BodyFontSize, plain.Coverage),
                (page.IsTruncated, page.Statistics.UnmappedGlyphCount, page.Statistics.HiddenGlyphCount, page.Source, page.BodyFontSize, page.Coverage));
        }
    }

    /// <summary>
    ///     Proves that on the geometry path the text of a filled widget is reported as a separate item with its field
    ///     name, source, rectangle, and words, and the body (blocks, text, glyph counts) does not contain it.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnnotationAppearances_GeometryPath_WidgetText_SeparateItems()
    {
        // Arrange: a page with a heading and a filled text field whose appearance shows the value
        using var document = FilledFormDocument();

        // Act: analyze with widgets selected
        var page = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Widgets } }, TestContext.Current.CancellationToken).Pages[0];

        // Assert: the body has the heading only, and the item is reported apart with its field and place
        Assert.Equal((PdfLayoutSource.Geometry, "Registration form"), (page.Source, page.GetText()));
        var item = Assert.Single(page.AnnotationTexts);
        Assert.Equal(("name", PdfAnnotationTextSource.Appearance, "Ada Lovelace", 0), (item.FieldName, item.Source, item.Text, item.AnnotationIndex));
        Assert.Equal(["Ada", "Lovelace"], item.Words.Select(word => word.Text));
        Assert.Equal(item.Annotation.Rectangle, item.Rectangle);
        Assert.Equal(item.Annotation.DisplayRectangle, item.DisplayRectangle);
        Assert.Equal("name: Ada Lovelace", item.ToString());
        Assert.Equal(PdfAnnotationTextSource.Appearance, item.Source);

        // Assert: the annotation letters are in no block, decoration, or count
        Assert.All(page.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).SelectMany(word => word.Letters), letter => Assert.Null(letter.SourceAnnotation));
        Assert.Empty(page.Decorations);
        Assert.Equal((0, 0, false), (page.Statistics.UnmappedGlyphCount, page.Statistics.HiddenGlyphCount, page.IsTruncated));
        Assert.Empty(page.Issues);
    }

    /// <summary>
    ///     Proves that a tagged page whose structure is usable stays on the structure path with the same coverage and
    ///     body when annotations are selected, and still gets its annotation items.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnnotationAppearances_StructurePath_TaggedPage_StaysUsableAndHasItems()
    {
        // Arrange: a tagged page whose only paragraph is the heading, with a filled field
        using var document = FilledFormDocument(structure: true);

        // Act: analyze without and with the annotations
        var without = PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages[0];
        var with = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.All } }, TestContext.Current.CancellationToken).Pages[0];

        // Assert: both are laid out from the structure with the same coverage and body
        Assert.Equal((PdfLayoutSource.Structure, "Registration form"), (without.Source, without.GetText()));
        Assert.Equal((without.Source, without.GetText()), (with.Source, with.GetText()));
        Assert.NotNull(with.Coverage);
        Assert.Equal(without.Coverage, with.Coverage);
        Assert.Equal(without.Items.Select(item => item.StructureType), with.Items.Select(item => item.StructureType));

        // Assert: the annotation is an item, and the page is not marked truncated or given an issue
        Assert.Empty(without.AnnotationTexts);
        var item = Assert.Single(with.AnnotationTexts);
        Assert.Equal(("name", "Ada Lovelace"), (item.FieldName, item.Text));
        Assert.Equal((false, 0), (with.IsTruncated, with.Issues.Count));
    }

    /// <summary>
    ///     Proves that letters a caller extracted with annotations selected are partitioned: the annotation letters
    ///     are reported as items (by annotation, in order of appearance) and are not in the body or its counts, also
    ///     when the options select no annotation.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnalyzeLetters_SourceAnnotationLetters_Partitioned()
    {
        // Arrange: the letters of the page extracted with annotations, so some have a source annotation
        using var document = FilledFormDocument();
        var page = document.Pages[0];
        var extracted = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.All }, TestContext.Current.CancellationToken);
        Assert.Contains(extracted.Letters, letter => letter.SourceAnnotation is not null);

        // Act: analyze the letters with the default options
        var layout = PdfLayoutAnalyzer.AnalyzeLetters(page, extracted.Letters, null, null, TestContext.Current.CancellationToken);

        // Assert: the body is the heading, and the annotation letters are an item of the field
        Assert.Equal("Registration form", layout.GetText());
        var item = Assert.Single(layout.AnnotationTexts);
        Assert.Equal(("name", PdfAnnotationTextSource.Appearance, "Ada Lovelace"), (item.FieldName, item.Source, item.Text));
        Assert.Equal(extracted.Letters.Count(letter => letter.SourceAnnotation is null), layout.Blocks.Sum((PdfLayoutBlock block) => block.Lines.Sum((PdfLayoutLine line) => line.Words.Sum((PdfLayoutWord word) => word.Letters.Count))));
        Assert.Empty(layout.Issues);

        // Act / Assert: letters without annotations give no item
        var plain = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        Assert.Empty(PdfLayoutAnalyzer.AnalyzeLetters(page, plain.Letters, null, null, TestContext.Current.CancellationToken).AnnotationTexts);
    }

    /// <summary>
    ///     Proves that a widget without an appearance is reported with the value of its form field, as a form value
    ///     item without words, and that a widget with neither appearance nor value gives no item.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnnotationAppearances_FormValueItem_WhenNoAppearance()
    {
        // Arrange: a filled field without an appearance, an empty one without an appearance, and one with an appearance
        using var document = AnnotationTestFile.Open(
            new Dictionary<int, string>
            {
                [10] = AnnotationTestFile.TextWidget("city", "Paris", "[72 600 272 620]", null),
                [11] = AnnotationTestFile.TextWidget("empty", null, "[72 560 272 580]", null),
                [12] = AnnotationTestFile.TextWidget("name", "Ada", "[72 520 272 540]", 13),
                [13] = AnnotationTestFile.TextAppearance("Ada"),
            },
            [10, 11, 12]);

        // Act: analyze with widgets selected
        var page = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Widgets } }, TestContext.Current.CancellationToken).Pages[0];

        // Assert: the form value item has no words, and the items are in annotation order
        Assert.Equal(["city", "name"], page.AnnotationTexts.Select(item => item.FieldName));
        Assert.Equal([PdfAnnotationTextSource.FormValue, PdfAnnotationTextSource.Appearance], page.AnnotationTexts.Select(item => item.Source));
        Assert.Equal(["Paris", "Ada"], page.AnnotationTexts.Select(item => item.Text));
        Assert.Empty(page.AnnotationTexts[0].Words);
        Assert.Equal([0, 2], page.AnnotationTexts.Select(item => item.AnnotationIndex));
    }

    /// <summary>
    ///     Proves that the lines of an annotation's appearance are grouped by the body's word and line grouping: the
    ///     text has one line per line of the appearance, the words are listed, and the kinds select what is reported.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnnotationAppearances_Items_WordsAndTextBuilt()
    {
        // Arrange: a field with two lines, a free text, and a stamp
        using var document = AnnotationTestFile.Open(
            new Dictionary<int, string>
            {
                [10] = AnnotationTestFile.TextWidget("address", "x", "[72 600 272 640]", 11),
                [11] = AnnotationTestFile.TextAppearance("12 Main Street", "Springfield"),
                [12] = AnnotationTestFile.Annotation("FreeText", "[72 500 272 540]", 13),
                [13] = AnnotationTestFile.TextAppearance("Check this"),
                [14] = AnnotationTestFile.Annotation("Stamp", "[72 400 272 440]", 15),
                [15] = AnnotationTestFile.TextAppearance("APPROVED"),
            },
            [10]);

        // Act: analyze with each kind alone, then all
        PdfLayoutPage Analyze(PdfAnnotationAppearanceKinds kinds) =>
            PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = kinds } }, TestContext.Current.CancellationToken).Pages[0];
        var widgets = Analyze(PdfAnnotationAppearanceKinds.Widgets);
        var freeText = Analyze(PdfAnnotationAppearanceKinds.FreeText);
        var stamps = Analyze(PdfAnnotationAppearanceKinds.Stamps);
        var all = Analyze(PdfAnnotationAppearanceKinds.All);

        // Assert: the two lines of the field give two lines of text and the words in order
        var address = Assert.Single(widgets.AnnotationTexts);
        Assert.Equal("12 Main Street\nSpringfield", address.Text);
        Assert.Equal(["12", "Main", "Street", "Springfield"], address.Words.Select(word => word.Text));
        Assert.Equal("Check this", Assert.Single(freeText.AnnotationTexts).Text);
        Assert.Equal(("APPROVED", null), (Assert.Single(stamps.AnnotationTexts).Text, stamps.AnnotationTexts[0].FieldName));
        Assert.Equal(["address", null, null], all.AnnotationTexts.Select(item => item.FieldName));
        Assert.Equal([0, 1, 2], all.AnnotationTexts.Select(item => item.AnnotationIndex));
        Assert.Equal("Registration form", all.GetText());
    }

    /// <summary>
    ///     Proves that an annotation with the hidden flag gives no item.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnnotationAppearances_HiddenAnnotation_NoItem()
    {
        // Arrange: a visible field and a field with the Hidden flag (2)
        using var document = AnnotationTestFile.Open(
            new Dictionary<int, string>
            {
                [10] = AnnotationTestFile.TextWidget("shown", "Visible", "[72 600 272 620]", 11),
                [11] = AnnotationTestFile.TextAppearance("Visible"),
                [12] = AnnotationTestFile.TextWidget("secret", "Secret", "[72 560 272 580]", 13, flags: 2),
                [13] = AnnotationTestFile.TextAppearance("Secret"),
            },
            [10, 12]);

        // Act: analyze with widgets selected
        var page = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Widgets } }, TestContext.Current.CancellationToken).Pages[0];

        // Assert: only the visible field is reported
        Assert.Equal(["shown"], page.AnnotationTexts.Select(item => item.FieldName));
        Assert.DoesNotContain("Secret", string.Join(' ', page.AnnotationTexts.Select(item => item.Text)), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the issues of the annotation extraction (here the summary of skipped annotations) are merged
    ///     into the issues of the page, on the geometry and the structure path, and not into the page when no
    ///     annotation is selected.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnnotationAppearances_IssuesMergedIntoPageIssues()
    {
        // Arrange: a widget without an appearance and without a value, which is skipped and counted
        var annotations = new Dictionary<int, string> { [10] = AnnotationTestFile.TextWidget("blank", null, "[72 600 272 620]", null) };
        using var geometric = AnnotationTestFile.Open(annotations, [10]);
        using var tagged = AnnotationTestFile.Open(annotations, [10], structure: true);
        var options = new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Widgets } };

        // Act: analyze with and without the annotations
        var geometryPage = PdfLayoutAnalyzer.Analyze(geometric, options, TestContext.Current.CancellationToken).Pages[0];
        var structurePage = PdfLayoutAnalyzer.Analyze(tagged, options, TestContext.Current.CancellationToken).Pages[0];

        // Assert: each page has the summary issue, attributed to the page, and no annotation item
        foreach (var page in new[] { geometryPage, structurePage })
        {
            var issue = Assert.Single(page.Issues);
            Assert.Equal((PdfIssueKind.AnnotationAppearance, PdfIssueSeverity.Information, page.PageIndex), (issue.Kind, issue.Severity, issue.PageIndex));
            Assert.Empty(page.AnnotationTexts);
        }

        Assert.Equal((PdfLayoutSource.Geometry, PdfLayoutSource.Structure), (geometryPage.Source, structurePage.Source));
        Assert.Empty(PdfLayoutAnalyzer.Analyze(geometric, null, TestContext.Current.CancellationToken).Pages[0].Issues);
    }

    /// <summary>
    ///     Proves that an undefined annotation kind flag is rejected when it is set on the text options, and that the
    ///     kinds of the text options decide which annotations are read; the body never contains annotation text.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnnotationAppearances_TextOptionsValidationAndKinds()
    {
        // Arrange: a field and a free text with appearances
        using var document = AnnotationTestFile.Open(
            new Dictionary<int, string>
            {
                [10] = AnnotationTestFile.TextWidget("name", "Ada", "[72 600 272 620]", 11),
                [11] = AnnotationTestFile.TextAppearance("Ada"),
                [12] = AnnotationTestFile.Annotation("FreeText", "[72 500 272 540]", 13),
                [13] = AnnotationTestFile.TextAppearance("Note"),
            },
            [10]);
        var textWidgets = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Widgets };

        // Act: the text options alone, and the layout option over text options of another kind
        var byText = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = textWidgets }, TestContext.Current.CancellationToken).Pages[0];
        var freeText = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = textWidgets with { AnnotationAppearances = PdfAnnotationAppearanceKinds.FreeText } }, TestContext.Current.CancellationToken).Pages[0];

        // Assert: the text options select the widgets; the layout option replaces them; the body is the heading only
        Assert.Equal(["Ada"], byText.AnnotationTexts.Select(item => item.Text));
        Assert.Equal(["Note"], freeText.AnnotationTexts.Select(item => item.Text));
        Assert.Equal(["Registration form", "Registration form"], new[] { byText.GetText(), freeText.GetText() });

        // Assert: an undefined flag is an option error naming the option
        var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
            PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = (PdfAnnotationAppearanceKinds)64 } }, TestContext.Current.CancellationToken));
        Assert.Equal("value", error.ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PdfLayoutAnalyzer.AnalyzeLetters(document.Pages[0], [], null, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = (PdfAnnotationAppearanceKinds)64 } }, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that a cancelled token stops an analysis that extracts annotations, throwing
    ///     <see cref="OperationCanceledException"/> and returning no partial result.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_AnnotationAppearances_Cancellation_Throws()
    {
        // Arrange: a filled form and a cancelled token
        using var document = FilledFormDocument();
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert: the analysis throws, and the document analyzes normally afterwards
        Assert.ThrowsAny<OperationCanceledException>(() =>
            PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.All } }, source.Token));
        var page = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.All } }, TestContext.Current.CancellationToken).Pages[0];
        Assert.Single(page.AnnotationTexts);
    }

    /// <summary>
    ///     Proves that the structured regions of a tagged page are reported by default, are removed (without changing
    ///     the items) by switching the option off, are absent on a page laid out by geometry, and that the outermost
    ///     region of an item is found.
    /// </summary>
    [Fact]
    public void PdfLayoutAnalyzer_Options_StructuredRegions_DefaultOnOffAndGeometry()
    {
        // Arrange: a tagged page with a one-row table of two cells, and a paragraph outside of it
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("TD", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Left"))
                .Tagged("TD", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 200, 700, Leading, "Right"))
                .Tagged("P", 2, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 600, Leading, "Outside"))
                .Finish();
            var root = structure.Element(null, "Document");
            var row = structure.Element(structure.Element(root, "Table", pages[0]), "TR");
            structure.Mcid(structure.Element(row, "TD"), 0);
            structure.Mcid(structure.Element(row, "TD"), 1);
            structure.Mcid(structure.Element(root, "P", pages[0]), 2);
        });

        // Act: analyze with the default, with the option off, and by geometry
        var regions = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var off = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { StructuredRegions = false }, TestContext.Current.CancellationToken).Pages[0];
        var geometry = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Mode = PdfLayoutMode.Geometry }, TestContext.Current.CancellationToken).Pages[0];

        // Assert: one table with the two cells; the items, blocks, and text are the same without regions
        var table = Assert.IsType<PdfLayoutTable>(Assert.Single(regions.Regions));
        Assert.Equal(["Left", "Right"], Assert.Single(table.Rows).Cells.Select(cell => cell.Text));
        Assert.Empty(off.Regions);
        Assert.Equal(regions.Blocks.Select(block => block.Text), off.Blocks.Select(block => block.Text));

        // Assert: the outermost region of an item is the table for its cells and none for the paragraph or without regions
        Assert.Same(table, regions.GetRegionOf(regions.Blocks.Single(block => block.Text == "Left")));
        Assert.Null(regions.GetRegionOf(regions.Blocks.Single(block => block.Text == "Outside")));
        Assert.Null(off.GetRegionOf(off.Items[0]));

        // Assert: a page laid out by geometry has no regions
        Assert.Equal(PdfLayoutSource.Geometry, geometry.Source);
        Assert.Empty(geometry.Regions);
    }

    /// <summary>
    ///     Builds a document with plain text, white text on the white page, and black text under a blend mode that
    ///     cannot be evaluated (undetermined).
    /// </summary>
    /// <returns>The opened document; the caller disposes it.</returns>
    private static PdfDocument OpenUndeterminedPage() =>
        RawPdfFile.Open(
            "BT /F1 10 Tf 72 700 Td (Plain) Tj ET BT /F1 10 Tf 1 g 72 650 Td (Pale) Tj ET /Bog gs BT /F1 10 Tf 0 g 72 600 Td (Maybe) Tj ET",
            "/Font << /F1 5 0 R >> /ExtGState << /Bog << /BM /Bogus >> >>",
            new Dictionary<int, string> { [5] = RawPdfFile.Helvetica });

    /// <summary>
    ///     Builds a document with a heading and one filled text field whose appearance shows the value.
    /// </summary>
    /// <param name="structure">Whether the page is tagged.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    private static PdfDocument FilledFormDocument(bool structure = false) =>
        AnnotationTestFile.Open(
            new Dictionary<int, string>
            {
                [10] = AnnotationTestFile.TextWidget("name", "Ada Lovelace", "[72 600 272 640]", 11),
                [11] = AnnotationTestFile.TextAppearance("Ada Lovelace"),
            },
            [10],
            structure: structure);
}
