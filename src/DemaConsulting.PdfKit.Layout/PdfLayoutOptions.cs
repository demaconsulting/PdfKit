namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The options of layout analysis: which pages are analyzed and how, the limits, and the options of each analysis
///     step.
/// </summary>
/// <remarks>
///     <para>
///         The defaults suit most documents: tagged pages are laid out from their structure when it is usable, other
///         pages by geometry; images become figures; content marked as <c>/Artifact</c> is kept out of the body (it
///         becomes a decoration, see <see cref="HonorArtifacts"/>); unmarked running headers, footers, and page
///         numbers repeating across the analyzed pages are kept out of the body too (see
///         <see cref="HeadersFooters"/>); and at most 250 000 letters of a page are analyzed. The step options
///         (<see cref="Words"/> to
///         <see cref="HeadersFooters"/>) tune the geometric analysis; their values are ratios of the font size, so the
///         same values work at any scale.
///     </para>
///     <para>
///         An immutable record; use a <c>with</c> expression to change a value. Values are checked when the options
///         are used: the step options must not be null and must be valid (see each record),
///         <see cref="MaxLettersPerPage"/> must be at least 1, and <see cref="PageIndexes"/> must hold distinct
///         indexes of pages of the document. Safe to share between threads.
///     </para>
/// </remarks>
public sealed record PdfLayoutOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfLayoutOptions Default { get; } = new();

    /// <summary>
    ///     Gets how the analyzer chooses between the tagged structure and the page geometry. Default
    ///     <see cref="PdfLayoutMode.Automatic"/>.
    /// </summary>
    public PdfLayoutMode Mode { get; init; } = PdfLayoutMode.Automatic;

    /// <summary>
    ///     Gets the zero-based indexes of the pages to analyze, in the order the result lists them, or null for all
    ///     pages in page order. Default null.
    /// </summary>
    /// <remarks>
    ///     Headers and footers are found by comparing each page with its neighbors in this list, so analyze a range of
    ///     consecutive pages for the best results; with a single index nothing can be compared and no unmarked header
    ///     or footer is found.
    /// </remarks>
    public IReadOnlyList<int>? PageIndexes { get; init; }

    /// <summary>
    ///     Gets the text extraction options for the pages laid out by geometry (and for the structure path when
    ///     <see cref="Reading"/> sets no content options), or null for the PdfKitCore defaults. Default null.
    /// </summary>
    /// <remarks>
    ///     <see cref="PdfTextExtractionOptions.ApplyActualText"/> (default true) decides, together with
    ///     <see cref="PdfWordOptions.ApplyActualText"/> of <see cref="Words"/>, whether the replacement text of an
    ///     <c>/ActualText</c> span stands for the span's letters in the text of the layout: the words, and so the lines,
    ///     blocks, and page text, hold the replacement once, at the span's first letter, only when both are true; when
    ///     either is false they hold the letters' own text. It also decides which letters are unmapped or private use
    ///     (a letter inside an applied span is neither). The ligature and normalization options of
    ///     <see cref="PdfTextExtractionOptions"/> do not apply to the layout, whose text is normalized by
    ///     <see cref="PdfBlockTextOptions"/> when it is read.
    /// </remarks>
    public PdfTextExtractionOptions? Text { get; init; }

    /// <summary>
    ///     Gets the logical reading options of the structure path, or null for the PdfKitCore defaults (a page uses its
    ///     structure when it covers at least 90 % of the page's non-artifact text). The analyzer always reads the
    ///     artifacts and the content the structure misses, whatever
    ///     <see cref="PdfLogicalReadingOptions.IncludeArtifacts"/> says. Default null.
    /// </summary>
    public PdfLogicalReadingOptions? Reading { get; init; }

    /// <summary>
    ///     Gets a value indicating whether images become figures of the reading order; when false, images are ignored.
    ///     Default true.
    /// </summary>
    public bool IncludeImages { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether content marked as <c>/Artifact</c> is kept out of the body and reported as
    ///     decorations (<see cref="PdfLayoutPage.Decorations"/>); when false, it is analyzed like any other content and
    ///     is part of <see cref="PdfLayoutPage.Items"/>. Default true.
    /// </summary>
    /// <remarks>
    ///     This switch is for content the producer marked as page furniture. It does not switch off the detection of
    ///     unmarked headers and footers by repetition (see <see cref="HeadersFooters"/>), which acts on the body blocks
    ///     whatever this value is.
    /// </remarks>
    public bool HonorArtifacts { get; init; } = true;

    /// <summary>
    ///     Gets the largest number of letters of one page that are analyzed, in content order; the page is flagged as
    ///     truncated when it has more. Default 250 000; must be at least 1.
    /// </summary>
    public int MaxLettersPerPage { get; init; } = 250_000;

    /// <summary>
    ///     Gets the word grouping options. Default <see cref="PdfWordOptions.Default"/>.
    /// </summary>
    public PdfWordOptions Words { get; init; } = PdfWordOptions.Default;

    /// <summary>
    ///     Gets the line grouping options. Default <see cref="PdfLineOptions.Default"/>.
    /// </summary>
    public PdfLineOptions Lines { get; init; } = PdfLineOptions.Default;

    /// <summary>
    ///     Gets the block segmentation and column detection options. Default <see cref="PdfBlockOptions.Default"/>.
    /// </summary>
    public PdfBlockOptions Blocks { get; init; } = PdfBlockOptions.Default;

    /// <summary>
    ///     Gets the figure detection options: which drawn images become figures. Default
    ///     <see cref="PdfFigureOptions.Default"/>.
    /// </summary>
    public PdfFigureOptions Figures { get; init; } = PdfFigureOptions.Default;

    /// <summary>
    ///     Gets the reading order options. Default <see cref="PdfReadingOrderOptions.Default"/>.
    /// </summary>
    public PdfReadingOrderOptions ReadingOrder { get; init; } = PdfReadingOrderOptions.Default;

    /// <summary>
    ///     Gets the header and footer detection options. Default <see cref="PdfHeaderFooterOptions.Default"/>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Detection of headers, footers, page numbers, and margin texts by repetition is on by default and has no
    ///         switch of its own: <see cref="PdfLayoutAnalyzer.Analyze(PdfDocument, PdfLayoutOptions, CancellationToken)"/> always compares the pages it lays out by
    ///         geometry with their neighbors, and the blocks it finds are removed from
    ///         <see cref="PdfLayoutPage.Items"/> and reported in <see cref="PdfLayoutPage.Decorations"/>. This record
    ///         only tunes how eagerly it finds them (see <see cref="PdfHeaderFooterOptions"/>). Content marked as an
    ///         artifact is handled by <see cref="HonorArtifacts"/> instead.
    ///     </para>
    ///     <para>
    ///         Nothing repeats on fewer than two pages, and a repeating block is only taken for a decoration with at
    ///         least three analyzed pages (two for a page number). To keep every unmarked block in the body, analyze
    ///         one page at a time (<see cref="PdfLayoutAnalyzer.AnalyzePage(PdfDocument, int, PdfLayoutOptions, CancellationToken)"/>, or a single index in
    ///         <see cref="PageIndexes"/>) or use <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/>; to get the page's
    ///         content without the decorations, use <see cref="PdfLayoutPage.Items"/> and ignore
    ///         <see cref="PdfLayoutPage.Decorations"/>.
    ///     </para>
    /// </remarks>
    public PdfHeaderFooterOptions HeadersFooters { get; init; } = PdfHeaderFooterOptions.Default;

    /// <summary>
    ///     Gets how text that a reader cannot see (invisible render mode, zero opacity, clipped away, outside the crop
    ///     box, in hidden optional content, zero size, or one of the heuristic reasons: the color of its background,
    ///     covered by a later opaque shape, soft masked, below the minimum size; see <see cref="PdfHiddenReason"/>) is
    ///     handled. Default
    ///     <see cref="PdfHiddenTextHandling.Include"/>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <see cref="PdfHiddenTextHandling.Include"/> (the default) lays out every letter as beta.1 did and adds no
    ///         issue; the hidden letters carry their reasons (<see cref="PdfLetter.HiddenReasons"/>) and the pages
    ///         count them (<see cref="PdfLayoutPage.HiddenGlyphCount"/>). <see cref="PdfHiddenTextHandling.Mark"/>
    ///         keeps the hidden letters but never joins a hidden and a visible letter into one word, so that
    ///         <see cref="PdfLayoutWord.IsHidden"/> is true for a whole word or not at all, and adds one
    ///         <see cref="PdfIssueKind.HiddenText"/> issue to each page with hidden letters. Hidden and
    ///         visible words on one baseline can still share a line and a block (see
    ///         <see cref="PdfLayoutBlock.IsEntirelyHidden"/>). <see cref="PdfHiddenTextHandling.Exclude"/> leaves
    ///         the hidden letters out of the layout (they are still counted and reported with the same issue).
    ///     </para>
    ///     <para>
    ///         A value other than <see cref="PdfHiddenTextHandling.Include"/> overrides
    ///         <see cref="PdfTextExtractionOptions.HiddenText"/> of <see cref="Text"/>, and of the content options of
    ///         <see cref="Reading"/>, on both analysis paths. Images are not removed by this option: they carry
    ///         <see cref="PdfPageImage.IsHidden"/>. Do not treat text as safe because nothing was reported: low-contrast
    ///         text and text over images or curved shapes are not detected. The minimum size is
    ///         <see cref="PdfTextExtractionOptions.MinimumVisibleFontSize"/> of <see cref="Text"/>.
    ///     </para>
    /// </remarks>
    public PdfHiddenTextHandling HiddenText { get; init; } = PdfHiddenTextHandling.Include;

    /// <summary>
    ///     Gets the optional content context that decides which layers are on (see
    ///     <see cref="PdfOptionalContentContext"/>), or null for the document's default configuration. Default null.
    /// </summary>
    /// <remarks>
    ///     Applied to the text extraction (unless <see cref="PdfTextExtractionOptions.OptionalContent"/> of
    ///     <see cref="Text"/> sets one) and to the image extraction of both analysis paths, so that text and images in
    ///     a layer that is off are hidden (<see cref="PdfHiddenReason.OptionalContentHidden"/>).
    /// </remarks>
    public PdfOptionalContentContext? OptionalContent { get; init; }

    /// <summary>
    ///     Gets the kinds of annotation whose text is extracted from their appearance streams and reported apart from
    ///     the body in <see cref="PdfLayoutPage.AnnotationTexts"/>. Default
    ///     <see cref="PdfAnnotationAppearanceKinds.None"/>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         With the default, no annotation is read and the result is exactly what 0.1.0-beta.1 produced. A value
    ///         other than <see cref="PdfAnnotationAppearanceKinds.None"/> overrides
    ///         <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> of <see cref="Text"/>; when this is
    ///         <see cref="PdfAnnotationAppearanceKinds.None"/>, the kinds of <see cref="Text"/> apply. Either way the
    ///         annotations never enter the body: <see cref="PdfLayoutPage.Items"/>, the structure coverage of a tagged
    ///         page (<see cref="PdfLayoutPage.Coverage"/>), the decorations, the glyph counts, and the reading order
    ///         are the same as without them, and the page's text extraction (on both analysis paths) is run with no
    ///         annotation selected. The annotations are extracted by a second, separate pass
    ///         (<see cref="PdfTextExtractor.ExtractAnnotationAppearances(PdfPage, PdfTextExtractionOptions, CancellationToken)"/>) that
    ///         honors <see cref="HiddenText"/>, <see cref="OptionalContent"/>, and the other options of
    ///         <see cref="Text"/>; its issues join <see cref="PdfLayoutPage.Issues"/>.
    ///     </para>
    ///     <para>
    ///         An undefined flag bit is reported by the analysis as <see cref="ArgumentOutOfRangeException"/>.
    ///     </para>
    /// </remarks>
    public PdfAnnotationAppearanceKinds AnnotationAppearances { get; init; } = PdfAnnotationAppearanceKinds.None;

    /// <summary>
    ///     Gets a value indicating whether the tables and lists of a page laid out from the tagged structure are
    ///     reported in <see cref="PdfLayoutPage.Regions"/>. Default <see langword="true"/>.
    /// </summary>
    /// <remarks>
    ///     The tagged regions are reported next to the items and change none of them (see <see cref="PdfLayoutRegion"/>), so
    ///     the default is on; set it to <see langword="false"/> to skip reporting them (their cost is linear in the
    ///     elements of the tables and lists on the page; a page with figures still builds them internally, so that a
    ///     caption never takes a block of a table or list). It has no effect on pages laid out by geometry, which have
    ///     no tagged regions; see <see cref="RegionDetection"/> for the tables and lists detected from their geometry.
    /// </remarks>
    public bool StructuredRegions { get; init; } = true;

    /// <summary>
    ///     Gets which regions are reported in <see cref="PdfLayoutPage.Regions"/>: only the tagged tables and lists
    ///     (the default, which changes nothing), or also the tables and lists detected from the geometry of the pages
    ///     laid out by geometry. Default <see cref="PdfLayoutRegionDetection.Tagged"/>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Most real-world PDFs are untagged, so their tables flatten into words and their lists into lines of
    ///         text. <see cref="PdfLayoutRegionDetection.TaggedThenGeometric"/> keeps the tagged regions of tagged
    ///         pages and searches every other page for ruled tables, whitespace-aligned tables, and bullet or numbered
    ///         lists; <see cref="PdfLayoutRegionDetection.Geometric"/> reports geometric regions only (see
    ///         <see cref="PdfLayoutRegionDetection"/>). The thresholds are <see cref="GeometricRegions"/>.
    ///     </para>
    ///     <para>
    ///         The detection is heuristic and reports its confidence (<see cref="PdfLayoutRegion.Confidence"/>). Unlike
    ///         tagged regions, which only group items that are already there, a geometric region changes the items of
    ///         its page: the words of a table cell become a block of their own, a list item's label and body become two
    ///         blocks, and the blocks of a region are consecutive in reading order (see
    ///         <see cref="PdfLayoutRegion"/>). With the default <see cref="PdfLayoutRegionDetection.Tagged"/> the
    ///         result is exactly what it was without this option. Ruled tables need the paths of the page, which a
    ///         second pass over its content reads; pages of
    ///         <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/>
    ///         are read from the page given.
    ///     </para>
    /// </remarks>
    public PdfLayoutRegionDetection RegionDetection { get; init; } = PdfLayoutRegionDetection.Tagged;

    /// <summary>
    ///     Gets the thresholds of geometric region detection. Default <see cref="PdfGeometricRegionOptions.Default"/>;
    ///     used only when <see cref="RegionDetection"/> asks for geometric regions.
    /// </summary>
    public PdfGeometricRegionOptions GeometricRegions { get; init; } = PdfGeometricRegionOptions.Default;

    /// <summary>
    ///     Checks every value and resolves the settings of the analysis.
    /// </summary>
    /// <returns>The settings of the analysis.</returns>
    /// <exception cref="ArgumentNullException">Thrown when a step option record is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is out of its documented range.</exception>
    internal LayoutSettings Validate()
    {
        // Each step option record must be present and valid
        RequireNotNull(Words, nameof(Words)).Validate();
        RequireNotNull(Lines, nameof(Lines)).Validate();
        RequireNotNull(Blocks, nameof(Blocks)).Validate();
        RequireNotNull(Figures, nameof(Figures)).Validate();
        RequireNotNull(ReadingOrder, nameof(ReadingOrder)).Validate();
        RequireNotNull(HeadersFooters, nameof(HeadersFooters)).Validate();
        RequireNotNull(GeometricRegions, nameof(GeometricRegions)).Validate();
        LayoutGeometry.RequireOption(Enum.IsDefined(Mode), Mode, nameof(Mode), "The layout mode is not defined.");
        LayoutGeometry.RequireOption(Enum.IsDefined(RegionDetection), RegionDetection, nameof(RegionDetection), "The region detection is not defined.");
        LayoutGeometry.RequireOption(Enum.IsDefined(HiddenText), HiddenText, nameof(HiddenText), "The hidden text handling is not defined.");
        LayoutGeometry.RequireOption(MaxLettersPerPage >= 1, MaxLettersPerPage, nameof(MaxLettersPerPage), "The letter limit must be at least 1.");
        LayoutGeometry.RequireOption(
            ((int)AnnotationAppearances & ~(int)PdfAnnotationAppearanceKinds.All) == 0,
            AnnotationAppearances,
            nameof(AnnotationAppearances),
            "The annotation kinds contain an undefined flag.");

        // The handling the letters get: the layout's when it asks for one, else the text options' (an undefined value
        // there is reported by the extraction, which is the only one to read it)
        var handling = HiddenText;
        if (handling == PdfHiddenTextHandling.Include && Text is { } text && Enum.IsDefined(text.HiddenText))
        {
            handling = text.HiddenText;
        }

        // The settings both analysis paths share. The replacement text of /ActualText reaches the words of the layout
        // only when both the word options and the text extraction options apply it
        return new LayoutSettings
        {
            Words = Text is { ApplyActualText: false } && Words.ApplyActualText ? Words with { ApplyActualText = false } : Words,
            Lines = Lines,
            Blocks = Blocks,
            Figures = Figures,
            ReadingOrder = ReadingOrder,
            IncludeImages = IncludeImages,
            HonorArtifacts = HonorArtifacts,
            MaxLetters = MaxLettersPerPage,
            HiddenText = handling,
            StructuredRegions = StructuredRegions && RegionDetection != PdfLayoutRegionDetection.Geometric,
            RegionDetection = RegionDetection,
            GeometricRegions = GeometricRegions,
            AnnotationAppearances = AnnotationAppearances != PdfAnnotationAppearanceKinds.None
                ? AnnotationAppearances
                : Text?.AnnotationAppearances ?? PdfAnnotationAppearanceKinds.None,
        };
    }

    /// <summary>
    ///     Returns the text extraction options the analysis uses for the page's own content: the given options with
    ///     this record's <see cref="HiddenText"/> (when it is not <see cref="PdfHiddenTextHandling.Include"/>) and
    ///     <see cref="OptionalContent"/> (when the options set none) applied, and with no annotation selected (the
    ///     annotations are extracted apart from the body; see <see cref="AnnotationAppearances"/>).
    /// </summary>
    /// <param name="text">The text options of the caller, or null.</param>
    /// <returns>The same options when nothing is to be applied; otherwise the effective options.</returns>
    internal PdfTextExtractionOptions? EffectiveText(PdfTextExtractionOptions? text)
    {
        // Annotations never enter the body or the structure coverage: they are read by a pass of their own
        if (text is { AnnotationAppearances: not PdfAnnotationAppearanceKinds.None })
        {
            text = text with { AnnotationAppearances = PdfAnnotationAppearanceKinds.None };
        }

        if (HiddenText == PdfHiddenTextHandling.Include && OptionalContent is null)
        {
            return text;
        }

        var effective = text ?? PdfTextExtractionOptions.Default;
        return effective with
        {
            HiddenText = HiddenText != PdfHiddenTextHandling.Include ? HiddenText : effective.HiddenText,
            OptionalContent = effective.OptionalContent ?? OptionalContent,
        };
    }

    /// <summary>
    ///     Returns the image extraction options the analysis uses: the given options with this record's
    ///     <see cref="OptionalContent"/> applied when the options set none.
    /// </summary>
    /// <param name="images">The image options of the caller, or null.</param>
    /// <returns>The same options when nothing is to be applied; otherwise the effective options.</returns>
    internal PdfImageExtractionOptions? EffectiveImages(PdfImageExtractionOptions? images)
    {
        if (OptionalContent is null)
        {
            return images;
        }

        var effective = images ?? PdfImageExtractionOptions.Default;
        return effective.OptionalContent is null ? effective with { OptionalContent = OptionalContent } : effective;
    }

    /// <summary>
    ///     Checks that a step option record is present.
    /// </summary>
    /// <typeparam name="T">The type of the record.</typeparam>
    /// <param name="value">The record.</param>
    /// <param name="name">The name of the option.</param>
    /// <returns>The record.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    private static T RequireNotNull<T>(T? value, string name)
        where T : class =>
        value ?? throw new ArgumentNullException(name, "The option must not be null.");
}
