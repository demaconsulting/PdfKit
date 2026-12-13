using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout.Tests.TestSupport;

/// <summary>
///     Builds synthetic PDF pages with the public PdfKitCore document and content API and runs them through text
///     extraction, so layout tests work on real letters from a saved and reopened file.
/// </summary>
/// <remarks>
///     Every document is created, drawn on a US Letter page (612 by 792 points), saved to bytes, and opened again, so
///     the letters come from the same parsing and interpretation path as any PDF file. The caller disposes the
///     returned document.
/// </remarks>
internal static class LayoutTestDocuments
{
    /// <summary>
    ///     Builds a one-page document from a drawing callback and opens the saved bytes.
    /// </summary>
    /// <param name="draw">Draws the page content with the content builder.</param>
    /// <returns>The reopened document; the caller disposes it.</returns>
    public static PdfDocument Build(Action<PdfContentBuilder> draw)
    {
        // Create the page, draw it, and save the document
        byte[] bytes;
        using (var built = PdfDocument.Create())
        {
            var page = built.AddPage(PdfPageSize.Letter);
            var content = page.BeginContent();
            draw(content);
            content.Finish();
            bytes = built.ToArray();
        }

        // Open the saved bytes, as a reader of the file would
        return PdfDocument.Open(bytes);
    }

    /// <summary>
    ///     Extracts the letters of a document's first page and projects them into layout glyphs.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="directionTolerance">The direction bucket width in degrees.</param>
    /// <returns>The glyphs in content order.</returns>
    public static IReadOnlyList<LayoutGlyph> Glyphs(PdfDocument document, double directionTolerance = 1.0)
    {
        var page = document.Pages[0];
        return LayoutGlyph.Project(page, PdfTextExtractor.Extract(page).Letters, directionTolerance);
    }

    /// <summary>
    ///     Builds a one-page document from a drawing callback and returns its layout glyphs.
    /// </summary>
    /// <param name="draw">Draws the page content with the content builder.</param>
    /// <returns>The glyphs in content order.</returns>
    public static IReadOnlyList<LayoutGlyph> Glyphs(Action<PdfContentBuilder> draw)
    {
        using var document = Build(draw);
        return Glyphs(document);
    }

    /// <summary>
    ///     Builds a one-page document from a drawing callback and groups its letters into words.
    /// </summary>
    /// <param name="draw">Draws the page content with the content builder.</param>
    /// <param name="options">The word options, or null for the defaults.</param>
    /// <returns>The words.</returns>
    public static IReadOnlyList<PdfLayoutWord> Words(Action<PdfContentBuilder> draw, PdfWordOptions? options = null)
    {
        var effective = options ?? PdfWordOptions.Default;
        using var document = Build(draw);
        return WordGrouper.Group(Glyphs(document, effective.DirectionTolerance), effective);
    }

    /// <summary>
    ///     Builds a one-page document from a drawing callback and groups its letters into words and lines.
    /// </summary>
    /// <param name="draw">Draws the page content with the content builder.</param>
    /// <param name="options">The line options, or null for the defaults.</param>
    /// <returns>The lines.</returns>
    public static IReadOnlyList<PdfLayoutLine> Lines(Action<PdfContentBuilder> draw, PdfLineOptions? options = null) =>
        LineGrouper.Group(Words(draw), options ?? PdfLineOptions.Default);

    /// <summary>
    ///     Builds a one-page document from a drawing callback and segments its letters into blocks.
    /// </summary>
    /// <param name="draw">Draws the page content with the content builder.</param>
    /// <param name="options">The block options, or null for the defaults.</param>
    /// <returns>The blocks.</returns>
    public static IReadOnlyList<PdfLayoutBlock> Blocks(Action<PdfContentBuilder> draw, PdfBlockOptions? options = null)
    {
        using var document = Build(draw);
        return PageBlocks(document, 0, options);
    }

    /// <summary>
    ///     Builds a multi-page document, drawing each page with a callback that receives the page index.
    /// </summary>
    /// <param name="pageCount">The number of pages.</param>
    /// <param name="draw">Draws one page with the content builder.</param>
    /// <returns>The reopened document; the caller disposes it.</returns>
    public static PdfDocument BuildPages(int pageCount, Action<PdfContentBuilder, int> draw)
    {
        // Create the pages, draw them, and save the document
        byte[] bytes;
        using (var built = PdfDocument.Create())
        {
            for (var index = 0; index < pageCount; index++)
            {
                var content = built.AddPage(PdfPageSize.Letter).BeginContent();
                draw(content, index);
                content.Finish();
            }

            bytes = built.ToArray();
        }

        // Open the saved bytes, as a reader of the file would
        return PdfDocument.Open(bytes);
    }

    /// <summary>
    ///     Segments the letters of one page of a document into blocks, leaving out letters marked as artifacts.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="pageIndex">The index of the page.</param>
    /// <param name="options">The block options, or null for the defaults.</param>
    /// <returns>The blocks of the page.</returns>
    public static IReadOnlyList<PdfLayoutBlock> PageBlocks(PdfDocument document, int pageIndex, PdfBlockOptions? options = null) =>
        BlocksOf(PageGlyphs(document, pageIndex).Where(glyph => !glyph.IsArtifact).ToList(), options);

    /// <summary>
    ///     Extracts the letters of one page of a document and projects them into layout glyphs.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="pageIndex">The index of the page.</param>
    /// <returns>The glyphs in content order, artifacts included.</returns>
    public static IReadOnlyList<LayoutGlyph> PageGlyphs(PdfDocument document, int pageIndex)
    {
        var page = document.Pages[pageIndex];
        return LayoutGlyph.Project(page, PdfTextExtractor.Extract(page).Letters, PdfWordOptions.Default.DirectionTolerance);
    }

    /// <summary>
    ///     Groups glyphs into words, lines, and blocks with the default word and line options.
    /// </summary>
    /// <param name="glyphs">The glyphs.</param>
    /// <param name="options">The block options, or null for the defaults.</param>
    /// <returns>The blocks.</returns>
    public static IReadOnlyList<PdfLayoutBlock> BlocksOf(IReadOnlyList<LayoutGlyph> glyphs, PdfBlockOptions? options = null) =>
        BlockSegmenter.Segment(
            LineGrouper.Group(WordGrouper.Group(glyphs, PdfWordOptions.Default), PdfLineOptions.Default),
            options ?? PdfBlockOptions.Default);

    /// <summary>
    ///     Analyzes the first page of a document the way the layout pipeline does: blocks, columns, figures from the
    ///     drawn images, and the reading order of blocks and figures together.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="figureOptions">The figure options, or null for the defaults.</param>
    /// <returns>The analyzed page.</returns>
    public static TestPageLayout Analyze(PdfDocument document, PdfFigureOptions? figureOptions = null)
    {
        // Group the text and find the columns
        var page = document.Pages[0];
        var glyphs = PageGlyphs(document, 0);
        var blocks = BlocksOf(glyphs.Where(glyph => !glyph.IsArtifact).ToList());
        var columns = BlockSegmenter.DetectColumns(blocks, PdfBlockOptions.Default);

        // Find the figures and order blocks and figures together
        var figures = FigureDetector.Detect(
            PdfImageExtractor.Extract(page), glyphs, blocks, page.DisplayWidth, page.DisplayHeight, true, figureOptions ?? PdfFigureOptions.Default);
        var (items, isApproximate) = ReadingOrderDetector.Order([.. blocks, .. figures], PdfReadingOrderOptions.Default);
        return new TestPageLayout(blocks, columns, figures, items, isApproximate);
    }

    /// <summary>
    ///     Builds a one-page document from a drawing callback and analyzes it (see <see cref="Analyze(PdfDocument, PdfFigureOptions?)"/>).
    /// </summary>
    /// <param name="draw">Draws the page content with the content builder.</param>
    /// <param name="figureOptions">The figure options, or null for the defaults.</param>
    /// <returns>The analyzed page.</returns>
    public static TestPageLayout Analyze(Action<PdfContentBuilder> draw, PdfFigureOptions? figureOptions = null)
    {
        using var document = Build(draw);
        return Analyze(document, figureOptions);
    }

    /// <summary>
    ///     Draws a paragraph wrapped to a width, one line below the other.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="font">The font.</param>
    /// <param name="size">The font size.</param>
    /// <param name="x">The left edge of the text.</param>
    /// <param name="y">The baseline of the first line, in page space (y up).</param>
    /// <param name="width">The width the lines are wrapped to.</param>
    /// <param name="leading">The distance between baselines.</param>
    /// <param name="text">The text of the paragraph.</param>
    /// <returns>The content builder.</returns>
    public static PdfContentBuilder Paragraph(
        this PdfContentBuilder content,
        PdfFont font,
        double size,
        double x,
        double y,
        double width,
        double leading,
        string text) =>
        content.TextLines(font, size, x, y, leading, Wrap(font, size, width, text));

    /// <summary>
    ///     Wraps a text into lines no wider than a width, breaking at spaces.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="size">The font size.</param>
    /// <param name="width">The largest line width.</param>
    /// <param name="text">The text.</param>
    /// <returns>The lines.</returns>
    public static string[] Wrap(PdfFont font, double size, double width, string text)
    {
        var lines = new List<string>();
        var line = string.Empty;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && font.MeasureWidth(candidate, size) > width)
            {
                lines.Add(line);
                line = word;
                continue;
            }

            line = candidate;
        }

        if (line.Length > 0)
        {
            lines.Add(line);
        }

        return [.. lines];
    }

    /// <summary>
    ///     Returns deterministic filler text: words drawn from a fixed vocabulary by a seeded generator, so different
    ///     seeds give different paragraphs.
    /// </summary>
    /// <param name="seed">The seed.</param>
    /// <param name="wordCount">The number of words.</param>
    /// <returns>The text.</returns>
    public static string Filler(int seed, int wordCount)
    {
        string[] vocabulary =
        [
            "layout", "page", "reading", "column", "block", "line", "word", "letter", "figure", "order", "text",
            "analysis", "document", "paragraph", "image", "region", "header", "footer", "table", "caption", "margin",
            "gutter", "number", "content", "stream", "font", "size", "space", "width", "height", "position", "result",
        ];
        var state = (uint)seed * 2654435761u + 12345u;
        var words = new string[wordCount];
        for (var index = 0; index < wordCount; index++)
        {
            state = (state * 1103515245u) + 12345u;
            words[index] = vocabulary[(int)((state >> 16) % (uint)vocabulary.Length)];
        }

        return string.Join(' ', words);
    }

    /// <summary>
    ///     Draws one line of invisible text (rendering mode 3), such as the text layer text recognition puts under the
    ///     image of a scanned page.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="x">The left edge of the text.</param>
    /// <param name="y">The baseline, in page space (y up).</param>
    /// <param name="text">The text.</param>
    /// <returns>The content builder.</returns>
    public static PdfContentBuilder InvisibleText(this PdfContentBuilder content, double x, double y, string text) =>
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 10).SetTextRenderingMode(PdfTextRenderingMode.Invisible).MoveText(x, y).ShowText(text).EndText();

    /// <summary>
    ///     Draws a solid image (one gray pixel scaled to a rectangle).
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="x">The left edge, in page space.</param>
    /// <param name="y">The bottom edge, in page space (y up).</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <returns>The content builder.</returns>
    public static PdfContentBuilder Picture(this PdfContentBuilder content, double x, double y, double width, double height) =>
        content.DrawImage(PdfImage.FromPixels([0, 128, 255], 1, 1, PdfPixelFormat.Rgb24), x, y, width, height);

    /// <summary>
    ///     Draws lines of text, one below the other, with a font and size.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="font">The font.</param>
    /// <param name="size">The font size.</param>
    /// <param name="x">The left edge of the text.</param>
    /// <param name="y">The baseline of the first line, in page space (y up).</param>
    /// <param name="leading">The distance between baselines.</param>
    /// <param name="lines">The lines of text.</param>
    /// <returns>The content builder.</returns>
    public static PdfContentBuilder TextLines(
        this PdfContentBuilder content,
        PdfFont font,
        double size,
        double x,
        double y,
        double leading,
        params string[] lines)
    {
        content.BeginText().SetFont(font, size).MoveText(x, y);
        for (var index = 0; index < lines.Length; index++)
        {
            if (index > 0)
            {
                content.MoveText(0, -leading);
            }

            content.ShowText(lines[index]);
        }

        return content.EndText();
    }

    /// <summary>
    ///     Builds a tagged document: creates the pages, lets a callback draw them and add their structure, writes the
    ///     catalog entries of a tagged document, and opens the saved bytes.
    /// </summary>
    /// <param name="pageCount">The number of pages.</param>
    /// <param name="build">Draws the pages (each with <see cref="PdfPage.BeginContent"/>) and adds the structure elements.</param>
    /// <param name="suspects">Whether the mark information says the tags are suspect.</param>
    /// <returns>The reopened document; the caller disposes it.</returns>
    public static PdfDocument BuildTagged(int pageCount, Action<IReadOnlyList<PdfPage>, TestStructureBuilder> build, bool suspects = false)
    {
        // Create the pages, draw them with their structure, and save the document
        byte[] bytes;
        using (var built = PdfDocument.Create())
        {
            var pages = Enumerable.Range(0, pageCount).Select(_ => built.AddPage(PdfPageSize.Letter)).ToList();
            var structure = new TestStructureBuilder(built);
            build(pages, structure);
            structure.Finish(suspects);
            bytes = built.ToArray();
        }

        // Open the saved bytes, as a reader of the file would
        return PdfDocument.Open(bytes);
    }

    /// <summary>
    ///     Draws content inside a marked-content sequence with a tag and a marked-content identifier.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="tag">The tag, such as <c>P</c> or <c>Figure</c>.</param>
    /// <param name="mcid">The marked-content identifier.</param>
    /// <param name="draw">Draws the tagged content.</param>
    /// <returns>The content builder.</returns>
    public static PdfContentBuilder Tagged(this PdfContentBuilder content, string tag, int mcid, Func<PdfContentBuilder, PdfContentBuilder> draw) =>
        draw(content.BeginMarkedContent(new PdfName(tag), mcid)).EndMarkedContent();

    /// <summary>
    ///     Draws content inside an <c>/Artifact</c> marked-content sequence of type <c>/Pagination</c>.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="subtype">The artifact subtype (such as <c>Header</c> or <c>Footer</c>), or null for none.</param>
    /// <param name="draw">Draws the artifact content.</param>
    /// <returns>The content builder.</returns>
    public static PdfContentBuilder Artifact(this PdfContentBuilder content, string? subtype, Func<PdfContentBuilder, PdfContentBuilder> draw)
    {
        var properties = new PdfDictionary { ["Type"] = new PdfName("Pagination") };
        if (subtype is not null)
        {
            properties["Subtype"] = new PdfName(subtype);
        }

        return draw(content.BeginMarkedContent(new PdfName("Artifact"), properties)).EndMarkedContent();
    }
}
