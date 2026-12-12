namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The annotation texts of one page, laid out as separate items, with the issues and truncation of the annotation
///     extraction that produced them.
/// </summary>
/// <remarks>
///     <para>
///         The analyzer extracts the annotations of a page apart from the page's own content (see
///         <see cref="PdfTextExtractor.ExtractAnnotationAppearances(PdfPage, PdfTextExtractionOptions)"/>), so that the
///         body, the structure coverage of a tagged page, and the decorations are what they are without annotations.
///         The letters of each annotation are grouped into words and lines by the body's own grouping, and the lines
///         become the text of the item. A page with no annotation selected, which is the default, has
///         <see cref="None"/>: no items, no issues, not truncated.
///     </para>
///     <para>
///         Immutable and safe to share between threads.
///     </para>
/// </remarks>
internal sealed class AnnotationLayout
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="AnnotationLayout"/> class.
    /// </summary>
    /// <param name="texts">The annotation texts, in <c>/Annots</c> order.</param>
    /// <param name="issues">The issues of the annotation extraction.</param>
    /// <param name="isTruncated">Whether a limit cut the annotation letters or text short.</param>
    private AnnotationLayout(IReadOnlyList<PdfLayoutAnnotationText> texts, IReadOnlyList<PdfExtractionIssue> issues, bool isTruncated)
    {
        Texts = texts;
        Issues = issues;
        IsTruncated = isTruncated;
    }

    /// <summary>
    ///     Gets the layout of a page whose annotations are not extracted.
    /// </summary>
    public static AnnotationLayout None { get; } = new([], [], false);

    /// <summary>
    ///     Gets the annotation texts of the page, in <c>/Annots</c> order.
    /// </summary>
    public IReadOnlyList<PdfLayoutAnnotationText> Texts { get; }

    /// <summary>
    ///     Gets the issues the annotation extraction reported for the page, plus the letter limit when it was reached.
    /// </summary>
    public IReadOnlyList<PdfExtractionIssue> Issues { get; }

    /// <summary>
    ///     Gets a value indicating whether a limit cut the annotation letters or text short.
    /// </summary>
    public bool IsTruncated { get; }

    /// <summary>
    ///     Extracts and lays out the annotation texts of a page.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="text">The effective text extraction options of the analysis (the body's), or null.</param>
    /// <param name="settings">The settings of the analysis, which select the annotation kinds.</param>
    /// <param name="cancellationToken">The token that cancels the extraction.</param>
    /// <returns>The annotation layout; <see cref="None"/> when no annotation kind is selected.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the text extraction options are out of range.</exception>
    /// <exception cref="ArgumentException">Thrown when the text extraction options are invalid.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static AnnotationLayout Extract(PdfPage page, PdfTextExtractionOptions? text, LayoutSettings settings, CancellationToken cancellationToken)
    {
        if (settings.AnnotationAppearances == PdfAnnotationAppearanceKinds.None)
        {
            return None;
        }

        // The annotations are extracted on their own; the letters beyond the letter limit are left out and reported
        var options = (text ?? PdfTextExtractionOptions.Default) with { AnnotationAppearances = settings.AnnotationAppearances };
        var extracted = PdfTextExtractor.ExtractAnnotationAppearances(page, options, cancellationToken);
        var isLimited = extracted.Letters.Count > settings.MaxLetters;
        var letters = isLimited ? [.. extracted.Letters.Take(settings.MaxLetters)] : extracted.Letters;
        var issues = isLimited ? [.. extracted.Issues, LayoutIssues.LetterLimit(settings.MaxLetters, page.Index)] : extracted.Issues;
        return new AnnotationLayout(Build(page, letters, extracted.AnnotationTexts, settings, cancellationToken), issues, extracted.IsTruncated || isLimited);
    }

    /// <summary>
    ///     Lays out the annotation texts of letters a caller extracted: one item per annotation the letters come from,
    ///     in the order the annotations first appear.
    /// </summary>
    /// <param name="page">The page the letters come from.</param>
    /// <param name="letters">The letters that have a <see cref="PdfLetter.SourceAnnotation"/>.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="cancellationToken">The token that cancels the layout.</param>
    /// <returns>The annotation layout, without issues; <see cref="None"/> when there are no letters.</returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static AnnotationLayout FromLetters(PdfPage page, IReadOnlyList<PdfLetter> letters, LayoutSettings settings, CancellationToken cancellationToken) =>
        letters.Count == 0 ? None : new AnnotationLayout(Build(page, letters, null, settings, cancellationToken), [], false);

    /// <summary>
    ///     Groups the letters of each annotation into words and lines and builds the items.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="letters">The annotation letters in content order.</param>
    /// <param name="entries">The extraction's entries, in <c>/Annots</c> order, or null to make one item per annotation of the letters.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="cancellationToken">The token that cancels the layout.</param>
    /// <returns>The annotation texts.</returns>
    private static List<PdfLayoutAnnotationText> Build(
        PdfPage page,
        IReadOnlyList<PdfLetter> letters,
        IReadOnlyList<PdfAnnotationText>? entries,
        LayoutSettings settings,
        CancellationToken cancellationToken)
    {
        var (groups, order) = GroupBySource(letters, settings);
        return entries is null
            ? BuildFromLetters(page, groups, order, settings, cancellationToken)
            : BuildFromEntries(page, groups, entries, settings, cancellationToken);
    }

    /// <summary>
    ///     Collects the letters of each annotation, by its position in <c>/Annots</c>.
    /// </summary>
    /// <param name="letters">The annotation letters in content order.</param>
    /// <param name="settings">The settings of the analysis; hidden letters are left out when they are to be excluded.</param>
    /// <returns>The letters of each annotation, and the positions of the annotations in order of first appearance.</returns>
    private static (Dictionary<int, List<PdfLetter>> Groups, List<int> Order) GroupBySource(IReadOnlyList<PdfLetter> letters, LayoutSettings settings)
    {
        var groups = new Dictionary<int, List<PdfLetter>>();
        var order = new List<int>();
        foreach (var letter in letters)
        {
            if (letter.SourceAnnotation is not { } source || (settings.HiddenText == PdfHiddenTextHandling.Exclude && letter.IsHidden))
            {
                continue;
            }

            if (!groups.TryGetValue(source.Index, out var group))
            {
                group = [];
                groups.Add(source.Index, group);
                order.Add(source.Index);
            }

            group.Add(letter);
        }

        return (groups, order);
    }

    /// <summary>
    ///     Makes one item per annotation of the letters, in order of first appearance.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="groups">The letters of each annotation, by its position in <c>/Annots</c>.</param>
    /// <param name="order">The positions of the annotations in order of first appearance.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="cancellationToken">The token that cancels the layout.</param>
    /// <returns>The annotation texts with text.</returns>
    private static List<PdfLayoutAnnotationText> BuildFromLetters(
        PdfPage page,
        Dictionary<int, List<PdfLetter>> groups,
        List<int> order,
        LayoutSettings settings,
        CancellationToken cancellationToken)
    {
        var items = new List<PdfLayoutAnnotationText>();
        foreach (var group in order.Select(index => groups[index]))
        {
            var (words, text) = Group(page, group, settings, cancellationToken);
            if (text.Length > 0)
            {
                items.Add(new PdfLayoutAnnotationText(group[0].SourceAnnotation!, group[0].SourceFieldName, PdfAnnotationTextSource.Appearance, text, words));
            }
        }

        return items;
    }

    /// <summary>
    ///     Makes one item per entry of the extraction, with the words of the entry's appearance letters when it has them.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="groups">The letters of each annotation, by its position in <c>/Annots</c>.</param>
    /// <param name="entries">The extraction's entries, in <c>/Annots</c> order.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="cancellationToken">The token that cancels the layout.</param>
    /// <returns>The annotation texts.</returns>
    private static List<PdfLayoutAnnotationText> BuildFromEntries(
        PdfPage page,
        Dictionary<int, List<PdfLetter>> groups,
        IReadOnlyList<PdfAnnotationText> entries,
        LayoutSettings settings,
        CancellationToken cancellationToken)
    {
        var items = new List<PdfLayoutAnnotationText>();
        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<PdfLayoutWord> words = [];
            var text = entry.Text;
            if (entry.Source == PdfAnnotationTextSource.Appearance && groups.TryGetValue(entry.AnnotationIndex, out var group))
            {
                var grouped = Group(page, group, settings, cancellationToken);
                words = grouped.Words;
                text = grouped.Text.Length > 0 ? grouped.Text : text;
            }

            items.Add(new PdfLayoutAnnotationText(entry.Annotation, entry.FieldName, entry.Source, text, words));
        }

        return items;
    }

    /// <summary>
    ///     Groups the letters of one annotation into words and lines.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="letters">The letters of the annotation.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="cancellationToken">The token that cancels the grouping.</param>
    /// <returns>The words and the text: the lines with text, joined with line feeds.</returns>
    private static (IReadOnlyList<PdfLayoutWord> Words, string Text) Group(
        PdfPage page,
        List<PdfLetter> letters,
        LayoutSettings settings,
        CancellationToken cancellationToken)
    {
        var glyphs = LayoutGlyph.Project(page, letters, settings.Words.DirectionTolerance, cancellationToken);
        var words = WordGrouper.Group(glyphs, settings.Words, settings.MarkHidden, cancellationToken);
        var lines = LineGrouper.Group(words, settings.Lines, cancellationToken);
        return (words, string.Join("\n", lines.Select(line => line.Text).Where(text => text.Length > 0)));
    }
}
