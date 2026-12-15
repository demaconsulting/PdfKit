namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The settings of the analysis of one page, resolved from the public layout options and validated once: the
///     options of each analysis step, whether images and artifacts are honored, and the letter limit.
/// </summary>
/// <remarks>
///     The analyzer builds one instance per analysis and hands it to the structure path and the geometry path, so both
///     paths group text and find figures with the same values. An immutable record, safe to share between threads.
/// </remarks>
internal sealed record LayoutSettings
{
    /// <summary>
    ///     Gets the word grouping options.
    /// </summary>
    public PdfWordOptions Words { get; init; } = PdfWordOptions.Default;

    /// <summary>
    ///     Gets the line grouping options.
    /// </summary>
    public PdfLineOptions Lines { get; init; } = PdfLineOptions.Default;

    /// <summary>
    ///     Gets the block segmentation and column options.
    /// </summary>
    public PdfBlockOptions Blocks { get; init; } = PdfBlockOptions.Default;

    /// <summary>
    ///     Gets the figure detection options.
    /// </summary>
    public PdfFigureOptions Figures { get; init; } = PdfFigureOptions.Default;

    /// <summary>
    ///     Gets the reading order options.
    /// </summary>
    public PdfReadingOrderOptions ReadingOrder { get; init; } = PdfReadingOrderOptions.Default;

    /// <summary>
    ///     Gets a value indicating whether images become figures; when false, images are ignored.
    /// </summary>
    public bool IncludeImages { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether content marked as <c>/Artifact</c> is kept out of the body and reported as
    ///     decorations; when false, it is analyzed like any other content.
    /// </summary>
    public bool HonorArtifacts { get; init; } = true;

    /// <summary>
    ///     Gets the largest number of letters of one page that are analyzed, in content order; at least 1.
    /// </summary>
    public int MaxLetters { get; init; } = 250_000;

    /// <summary>
    ///     Gets how hidden letters are handled: the effective handling after the layout options and the text options
    ///     are combined (see <see cref="PdfTextExtractionOptions.HiddenText"/>).
    /// </summary>
    public PdfHiddenTextHandling HiddenText { get; init; } = PdfHiddenTextHandling.Include;

    /// <summary>
    ///     Gets the kinds of annotation whose text is extracted and reported apart from the body: the effective kinds
    ///     after the layout options and the text options are combined (see
    ///     <see cref="PdfTextExtractionOptions.AnnotationAppearances"/>).
    /// </summary>
    public PdfAnnotationAppearanceKinds AnnotationAppearances { get; init; } = PdfAnnotationAppearanceKinds.None;

    /// <summary>
    ///     Gets a value indicating whether words are split where the hidden state of the letters changes, so that
    ///     every word is hidden or visible as a whole: true only for <see cref="PdfHiddenTextHandling.Mark"/>.
    /// </summary>
    public bool MarkHidden => HiddenText == PdfHiddenTextHandling.Mark;

    /// <summary>
    ///     Gets a value indicating whether the tables and lists of a tagged page are reported as regions (see
    ///     <see cref="PdfLayoutOptions.StructuredRegions"/>).
    /// </summary>
    public bool StructuredRegions { get; init; } = true;

    /// <summary>
    ///     Gets which regions are reported (see <see cref="PdfLayoutOptions.RegionDetection"/>).
    /// </summary>
    public PdfLayoutRegionDetection RegionDetection { get; init; } = PdfLayoutRegionDetection.Tagged;

    /// <summary>
    ///     Gets the thresholds of geometric region detection.
    /// </summary>
    public PdfGeometricRegionOptions GeometricRegions { get; init; } = PdfGeometricRegionOptions.Default;

    /// <summary>
    ///     Gets a value indicating whether the pages laid out by geometry are searched for tables and lists.
    /// </summary>
    public bool DetectsGeometricRegions => RegionDetection != PdfLayoutRegionDetection.Tagged;
}
