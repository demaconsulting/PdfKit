namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The layout of one page: its body blocks and figures in reading order, its decorations (running headers,
///     footers, page numbers, and other repeated page furniture) kept apart from the body, its columns, and how it was
///     analyzed.
/// </summary>
/// <remarks>
///     <para>
///         <b>Body and decorations.</b> The page's content is split in two collections that never overlap.
///         <see cref="Items"/> is the body: text blocks and figures as one sequence in reading order (tell them apart
///         by <see cref="PdfLayoutItem.Kind"/>); <see cref="Blocks"/> and <see cref="Figures"/> are the same items
///         filtered by kind. <see cref="Decorations"/> holds what was taken out of the body: running headers, footers,
///         page numbers, margin texts, and content the page marks as an artifact. A block is in exactly one of the
///         two, so <see cref="Items"/>, <see cref="Blocks"/>, <see cref="Figures"/>, and <see cref="GetText"/> are the
///         "body only" view with no header, footer, or page number in it, and each decoration's
///         <see cref="PdfLayoutDecoration.Block"/> is not among the items (its
///         <see cref="PdfLayoutItem.ReadingIndex"/> is -1). The split exists because a header or page number read in
///         the middle of a paragraph flow is noise for text extraction, search, and summarization, yet the text is
///         still wanted by those who check a document's furniture, so it is reported instead of dropped.
///     </para>
///     <para>
///         <b>Everything in page order.</b> Decorations are not part of the reading order, so there is no single
///         sequence holding both. To get one, merge the two collections yourself by
///         <see cref="PdfLayoutItem.DisplayBounds"/> (for example by <c>Y</c>, top to bottom): items and decorations
///         share the same display space, whose origin is the top-left corner of the page as shown, y down, in points.
///         <see cref="Decorations"/> itself is ordered, but not by reading order: artifacts come first in the order the
///         page marks them, then the blocks found by repetition from top to bottom.
///     </para>
///     <para>
///         <b>When decorations are found.</b> Content the page marks as an <c>/Artifact</c> is reported as a
///         decoration whenever <see cref="PdfLayoutOptions.HonorArtifacts"/> is set (the default), by every analysis.
///         Headers and footers that are not marked are found by repetition, which compares the page with its
///         neighbors and so only happens in <see cref="PdfLayoutAnalyzer.Analyze(PdfDocument, PdfLayoutOptions, CancellationToken)"/> over several pages (at least
///         three, or two for page numbers; see <see cref="PdfLayoutOptions.HeadersFooters"/>);
///         <see cref="PdfLayoutAnalyzer.AnalyzePage(PdfDocument, int, PdfLayoutOptions, CancellationToken)"/> and
///         <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/> see one page
///         only and leave such blocks in the body.
///     </para>
///     <para>
///         <see cref="Source"/> states whether the page was laid out from the tagged structure (items in logical order
///         with structure types) or by geometry. Every analyzed letter of the page is in exactly one block, figure, or
///         decoration. Instances are immutable and safe to share between threads.
///     </para>
/// </remarks>
public sealed partial class PdfLayoutPage
{
    /// <summary>
    ///     The region of each item that belongs to one, built on first use.
    /// </summary>
    private readonly Lazy<IReadOnlyDictionary<PdfLayoutItem, PdfLayoutRegion>> _regionOf;

    /// <summary>
    ///     The zero-based index of the page in its document.
    /// </summary>
    private readonly int _pageIndex;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutPage"/> class.
    /// </summary>
    /// <param name="items">The items of the page in reading order, numbered.</param>
    internal PdfLayoutPage(IReadOnlyList<PdfLayoutItem> items)
    {
        Items = items;
        Blocks = [.. items.OfType<PdfLayoutBlock>()];
        Figures = [.. items.OfType<PdfLayoutFigure>()];
        _regionOf = new Lazy<IReadOnlyDictionary<PdfLayoutItem, PdfLayoutRegion>>(() =>
            Regions.SelectMany(region => region.ContentItems.Select(item => (item, region))).ToDictionary(pair => pair.item, pair => pair.region));
    }

    /// <summary>
    ///     Gets the tables and lists of the page, outermost only, in reading order (by
    ///     <see cref="PdfLayoutRegion.FirstItemIndex"/>): the ones the tagged structure declares on a page laid out from
    ///     it, and, when <see cref="PdfLayoutOptions.RegionDetection"/> asks for them, the ones detected from the
    ///     geometry of a page laid out by geometry (<see cref="PdfLayoutRegion.Source"/> tells them apart). Empty by
    ///     geometry with the default options, when <see cref="PdfLayoutOptions.StructuredRegions"/> is off for a tagged
    ///     page, and when the page has none. Never null.
    /// </summary>
    /// <remarks>
    ///     Tagged regions do not change <see cref="Items"/>, <see cref="Blocks"/>, or <see cref="GetText"/>: they group
    ///     items that are already there (see <see cref="PdfLayoutRegion"/> for how to read them in reading order and how
    ///     tables that continue across pages are joined). Geometric regions make the blocks of their cells and items
    ///     part of the items, consecutive in reading order. Regions of the page's decorations are not reported.
    /// </remarks>
    public IReadOnlyList<PdfLayoutRegion> Regions { get; internal init; } = [];

    /// <summary>
    ///     Gets the display transformation of the page, which maps page space to the display space of the items; null
    ///     for a page that was not built from a <see cref="PdfPage"/>.
    /// </summary>
    internal PdfMatrix? DisplayTransform { get; init; }

    /// <summary>
    ///     Finds the outermost region an item belongs to.
    /// </summary>
    /// <remarks>
    ///     Use it while reading <see cref="Items"/> in order to skip the items a region already holds. Costs one lookup
    ///     after the first call, which indexes the regions' items.
    /// </remarks>
    /// <param name="item">The item; must not be null.</param>
    /// <returns>The region whose <see cref="PdfLayoutRegion.ContentItems"/> hold the item, or null when it is in none.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="item"/> is null.</exception>
    public PdfLayoutRegion? GetRegionOf(PdfLayoutItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return Regions.Count > 0 && _regionOf.Value.TryGetValue(item, out var region) ? region : null;
    }

    /// <summary>
    ///     Gets the zero-based index of the page in its document.
    /// </summary>
    /// <remarks>
    ///     Setting it also places the page's items on the page (<see cref="PdfLayoutItem.PageIndex"/>).
    /// </remarks>
    public int PageIndex
    {
        get => _pageIndex;
        internal init
        {
            _pageIndex = value;
            foreach (var item in Items)
            {
                item.PageIndex = value;
            }
        }
    }

    /// <summary>
    ///     Gets where the layout comes from: the tagged structure or the page geometry.
    /// </summary>
    /// <remarks>
    ///     <see cref="PdfLayoutSource.Structure"/> means the items follow the logical order the producer declared and
    ///     carry <see cref="PdfLayoutItem.StructureType"/>, <see cref="PdfLayoutItem.HeadingLevel"/>, and
    ///     <see cref="PdfLayoutItem.StructureElement"/>; <see cref="PdfLayoutSource.Geometry"/> means words, lines,
    ///     blocks, and reading order were inferred from the positions of the letters and images, and those three
    ///     properties are null. It does not change what <see cref="Items"/> and <see cref="Decorations"/> hold, with
    ///     one difference: only geometry pages take part in the repetition that finds unmarked headers and footers, so
    ///     the decorations of a structure page are its artifacts only.
    /// </remarks>
    public PdfLayoutSource Source { get; internal init; }

    /// <summary>
    ///     Gets the width of the page as displayed, in points.
    /// </summary>
    public double DisplayWidth { get; internal init; }

    /// <summary>
    ///     Gets the height of the page as displayed, in points.
    /// </summary>
    public double DisplayHeight { get; internal init; }

    /// <summary>
    ///     Gets the body of the page: its text blocks and figures in reading order, without the decorations
    ///     (<see cref="PdfLayoutItem.ReadingIndex"/> is the position in this list).
    /// </summary>
    /// <remarks>
    ///     This is the "body only" collection: running headers, footers, page numbers, margin texts, and artifacts are
    ///     not in it but in <see cref="Decorations"/>, and an item is never in both. Each item is a
    ///     <see cref="PdfLayoutBlock"/> or a <see cref="PdfLayoutFigure"/>; test <see cref="PdfLayoutItem.Kind"/> or use
    ///     <see cref="Blocks"/> and <see cref="Figures"/> to get one kind. The list is empty for a page without body
    ///     content.
    /// </remarks>
    public IReadOnlyList<PdfLayoutItem> Items { get; }

    /// <summary>
    ///     Gets the body text blocks of the page in reading order: the blocks of <see cref="Items"/>, without the
    ///     figures and without the decorations.
    /// </summary>
    public IReadOnlyList<PdfLayoutBlock> Blocks { get; }

    /// <summary>
    ///     Gets the figures of the page in reading order: the figures of <see cref="Items"/>.
    /// </summary>
    public IReadOnlyList<PdfLayoutFigure> Figures { get; }

    /// <summary>
    ///     Gets the decorations of the page: the running headers, footers, page numbers, margin texts, and artifacts
    ///     that were taken out of the body, so they are not in <see cref="Items"/>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Every text block of the page is either an item or a decoration, never both: the letters of a decoration
    ///         are in no item, and <see cref="PdfLayoutDecoration.Block"/> carries them with their lines, text, and
    ///         <see cref="PdfLayoutItem.DisplayBounds"/> in the same display space as the items. The list is empty when
    ///         the page marks no artifacts (or <see cref="PdfLayoutOptions.HonorArtifacts"/> is off) and no repeated
    ///         block was found, which is always so for
    ///         <see cref="PdfLayoutAnalyzer.AnalyzePage(PdfDocument, int, PdfLayoutOptions, CancellationToken)"/> and
    ///         <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/>
    ///         on a page without artifacts.
    ///     </para>
    ///     <para>
    ///         The decorations are not in reading order. Artifacts come first, in the order the page marks them;
    ///         the blocks found by repetition follow, top to bottom (then left to right). To read everything in page
    ///         order, merge them with <see cref="Items"/> by <see cref="PdfLayoutItem.DisplayBounds"/>; to read the body
    ///         only, ignore this list.
    ///     </para>
    /// </remarks>
    public IReadOnlyList<PdfLayoutDecoration> Decorations { get; internal init; } = [];

    /// <summary>
    ///     Gets the text of the page's annotations (form field values, free text, stamps, and others), reported apart
    ///     from the body when <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> selects their kinds; empty by
    ///     default. Never null.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         One item per annotation that gave text, in the order of the page's <c>/Annots</c> array (for
    ///         <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/>:
    ///         in the order the annotations first appear in the letters). The items are in no block, are not part of
    ///         <see cref="Items"/> or <see cref="Decorations"/> and have no reading index, so
    ///         <see cref="GetText"/>, <see cref="Coverage"/>, and <see cref="BodyFontSize"/> are the same with and
    ///         without them; to read them with the body, merge them by <see cref="PdfLayoutAnnotationText.DisplayRectangle"/>
    ///         and <see cref="PdfLayoutItem.DisplayBounds"/>. Their issues are in <see cref="Issues"/>, and a limit
    ///         that cut them short sets <see cref="IsTruncated"/>; their glyphs are not in
    ///         <see cref="UnmappedGlyphCount"/> or <see cref="HiddenGlyphCount"/>.
    ///     </para>
    ///     <para>
    ///         For <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/>,
    ///         letters that have a <see cref="PdfLetter.SourceAnnotation"/> are taken out of the body and reported here,
    ///         whatever the options say, so a caller that extracted a page with annotations selected gets the same
    ///         separation; nothing is extracted there, so there are no form value items.
    ///     </para>
    /// </remarks>
    public IReadOnlyList<PdfLayoutAnnotationText> AnnotationTexts { get; internal init; } = [];

    /// <summary>
    ///     Gets the columns of the page, numbered in its dominant text direction; empty when none were detected.
    /// </summary>
    public IReadOnlyList<PdfLayoutColumn> Columns { get; internal init; } = [];

    /// <summary>
    ///     Gets how much of the page's content the structure tree accounts for, when the document's structure was read
    ///     (it is usable and the mode is <see cref="PdfLayoutMode.Automatic"/>); otherwise null.
    /// </summary>
    public PdfStructureCoverage? Coverage { get; internal init; }

    /// <summary>
    ///     Gets the body font size of the page: the size most letters of its blocks have, in points; 0 when the page
    ///     has no text.
    /// </summary>
    public double BodyFontSize { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether a limit cut the page's letters short: the letter limit of the layout options
    ///     or a limit of PdfKitCore's text extraction.
    /// </summary>
    public bool IsTruncated { get; internal init; }

    /// <summary>
    ///     Gets the problems found while analyzing the page: defects of its content and fonts, glyphs without Unicode
    ///     text, the limits that were reached, and the defects of the document's structure tree that concern the
    ///     page. Never null.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The issues are those PdfKitCore reports for the page's extraction (see
    ///         <see cref="PdfPageText.Issues"/> and <see cref="PdfLogicalPage.Issues"/>), followed, on a page laid
    ///         out from the structure, by the structure tree's issues whose element has content on the page, and by the
    ///         limits of the layout itself: kind <see cref="PdfIssueKind.LimitReached"/> with
    ///         <see cref="PdfIssue.LimitName"/> <c>MaxLetters</c> when the page had more letters than
    ///         <see cref="PdfLayoutOptions.MaxLettersPerPage"/>, and <c>MaxGraphItems</c> (severity
    ///         <see cref="PdfIssueSeverity.Information"/>) when the reading order is approximate. Issues of
    ///         the structure tree that no analyzed page can claim are not here but in
    ///         <see cref="PdfLayoutDocument.Issues"/>.
    ///     </para>
    ///     <para>
    ///         Whenever <see cref="IsTruncated"/> is true, at least one issue of kind
    ///         <see cref="PdfIssueKind.LimitReached"/> explains it. For a page from
    ///         <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/>
    ///         nothing was extracted, so only the unmapped-glyph issues (one per font of the letters) and the layout
    ///         limits are reported. The kinds are not exhaustive: handle unknown values.
    ///     </para>
    /// </remarks>
    public IReadOnlyList<PdfIssue> Issues { get; internal init; } = [];

    /// <summary>
    ///     Gets the number of the page's letters that have no Unicode text and that no applied replacement text
    ///     supplies (see <see cref="PdfPageText.UnmappedGlyphCount"/> and <see cref="PdfLetter.HasUnicode"/>).
    /// </summary>
    /// <remarks>
    ///     Counted by the extraction, so it is not limited by <see cref="PdfLayoutOptions.MaxLettersPerPage"/>; for
    ///     <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/>
    ///     it is counted from the letters given.
    /// </remarks>
    public int UnmappedGlyphCount { get; internal init; }

    /// <summary>
    ///     Gets the number of the page's letters whose text is a private use character (see
    ///     <see cref="PdfLetter.IsPrivateUse"/> and <see cref="PdfPageText.PrivateUseCount"/>) and that no applied
    ///     replacement text covers. Default 0.
    /// </summary>
    /// <remarks>
    ///     Private use characters have no standard meaning (symbol and icon fonts map bullets and pictograms to them),
    ///     so their text is as little readable as an unmapped glyph's. Counted by the extraction, so it is not limited by
    ///     <see cref="PdfLayoutOptions.MaxLettersPerPage"/>; for
    ///     <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/>
    ///     it is counted from the letters given. The affected fonts are named by issues of kind
    ///     <see cref="PdfIssueKind.PrivateUseCharacters"/> in <see cref="Issues"/>. The text of the layout is
    ///     not changed (the characters stay in the words and blocks).
    /// </remarks>
    public int PrivateUseCount { get; internal init; }

    /// <summary>
    ///     Gets the number of the page's letters that a reader cannot see for any reason (see
    ///     <see cref="PdfLetter.HiddenReasons"/> and <see cref="PdfPageText.HiddenGlyphCount"/>), whether they were
    ///     kept or left out by <see cref="PdfTextExtractionOptions.HiddenText"/>. Default 0.
    /// </summary>
    /// <remarks>
    ///     Counted by the extraction, so it is not limited by <see cref="PdfLayoutOptions.MaxLettersPerPage"/>; for
    ///     <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/>
    ///     it is counted from the letters given. Letters dropped by
    ///     <see cref="PdfTextExtractionOptions.IncludeInvisibleText"/> being false are not counted.
    /// </remarks>
    public int HiddenGlyphCount { get; internal init; }

    /// <summary>
    ///     Gets how many of the page's hidden letters have each single <see cref="PdfHiddenReasons"/>; a letter with
    ///     several reasons counts once for each, and reasons nobody has are absent. Never null.
    /// </summary>
    public IReadOnlyDictionary<PdfHiddenReasons, int> HiddenGlyphReasonCounts { get; internal init; } = new Dictionary<PdfHiddenReasons, int>();

    /// <summary>
    ///     Gets a value indicating whether the reading order is approximate because the page has more items than the
    ///     reading order's graph limit (see <see cref="PdfReadingOrderOptions.MaxGraphItems"/>).
    /// </summary>
    public bool IsReadingOrderApproximate { get; internal init; }

    /// <summary>
    ///     Gets what kind of content the page has: text, a text layer over a scan, a scan without text, or nothing.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The kind is computed on both analysis paths and for
    ///         <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/>
    ///         from what the analysis already knows, without decoding any pixel (documented heuristics):
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description>
    ///             <see cref="PdfLayoutContentKind.OcrLayer"/>: at least half of the letters seen are hidden by the invisible
    ///             rendering mode (<see cref="PdfHiddenReasons.InvisibleRenderMode"/>), and at least one is. This is the
    ///             rule behind the "likely an OCR text layer" wording of the hidden text issue (kind
    ///             <see cref="PdfIssueKind.HiddenText"/>), which is still reported as before. The letters seen are
    ///             those of the body, the decorations, and the figures, and the hidden letters left out of the layout by
    ///             <see cref="PdfHiddenTextHandling.Exclude"/>; letters that <see cref="PdfTextExtractionOptions.IncludeInvisibleText"/>
    ///             set to false dropped, and letters beyond <see cref="PdfLayoutOptions.MaxLettersPerPage"/>, are not seen,
    ///             so such a page is <see cref="PdfLayoutContentKind.ImageOnly"/> or <see cref="PdfLayoutContentKind.Empty"/>
    ///             instead. It does not depend on <see cref="PdfTextExtractionOptions.HiddenText"/>.
    ///         </description></item>
    ///         <item><description>
    ///             <see cref="PdfLayoutContentKind.Text"/>: the page has letters and they are not mostly invisible.
    ///         </description></item>
    ///         <item><description>
    ///             <see cref="PdfLayoutContentKind.ImageOnly"/>: the page has no letter and its largest drawn, visible image
    ///             covers at least half of the page (clipped to the page), whether or not the image is a
    ///             <see cref="PdfLayoutFigure"/> (a page-sized image is a background and not a figure). Needs
    ///             <see cref="PdfLayoutOptions.IncludeImages"/>.
    ///         </description></item>
    ///         <item><description>
    ///             <see cref="PdfLayoutContentKind.Empty"/>: everything else without letters.
    ///         </description></item>
    ///     </list>
    ///     <para>
    ///         A scan whose text layer is drawn visibly (for example in a transparent color) is <see cref="PdfLayoutContentKind.Text"/>:
    ///         only the invisible rendering mode is recognized.
    ///     </para>
    /// </remarks>
    public PdfLayoutContentKind ContentKind { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the page is probably the scan of a page: <see cref="ContentKind"/> is
    ///     <see cref="PdfLayoutContentKind.OcrLayer"/> (a scan with a text layer) or
    ///     <see cref="PdfLayoutContentKind.ImageOnly"/> (a scan without text).
    /// </summary>
    /// <remarks>
    ///     A consumer that needs reliable text can send such a page to text recognition, or trust its text layer only as
    ///     far as it trusts the recognition that made it. A page picture that is not a scan (a poster) is also image only.
    /// </remarks>
    public bool IsLikelyScanned => ContentKind is PdfLayoutContentKind.OcrLayer or PdfLayoutContentKind.ImageOnly;

    /// <summary>
    ///     Returns the text of the page: the texts of its blocks in reading order, separated by blank lines.
    /// </summary>
    /// <remarks>
    ///     Figures and decorations contribute no text; blocks without text are skipped.
    /// </remarks>
    /// <param name="options">How each block's lines are joined, or null for <see cref="PdfBlockTextOptions.Default"/>.</param>
    /// <returns>The text of the page.</returns>
    public string GetText(PdfBlockTextOptions? options = null) =>
        string.Join("\n\n", Blocks.Select(block => block.GetText(options)).Where(text => text.Length > 0));

    /// <summary>
    ///     Describes the page, for diagnostics.
    /// </summary>
    /// <returns>For example <c>page 1 Geometry 12 items</c>.</returns>
    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"page {PageIndex + 1} {Source} {Items.Count} items");
}
