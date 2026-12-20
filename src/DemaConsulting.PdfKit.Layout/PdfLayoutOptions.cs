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
///         indexes of pages of the document. Safe to share between threads. The text of the layout follows the text
///         extraction options in <see cref="Text"/>: <see cref="PdfTextExtractionOptions.HiddenText"/>,
///         <see cref="PdfTextExtractionOptions.OptionalContent"/>, <see cref="PdfTextExtractionOptions.AnnotationAppearances"/>,
///         <see cref="PdfTextExtractionOptions.ApplyActualText"/>, and <see cref="PdfTextExtractionOptions.UnmappedCharacter"/>
///         are the only source of those values, so there is no second setting and no precedence rule.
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
    ///     <see cref="PdfTextExtractionOptions.ApplyActualText"/> (default true) decides whether the replacement text of
    ///     an <c>/ActualText</c> span stands for the span's letters in the text of the layout: the words, and so the
    ///     lines, blocks, and page text, hold the replacement once, at the span's first letter, when it is true, and
    ///     the letters' own text when it is false. It also decides which letters are unmapped or private use (a letter
    ///     inside an applied span is neither), and <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> is the text
    ///     of a glyph that maps to none. <see cref="PdfTextExtractionOptions.HiddenText"/> decides how hidden text (text with a definite
    ///     reason; undetermined text is always kept and flagged) is
    ///     handled (see <see cref="PdfHiddenTextHandling"/>), <see cref="PdfTextExtractionOptions.OptionalContent"/> which
    ///     layers are on, and <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> which annotations are read
    ///     apart from the body into <see cref="PdfLayoutPage.AnnotationTexts"/> (the page's own extraction is run with
    ///     none selected). <see cref="PdfTextExtractionOptions.ExpandLigatures"/> and
    ///     <see cref="PdfTextExtractionOptions.UnicodeNormalization"/> are the defaults of the text of the layout when it
    ///     is read: <see cref="PdfLayoutBlock.Text"/>, <see cref="PdfLayoutBlock.GetText"/>, the page and document text,
    ///     and <see cref="PdfLayoutWord.GetText"/> apply them unless the <see cref="PdfBlockTextOptions"/> passed in
    ///     set the same value (the explicit value wins, per property). The words and lines (<see cref="PdfLayoutWord.Text"/>,
    ///     <see cref="PdfLayoutLine.Text"/>) keep the text of their glyphs.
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
    ///     Gets a value indicating whether the tables and lists of a page laid out from the tagged structure are
    ///     reported in <see cref="PdfLayoutPage.Regions"/>. Default <see langword="true"/>.
    /// </summary>
    /// <remarks>
    ///     The tagged regions are reported next to the items and change none of them (see <see cref="PdfLayoutRegion"/>), so
    ///     the default is on; set it to <see langword="false"/> to skip reporting them (their cost is linear in the
    ///     elements of the tables and lists on the page; a page with figures still builds them internally, so that a
    ///     caption never takes a block of a table or list). It has no effect on pages laid out by geometry, which have
    ///     no tagged regions; see <see cref="RegionDetection"/> for the tables and lists detected from their geometry. It
    ///     is also off whenever <see cref="RegionDetection"/> is <see cref="PdfLayoutRegionDetection.Geometric"/>, which
    ///     reports no tagged region whatever this value is; if <see cref="PdfLayoutPage.Regions"/> of a tagged page is empty,
    ///     see the checklist in <see cref="PdfLayoutRegion"/>.
    /// </remarks>
    public bool StructuredRegions { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether blocks of pages laid out by geometry get an inferred heading level
    ///     (<see cref="PdfLayoutItem.HeadingLevel"/> with <see cref="PdfLayoutHeadingSource.FontStatistics"/>). Default
    ///     <see langword="true"/>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Untagged pages have no heading elements, so the level is read from the font statistics, conservatively:
    ///         a missed heading is better than a false one. A pass over all analyzed pages (just the page for
    ///         <see cref="PdfLayoutAnalyzer.AnalyzePage(PdfDocument, int, PdfLayoutOptions, CancellationToken)"/> and
    ///         <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/>)
    ///         takes the body text size of the analyzed pages (the size most certainly visible letters of their blocks
    ///         have, the same as <see cref="PdfLayoutDocument.BodyFontSize"/>; hidden letters, such as tiny or white
    ///         filler text, and letters whose visibility is undetermined, such as soft-masked text, do not count, unless
    ///         no analyzed page has a certainly visible letter: then the visible or undetermined letters count, then
    ///         all), picks the blocks that are headings, and
    ///         ranks them, so
    ///         the levels are the same on every page of one analysis. Pages laid out from the tagged structure are
    ///         never changed (the structure wins) but count for the body size.
    ///     </para>
    ///     <para>
    ///         <b>A block is a heading</b> when all of these hold. It is a body block (not a header, footer, page
    ///         number, or other decoration), of a page laid out by geometry, with visible, horizontal text that is
    ///         not monospace and not part of a paragraph that continues from or onto another block. It is not an item
    ///         of a table or list region (see <see cref="PdfLayoutPage.Regions"/>), not the caption of a figure or
    ///         table, and not in the outer 7 percent of the page height at the top or bottom, where page numbers and
    ///         running text are. It has at most 2 lines and 20 words, at least 2 letters, does not end in a period,
    ///         comma, semicolon, or colon, and does not start with a bullet or dash. No other short block (at most 2
    ///         lines) beside it, at the same height (vertical overlap of at least half the smaller height), as in the
    ///         row of a table whose ruling was not detected. And its style says heading, by either of two rules:
    ///     </para>
    ///     <list type="bullet">
    ///         <item>
    ///             <description>
    ///                 <b>Larger</b>: its dominant font size (<see cref="PdfFontStatistics.FontSize"/>) is at least 1.15
    ///                 times the body size, whatever its weight.
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 <b>Bold at body size</b>: one line of at most 12 words, bold throughout (at least 90 percent of
    ///                 its letters), with a size from 0.95 to below 1.15 times the body size, on a page whose body text
    ///                 is regular (under half the body-sized letters are bold), and followed on the page by a regular
    ///                 text block, which it introduces. A bold run at the start of a paragraph is part of that
    ///                 paragraph and never a heading.
    ///             </description>
    ///         </item>
    ///     </list>
    ///     <para>
    ///         <b>Levels.</b> The distinct heading sizes of all analyzed pages are grouped (a size within 3 percent of
    ///         the largest size of its group joins the group), and the heading styles, a group with bold or regular
    ///         weight, are ranked from the largest group to the smallest, bold before regular within one group. The
    ///         first style is level 1, the next level 2, and so on; styles beyond the sixth get level 6. The ranks come
    ///         from the sizes found, not from fixed sizes, so a document with a 24 point title, 16 point section
    ///         headings, and bold body-sized run-in headings has levels 1, 2, and 3. A block that gets no level has a
    ///         null <see cref="PdfLayoutItem.HeadingLevel"/> and <see cref="PdfLayoutHeadingSource.None"/>.
    ///     </para>
    ///     <para>
    ///         A document whose body text is large or all bold has no heading found by size alone, and a text that
    ///         looks like a heading but is set in the body style is not one. With <see langword="false"/> no level is
    ///         inferred and the analysis result is the same as before the inference existed.
    ///     </para>
    /// </remarks>
    public bool InferHeadings { get; init; } = true;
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
    ///         lists; <see cref="PdfLayoutRegionDetection.Geometric"/> reports geometric regions only, so the tagged tables
    ///         and lists of a tagged page are <em>not</em> reported with it (use <c>TaggedThenGeometric</c> to get both; see
    ///         <see cref="PdfLayoutRegionDetection"/>). The thresholds are <see cref="GeometricRegions"/>, which also says
    ///         what a text must look like to be found.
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
        LayoutGeometry.RequireOption(MaxLettersPerPage >= 1, MaxLettersPerPage, nameof(MaxLettersPerPage), "The letter limit must be at least 1.");

        // The text rules, the hidden text handling, and the annotation kinds are those of the text extraction options
        var text = Text ?? PdfTextExtractionOptions.Default;

        // The settings both analysis paths share. The replacement text of /ActualText and the text of an unmapped
        // glyph reach the words of the layout as the text extraction options say
        return new LayoutSettings
        {
            Words = Words with { ApplyActualText = text.ApplyActualText, UnmappedCharacter = text.UnmappedCharacter },
            Lines = Lines,
            Blocks = Blocks,
            Figures = Figures,
            ReadingOrder = ReadingOrder,
            IncludeImages = IncludeImages,
            HonorArtifacts = HonorArtifacts,
            MaxLetters = MaxLettersPerPage,
            HiddenText = text.HiddenText,
            StructuredRegions = StructuredRegions && RegionDetection != PdfLayoutRegionDetection.Geometric,
            RegionDetection = RegionDetection,
            GeometricRegions = GeometricRegions,
            AnnotationAppearances = text.AnnotationAppearances,
        };
    }

    /// <summary>
    ///     Returns the text extraction options the analysis uses for the page's own content: the given options with no
    ///     annotation selected (the annotations are extracted apart from the body, as
    ///     <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> of <see cref="Text"/> says).
    /// </summary>
    /// <param name="text">The text options of the caller, or null.</param>
    /// <returns>The same options when nothing is to be applied; otherwise the effective options.</returns>
    internal static PdfTextExtractionOptions? EffectiveText(PdfTextExtractionOptions? text) =>
        // Annotations never enter the body or the structure coverage: they are read by a pass of their own
        text is { AnnotationAppearances: not PdfAnnotationAppearanceKinds.None }
            ? text with { AnnotationAppearances = PdfAnnotationAppearanceKinds.None }
            : text;

    /// <summary>
    ///     Returns the image extraction options the analysis uses: the given options with the optional content context
    ///     of <see cref="Text"/> applied when the options set none.
    /// </summary>
    /// <param name="images">The image options of the caller, or null.</param>
    /// <returns>The same options when nothing is to be applied; otherwise the effective options.</returns>
    internal PdfImageExtractionOptions? EffectiveImages(PdfImageExtractionOptions? images)
    {
        if (Text?.OptionalContent is not { } context)
        {
            return images;
        }

        var effective = images ?? PdfImageExtractionOptions.Default;
        return effective.OptionalContent is null ? effective with { OptionalContent = context } : effective;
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
