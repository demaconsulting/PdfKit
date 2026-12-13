using DemaConsulting.PdfKit.Objects;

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
///         <b>Diagnostics.</b> Each result page reports what went wrong or was left out in
///         <see cref="PdfLayoutPage.Issues"/> and <see cref="PdfLayoutPage.UnmappedGlyphCount"/> (the glyphs whose
///         text is unknown, which the text lacks), and the document in <see cref="PdfLayoutDocument.Issues"/>:
///         document-level issues first, then the pages' in page order. They carry PdfKitCore's extraction issues, the
///         defects of the structure tree attributed to the pages they concern, and the layout's own limits, so that
///         every truncated or approximate page has an issue that says which limit was reached. Analysis never throws
///         for a defect of the document's content.
///     </para>
///     <para>
///         <b>Cancellation.</b> The overloads with a <see cref="CancellationToken"/> poll the token between pages and
///         inside the long loops of every stage, and throw <see cref="OperationCanceledException"/>; see
///         <see cref="Analyze(PdfDocument, PdfLayoutOptions, CancellationToken)"/>.
///     </para>
///     <para>
///         <b>Body and decorations.</b> Each result page splits its content in two that never overlap:
///         <see cref="PdfLayoutPage.Items"/> is the body in reading order (blocks and figures), and
///         <see cref="PdfLayoutPage.Decorations"/> holds the running headers, footers, page numbers, margin texts, and
///         artifacts taken out of it. Content the page marks as an artifact is a decoration unless
///         <see cref="PdfLayoutOptions.HonorArtifacts"/> is off; headers and footers that are not marked are found by
///         comparing each geometric page with its neighbors, which only <see cref="Analyze(PdfDocument, PdfLayoutOptions)"/> does (see
///         <see cref="PdfLayoutOptions.HeadersFooters"/>). Use the items for the body only; merge items and
///         decorations by <see cref="PdfLayoutItem.DisplayBounds"/> for everything in page order.
///     </para>
///     <para>
///         <b>Annotation text.</b> With <see cref="PdfLayoutOptions.AnnotationAppearances"/> the text of annotations
///         (form field values, free text, stamps) is read from their appearance streams and reported apart from the
///         body in <see cref="PdfLayoutPage.AnnotationTexts"/>, one item per annotation, never in the reading order;
///         by default no annotation is read, and the result is the same as without the option.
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
    public static PdfLayoutDocument Analyze(PdfDocument document, PdfLayoutOptions? options = null) =>
        Analyze(document, options, CancellationToken.None);

    /// <summary>
    ///     Analyzes the layout of the pages of a document, honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The same as <see cref="Analyze(PdfDocument, PdfLayoutOptions)"/>, with the token polled between pages,
    ///         between the stages of a page (reading the structure, extraction, projection, word, line, and block
    ///         grouping, header and footer detection, column and figure detection, and reading order), and inside
    ///         their loops over letters, lines, blocks, items, and structure elements, and passed to PdfKitCore's
    ///         structure reading and extraction. A single decoding of a stream or parsing of a font cannot be
    ///         interrupted, so cancellation takes effect at the next check after it.
    ///     </para>
    ///     <para>
    ///         Cancellation throws <see cref="OperationCanceledException"/> (never converted to an issue, and no
    ///         partial result is returned); the document stays usable. A token that is already cancelled throws
    ///         before any work is done. Tokens are thread-safe, but the analysis is not: a document must not be
    ///         analyzed or used from several threads at once, as for <see cref="Analyze(PdfDocument, PdfLayoutOptions)"/>.
    ///     </para>
    /// </remarks>
    /// <param name="document">The document; must not be null and must be open.</param>
    /// <param name="options">The options, or null for <see cref="PdfLayoutOptions.Default"/>.</param>
    /// <param name="cancellationToken">The token that cancels the analysis.</param>
    /// <returns>The layout of the requested pages, in the requested order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> or a step option record is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when an option is out of its documented range or a page index is not a page of the document or is
    ///     given twice; also for out-of-range PdfKitCore reading options.
    /// </exception>
    /// <exception cref="ArgumentException">Thrown when the text extraction options are invalid.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfLayoutDocument Analyze(PdfDocument document, PdfLayoutOptions? options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        options ??= PdfLayoutOptions.Default;
        var settings = options.Validate();
        var pages = document.Pages;
        var indexes = PageList(options.PageIndexes, pages.Count);
        cancellationToken.ThrowIfCancellationRequested();

        // Read the structure tree once; read the logical structure only when the tree is worth using
        var reading = ReadingOptions(options);
        var tree = PdfStructureTree.Read(document, reading.Structure, cancellationToken);
        var structure = options.Mode == PdfLayoutMode.Automatic && tree.IsUsable
            ? ReadStructure(document, indexes, reading, settings, cancellationToken)
            : [];

        // Attribute the tree's issues to the structure pages they concern; the others belong to the document
        var treeIssues = AttributeTreeIssues(tree.Issues, structure, reading.Structure ?? PdfStructureReadOptions.Default, cancellationToken);

        // Lay out the pages whose structure is usable; prepare the others for the geometry path
        var results = new PdfLayoutPage[indexes.Count];
        var geometric = new List<(int Slot, GeometryPage Page)>();
        for (var slot = 0; slot < indexes.Count; slot++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = pages[indexes[slot]];
            var logical = structure.GetValueOrDefault(page.Index);

            // The annotations are read apart from the page's content, so the structure coverage and the body stay as they are
            var annotations = AnnotationLayout.Extract(page, options.EffectiveText(options.Text), settings, cancellationToken);
            if (logical.Page is { IsUsable: true })
            {
                results[slot] = StructuredPage(page, logical.Layout, logical.Page, treeIssues.OnPages.GetValueOrDefault(page.Index) ?? [], annotations, settings, cancellationToken);
                continue;
            }

            var text = PdfTextExtractor.Extract(page, options.EffectiveText(options.Text), cancellationToken);
            var (images, imageIssues) = settings.IncludeImages ? ExtractImages(page, options, cancellationToken) : ([], []);
            geometric.Add((slot, PrepareGeometry(
                page,
                new PageExtraction(
                    text.Letters,
                    text.IsTruncated,
                    LayoutIssues.CombineImageIssues(text.Issues, imageIssues),
                    text.UnmappedGlyphCount,
                    (text.HiddenGlyphCount, text.HiddenGlyphReasonCounts),
                    text.PrivateUseCount,
                    ReadRulings(page, options, settings, cancellationToken)),
                images,
                settings,
                logical.Page?.Coverage,
                annotations,
                cancellationToken)));
        }

        // Find the headers and footers repeating across the geometric pages, then finish each one
        var repeated = HeaderFooterDetector.Detect(
            [.. geometric.Select(entry => new HeaderFooterPage(entry.Page.Page.DisplayHeight, entry.Page.Blocks))],
            options.HeadersFooters,
            cancellationToken);
        for (var index = 0; index < geometric.Count; index++)
        {
            results[geometric[index].Slot] = FinishGeometry(geometric[index].Page, repeated[index], settings, cancellationToken);
        }

        // Join the tables that continue on the next page, then link the parts of paragraphs that column and page breaks cut
        if (settings.DetectsGeometricRegions && settings.GeometricRegions.JoinTablesAcrossPages)
        {
            RegionAssembly.JoinTables(results, settings.GeometricRegions, cancellationToken);
        }

        BlockContinuation.Link(results, cancellationToken);
        return new PdfLayoutDocument(results, treeIssues.Document) { IsTagged = tree.IsTagged };
    }

    /// <summary>
    ///     Analyzes the layout of one page of a document.
    /// </summary>
    /// <remarks>
    ///     The same as <see cref="Analyze(PdfDocument, PdfLayoutOptions)"/> for that page alone: the structure is used
    ///     when it is usable for the page, and artifacts are honored, but headers and footers cannot be found by
    ///     repetition across pages. <see cref="PdfLayoutOptions.PageIndexes"/> is ignored.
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
    public static PdfLayoutPage AnalyzePage(PdfDocument document, int pageIndex, PdfLayoutOptions? options = null) =>
        AnalyzePage(document, pageIndex, options, CancellationToken.None);

    /// <summary>
    ///     Analyzes the layout of one page of a document, honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     The same as <see cref="AnalyzePage(PdfDocument, int, PdfLayoutOptions)"/>, with the token polled as
    ///     described for <see cref="Analyze(PdfDocument, PdfLayoutOptions, CancellationToken)"/>: cancellation throws
    ///     <see cref="OperationCanceledException"/>, and a token that is already cancelled throws before any work.
    /// </remarks>
    /// <param name="document">The document; must not be null and must be open.</param>
    /// <param name="pageIndex">The zero-based index of the page; must be a page of the document.</param>
    /// <param name="options">The options, or null for <see cref="PdfLayoutOptions.Default"/>.</param>
    /// <param name="cancellationToken">The token that cancels the analysis.</param>
    /// <returns>The layout of the page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> or a step option record is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="pageIndex"/> or an option is out of range.</exception>
    /// <exception cref="ArgumentException">Thrown when the text extraction options are invalid.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfLayoutPage AnalyzePage(PdfDocument document, int pageIndex, PdfLayoutOptions? options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        options ??= PdfLayoutOptions.Default;
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, document.Pages.Count);
        return Analyze(document, options with { PageIndexes = [pageIndex] }, cancellationToken).Pages[0];
    }

    /// <summary>
    ///     Analyzes the layout of letters (and images) a caller has already extracted from a page, by geometry.
    /// </summary>
    /// <remarks>
    ///     For callers that run their own extraction (for example with custom text extraction options, or a device that
    ///     also collects paths): the letters are grouped, ordered, and reported exactly as on the geometry path of
    ///     <see cref="Analyze(PdfDocument, PdfLayoutOptions)"/>, without reading the structure and without headers and
    ///     footers found by repetition. Letters inside <c>/Artifact</c> marked content become decorations when
    ///     <see cref="PdfLayoutOptions.HonorArtifacts"/> is set. Nothing is extracted from the page; only its display
    ///     transformation and size are used. <see cref="PdfLayoutOptions.Mode"/> and
    ///     <see cref="PdfLayoutOptions.PageIndexes"/> are ignored. As nothing is extracted, the page's
    ///     <see cref="PdfLayoutPage.Issues"/> hold only what the letters show: one unmapped-glyph issue per font and
    ///     the letter limit; the content and font defects belong to the extraction the caller ran. A letter counts as
    ///     unmapped (<see cref="PdfLayoutPage.UnmappedGlyphCount"/>) when it has no Unicode text
    ///     (<see cref="PdfLetter.HasUnicode"/>) and no replacement text that
    ///     <see cref="PdfTextExtractionOptions.ApplyActualText"/> of <see cref="PdfLayoutOptions.Text"/> (the default
    ///     applies it) supplies. Hidden letters (see <see cref="PdfLayoutOptions.HiddenText"/>) are counted from the
    ///     letters given in <see cref="PdfLayoutPage.HiddenGlyphCount"/>; with
    ///     <see cref="PdfHiddenTextHandling.Exclude"/> they are left out of the layout, and with
    ///     <see cref="PdfHiddenTextHandling.Mark"/> or <see cref="PdfHiddenTextHandling.Exclude"/> the page gets a
    ///     <see cref="PdfExtractionIssueKind.HiddenText"/> issue when it has any. Letters that have a
    ///     <see cref="PdfLetter.SourceAnnotation"/> (extracted with
    ///     <see cref="PdfTextExtractionOptions.AnnotationAppearances"/>) are not laid out in the body; they are
    ///     reported apart in <see cref="PdfLayoutPage.AnnotationTexts"/> and are not counted in the page's glyph counts.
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
        PdfLayoutOptions? options = null) =>
        AnalyzeLetters(page, letters, images, options, CancellationToken.None);

    /// <summary>
    ///     Analyzes the layout of letters (and images) a caller has already extracted from a page, by geometry,
    ///     honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     The same as
    ///     <see cref="AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions)"/>,
    ///     with the token polled as described for <see cref="Analyze(PdfDocument, PdfLayoutOptions, CancellationToken)"/>:
    ///     cancellation throws <see cref="OperationCanceledException"/>, and a token that is already cancelled throws
    ///     before any work.
    /// </remarks>
    /// <param name="page">The page the letters come from; must not be null.</param>
    /// <param name="letters">The letters in content order; must not be null or hold null.</param>
    /// <param name="images">The images of the page, or null for none; must not hold null.</param>
    /// <param name="options">The options, or null for <see cref="PdfLayoutOptions.Default"/>.</param>
    /// <param name="cancellationToken">The token that cancels the analysis.</param>
    /// <returns>The layout of the page, with <see cref="PdfLayoutSource.Geometry"/> as its source.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/>, <paramref name="letters"/>, a letter, an image, or a step option record is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is out of its documented range.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfLayoutPage AnalyzeLetters(
        PdfPage page,
        IReadOnlyList<PdfLetter> letters,
        IReadOnlyList<PdfPageImage>? images,
        PdfLayoutOptions? options,
        CancellationToken cancellationToken)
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
        var effective = options ?? PdfLayoutOptions.Default;
        var settings = effective.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        var applyActualText = (options?.Text ?? PdfTextExtractionOptions.Default).ApplyActualText;

        // The letters of annotations are reported apart from the body, whatever the options say
        var annotations = AnnotationLayout.None;
        if (letters.Any(letter => letter.SourceAnnotation is not null))
        {
            annotations = AnnotationLayout.FromLetters(page, [.. letters.Where(letter => letter.SourceAnnotation is not null)], settings, cancellationToken);
            letters = [.. letters.Where(letter => letter.SourceAnnotation is null)];
        }

        // Hidden letters are counted from the letters given, and left out when asked for
        var hidden = LayoutIssues.CountHidden(letters);
        var excluded = settings.HiddenText == PdfHiddenTextHandling.Exclude && hidden.Count > 0;
        var analyzed = excluded ? [.. letters.Where(letter => !letter.IsHidden)] : letters;
        var (unmapped, unmappedIssues) = LayoutIssues.Unmapped(analyzed, applyActualText, page.Index);
        var (privateUse, privateUseIssues) = LayoutIssues.PrivateUse(analyzed, applyActualText, page.Index);
        var glyphIssues = privateUseIssues.Count == 0 ? unmappedIssues : [.. unmappedIssues, .. privateUseIssues];
        var issues = settings.HiddenText != PdfHiddenTextHandling.Include && hidden.Count > 0
            ? [.. glyphIssues, LayoutIssues.HiddenText(page.Index, hidden.Count, hidden.Reasons, letters.Count, excluded)]
            : glyphIssues;
        var prepared = PrepareGeometry(
            page,
            new PageExtraction(analyzed, false, issues, unmapped, hidden, privateUse, ReadRulings(page, effective, settings, cancellationToken)),
            settings.IncludeImages ? images ?? [] : [],
            settings,
            null,
            annotations,
            cancellationToken);
        var layoutPage = FinishGeometry(prepared, new HeaderFooterResult(prepared.Blocks, []), settings, cancellationToken);
        BlockContinuation.Link([layoutPage], cancellationToken);
        return layoutPage;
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
        // The hidden text handling and the optional content context reach the content options the caller supplied too
        var reading = options.Reading ?? PdfLogicalReadingOptions.Default;
        var content = reading.Content is { } supplied
            ? supplied with { Text = options.EffectiveText(supplied.Text), Images = options.EffectiveImages(supplied.Images) }
            : new PdfStructureContentOptions { Text = options.EffectiveText(options.Text), Images = options.EffectiveImages(null) };
        return reading with
        {
            IncludeArtifacts = true,
            Content = content,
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
    /// <param name="cancellationToken">The token that cancels the reading.</param>
    /// <returns>The structure layout and logical page of each page, by page index.</returns>
    private static Dictionary<int, (StructureLayout Layout, PdfLogicalPage? Page)> ReadStructure(
        PdfDocument document,
        List<int> indexes,
        PdfLogicalReadingOptions reading,
        LayoutSettings settings,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<int, (StructureLayout Layout, PdfLogicalPage? Page)>();
        if (indexes.Count == document.Pages.Count)
        {
            var structure = PdfLogicalStructure.Read(document, reading, cancellationToken);
            var layout = new StructureLayout(structure.Elements, settings, cancellationToken);
            foreach (var page in structure.Pages)
            {
                result[page.PageIndex] = (layout, page);
            }

            return result;
        }

        foreach (var index in indexes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var structure = PdfLogicalStructure.ReadPage(document.Pages[index], reading, cancellationToken);
            result[index] = (new StructureLayout(structure.Elements, settings, cancellationToken), structure.Pages[0]);
        }

        return result;
    }

    /// <summary>
    ///     Splits the issues of the structure tree into those that concern a page laid out from the structure and
    ///     those that belong to the document.
    /// </summary>
    /// <remarks>
    ///     An issue concerns a page when it names an indirect element that has content of its own on that page, as
    ///     found by the page's structure layout. An issue that names no object, or an element with no content on any
    ///     page laid out from the structure, is a document issue, reported once.
    /// </remarks>
    /// <param name="issues">The issues of the structure tree.</param>
    /// <param name="structure">The structure layout and logical page of each analyzed page, by page index.</param>
    /// <param name="options">The options the tree was read with.</param>
    /// <param name="cancellationToken">The token that cancels the attribution.</param>
    /// <returns>The issues of each page, by page index, and the document issues.</returns>
    private static (Dictionary<int, List<PdfExtractionIssue>> OnPages, List<PdfExtractionIssue> Document) AttributeTreeIssues(
        IReadOnlyList<PdfStructureIssue> issues,
        Dictionary<int, (StructureLayout Layout, PdfLogicalPage? Page)> structure,
        PdfStructureReadOptions options,
        CancellationToken cancellationToken)
    {
        var onPages = new Dictionary<int, List<PdfExtractionIssue>>();
        var document = new List<PdfExtractionIssue>();
        var layouts = structure.Values.Where(entry => entry.Page is { IsUsable: true }).Select(entry => entry.Layout).Distinct().ToList();
        for (var index = 0; index < issues.Count; index++)
        {
            if ((index & 0xFF) == 0xFF)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var issue = issues[index];
            var claimed = issue.ObjectId is { } id && AttributeToPages(issue, id, layouts, structure, options, onPages);
            if (!claimed)
            {
                document.Add(LayoutIssues.FromStructure(issue, options, null));
            }
        }

        return (onPages, document);
    }

    /// <summary>
    ///     Attributes a tree issue to the pages that show the element it names.
    /// </summary>
    /// <param name="issue">The issue.</param>
    /// <param name="id">The element the issue names.</param>
    /// <param name="layouts">The structure layouts of the pages laid out from the structure.</param>
    /// <param name="structure">The structure layout and logical page of each analyzed page, by page index.</param>
    /// <param name="options">The options the tree was read with.</param>
    /// <param name="onPages">The issues of each page, by page index; the issue is added to each page that shows the element.</param>
    /// <returns><see langword="true"/> when at least one page shows the element.</returns>
    private static bool AttributeToPages(
        PdfStructureIssue issue,
        PdfObjectId id,
        List<StructureLayout> layouts,
        Dictionary<int, (StructureLayout Layout, PdfLogicalPage? Page)> structure,
        PdfStructureReadOptions options,
        Dictionary<int, List<PdfExtractionIssue>> onPages)
    {
        var claimed = false;
        foreach (var layout in layouts)
        {
            // The pages the element has content on, among the pages laid out from this very layout
            var pageIndexes = layout.PagesOf(id).Where(pageIndex =>
                structure.TryGetValue(pageIndex, out var entry) && entry.Page is { IsUsable: true } && ReferenceEquals(entry.Layout, layout));
            foreach (var pageIndex in pageIndexes)
            {
                if (!onPages.TryGetValue(pageIndex, out var list))
                {
                    list = [];
                    onPages[pageIndex] = list;
                }

                list.Add(LayoutIssues.FromStructure(issue, options, pageIndex));
                claimed = true;
            }
        }

        return claimed;
    }

    /// <summary>
    ///     Lists the images of a page with the issues the image pass found.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="options">The layout options, whose optional content context is applied.</param>
    /// <param name="cancellationToken">The token that cancels the listing.</param>
    /// <returns>The images and the image pass's issues.</returns>
    private static (IReadOnlyList<PdfPageImage> Images, IReadOnlyList<PdfExtractionIssue> Issues) ExtractImages(PdfPage page, PdfLayoutOptions options, CancellationToken cancellationToken)
    {
        var imageOptions = options.EffectiveImages(null);
        var extractor = new PdfImageExtractor(page, imageOptions);
        var interpreterOptions = imageOptions?.OptionalContent is { } context ? new PdfInterpreterOptions { OptionalContent = context } : null;
        new PdfContentInterpreter(extractor, interpreterOptions).Run(page, PdfMatrix.Identity, cancellationToken);
        return (extractor.GetResult(), extractor.Issues);
    }

    /// <summary>
    ///     Lays out a page from the structure.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="layout">The structure layout of its document.</param>
    /// <param name="logical">The logical reading of the page.</param>
    /// <param name="treeIssues">The issues of the structure tree that concern the page.</param>
    /// <param name="annotations">The annotation texts of the page and the issues of their extraction.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="cancellationToken">The token that cancels the layout.</param>
    /// <returns>The layout of the page.</returns>
    private static PdfLayoutPage StructuredPage(
        PdfPage page,
        StructureLayout layout,
        PdfLogicalPage logical,
        List<PdfExtractionIssue> treeIssues,
        AnnotationLayout annotations,
        LayoutSettings settings,
        CancellationToken cancellationToken)
    {
        var result = layout.Layout(page, logical, cancellationToken);
        var blocks = result.Items.OfType<PdfLayoutBlock>().ToList();

        // The extraction's issues, the tree's issues for the page, then the layout's own limits
        var issues = new List<PdfExtractionIssue>(logical.Issues);
        issues.AddRange(treeIssues);
        issues.AddRange(annotations.Issues);
        if (result.IsLetterLimitReached)
        {
            issues.Add(LayoutIssues.LetterLimit(settings.MaxLetters, page.Index));
        }

        if (result.IsReadingOrderApproximate)
        {
            issues.Add(LayoutIssues.GraphLimit(settings.ReadingOrder.MaxGraphItems, page.Index));
        }

        return new PdfLayoutPage(result.Items)
        {
            PageIndex = page.Index,
            Source = PdfLayoutSource.Structure,
            Width = page.DisplayWidth,
            Height = page.DisplayHeight,
            Decorations = result.Decorations,
            ContentKind = PageContentClassifier.Classify(
                result.Items,
                result.Decorations,
                logical.HiddenGlyphCount,
                logical.HiddenGlyphReasonCounts,
                PageContentClassifier.Coverage(StructuredImages(result.Items, logical), page.DisplayWidth, page.DisplayHeight)),
            Columns = BlockSegmenter.DetectColumns(blocks, settings.Blocks, cancellationToken),
            Coverage = logical.Coverage,
            BodyFontSize = BodySize(blocks),
            IsTruncated = result.IsTruncated || annotations.IsTruncated,
            IsReadingOrderApproximate = result.IsReadingOrderApproximate,
            Issues = issues,
            AnnotationTexts = annotations.Texts,
            Regions = result.Regions ?? [],
            DisplayTransform = page.DisplayTransform,
            UnmappedGlyphCount = logical.UnmappedGlyphCount,
            PrivateUseCount = logical.PrivateUseCount,
            HiddenGlyphCount = logical.HiddenGlyphCount,
            HiddenGlyphReasonCounts = logical.HiddenGlyphReasonCounts,
        };
    }

    /// <summary>
    ///     Lists the images of a page laid out from the structure that count for its content kind: the images of its
    ///     figures, the images the structure misses, and those of its artifacts (a scan's page image is often one).
    /// </summary>
    /// <param name="items">The items of the page.</param>
    /// <param name="logical">The logical reading of the page.</param>
    /// <returns>The images.</returns>
    private static IEnumerable<PdfPageImage> StructuredImages(IReadOnlyList<PdfLayoutItem> items, PdfLogicalPage logical) =>
        items.OfType<PdfLayoutFigure>().Select(figure => figure.Image).OfType<PdfPageImage>()
            .Concat(logical.UnreferencedImages)
            .Concat(logical.Artifacts.SelectMany(artifact => artifact.Images));

    /// <summary>
    ///     Groups the letters of a page into blocks and turns its artifacts into decorations, the steps of the geometry
    ///     path that come before header and footer detection.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="extraction">The letters of the page and what the extraction found about them.</param>
    /// <param name="images">The images of the page.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="coverage">The structure coverage of the page, or null.</param>
    /// <param name="annotations">The annotation texts of the page and the issues of their extraction.</param>
    /// <param name="cancellationToken">The token that cancels the preparation.</param>
    /// <returns>The prepared page.</returns>
    private static GeometryPage PrepareGeometry(
        PdfPage page,
        PageExtraction extraction,
        IReadOnlyList<PdfPageImage> images,
        LayoutSettings settings,
        PdfStructureCoverage? coverage,
        AnnotationLayout annotations,
        CancellationToken cancellationToken)
    {
        var (letters, textTruncated, issues, unmappedGlyphCount, hidden, privateUseCount, rulings) = extraction;
        // Analyze the first letters up to the limit, and say so when letters were left out
        var isLetterLimitReached = letters.Count > settings.MaxLetters;
        var kept = isLetterLimitReached ? letters.Take(settings.MaxLetters).ToList() : letters;
        var pageIssues = isLetterLimitReached ? [.. issues, LayoutIssues.LetterLimit(settings.MaxLetters, page.Index)] : issues;
        if (annotations.Issues.Count > 0)
        {
            pageIssues = [.. pageIssues, .. annotations.Issues];
        }

        var glyphs = LayoutGlyph.Project(page, kept, settings.Words.DirectionTolerance, cancellationToken);

        // Artifacts become decorations and stay out of the body when honored
        var body = settings.HonorArtifacts ? [.. glyphs.Where(glyph => !glyph.IsArtifact)] : glyphs;
        var decorations = settings.HonorArtifacts ? HeaderFooterDetector.Artifacts(glyphs, settings.Words, settings.Lines, settings.MarkHidden, cancellationToken) : [];

        // Words, lines, and blocks; with hidden text marked, a word never mixes hidden and visible letters
        var words = WordGrouper.Group(body, settings.Words, settings.MarkHidden, cancellationToken);
        if (!settings.DetectsGeometricRegions)
        {
            var blocks = BlockSegmenter.Segment(LineGrouper.Group(words, settings.Lines, cancellationToken), settings.Blocks, cancellationToken);
            return new GeometryPage(page, glyphs, blocks, decorations, images, textTruncated || isLetterLimitReached || annotations.IsTruncated, coverage, pageIssues, unmappedGlyphCount, hidden.Count, hidden.Reasons, annotations.Texts, privateUseCount);
        }

        // The words are also searched for tables and lists, which group their own blocks
        var found = GeometricRegions.Detect(words, rulings, settings, cancellationToken);
        if (found.LimitName is { } limitName)
        {
            pageIssues = [.. pageIssues, LayoutIssues.RegionLimit(limitName, LimitValue(limitName, settings), page.Index)];
        }

        return new GeometryPage(page, glyphs, found.Blocks, decorations, images, textTruncated || isLetterLimitReached || annotations.IsTruncated, coverage, pageIssues, unmappedGlyphCount, hidden.Count, hidden.Reasons, annotations.Texts, privateUseCount, found.Plans);
    }

    /// <summary>
    ///     Reads the rulings of a page when ruled tables are to be detected.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="options">The layout options, whose optional content context is applied.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="cancellationToken">The token that cancels the pass.</param>
    /// <returns>The rulings, or null when ruled tables are not detected.</returns>
    private static PageRulings? ReadRulings(PdfPage page, PdfLayoutOptions options, LayoutSettings settings, CancellationToken cancellationToken) =>
        settings.DetectsGeometricRegions && settings.GeometricRegions.DetectRuledTables
            ? RulingCollector.Collect(page, settings.GeometricRegions.MaxRulings, options.OptionalContent, cancellationToken)
            : null;

    /// <summary>
    ///     Gives the value of the limit that cut region detection short, for its issue.
    /// </summary>
    /// <param name="limitName">The name of the limit.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <returns>The limit value.</returns>
    private static int LimitValue(string limitName, LayoutSettings settings) => limitName switch
    {
        nameof(PdfGeometricRegionOptions.MaxRulings) => settings.GeometricRegions.MaxRulings,
        nameof(PdfGeometricRegionOptions.MaxGridCells) => settings.GeometricRegions.MaxGridCells,
        RuledTableDetector.TableLimitName => RuledTableDetector.MaxTables,
        _ => RuledTableDetector.MaxIntersectionTests,
    };

    /// <summary>
    ///     Finishes a page on the geometry path: columns, figures, and the reading order of blocks and figures.
    /// </summary>
    /// <param name="prepared">The prepared page.</param>
    /// <param name="repeated">The page's body blocks and repeating decorations from header and footer detection.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="cancellationToken">The token that cancels the finishing.</param>
    /// <returns>The layout of the page.</returns>
    private static PdfLayoutPage FinishGeometry(GeometryPage prepared, HeaderFooterResult repeated, LayoutSettings settings, CancellationToken cancellationToken)
    {
        // Columns from the body blocks, and the figures among the images
        var page = prepared.Page;
        var body = repeated.Body;
        var columns = BlockSegmenter.DetectColumns(body, settings.Blocks, cancellationToken);
        var figures = prepared.Images.Count > 0 && StructureLayout.HasArea(page)
            ? FigureDetector.Detect(prepared.Images, prepared.Glyphs, body, page.DisplayWidth, page.DisplayHeight, settings.HonorArtifacts, settings.Figures, cancellationToken)
            : [];

        // One reading order for text and images together; the blocks of the regions found by geometry are then made
        // consecutive, and a figure never takes the caption of a block of a region
        var (ordered, isApproximate) = ReadingOrderDetector.Order([.. body, .. figures], settings.ReadingOrder, cancellationToken);
        var (items, regions) = prepared.Regions is { Count: > 0 } plans ? RegionAssembly.Apply(plans, ordered, page.Index) : (ordered, []);
        FigureCaptions.Assign(items, regions);
        var decorations = new List<PdfLayoutDecoration>([.. prepared.Decorations, .. repeated.Decorations]);
        var imageCoverage = PageContentClassifier.Coverage(prepared.Images, page.DisplayWidth, page.DisplayHeight);
        return new PdfLayoutPage(items)
        {
            PageIndex = page.Index,
            Source = PdfLayoutSource.Geometry,
            Width = page.DisplayWidth,
            Height = page.DisplayHeight,
            Decorations = decorations,
            ContentKind = PageContentClassifier.Classify(items, decorations, prepared.HiddenGlyphCount, prepared.HiddenGlyphReasonCounts, imageCoverage),
            Columns = columns,
            Coverage = prepared.Coverage,
            BodyFontSize = BodySize(body),
            IsTruncated = prepared.IsTruncated,
            IsReadingOrderApproximate = isApproximate,
            Issues = isApproximate ? [.. prepared.Issues, LayoutIssues.GraphLimit(settings.ReadingOrder.MaxGraphItems, page.Index)] : prepared.Issues,
            UnmappedGlyphCount = prepared.UnmappedGlyphCount,
            PrivateUseCount = prepared.PrivateUseCount,
            HiddenGlyphCount = prepared.HiddenGlyphCount,
            HiddenGlyphReasonCounts = prepared.HiddenGlyphReasonCounts,
            AnnotationTexts = prepared.AnnotationTexts,
            Regions = regions,
            DisplayTransform = page.DisplayTransform,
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
    ///     The letters of a page and what the extraction found about them.
    /// </summary>
    /// <param name="Letters">The letters of the page in content order.</param>
    /// <param name="IsTruncated">Whether the text extraction was cut short.</param>
    /// <param name="Issues">The issues of the page's extraction, or what the letters show when nothing was extracted.</param>
    /// <param name="UnmappedGlyphCount">The number of letters without Unicode text.</param>
    /// <param name="Hidden">The number of hidden letters of the page and the count per single reason.</param>
    /// <param name="PrivateUseCount">The number of letters whose text is a private use character that no replacement text covers.</param>
    /// <param name="Rulings">The rulings of the page when ruled tables are to be detected, otherwise null.</param>
    private sealed record PageExtraction(
        IReadOnlyList<PdfLetter> Letters,
        bool IsTruncated,
        IReadOnlyList<PdfExtractionIssue> Issues,
        int UnmappedGlyphCount,
        (int Count, IReadOnlyDictionary<PdfHiddenReason, int> Reasons) Hidden,
        int PrivateUseCount = 0,
        PageRulings? Rulings = null);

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
    /// <param name="Issues">The issues of the page so far: the extraction's, and the letter limit.</param>
    /// <param name="UnmappedGlyphCount">The number of the page's letters without Unicode text.</param>
    /// <param name="HiddenGlyphCount">The number of the page's hidden letters.</param>
    /// <param name="HiddenGlyphReasonCounts">The number of hidden letters per single reason.</param>
    /// <param name="AnnotationTexts">The annotation texts of the page.</param>
    /// <param name="PrivateUseCount">The number of the page's letters whose text is a private use character.</param>
    /// <param name="Regions">The tables and lists found by geometry, or null when region detection is off.</param>
    private sealed record GeometryPage(
        PdfPage Page,
        IReadOnlyList<LayoutGlyph> Glyphs,
        IReadOnlyList<PdfLayoutBlock> Blocks,
        IReadOnlyList<PdfLayoutDecoration> Decorations,
        IReadOnlyList<PdfPageImage> Images,
        bool IsTruncated,
        PdfStructureCoverage? Coverage,
        IReadOnlyList<PdfExtractionIssue> Issues,
        int UnmappedGlyphCount,
        int HiddenGlyphCount,
        IReadOnlyDictionary<PdfHiddenReason, int> HiddenGlyphReasonCounts,
        IReadOnlyList<PdfLayoutAnnotationText> AnnotationTexts,
        int PrivateUseCount = 0,
        IReadOnlyList<RegionPlan>? Regions = null);
}
