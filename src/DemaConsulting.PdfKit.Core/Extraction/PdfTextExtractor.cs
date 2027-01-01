using System.Collections.ObjectModel;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A content device that extracts the text of a page: positioned letters with their Unicode text, font, size,
///     boxes in page and display space, rendering mode, colors, marked content, and location, and the plain text in
///     content order.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Extract(PdfPage, PdfTextExtractionOptions, CancellationToken)"/> runs a page through a <see cref="PdfContentInterpreter"/> and returns the result. A
///         caller that needs other events in the same pass can instead create the extractor, run the page with its own
///         interpreter (the page must be run with the identity initial transformation, so that page space is the
///         page's default user space), and call <see cref="GetResult"/>.
///     </para>
///     <para>
///         <b>Letters.</b> Every glyph the content shows on the page and in the form XObjects it draws becomes one
///         <see cref="PdfLetter"/>, in content order. Glyphs shown inside Type 3 glyph procedures are part of the
///         Type 3 glyph's drawing, not text of the page, and are not extracted (the Type 3 glyph itself is); the
///         replacement text of marked content inside a glyph procedure is ignored for the same reason.
///         Invisible text (rendering mode 3) is extracted unless
///         <see cref="PdfTextExtractionOptions.IncludeInvisibleText"/> is false.
///     </para>
///     <para>
///         <b>Plain text.</b> <see cref="PdfPageText.Text"/> concatenates the letters' text in content order, with
///         <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> for a glyph whose text is unknown. No spaces, line
///         breaks, or reordering are inserted: grouping letters into words and lines is not part of extraction.
///     </para>
///     <para>
///         <b>Replacement text.</b> A marked-content sequence whose property list has an <c>/ActualText</c> entry
///         (ISO 32000-2 §14.9.4) gives the text that stands for everything it encloses — a ligature, a hyphenated
///         word, or a glyph run whose glyphs do not map back to their text. The outermost such sequence wins: nested
///         <c>/ActualText</c> entries are covered by the enclosing one. Each letter inside keeps its own decoded
///         <see cref="PdfLetter.Text"/> and position and reports the replacement in <see cref="PdfLetter.ActualText"/>
///         with the span's number in <see cref="PdfLetter.ActualTextSpan"/>. When
///         <see cref="PdfTextExtractionOptions.ApplyActualText"/> is set (the default), the plain text holds the
///         replacement once, at the span's first extracted letter, instead of the span's letters; a span that shows
///         no extracted letter (a replacement for an image or for nothing) gives its replacement where it ends. An
///         <c>/ActualText</c> value that is not a string is ignored. Replacement text given in the structure tree is
///         not applied.
///     </para>
///     <para>
///         <b>Limits.</b> The text kept for a page — every letter's text and every replacement text read — is bounded
///         by <see cref="PdfTextExtractionOptions.MaxTextLength"/>: when the next letter or replacement would exceed
///         it, no further letters or text are recorded, <see cref="PdfPageText.IsTruncated"/> is set, and the
///         extractor asks the interpreter to stop the run (<see cref="PdfContentDevice.RequestStop"/>), since nothing
///         more would be recorded. A replacement is counted when a kept letter of its span or the end of the span
///         brings it into the text, so one whose letters are all excluded as hidden costs nothing. The number of
///         letters is bounded by the interpreter's <see cref="PdfInterpreterOptions.MaxGlyphs"/>; a run stopped by an
///         interpreter limit also sets <see cref="PdfPageText.IsTruncated"/>. Every truncation is explained by an
///         issue of kind <see cref="PdfIssueKind.LimitReached"/> that names the limit.
///     </para>
///     <para>
///         <b>Diagnostics.</b> The extractor collects what went wrong in <see cref="PdfPageText.Issues"/> instead of
///         hiding it: the content defects the interpreter reports (each with its location), one issue per warning of
///         each font the page shows (once per font and page, also when a shared interpreter loaded the font on an
///         earlier page), the limits that were reached, and, per font, a summary of the glyphs that have no Unicode
///         text (<see cref="PdfTextStatistics.UnmappedGlyphCount"/>, <see cref="PdfLetter.HasUnicode"/>). The number of
///         issues is bounded by <see cref="PdfTextExtractionOptions.MaxIssues"/>.
///     </para>
///     <para>
///         <b>Hidden text.</b> Every letter reports why a reader cannot see it, if so
///         (<see cref="PdfLetter.HiddenReasons"/>: invisible render mode, zero alpha, clipped out, outside the crop
///         box, in optional content that is off, zero size, and the documented heuristics: the color of the background
///         (in sRGB, also inside stroked shapes) or almost that color (low contrast), covered by a later opaque
///         rectangle or image, below the minimum size as rendered, and glyphs that draw nothing), and the
///         page counts its hidden glyphs
///         (<see cref="PdfTextStatistics.HiddenGlyphCount"/>). Reasons the content cannot decide (a soft mask, a blend
///         mode that cannot be evaluated, white or black text over a backdrop that is not known) are not hidden but
///         undetermined: the letter keeps its text, is flagged (<see cref="PdfLetter.IsVisibilityUndetermined"/>), and
///         the page counts such glyphs in <see cref="PdfTextStatistics.UndeterminedGlyphCount"/>; undetermined means
///         PdfKit cannot decide from the content alone; render the page to check.
///         <see cref="PdfTextExtractionOptions.HiddenText"/> chooses
///         whether hidden (definite) letters are kept, marked with an issue, or excluded; the default keeps them.
///         Undetermined letters are always kept. Detection is
///         conservative and from the content alone, without rendering: text over images, shadings, patterns, or curved
///         or translucent shapes is not judged by color (white or black text there is undetermined), and text of a
///         contrast above <see cref="PdfTextExtractionOptions.MinimumContrast"/>, is not detected. Whether a glyph is covered by later
///         content (or, for a Type 3 glyph, whether its procedure paints anything) is known only when the page is done,
///         so it is added when <see cref="GetResult"/> reads the letters
///         (and with <see cref="PdfHiddenTextHandling.Exclude"/> those letters leave the result then).
///         <see cref="PdfLetter.VisibleFraction"/> tells how much of a partly clipped letter can be seen.
///     </para>
///     <para>
///         <b>Content kinds.</b> Every letter reports the kind of content it belongs to
///         (<see cref="PdfLetter.ContentKind"/>): body text, or the kind of artifact (running header, footer,
///         watermark, other pagination, layout, background, other) of the innermost <c>/Artifact</c> marked-content
///         sequence that encloses it (<see cref="PdfContentKinds"/>). <see cref="PdfTextExtractionOptions.ContentKinds"/>
///         chooses the kinds that are extracted; the default keeps all. A letter of a kind that is not chosen is left out of
///         <see cref="PdfPageText.Letters"/>, <see cref="PdfPageText.Text"/>, and the text length limit like excluded hidden
///         text, its replacement text is not applied, and it is not counted in the statistics or reported as an issue.
///         A file without <c>/Artifact</c> sequences has only body letters.
///     </para>
///     <para>
///         <b>Annotation text.</b> The text of filled-in form fields, free text notes, and stamps is drawn by the
///         annotations' appearance streams, not by the page's content, so it is not extracted by default. With
///         <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> the extractor runs the normal appearance of the
///         selected annotations after the page's content, in <c>/Annots</c>
///         order and placed in each annotation's rectangle, tags their letters with the annotation
///         (<see cref="PdfLetter.SourceAnnotation"/>), and lists the text of each annotation in
///         <see cref="PdfPageText.AnnotationTexts"/>. Hidden and no-view annotations and annotations in optional
///         content that is off are skipped. The value of a form field that has no usable appearance is reported without
///         letters (<see cref="PdfAnnotationTextSource.FormValue"/>). <see cref="ExtractAnnotationAppearances(PdfPage, PdfTextExtractionOptions, CancellationToken)"/>
///         extracts the annotations alone, for a caller that handles the page's own text itself.
///     </para>
///     <para>
///         <b>Cancellation.</b> <see cref="Extract(PdfPage, PdfTextExtractionOptions, CancellationToken)"/> honors a
///         <see cref="CancellationToken"/> by throwing <see cref="OperationCanceledException"/> (see
///         <see cref="PdfContentInterpreter.Run(PdfPage, PdfMatrix?, CancellationToken)"/> for where it is polled); a
///         cancelled extraction returns no result.
///     </para>
///     <para>
///         An extractor belongs to one page and one run; it is not thread-safe.
///     </para>
/// </remarks>
/// <example>
///     Extract the text of a page and the position of each letter in display space (origin at the top left, y downward,
///     after the crop box and the page rotation), skipping invisible text:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("report.pdf");
///     var page = document.Pages[0];
///
///     // Plain text in content order, as the page draws it: strings drawn separately are joined without added spaces or line
///     // breaks, and letters carry what you need to group or place them yourself
///     var options = new PdfTextExtractionOptions { IncludeInvisibleText = false };
///     var text = PdfTextExtractor.Extract(page, options);
///     Console.WriteLine(text.Text);
///     if (text.IsTruncated)
///     {
///         Console.WriteLine("The text is incomplete: an extraction or interpreter limit was reached");
///     }
///
///     foreach (var letter in text.Letters.Take(5))
///     {
///         // DisplayBounds is where a viewer shows the glyph; Bounds is the same box in page space
///         var box = letter.DisplayBounds;
///         Console.WriteLine(
///             $"'{letter.Text}' at ({box.X:F1}, {box.Y:F1}), {box.Width:F1} x {box.Height:F1}, " +
///             $"{letter.FontName} {letter.PointSize:F1} pt, baseline direction {letter.Rotation:F0} degrees, MCID {letter.Mcid}");
///     }
///
///     // Letters are in content order, not reading order and not grouped. To get words, lines, blocks, and reading order
///     // use PdfLayoutAnalyzer in the DemaConsulting.PdfKit.Layout package
///     </code>
/// </example>
public sealed partial class PdfTextExtractor : PdfContentDevice
{
    /// <summary>
    ///     The page whose text is extracted.
    /// </summary>
    private readonly PdfPage _page;

    /// <summary>
    ///     The extraction options.
    /// </summary>
    private readonly PdfTextExtractionOptions _options;

    /// <summary>
    ///     The page's display transformation, captured when the extractor is created.
    /// </summary>
    private readonly PdfMatrix _display;

    /// <summary>
    ///     The letters found so far, in content order.
    /// </summary>
    private readonly List<PdfLetter> _letters = [];

    /// <summary>
    ///     The plain text found so far.
    /// </summary>
    private readonly StringBuilder _text = new();

    /// <summary>
    ///     The open marked-content sequences whose begin event was received, each with the outermost sequence with
    ///     replacement text that encloses it (itself included), or null when there is none.
    /// </summary>
    private readonly Dictionary<PdfMarkedContent, PdfMarkedContent?> _outermost = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The open marked-content sequences whose begin event was received, each with the content kind of what it
    ///     encloses (see <see cref="PdfContentKinds"/>).
    /// </summary>
    private readonly Dictionary<PdfMarkedContent, PdfContentKinds> _kinds = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The open outermost replacement-text span, or null.
    /// </summary>
    private ActualTextSpan? _span;

    /// <summary>
    ///     The number of replacement-text spans opened so far, which numbers the next one.
    /// </summary>
    private int _spanCount;

    /// <summary>
    ///     The number of UTF-16 code units of text kept so far: the letters' text and the replacement texts read.
    /// </summary>
    private long _textLength;

    /// <summary>
    ///     Whether the text is incomplete because a limit was reached.
    /// </summary>
    private bool _truncated;

    /// <summary>
    ///     The issues found while the content ran (the interpreter's defects, font warnings, limits), in order.
    /// </summary>
    private readonly List<PdfIssue> _issues = [];

    /// <summary>
    ///     The fonts whose warnings were already reported on this page, compared by identity.
    /// </summary>
    private readonly HashSet<PdfDocumentFont> _reportedFonts = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The font checked last for its warnings, so that glyph after glyph of one font costs a comparison, not a
    ///     lookup.
    /// </summary>
    private PdfDocumentFont? _lastCheckedFont;

    /// <summary>
    ///     The glyphs without Unicode text of each font, in the order the fonts first showed one.
    /// </summary>
    private readonly List<UnmappedTally> _unmapped = [];

    /// <summary>
    ///     The tally of each font that showed a glyph without Unicode text, compared by identity.
    /// </summary>
    private readonly Dictionary<PdfDocumentFont, UnmappedTally> _unmappedByFont = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The number of unmapped glyphs found so far, all fonts together.
    /// </summary>
    private int _unmappedCount;

    /// <summary>
    ///     The glyphs with private use text of each font, in the order the fonts first showed one.
    /// </summary>
    private readonly List<UnmappedTally> _privateUse = [];

    /// <summary>
    ///     The tally of each font that showed a glyph with private use text, compared by identity.
    /// </summary>
    private readonly Dictionary<PdfDocumentFont, UnmappedTally> _privateUseByFont = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The number of glyphs with private use text found so far, all fonts together.
    /// </summary>
    private int _privateUseCount;

    /// <summary>
    ///     The number of glyphs classified so far, hidden or not (those <see cref="PdfTextExtractionOptions.IncludeInvisibleText"/>
    ///     dropped and those after a limit are not seen).
    /// </summary>
    private int _glyphsSeen;

    /// <summary>
    ///     The number of hidden glyphs (with a definite reason) found so far.
    /// </summary>
    private int _hiddenCount;

    /// <summary>
    ///     The number of hidden glyphs found so far for each single reason.
    /// </summary>
    private readonly Dictionary<PdfHiddenReasons, int> _hiddenReasonCounts = [];

    /// <summary>
    ///     The number of glyphs found so far whose visibility is undetermined (no definite reason, at least one
    ///     undetermined one).
    /// </summary>
    private int _undeterminedCount;

    /// <summary>
    ///     The number of glyphs with undetermined visibility found so far for each single reason.
    /// </summary>
    private readonly Dictionary<PdfHiddenReasons, int> _undeterminedReasonCounts = [];

    /// <summary>
    ///     The single flags of <see cref="PdfHiddenReasons"/>, in order, that the tallies iterate.
    /// </summary>
    private static readonly PdfHiddenReasons[] SingleReasons =
    [
        PdfHiddenReasons.InvisibleRenderMode,
        PdfHiddenReasons.Transparent,
        PdfHiddenReasons.ClippedOut,
        PdfHiddenReasons.OutsideCropBox,
        PdfHiddenReasons.OptionalContentHidden,
        PdfHiddenReasons.ZeroSize,
        PdfHiddenReasons.SameColorAsBackground,
        PdfHiddenReasons.Occluded,
        PdfHiddenReasons.SoftMasked,
        PdfHiddenReasons.BelowMinimumSize,
        PdfHiddenReasons.LowContrast,
        PdfHiddenReasons.GlyphDrawsNothing,
        PdfHiddenReasons.BlendModeUnevaluated,
        PdfHiddenReasons.BackdropUnknown,
    ];

    /// <summary>
    ///     The undetermined flags that are never given next to a definite reason (<see cref="PdfHiddenReasons.SoftMasked"/>
    ///     is the exception: it is kept).
    /// </summary>
    private const PdfHiddenReasons NotWithDefinite = PdfHiddenReasons.BlendModeUnevaluated | PdfHiddenReasons.BackdropUnknown;

    /// <summary>
    ///     The number of issues of <see cref="_issues"/> that count against the issue budget (limit issues do not).
    /// </summary>
    private int _budgetedIssues;

    /// <summary>
    ///     Whether an issue was dropped because the issue budget was spent.
    /// </summary>
    private bool _issuesDropped;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfTextExtractor"/> class for a page.
    /// </summary>
    /// <param name="page">The page whose content will be run into the extractor; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfTextExtractionOptions.Default"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    public PdfTextExtractor(PdfPage page, PdfTextExtractionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        _page = page;
        _options = options ?? PdfTextExtractionOptions.Default;
        _display = page.DisplayTransform;
        _paint = new PaintTracker(page.CropBox, page.Resolver);
    }

    /// <summary>
    ///     Extracts the text of a page.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Runs the page's content with a new <see cref="PdfContentInterpreter"/> (default interpreter options) into a
    ///         new extractor. Malformed content never makes extraction fail; what can be read is extracted, and what went
    ///         wrong is described by <see cref="PdfPageText.Issues"/>. Reads the page's content and resources from its
    ///         document.
    ///     </para>
    ///     <para>
    ///         For callers that must stay responsive while hostile or huge content is extracted (a service with a
    ///         deadline, a user interface). The token is polled as described for
    ///         <see cref="PdfContentInterpreter.Run(PdfPage, PdfMatrix?, CancellationToken)"/>: before the run, at the
    ///         start of each content stream, and every 64 units of work. A single filter decode or font parse cannot be
    ///         interrupted.
    ///     </para>
    ///     <para>
    ///         Cancellation throws <see cref="OperationCanceledException"/> and returns no partial result (it is never
    ///         reported as an issue and never swallowed). Tokens are thread-safe; the extraction itself
    ///         uses one extractor and interpreter per call, so concurrent calls for different pages are safe as far as
    ///         the document allows concurrent reading.
    ///     </para>
    /// </remarks>
    /// <param name="page">The page; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfTextExtractionOptions.Default"/>.</param>
    /// <param name="cancellationToken">The token that cancels the extraction.</param>
    /// <returns>The letters and the plain text of the page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the page's document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfPageText Extract(PdfPage page, PdfTextExtractionOptions? options = null, CancellationToken cancellationToken = default)
    {
        // The optional content context of the options is the interpreter's, so hidden layers are recognized; the
        // annotation pass (when the options select annotations) reuses the interpreter, so fonts are shared
        var extractor = new PdfTextExtractor(page, options);
        var interpreter = new PdfContentInterpreter(extractor, CreateInterpreterOptions(options));
        interpreter.Run(page, PdfMatrix.Identity, cancellationToken);
        extractor.AddAnnotationAppearances(interpreter, cancellationToken);
        return extractor.GetResult();
    }

    /// <summary>
    ///     Gets the text found so far: after a run, the text of the page.
    /// </summary>
    /// <returns>A snapshot of the letters, the plain text, and the issues; later events do not change it.</returns>
    public PdfPageText GetResult()
    {
        // Occlusion is known only after the later content ran, so it is decided here, on a snapshot, without changing
        // what the extractor recorded
        var late = FindLate();
        var hiddenCount = late?.HiddenCount ?? _hiddenCount;
        var reasonCounts = late?.ReasonCounts ?? _hiddenReasonCounts;
        var undeterminedCount = late?.UndeterminedCount ?? _undeterminedCount;
        var undeterminedCounts = late?.UndeterminedReasonCounts ?? _undeterminedReasonCounts;

        // The unmapped-glyph summaries are built here, one per font, so that every snapshot is consistent with the
        // letters it holds; they count against the issue budget like the other issues
        var issues = new List<PdfIssue>(_issues);
        var budgeted = _budgetedIssues;
        var dropped = _issuesDropped;
        AddGlyphSummaries(issues, ref budgeted, ref dropped);
        // The hidden-text summary, one per page, when the options ask for hidden text to be marked or excluded; it
        // counts against the issue budget like the other summaries
        if (_options.HiddenText != PdfHiddenTextHandling.Include && hiddenCount > 0)
        {
            if (budgeted < _options.MaxIssues)
            {
                issues.Add(ExtractionIssueMapper.CreateHiddenText(
                    _page.Index, hiddenCount, reasonCounts, _glyphsSeen, _options.HiddenText == PdfHiddenTextHandling.Exclude));
                budgeted++;
            }
            else
            {
                dropped = true;
            }
        }

        // The summary of annotations skipped by the annotation pass, one per page
        if (_skippedHidden + _skippedOptionalContent + _skippedNoAppearance > 0)
        {
            if (budgeted < _options.MaxIssues)
            {
                issues.Add(ExtractionIssueMapper.CreateAnnotationSkips(_page.Index, _skippedHidden, _skippedOptionalContent, _skippedNoAppearance));
            }
            else
            {
                dropped = true;
            }
        }

        if (dropped)
        {
            issues.Add(ExtractionIssueMapper.CreateIssueLimitReached(_options.MaxIssues, _page.Index));
        }

        return new PdfPageText(
            late?.Letters ?? [.. _letters],
            Normalize(late?.Text ?? _text.ToString()),
            _truncated,
            issues,
            new PdfPageText.GlyphTallies(
                _unmappedCount,
                hiddenCount,
                new ReadOnlyDictionary<PdfHiddenReasons, int>(new Dictionary<PdfHiddenReasons, int>(reasonCounts)),
                _privateUseCount,
                undeterminedCount,
                new ReadOnlyDictionary<PdfHiddenReasons, int>(new Dictionary<PdfHiddenReasons, int>(undeterminedCounts))),
            late?.AnnotationTexts ?? [.. _annotationTexts],
            _page.DisplayTransform);
    }

    /// <summary>
    ///     Adds the summaries of the glyphs without Unicode text and of the glyphs with private use text, one per font
    ///     each, to the issues, as far as the issue budget allows.
    /// </summary>
    /// <param name="issues">The issues, appended to.</param>
    /// <param name="budgeted">The number of issues that count against the budget so far; updated.</param>
    /// <param name="dropped">Whether an issue was dropped for want of budget; set when one is.</param>
    private void AddGlyphSummaries(List<PdfIssue> issues, ref int budgeted, ref bool dropped)
    {
        // Unmapped glyphs first, then private use glyphs, each font in the order it first showed one
        var summaries = _unmapped
            .Select(tally => ExtractionIssueMapper.CreateUnmappedGlyphs(tally.Font, tally.ResourceName, tally.Count, _page.Index, tally.Location))
            .Concat(_privateUse.Select(tally => ExtractionIssueMapper.CreatePrivateUse(tally.Font, tally.ResourceName, tally.Count, _page.Index, tally.Location)));
        foreach (var summary in summaries)
        {
            if (budgeted < _options.MaxIssues)
            {
                budgeted++;
                issues.Add(summary);
            }
            else
            {
                dropped = true;
            }
        }
    }

    /// <summary>
    ///     Applies the options' ligature expansion and normalization form to the plain text.
    /// </summary>
    /// <param name="text">The plain text as extracted.</param>
    /// <returns>The text; the same instance with the default options.</returns>
    private string Normalize(string text) =>
        _options.ExpandLigatures || _options.UnicodeNormalization != PdfUnicodeNormalization.None
            ? PdfTextNormalizer.Normalize(text, _options.ExpandLigatures, _options.UnicodeNormalization)
            : text;

    /// <summary>
    ///     Records the defects the interpreter reports and notes a run stopped by an interpreter limit, which leaves
    ///     the text incomplete.
    /// </summary>
    /// <param name="issue">The issue.</param>
    public override void ReportIssue(PdfContentIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (issue.Kind == PdfContentIssueKind.OperationLimitReached)
        {
            _truncated = true;
        }

        // The font summary names only the first warning of a font; every warning is reported from the font itself
        if (issue.Font is { } font)
        {
            ReportFontWarnings(font, issue.FontResourceName, issue.Location);
            return;
        }

        if (ExtractionIssueMapper.FromContent(issue, _page.Index) is { } mapped)
        {
            AddIssue(TagWithAnnotation(mapped), always: mapped.Kind == PdfIssueKind.LimitReached);
        }
    }

    /// <summary>
    ///     Adds an issue, unless the issue budget is spent.
    /// </summary>
    /// <param name="issue">The issue.</param>
    /// <param name="always">
    ///     Whether the issue is kept even when the budget is spent: limit issues explain an incomplete result.
    /// </param>
    private void AddIssue(PdfIssue issue, bool always)
    {
        if (always)
        {
            _issues.Add(issue);
        }
        else if (_budgetedIssues < _options.MaxIssues)
        {
            _budgetedIssues++;
            _issues.Add(issue);
        }
        else
        {
            _issuesDropped = true;
        }
    }

    /// <summary>
    ///     Reports every warning of a font once per page.
    /// </summary>
    /// <remarks>
    ///     The interpreter reports a font with defects once, when it first loads the font, and a shared interpreter
    ///     loads a font only on the first page that uses it; reporting from the extractor, keyed by the font instance,
    ///     makes every page that shows the font report its warnings, each exactly once.
    /// </remarks>
    /// <param name="font">The font.</param>
    /// <param name="resourceName">The font's resource name, or null.</param>
    /// <param name="location">Where the font was selected or used.</param>
    private void ReportFontWarnings(PdfDocumentFont font, PdfName? resourceName, PdfContentLocation? location)
    {
        if (ReferenceEquals(font, _lastCheckedFont))
        {
            return;
        }

        _lastCheckedFont = font;
        if (font.Issues.Count == 0 || !_reportedFonts.Add(font))
        {
            return;
        }

        foreach (var issue in font.Issues)
        {
            AddIssue(ExtractionIssueMapper.FromFontIssue(font, resourceName, issue, _page.Index, location), always: false);
        }
    }

    /// <summary>
    ///     Counts a glyph without Unicode text against its font.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="resourceName">The font's resource name, or null.</param>
    /// <param name="location">Where the glyph was shown.</param>
    private void CountUnmapped(PdfDocumentFont font, PdfName? resourceName, PdfContentLocation location)
    {
        _unmappedCount++;
        AddToTally(_unmappedByFont, _unmapped, font, resourceName, location);
    }

    /// <summary>
    ///     Counts a glyph whose text is a private use character against its font.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="resourceName">The font's resource name, or null.</param>
    /// <param name="location">Where the glyph was shown.</param>
    private void CountPrivateUse(PdfDocumentFont font, PdfName? resourceName, PdfContentLocation location)
    {
        _privateUseCount++;
        AddToTally(_privateUseByFont, _privateUse, font, resourceName, location);
    }

    /// <summary>
    ///     Counts a glyph that gives no readable text: one without Unicode text, or one with private use text.
    /// </summary>
    /// <param name="e">The glyph event.</param>
    private void CountUnreadable(in PdfGlyphEvent e)
    {
        if (e.Unicode is null)
        {
            CountUnmapped(e.Font, e.State.FontResourceName, e.Location);
        }
        else if (PdfTextNormalizer.ContainsPrivateUse(e.Unicode))
        {
            CountPrivateUse(e.Font, e.State.FontResourceName, e.Location);
        }
    }

    /// <summary>
    ///     Adds a glyph to the tally of its font, creating the tally when the font shows its first.
    /// </summary>
    /// <param name="byFont">The tally of each font.</param>
    /// <param name="tallies">The tallies in the order the fonts first showed a glyph.</param>
    /// <param name="font">The font.</param>
    /// <param name="resourceName">The font's resource name, or null.</param>
    /// <param name="location">Where the glyph was shown.</param>
    private static void AddToTally(
        Dictionary<PdfDocumentFont, UnmappedTally> byFont,
        List<UnmappedTally> tallies,
        PdfDocumentFont font,
        PdfName? resourceName,
        PdfContentLocation location)
    {
        if (byFont.TryGetValue(font, out var tally))
        {
            tally.Count++;
            return;
        }

        tally = new UnmappedTally(font, resourceName, location);
        byFont[font] = tally;
        tallies.Add(tally);
    }

    /// <summary>
    ///     Opens a replacement-text span when an outermost sequence with <c>/ActualText</c> begins.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void BeginMarkedContent(in PdfMarkedContentEvent e)
    {
        // Remember the outermost sequence with replacement text and the content kind of the open sequence, so that
        // neither this event nor the glyphs inside walk the whole stack of open sequences
        if (e.MarkedContent is not { } node)
        {
            return;
        }

        var kind = node.Tag == ExtractionContentKind.ArtifactTag
            ? ExtractionContentKind.ClassifyArtifact(node, _page.Resolver)
            : FindContentKind(node.Parent);
        _kinds[node] = kind;
        var enclosing = FindOutermost(node.Parent);
        var outermost = enclosing ?? (HasActualText(node) ? node : null);
        _outermost[node] = outermost;

        // Marked content inside a Type 3 glyph procedure belongs to the glyph's drawing, whose glyphs are not
        // extracted; only the outermost sequence with replacement text opens a span: nested ones are covered by it
        // Once the text limit is reached nothing more is read; optional content that is off is not read when hidden
        // text is excluded, so its replacement text does not appear. The replacement is read here but counted against
        // the limit only when a kept letter of the span or the end of the span uses it. Likewise for a sequence whose
        // content kind is not selected: its letters are not extracted, so its replacement text is not read
        var excludedHidden = _options.HiddenText == PdfHiddenTextHandling.Exclude && node.IsOptionalContentHidden;
        var excludedKind = (_options.ContentKinds & kind) == 0;
        if (_truncated || _span is not null || excludedHidden || excludedKind || !ReferenceEquals(outermost, node) || IsInsideType3Glyph(e.Location.Scope))
        {
            return;
        }

        _span = OpenSpan(node);
    }

    /// <summary>
    ///     Closes the open replacement-text span when its sequence ends, writing the replacement when no letter of the
    ///     span wrote it.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void EndMarkedContent(in PdfMarkedContentEvent e)
    {
        if (e.MarkedContent is { } node)
        {
            _outermost.Remove(node);
            _kinds.Remove(node);
        }

        if (_span is null || !ReferenceEquals(e.MarkedContent, _span.Node))
        {
            return;
        }

        // The replacement is counted when the first kept letter or this end writes it; after a limit nothing more is
        // written, and a span whose letters were excluded as hidden does not bring its replacement text back
        if (_options.ApplyActualText && !_span.Written && !_span.LetterExcluded && !_truncated && ChargeSpan(_span, e.Location))
        {
            AppendText(_span.Text, -1, -1);
        }

        _span = null;
    }

    /// <summary>
    ///     Records a glyph as a letter and appends its text.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void ShowGlyph(in PdfGlyphEvent e)
    {
        // A Type 3 glyph procedure follows the glyph that selects it at once, so one not run leaves nothing pending
        _pendingType3 = null;

        // Glyphs drawn by Type 3 glyph procedures belong to the Type 3 glyph; invisible text is optional; after the
        // text limit no more letters are recorded
        if (IsSkippedGlyph(e))
        {
            NotePaintedGlyph(e);
            return;
        }

        // A glyph of a content kind that is not selected leaves no trace: it is not classified as hidden or counted, and
        // the replacement text of its span must not bring it back (its paint still counts for Type 3 glyph procedures)
        var contentKind = FindContentKind(e.MarkedContent);
        if ((_options.ContentKinds & contentKind) == 0)
        {
            NotePaintedGlyph(e);
            _span?.ExcludeLetter();
            return;
        }

        // Find out whether the glyph is hidden from a reader and tally it; hidden glyphs are counted whether or not
        // they are kept
        var matrix = e.TextRenderingMatrix;
        var pointSize = double.Hypot(matrix.C, matrix.D);
        var hidden = ExtractionVisibility.Classify(e.State, e.Bounds, e.IsOptionalContentHidden, _page.CropBox, e.RenderingMode, pointSize <= double.Epsilon);
        hidden |= ClassifyGlyphContent(e);
        hidden |= ExtractionVisibility.ClassifyHeuristic(e, hidden, _options, _paint);
        _glyphsSeen++;
        if (IsExcludedAsHidden(hidden))
        {
            return;
        }

        // A font is reported with its warnings the first time the page shows one of its glyphs, also when the shared
        // interpreter loaded it on an earlier page
        ReportFontWarnings(e.Font, e.State.FontResourceName, e.Location);

        // Find the glyph's replacement-text span and count its replacement text (once, now that a letter of the span is
        // kept), then count the letter's text against the limit
        var span = FindSpan(e.MarkedContent);
        if (span is not null && !ChargeSpan(span, e.Location))
        {
            return;
        }

        if (!TryCountText((e.Unicode ?? _options.UnmappedCharacter).Length, e.Location))
        {
            return;
        }

        if (_truncated)
        {
            return;
        }

        // Build the letter with its page-space and display-space geometry and its replacement-text span
        var letter = new PdfLetter
        {
            Text = e.Unicode,
            CharacterCode = e.CharacterCode,
            Cid = e.Cid,
            GlyphId = e.GlyphId,
            GlyphName = e.GlyphName,
            Font = e.Font,
            FontSize = e.FontSize,
            PointSize = pointSize,
            Origin = e.Origin,
            EndPoint = (e.Origin.X + e.Advance.X, e.Origin.Y + e.Advance.Y),
            Quad = e.Quad,
            Bounds = e.Bounds,
            DisplayBounds = PdfDisplayRectangle.TryCreate(_display, e.Quad, out var displayBounds) ? displayBounds : default,
            Rotation = GetDisplayAngle(matrix),
            RenderingMode = e.RenderingMode,
            IsVertical = e.IsVertical,
            HiddenReasons = hidden,
            VisibleFraction = ExtractionVisibility.ComputeVisibleFraction(e.State, e.Bounds, _page.CropBox),
            FillColor = e.State.FillColor,
            StrokeColor = e.State.StrokeColor,
            MarkedContent = e.MarkedContent,
            ContentKind = contentKind,
            ActualText = span?.Text,
            ActualTextSpan = span?.Index,
            Location = e.Location,
            IndexInOperation = e.IndexInOperation,
            SourceAnnotation = _currentAnnotation,
            SourceAnnotationIndex = _currentAnnotation?.Index,
            SourceFieldName = _currentFieldName,
        };
        _letters.Add(letter);
        _letterPaintCount.Add(_currentAnnotation is null ? _paint.Count : -1);
        NoteType3Letter(e, _letters.Count - 1);

        // Count a glyph whose text is unknown, or private use text that gives no meaning, unless an applied replacement
        // text stands for it in the plain text
        if (!(span is not null && _options.ApplyActualText))
        {
            CountUnreadable(e);
        }

        // Append the letter's text, or the span's replacement once for the whole span
        AppendLetterText(letter, span);
    }

    /// <summary>
    ///     Gets a value indicating whether a glyph is left out before it is classified.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <returns>
    ///     <see langword="true"/> after the text limit, inside a Type 3 glyph procedure, and for invisible text that is
    ///     not included.
    /// </returns>
    private bool IsSkippedGlyph(in PdfGlyphEvent e) =>
        _truncated || IsInsideType3Glyph(e.Location.Scope) || (e.IsInvisible && !_options.IncludeInvisibleText);

    /// <summary>
    ///     Tallies a glyph that is hidden (it has a definite reason) and decides whether hidden text is excluded;
    ///     tallies a glyph whose visibility is only undetermined, which is never excluded.
    /// </summary>
    /// <param name="hidden">The reasons found for the glyph; <see cref="PdfHiddenReasons.None"/> when there are none.</param>
    /// <returns><see langword="true"/> when the glyph is hidden and hidden text is excluded.</returns>
    private bool IsExcludedAsHidden(PdfHiddenReasons hidden)
    {
        // A glyph with only undetermined reasons is kept and flagged: it is tallied apart from the hidden ones
        if ((hidden & PdfHiddenReasons.Definite) == 0)
        {
            if (hidden != PdfHiddenReasons.None)
            {
                TallyUndetermined(hidden);
            }

            return false;
        }

        TallyHidden(hidden);
        if (_options.HiddenText != PdfHiddenTextHandling.Exclude)
        {
            return false;
        }

        // Replacement text of the span must not bring the excluded text back at the span's end
        _span?.ExcludeLetter();
        return true;
    }

    /// <summary>
    ///     Appends the text of a letter, or the replacement of its span once for the whole span.
    /// </summary>
    /// <param name="letter">The letter.</param>
    /// <param name="span">The replacement-text span of the letter, or null.</param>
    private void AppendLetterText(PdfLetter letter, ActualTextSpan? span)
    {
        if (span is null || !_options.ApplyActualText)
        {
            AppendText(letter.Text ?? _options.UnmappedCharacter, _letters.Count - 1, -1);
        }
        else if (!span.Written)
        {
            AppendText(span.Text, -1, span.Index);
            span.Written = true;
        }
    }

    /// <summary>
    ///     Counts a hidden glyph, in total and once for each reason that applies.
    /// </summary>
    /// <param name="reasons">The reasons the glyph is hidden; includes a definite reason.</param>
    private void TallyHidden(PdfHiddenReasons reasons)
    {
        _hiddenCount++;
        foreach (var reason in SingleReasons.Where(reason => (reasons & reason) != 0))
        {
            _hiddenReasonCounts[reason] = _hiddenReasonCounts.GetValueOrDefault(reason) + 1;
        }
    }

    /// <summary>
    ///     Counts a glyph whose visibility is undetermined, in total and once for each reason that applies.
    /// </summary>
    /// <param name="reasons">The reasons of the glyph; only undetermined reasons.</param>
    private void TallyUndetermined(PdfHiddenReasons reasons)
    {
        _undeterminedCount++;
        foreach (var reason in SingleReasons.Where(reason => (reasons & reason) != 0))
        {
            _undeterminedReasonCounts[reason] = _undeterminedReasonCounts.GetValueOrDefault(reason) + 1;
        }
    }

    /// <summary>
    ///     Gets a value indicating whether content runs inside a Type 3 glyph procedure.
    /// </summary>
    /// <param name="scope">The scope of the event, or null.</param>
    /// <returns><see langword="true"/> when the scope or one of its ancestors is a Type 3 glyph.</returns>
    private static bool IsInsideType3Glyph(PdfContentScope? scope) =>
        scope is not null && scope.Count(PdfContentScopeKind.Type3Glyph) > 0;

    /// <summary>
    ///     Computes the direction of a glyph's baseline in display space.
    /// </summary>
    /// <param name="textRenderingMatrix">The glyph's text rendering matrix, whose x axis is the baseline.</param>
    /// <returns>The angle in degrees clockwise from the display x axis, from 0 to below 360; 0 for a degenerate matrix.</returns>
    private double GetDisplayAngle(PdfMatrix textRenderingMatrix)
    {
        // Map the baseline direction with the linear part of the display transformation (y grows downward there, so
        // the counterclockwise angle of atan2 is clockwise on the display)
        var dx = (_display.A * textRenderingMatrix.A) + (_display.C * textRenderingMatrix.B);
        var dy = (_display.B * textRenderingMatrix.A) + (_display.D * textRenderingMatrix.B);
        if (!double.IsFinite(dx) || !double.IsFinite(dy))
        {
            return 0;
        }

        // Atan2 gives 0 for a degenerate (zero) direction
        var degrees = Math.Atan2(dy, dx) * 180 / Math.PI;
        return degrees < 0 ? Math.Min(degrees + 360, Math.BitDecrement(360.0)) : degrees;
    }

    /// <summary>
    ///     Finds the replacement-text span a glyph belongs to.
    /// </summary>
    /// <remarks>
    ///     Normally the open span, when the glyph's marked content lies inside it. A glyph inside a sequence with
    ///     <c>/ActualText</c> that began without a begin event (which the interpreter does not produce) opens a span of
    ///     its own, so its replacement still applies.
    /// </remarks>
    /// <param name="markedContent">The glyph's innermost marked-content sequence, or null.</param>
    /// <returns>The span, or null when the glyph lies in no sequence with replacement text.</returns>
    private ActualTextSpan? FindSpan(PdfMarkedContent? markedContent)
    {
        if (markedContent is null)
        {
            return null;
        }

        // The open span applies when its sequence is the outermost one with replacement text enclosing the glyph
        if (FindOutermost(markedContent) is not { } outermost)
        {
            return null;
        }

        if (_span is not null && ReferenceEquals(outermost, _span.Node))
        {
            return _span;
        }

        _span = OpenSpan(outermost);
        return _span;
    }

    /// <summary>
    ///     Opens a replacement-text span, reading its replacement text; the text is counted against the text limit when
    ///     the span first contributes (see <see cref="ChargeSpan"/>), not here.
    /// </summary>
    /// <param name="node">The sequence with the <c>/ActualText</c> entry.</param>
    /// <returns>The span, or null when the replacement cannot be read.</returns>
    private ActualTextSpan? OpenSpan(PdfMarkedContent node) =>
        ReadActualText(node) is { } text ? new ActualTextSpan(node, text, _spanCount++) : null;

    /// <summary>
    ///     Counts the replacement text of a span against the text limit, once, when the span first contributes a kept
    ///     letter or writes its replacement.
    /// </summary>
    /// <param name="span">The span.</param>
    /// <param name="location">Where the text is shown, for the issue of the limit, or null when unknown.</param>
    /// <returns><see langword="true"/> when the replacement is counted; <see langword="false"/> after the limit.</returns>
    private bool ChargeSpan(ActualTextSpan span, PdfContentLocation? location = null)
    {
        if (span.Counted)
        {
            return true;
        }

        if (!TryCountText(span.Text.Length, location))
        {
            return false;
        }

        span.Counted = true;
        return true;
    }

    /// <summary>
    ///     Counts text about to be kept against the text limit, marking the result truncated when it would exceed it.
    /// </summary>
    /// <param name="length">The number of UTF-16 code units.</param>
    /// <param name="location">Where the text is shown, for the issue of the limit, or null when unknown.</param>
    /// <returns><see langword="true"/> when the text may be kept; <see langword="false"/> after the limit.</returns>
    private bool TryCountText(int length, PdfContentLocation? location = null)
    {
        if (!_truncated)
        {
            if (_textLength + length <= _options.MaxTextLength)
            {
                _textLength += length;
                return true;
            }

            // The first time the text limit cuts the page short, say which limit it was (always kept: it explains
            // the truncation)
            AddIssue(
                IssueFactory.CreateLimitReached(
                    $"The text of the page exceeds the limit of {_options.MaxTextLength} UTF-16 code units (MaxTextLength); the rest of the page is not extracted.",
                    nameof(PdfTextExtractionOptions.MaxTextLength),
                    _options.MaxTextLength,
                    _page.Index,
                    location),
                always: true);
        }

        // Nothing more will be recorded, so the run need not go on
        _truncated = true;
        RequestStop();
        return false;
    }

    /// <summary>
    ///     Finds the outermost sequence with replacement text from a sequence up to the outermost open one.
    /// </summary>
    /// <remarks>
    ///     An open sequence whose begin event the extractor received is answered from what it remembered then; any
    ///     other sequence is walked.
    /// </remarks>
    /// <param name="markedContent">The innermost sequence to consider, or null.</param>
    /// <returns>The outermost sequence whose <c>/ActualText</c> is a string, or null when there is none.</returns>
    private PdfMarkedContent? FindOutermost(PdfMarkedContent? markedContent)
    {
        if (markedContent is null)
        {
            return null;
        }

        if (_outermost.TryGetValue(markedContent, out var known))
        {
            return known;
        }

        PdfMarkedContent? outermost = null;
        for (var node = markedContent; node is not null; node = node.Parent)
        {
            if (HasActualText(node))
            {
                outermost = node;
            }
        }

        return outermost;
    }

    /// <summary>
    ///     Finds the content kind of the content inside a marked-content sequence.
    /// </summary>
    /// <remarks>
    ///     An open sequence whose begin event the extractor received is answered from what it remembered then; any
    ///     other sequence is walked.
    /// </remarks>
    /// <param name="markedContent">The innermost sequence, or null.</param>
    /// <returns>A single kind; <see cref="PdfContentKinds.Body"/> when the content is in no artifact.</returns>
    private PdfContentKinds FindContentKind(PdfMarkedContent? markedContent)
    {
        if (markedContent is null)
        {
            return PdfContentKinds.Body;
        }

        return _kinds.TryGetValue(markedContent, out var known)
            ? known
            : ExtractionContentKind.Classify(markedContent, _page.Resolver);
    }

    /// <summary>
    ///     Tells whether a marked-content sequence has replacement text, without decoding it.
    /// </summary>
    /// <param name="markedContent">The sequence.</param>
    /// <returns><see langword="true"/> when its <c>/ActualText</c> entry is a string.</returns>
    private bool HasActualText(PdfMarkedContent markedContent)
    {
        if (markedContent.Properties?.Get("ActualText") is not { } value)
        {
            return false;
        }

        try
        {
            return _page.Resolver.Resolve(value) is PdfString;
        }
        catch (PdfException)
        {
            // A reference that cannot be resolved gives no replacement text
            return false;
        }
    }

    /// <summary>
    ///     Reads the replacement text of a marked-content sequence.
    /// </summary>
    /// <param name="markedContent">The sequence.</param>
    /// <returns>The decoded <c>/ActualText</c> string, or null when the entry is absent, not a string, or unreadable.</returns>
    private string? ReadActualText(PdfMarkedContent markedContent)
    {
        if (markedContent.Properties?.Get("ActualText") is not { } value)
        {
            return null;
        }

        try
        {
            return _page.Resolver.Resolve(value) is PdfString text ? text.ToText() : null;
        }
        catch (PdfException)
        {
            // A reference that cannot be resolved gives no replacement text
            return null;
        }
    }

    /// <summary>
    ///     The glyphs of one font on the page that a count reports: those without Unicode text, or those with private
    ///     use text.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="resourceName">The font's resource name when its first unmapped glyph was shown, or null.</param>
    /// <param name="location">Where the font's first unmapped glyph was shown.</param>
    private sealed class UnmappedTally(PdfDocumentFont font, PdfName? resourceName, PdfContentLocation location)
    {
        /// <summary>
        ///     Gets the font.
        /// </summary>
        public PdfDocumentFont Font { get; } = font;

        /// <summary>
        ///     Gets the font's resource name, or null.
        /// </summary>
        public PdfName? ResourceName { get; } = resourceName;

        /// <summary>
        ///     Gets the location of the first unmapped glyph.
        /// </summary>
        public PdfContentLocation Location { get; } = location;

        /// <summary>
        ///     Gets or sets the number of unmapped glyphs; the first one is counted when the tally is created.
        /// </summary>
        public int Count { get; set; } = 1;
    }

    /// <summary>
    ///     One open replacement-text span.
    /// </summary>
    /// <param name="node">The marked-content sequence with the <c>/ActualText</c> entry.</param>
    /// <param name="text">The replacement text.</param>
    /// <param name="index">The span's number in the extraction.</param>
    private sealed class ActualTextSpan(PdfMarkedContent node, string text, int index)
    {
        /// <summary>
        ///     Gets the marked-content sequence.
        /// </summary>
        public PdfMarkedContent Node { get; } = node;

        /// <summary>
        ///     Gets the replacement text.
        /// </summary>
        public string Text { get; } = text;

        /// <summary>
        ///     Gets the span's number.
        /// </summary>
        public int Index { get; } = index;

        /// <summary>
        ///     Gets or sets a value indicating whether the replacement has been written to the plain text.
        /// </summary>
        public bool Written { get; set; }

        /// <summary>
        ///     Gets or sets a value indicating whether the replacement text has been counted against the text limit,
        ///     which happens when the span first contributes a kept letter or its replacement is written, not when it
        ///     opens (a span whose letters are all hidden and excluded costs nothing).
        /// </summary>
        public bool Counted { get; set; }

        /// <summary>
        ///     Gets a value indicating whether a letter of the span was excluded (as hidden text, or because of its
        ///     content kind), so that the replacement text is not written when the span ends.
        /// </summary>
        public bool LetterExcluded { get; private set; }

        /// <summary>
        ///     Notes that a letter of the span was excluded.
        /// </summary>
        public void ExcludeLetter() => LetterExcluded = true;
    }
}
