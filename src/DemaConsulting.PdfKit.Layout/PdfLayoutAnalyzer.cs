namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Analyzes the layout of PDF pages: groups their letters into words, lines, and blocks, finds columns, figures,
///     running headers, footers, and page numbers, and orders blocks and figures for reading, using the tagged
///     structure of a document where it is usable.
/// </summary>
/// <remarks>
///     <para>
///         <b>Two paths.</b> With <see cref="PdfLayoutMode.Automatic"/> (the default), the document's structure tree
///         is read first. When PdfKitCore reports it usable (<see cref="PdfStructureTree.IsUsable"/>), the logical
///         structure is read, and each page whose own verdict is usable (<see cref="PdfLogicalPage.IsUsable"/>) is laid
///         out from it: its items follow the logical order and carry structure types. Every other page, and every
///         page with <see cref="PdfLayoutMode.Geometry"/>, is laid out by geometry: its letters and drawn images are
///         extracted, letters marked as artifacts become decorations, the rest are grouped into words, lines, and
///         blocks, repeating headers and footers are found across the analyzed pages, columns and figures are
///         detected, and blocks and figures are ordered together for reading. <see cref="PdfLayoutPage.Source"/>
///         states the path of each page.
///     </para>
///     <para>
///         <b>Cost.</b> An untagged document's pages are extracted once. A tagged document with a usable tree is read
///         once by the logical reading (each page extracted once); pages whose structure is not usable are then
///         extracted again for the geometry path, because the logical reading does not expose a page's letters in
///         content order. When <see cref="PdfLayoutOptions.PageIndexes"/> selects some pages only, the structure tree
///         is re-read for each of them (see <see cref="PdfLogicalStructure.ReadPage(PdfPage, PdfLogicalReadingOptions)"/>).
///     </para>
///     <para>
///         <b>Bounded and deterministic.</b> At most <see cref="PdfLayoutOptions.MaxLettersPerPage"/> letters of a
///         page are analyzed (the page is flagged <see cref="PdfLayoutPage.IsTruncated"/> otherwise, as it is when
///         PdfKitCore's extraction limits cut the page), neighbor searches are capped, and pages with more items than
///         the reading order's graph limit are ordered approximately and flagged. The same document and options give
///         the same result.
///     </para>
///     <para>
///         <b>Body and decorations.</b> Each result page splits its content in two that never overlap:
///         <see cref="PdfLayoutPage.Items"/> is the body in reading order (blocks and figures), and
///         <see cref="PdfLayoutPage.Decorations"/> holds the running headers, footers, page numbers, margin texts, and
///         artifacts taken out of it. Content the page marks as an artifact is a decoration unless
///         <see cref="PdfLayoutOptions.HonorArtifacts"/> is off; headers and footers that are not marked are found by
///         comparing each geometric page with its neighbors, which only <see cref="Analyze"/> does (see
///         <see cref="PdfLayoutOptions.HeadersFooters"/>). Use the items for the body only; merge items and
///         decorations by <see cref="PdfLayoutItem.DisplayBounds"/> for everything in page order.
///     </para>
///     <para>
///         <b>Thread safety.</b> The methods are stateless, but analysis loads the document's objects, so a document
///         must not be analyzed or used from several threads at once. The results are immutable and safe to share.
///     </para>
/// </remarks>
/// <example>
///     Analyze a report, print each page's body in reading order, report its running headers, footers, and page
///     numbers apart, and analyze letters extracted separately (which cannot find repeated headers):
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Layout;
///
///     using var document = PdfDocument.Open("report.pdf");
///
///     // Several pages at once, so that repeated headers and footers can be found by comparing the pages
///     var layout = PdfLayoutAnalyzer.Analyze(document);
///     foreach (var page in layout.Pages)
///     {
///         // Source says how the page was laid out: tagged pages carry structure types, geometric ones do not
///         Console.WriteLine($"Page {page.PageIndex + 1} ({page.Source}), {page.Width} x {page.Height} points");
///
///         // The body only: blocks and figures in reading order, with no header, footer, or page number
///         foreach (var item in page.Items)
///         {
///             var text = item is PdfLayoutBlock block ? block.Text.Replace('\n', ' ') : "(image)";
///             var type = page.Source == PdfLayoutSource.Structure ? item.StructureType?.ToString() : item.Kind.ToString();
///             var bounds = item.DisplayBounds; // points, origin at the top-left corner of the page, y down
///             Console.WriteLine($"  #{item.ReadingIndex} {type} at ({bounds.X:0}, {bounds.Y:0}): {text}");
///         }
///
///         // The decorations, apart from the body: artifacts first, then repeated blocks from top to bottom
///         foreach (var decoration in page.Decorations)
///         {
///             Console.WriteLine($"  {decoration.Kind}: {decoration.Text} (marked as artifact: {decoration.IsArtifact})");
///         }
///
///         // The text of the body alone
///         Console.WriteLine(page.GetText());
///     }
///
///     // Letters you extracted yourself are analyzed as one page: only marked artifacts become decorations
///     var first = document.Pages[0];
///     var letters = PdfTextExtractor.Extract(first).Letters;
///     var single = PdfLayoutAnalyzer.AnalyzeLetters(first, letters);
///     Console.WriteLine($"{single.Items.Count} items, {single.Decorations.Count} decorations");
///     </code>
/// </example>
public static class PdfLayoutAnalyzer
{
    /// <summary>
    ///     Analyzes the layout of the pages of a document.
    /// </summary>
    /// <param name="document">The document; must not be null and must be open.</param>
    /// <param name="options">The options, or null for <see cref="PdfLayoutOptions.Default"/>.</param>
    /// <returns>The layout of the requested pages, in the requested order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> or a step option record is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when an option is out of its documented range or a page index is not a page of the document or is
    ///     given twice; also for out-of-range PdfKitCore reading options.
    /// </exception>
    /// <exception cref="ArgumentException">Thrown when the text extraction options are invalid.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    public static PdfLayoutDocument Analyze(PdfDocument document, PdfLayoutOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        options ??= PdfLayoutOptions.Default;
        var settings = options.Validate();
        var pages = document.Pages;
        var indexes = PageList(options.PageIndexes, pages.Count);

        // Read the structure tree once; read the logical structure only when the tree is worth using
        var reading = ReadingOptions(options);
        var tree = PdfStructureTree.Read(document, reading.Structure);
        var structure = options.Mode == PdfLayoutMode.Automatic && tree.IsUsable
            ? ReadStructure(document, indexes, reading, settings)
            : [];

        // Lay out the pages whose structure is usable; prepare the others for the geometry path
        var results = new PdfLayoutPage[indexes.Count];
        var geometric = new List<(int Slot, GeometryPage Page)>();
        for (var slot = 0; slot < indexes.Count; slot++)
        {
            var page = pages[indexes[slot]];
            var logical = structure.GetValueOrDefault(page.Index);
            if (logical.Page is { IsUsable: true })
            {
                results[slot] = StructuredPage(page, logical.Layout, logical.Page, settings);
                continue;
            }

            var text = PdfTextExtractor.Extract(page, options.Text);
            var images = settings.IncludeImages ? PdfImageExtractor.Extract(page) : [];
            geometric.Add((slot, PrepareGeometry(page, text.Letters, text.IsTruncated, images, settings, logical.Page?.Coverage)));
        }

        // Find the headers and footers repeating across the geometric pages, then finish each one
        var repeated = HeaderFooterDetector.Detect([.. geometric.Select(entry => new HeaderFooterPage(entry.Page.Page.DisplayHeight, entry.Page.Blocks))], options.HeadersFooters);
        for (var index = 0; index < geometric.Count; index++)
        {
            results[geometric[index].Slot] = FinishGeometry(geometric[index].Page, repeated[index], settings);
        }

        return new PdfLayoutDocument(results) { IsTagged = tree.IsTagged };
    }

    /// <summary>
    ///     Analyzes the layout of one page of a document.
    /// </summary>
    /// <remarks>
    ///     The same as <see cref="Analyze"/> for that page alone: the structure is used when it is usable for the page,
    ///     and artifacts are honored, but headers and footers cannot be found by repetition across pages.
    ///     <see cref="PdfLayoutOptions.PageIndexes"/> is ignored.
    /// </remarks>
    /// <param name="document">The document; must not be null and must be open.</param>
    /// <param name="pageIndex">The zero-based index of the page; must be a page of the document.</param>
    /// <param name="options">The options, or null for <see cref="PdfLayoutOptions.Default"/>.</param>
    /// <returns>The layout of the page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> or a step option record is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="pageIndex"/> or an option is out of range.</exception>
    /// <exception cref="ArgumentException">Thrown when the text extraction options are invalid.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    public static PdfLayoutPage AnalyzePage(PdfDocument document, int pageIndex, PdfLayoutOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        options ??= PdfLayoutOptions.Default;
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, document.Pages.Count);
        return Analyze(document, options with { PageIndexes = [pageIndex] }).Pages[0];
    }

    /// <summary>
    ///     Analyzes the layout of letters (and images) a caller has already extracted from a page, by geometry.
    /// </summary>
    /// <remarks>
    ///     For callers that run their own extraction (for example with custom text extraction options, or a device that
    ///     also collects paths): the letters are grouped, ordered, and reported exactly as on the geometry path of
    ///     <see cref="Analyze"/>, without reading the structure and without headers and footers found by repetition.
    ///     Letters inside <c>/Artifact</c> marked content become decorations when
    ///     <see cref="PdfLayoutOptions.HonorArtifacts"/> is set. Nothing is extracted from the page; only its display
    ///     transformation and size are used. <see cref="PdfLayoutOptions.Mode"/> and
    ///     <see cref="PdfLayoutOptions.PageIndexes"/> are ignored.
    /// </remarks>
    /// <param name="page">The page the letters come from; must not be null.</param>
    /// <param name="letters">The letters in content order (as <see cref="PdfTextExtractor"/> gives them); must not be null or hold null.</param>
    /// <param name="images">The images of the page (as <see cref="PdfImageExtractor"/> gives them), or null for none; must not hold null.</param>
    /// <param name="options">The options, or null for <see cref="PdfLayoutOptions.Default"/>.</param>
    /// <returns>The layout of the page, with <see cref="PdfLayoutSource.Geometry"/> as its source.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/>, <paramref name="letters"/>, a letter, an image, or a step option record is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is out of its documented range.</exception>
    public static PdfLayoutPage AnalyzeLetters(
        PdfPage page,
        IReadOnlyList<PdfLetter> letters,
        IReadOnlyList<PdfPageImage>? images = null,
        PdfLayoutOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(letters);
        if (letters.Any(letter => letter is null))
        {
            throw new ArgumentNullException(nameof(letters), "A letter is null.");
        }

        if (images is not null && images.Any(image => image is null))
        {
            throw new ArgumentNullException(nameof(images), "An image is null.");
        }

        // The geometry path for one page, with no other page to compare with
        var settings = (options ?? PdfLayoutOptions.Default).Validate();
        var prepared = PrepareGeometry(page, letters, false, settings.IncludeImages ? images ?? [] : [], settings, null);
        return FinishGeometry(prepared, new HeaderFooterResult(prepared.Blocks, []), settings);
    }

    /// <summary>
    ///     Returns the indexes of the pages to analyze.
    /// </summary>
    /// <param name="requested">The requested indexes, or null for all pages.</param>
    /// <param name="pageCount">The number of pages of the document.</param>
    /// <returns>The indexes, in order.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an index is not a page of the document or is given twice.</exception>
    private static List<int> PageList(IReadOnlyList<int>? requested, int pageCount)
    {
        if (requested is null)
        {
            return [.. Enumerable.Range(0, pageCount)];
        }

        var seen = new HashSet<int>();
        foreach (var index in requested)
        {
            if (index < 0 || index >= pageCount)
            {
                LayoutGeometry.RequireOption(false, index, nameof(PdfLayoutOptions.PageIndexes), "The page index is not a page of the document.");
            }

            if (!seen.Add(index))
            {
                LayoutGeometry.RequireOption(false, index, nameof(PdfLayoutOptions.PageIndexes), "The page index is given twice.");
            }
        }

        return [.. requested];
    }

    /// <summary>
    ///     Returns the logical reading options of the structure path: the caller's, with artifacts and missed content
    ///     always read, and the text options of the layout options when the caller sets no content options.
    /// </summary>
    /// <param name="options">The layout options.</param>
    /// <returns>The logical reading options.</returns>
    private static PdfLogicalReadingOptions ReadingOptions(PdfLayoutOptions options)
    {
        var reading = options.Reading ?? PdfLogicalReadingOptions.Default;
        return reading with
        {
            IncludeArtifacts = true,
            Content = reading.Content ?? new PdfStructureContentOptions { Text = options.Text },
        };
    }

    /// <summary>
    ///     Reads the logical structure for the pages to analyze.
    /// </summary>
    /// <remarks>
    ///     The whole document is read at once when every page is analyzed; otherwise each page is read on its own.
    /// </remarks>
    /// <param name="document">The document.</param>
    /// <param name="indexes">The indexes of the pages to analyze.</param>
    /// <param name="reading">The logical reading options.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <returns>The structure layout and logical page of each page, by page index.</returns>
    private static Dictionary<int, (StructureLayout Layout, PdfLogicalPage? Page)> ReadStructure(
        PdfDocument document,
        List<int> indexes,
        PdfLogicalReadingOptions reading,
        LayoutSettings settings)
    {
        var result = new Dictionary<int, (StructureLayout Layout, PdfLogicalPage? Page)>();
        if (indexes.Count == document.Pages.Count)
        {
            var structure = PdfLogicalStructure.Read(document, reading);
            var layout = new StructureLayout(structure.Elements, settings);
            foreach (var page in structure.Pages)
            {
                result[page.PageIndex] = (layout, page);
            }

            return result;
        }

        foreach (var index in indexes)
        {
            var structure = PdfLogicalStructure.ReadPage(document.Pages[index], reading);
            result[index] = (new StructureLayout(structure.Elements, settings), structure.Pages[0]);
        }

        return result;
    }

    /// <summary>
    ///     Lays out a page from the structure.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="layout">The structure layout of its document.</param>
    /// <param name="logical">The logical reading of the page.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <returns>The layout of the page.</returns>
    private static PdfLayoutPage StructuredPage(PdfPage page, StructureLayout layout, PdfLogicalPage logical, LayoutSettings settings)
    {
        var result = layout.Layout(page, logical);
        var blocks = result.Items.OfType<PdfLayoutBlock>().ToList();
        return new PdfLayoutPage(result.Items)
        {
            PageIndex = page.Index,
            Source = PdfLayoutSource.Structure,
            Width = page.DisplayWidth,
            Height = page.DisplayHeight,
            Decorations = result.Decorations,
            Columns = BlockSegmenter.DetectColumns(blocks, settings.Blocks),
            Coverage = logical.Coverage,
            BodyFontSize = BodySize(blocks),
            IsTruncated = result.IsTruncated,
            IsReadingOrderApproximate = result.IsReadingOrderApproximate,
        };
    }

    /// <summary>
    ///     Groups the letters of a page into blocks and turns its artifacts into decorations, the steps of the geometry
    ///     path that come before header and footer detection.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="letters">The letters of the page in content order.</param>
    /// <param name="textTruncated">Whether the text extraction was cut short.</param>
    /// <param name="images">The images of the page.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="coverage">The structure coverage of the page, or null.</param>
    /// <returns>The prepared page.</returns>
    private static GeometryPage PrepareGeometry(
        PdfPage page,
        IReadOnlyList<PdfLetter> letters,
        bool textTruncated,
        IReadOnlyList<PdfPageImage> images,
        LayoutSettings settings,
        PdfStructureCoverage? coverage)
    {
        // Analyze the first letters up to the limit
        var kept = letters.Count > settings.MaxLetters ? letters.Take(settings.MaxLetters).ToList() : letters;
        var glyphs = LayoutGlyph.Project(page, kept, settings.Words.DirectionTolerance);

        // Artifacts become decorations and stay out of the body when honored
        var body = settings.HonorArtifacts ? [.. glyphs.Where(glyph => !glyph.IsArtifact)] : glyphs;
        var decorations = settings.HonorArtifacts ? HeaderFooterDetector.Artifacts(glyphs, settings.Words, settings.Lines) : [];

        // Words, lines, and blocks
        var blocks = BlockSegmenter.Segment(LineGrouper.Group(WordGrouper.Group(body, settings.Words), settings.Lines), settings.Blocks);
        return new GeometryPage(page, glyphs, blocks, decorations, images, textTruncated || letters.Count > settings.MaxLetters, coverage);
    }

    /// <summary>
    ///     Finishes a page on the geometry path: columns, figures, and the reading order of blocks and figures.
    /// </summary>
    /// <param name="prepared">The prepared page.</param>
    /// <param name="repeated">The page's body blocks and repeating decorations from header and footer detection.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <returns>The layout of the page.</returns>
    private static PdfLayoutPage FinishGeometry(GeometryPage prepared, HeaderFooterResult repeated, LayoutSettings settings)
    {
        // Columns from the body blocks, and the figures among the images
        var page = prepared.Page;
        var body = repeated.Body;
        var columns = BlockSegmenter.DetectColumns(body, settings.Blocks);
        var figures = prepared.Images.Count > 0 && StructureLayout.HasArea(page)
            ? FigureDetector.Detect(prepared.Images, prepared.Glyphs, body, page.DisplayWidth, page.DisplayHeight, settings.HonorArtifacts, settings.Figures)
            : [];

        // One reading order for text and images together
        var (items, isApproximate) = ReadingOrderDetector.Order([.. body, .. figures], settings.ReadingOrder);
        return new PdfLayoutPage(items)
        {
            PageIndex = page.Index,
            Source = PdfLayoutSource.Geometry,
            Width = page.DisplayWidth,
            Height = page.DisplayHeight,
            Decorations = [.. prepared.Decorations, .. repeated.Decorations],
            Columns = columns,
            Coverage = prepared.Coverage,
            BodyFontSize = BodySize(body),
            IsTruncated = prepared.IsTruncated,
            IsReadingOrderApproximate = isApproximate,
        };
    }

    /// <summary>
    ///     Returns the body font size of a page: the size most letters of its blocks have, or 0 without text.
    /// </summary>
    /// <param name="blocks">The blocks of the page.</param>
    /// <returns>The body font size.</returns>
    private static double BodySize(IReadOnlyList<PdfLayoutBlock> blocks) =>
        LayoutGeometry.WeightedMode(blocks.Select(block => (block.Font.FontSize, (double)block.Font.LetterCount)));

    /// <summary>
    ///     A page on the geometry path between block segmentation and header and footer detection.
    /// </summary>
    /// <param name="Page">The page.</param>
    /// <param name="Glyphs">All analyzed glyphs of the page, artifacts included, in content order.</param>
    /// <param name="Blocks">The blocks of the page's body letters.</param>
    /// <param name="Decorations">The decorations from the page's artifacts.</param>
    /// <param name="Images">The images of the page.</param>
    /// <param name="IsTruncated">Whether the page's letters were cut short.</param>
    /// <param name="Coverage">The structure coverage of the page, or null.</param>
    private sealed record GeometryPage(
        PdfPage Page,
        IReadOnlyList<LayoutGlyph> Glyphs,
        IReadOnlyList<PdfLayoutBlock> Blocks,
        IReadOnlyList<PdfLayoutDecoration> Decorations,
        IReadOnlyList<PdfPageImage> Images,
        bool IsTruncated,
        PdfStructureCoverage? Coverage);
}
