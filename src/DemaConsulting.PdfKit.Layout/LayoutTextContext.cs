namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     What the blocks and words of one analysis result know about the analysis that produced them: the clean-up of
///     the text extraction options it ran with, which is the default of <see cref="PdfBlockTextOptions"/>, and the
///     words of all its pages, which decide the hyphen of a word broken at a line end.
/// </summary>
/// <remarks>
///     <para>
///         One instance is shared by every page, block, and word of a result (the pages of one
///         <see cref="PdfLayoutAnalyzer.Analyze(PdfDocument, PdfLayoutOptions, CancellationToken)"/> call, or the single
///         page of the other analysis methods). It is attached once, while the result is built, and never changes, so
///         the public result stays immutable and safe to share between threads. The evidence index is built on first
///         use and cached, see <see cref="WordEvidence"/>.
///     </para>
/// </remarks>
internal sealed class LayoutTextContext
{
    /// <summary>
    ///     The evidence of the result, built on first use.
    /// </summary>
    private readonly Lazy<WordEvidence> _evidence;

    /// <summary>
    ///     Initializes a new instance of the <see cref="LayoutTextContext"/> class.
    /// </summary>
    /// <param name="pages">The pages of the result.</param>
    /// <param name="text">The text extraction options of the analysis.</param>
    private LayoutTextContext(IReadOnlyList<PdfLayoutPage> pages, PdfTextExtractionOptions text)
    {
        ExpandLigatures = text.ExpandLigatures;
        UnicodeNormalization = text.UnicodeNormalization;
        _evidence = new Lazy<WordEvidence>(() => WordEvidence.Build(pages.SelectMany(page => page.Blocks)));
    }

    /// <summary>
    ///     Gets a value indicating whether the layout options expand ligatures in the text of blocks.
    /// </summary>
    public bool ExpandLigatures { get; }

    /// <summary>
    ///     Gets the normalization form the layout options apply to the text of blocks.
    /// </summary>
    public PdfUnicodeNormalization UnicodeNormalization { get; }

    /// <summary>
    ///     Gets a value indicating whether the layout options clean the text of blocks (expand ligatures or normalize).
    /// </summary>
    public bool HasCleanUp => ExpandLigatures || UnicodeNormalization != PdfUnicodeNormalization.None;

    /// <summary>
    ///     Gets the words of the result's body blocks, counted by form.
    /// </summary>
    public WordEvidence Evidence => _evidence.Value;

    /// <summary>
    ///     Attaches one context to every block and word of the pages.
    /// </summary>
    /// <param name="pages">The pages of one analysis result.</param>
    /// <param name="text">The text extraction options of the analysis, or null for the defaults.</param>
    public static void Attach(IReadOnlyList<PdfLayoutPage> pages, PdfTextExtractionOptions? text)
    {
        var context = new LayoutTextContext(pages, text ?? PdfTextExtractionOptions.Default);
        foreach (var block in pages.SelectMany(page => page.Blocks.Concat(page.Decorations.Select(decoration => decoration.Block))))
        {
            block.Attach(context);
        }
    }

    /// <summary>
    ///     Cleans text as block text options say, with the layout's values where the options hold none.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="options">The options.</param>
    /// <param name="context">The context of the result the text belongs to, or null.</param>
    /// <returns>The text with ligatures expanded and normalized as asked.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the normalization form is not a defined value.</exception>
    public static string Clean(string text, PdfBlockTextOptions options, LayoutTextContext? context)
    {
        var expand = options.ExpandLigatures ?? context?.ExpandLigatures ?? false;
        var form = options.UnicodeNormalization ?? context?.UnicodeNormalization ?? PdfUnicodeNormalization.None;

        // Ligature expansion and normalization come last, on the joined text, so that a hyphen or a space that was
        // removed or added first does not change what is normalized
        return expand || form != PdfUnicodeNormalization.None
            ? PdfTextNormalizer.Normalize(text, expand, form)
            : text;
    }
}
