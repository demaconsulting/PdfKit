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
///         <see cref="Extract"/> runs a page through a <see cref="PdfContentInterpreter"/> and returns the result. A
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
///         more would be recorded. The number of
///         letters is bounded by the interpreter's <see cref="PdfInterpreterOptions.MaxGlyphs"/>; a run stopped by an
///         interpreter limit also sets <see cref="PdfPageText.IsTruncated"/>.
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
public sealed class PdfTextExtractor : PdfContentDevice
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
    ///     Initializes a new instance of the <see cref="PdfTextExtractor"/> class for a page.
    /// </summary>
    /// <param name="page">The page whose content will be run into the extractor; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfTextExtractionOptions.Default"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> of <paramref name="options"/> is null.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <see cref="PdfTextExtractionOptions.MaxTextLength"/> of <paramref name="options"/> is negative.
    /// </exception>
    public PdfTextExtractor(PdfPage page, PdfTextExtractionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        options ??= PdfTextExtractionOptions.Default;
        if (options.UnmappedCharacter is null)
        {
            throw new ArgumentException("The unmapped character text must not be null.", nameof(options));
        }

        if (options.MaxTextLength < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "The text length limit must not be negative.");
        }

        _page = page;
        _options = options;
        _display = page.DisplayTransform;
    }

    /// <summary>
    ///     Extracts the text of a page.
    /// </summary>
    /// <remarks>
    ///     Runs the page's content with a new <see cref="PdfContentInterpreter"/> (default interpreter options) into a
    ///     new extractor. Malformed content never makes extraction fail; what can be read is extracted. Reads the
    ///     page's content and resources from its document.
    /// </remarks>
    /// <param name="page">The page; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfTextExtractionOptions.Default"/>.</param>
    /// <returns>The letters and the plain text of the page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> of <paramref name="options"/> is null.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <see cref="PdfTextExtractionOptions.MaxTextLength"/> of <paramref name="options"/> is negative.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the page's document has been disposed.</exception>
    public static PdfPageText Extract(PdfPage page, PdfTextExtractionOptions? options = null)
    {
        var extractor = new PdfTextExtractor(page, options);
        new PdfContentInterpreter(extractor).Run(page);
        return extractor.GetResult();
    }

    /// <summary>
    ///     Gets the text found so far: after a run, the text of the page.
    /// </summary>
    /// <returns>A snapshot of the letters and the plain text; later events do not change it.</returns>
    public PdfPageText GetResult() => new([.. _letters], _text.ToString(), _truncated);

    /// <summary>
    ///     Notes a run stopped by an interpreter limit, which leaves the text incomplete.
    /// </summary>
    /// <param name="issue">The issue.</param>
    public override void ReportIssue(PdfContentIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (issue.Kind == PdfContentIssueKind.OperationLimitReached)
        {
            _truncated = true;
        }
    }

    /// <summary>
    ///     Opens a replacement-text span when an outermost sequence with <c>/ActualText</c> begins.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void BeginMarkedContent(in PdfMarkedContentEvent e)
    {
        // Remember the outermost sequence with replacement text of the open sequence, so that neither this event nor
        // the glyphs inside walk the whole stack of open sequences
        if (e.MarkedContent is not { } node)
        {
            return;
        }

        var enclosing = FindOutermost(node.Parent);
        var outermost = enclosing ?? (HasActualText(node) ? node : null);
        _outermost[node] = outermost;

        // Marked content inside a Type 3 glyph procedure belongs to the glyph's drawing, whose glyphs are not
        // extracted; only the outermost sequence with replacement text opens a span: nested ones are covered by it
        // Once the text limit is reached nothing more is read
        if (_truncated || _span is not null || !ReferenceEquals(outermost, node) || IsInsideType3Glyph(e.Location.Scope))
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
        }

        if (_span is null || !ReferenceEquals(e.MarkedContent, _span.Node))
        {
            return;
        }

        // The replacement was counted when the span opened; after a limit nothing more is written
        if (_options.ApplyActualText && !_span.Written && !_truncated)
        {
            _text.Append(_span.Text);
        }

        _span = null;
    }

    /// <summary>
    ///     Records a glyph as a letter and appends its text.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void ShowGlyph(in PdfGlyphEvent e)
    {
        // Glyphs drawn by Type 3 glyph procedures belong to the Type 3 glyph; invisible text is optional; after the
        // text limit no more letters are recorded
        if (_truncated || IsInsideType3Glyph(e.Location.Scope) || (e.IsInvisible && !_options.IncludeInvisibleText))
        {
            return;
        }

        // Count the letter's text against the limit, then find its replacement-text span (which counts its own)
        if (!TryCountText((e.Unicode ?? _options.UnmappedCharacter).Length))
        {
            return;
        }

        var span = FindSpan(e.MarkedContent);
        if (_truncated)
        {
            return;
        }

        // Build the letter with its page-space and display-space geometry and its replacement-text span
        var matrix = e.TextRenderingMatrix;
        var letter = new PdfLetter
        {
            Text = e.Unicode,
            Code = e.Code,
            Cid = e.Cid,
            GlyphId = e.GlyphId,
            GlyphName = e.GlyphName,
            Font = e.Font,
            FontSize = e.FontSize,
            PointSize = double.Hypot(matrix.C, matrix.D),
            Origin = e.Origin,
            EndPoint = (e.Origin.X + e.Advance.X, e.Origin.Y + e.Advance.Y),
            Quad = e.Quad,
            Bounds = e.Bounds,
            DisplayBounds = PdfDisplayRectangle.TryCreate(_display, e.Quad, out var displayBounds) ? displayBounds : default,
            Rotation = GetDisplayAngle(matrix),
            RenderingMode = e.RenderingMode,
            IsVertical = e.IsVertical,
            FillColor = e.State.FillColor,
            StrokeColor = e.State.StrokeColor,
            MarkedContent = e.MarkedContent,
            ActualText = span?.Text,
            ActualTextSpan = span?.Index,
            Location = e.Location,
            IndexInOperation = e.IndexInOperation,
        };
        _letters.Add(letter);

        // Append the letter's text, or the span's replacement once for the whole span
        if (span is not null && _options.ApplyActualText)
        {
            if (!span.Written)
            {
                _text.Append(span.Text);
                span.Written = true;
            }
        }
        else
        {
            _text.Append(letter.Text ?? _options.UnmappedCharacter);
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
    ///     Opens a replacement-text span, reading its replacement text and counting it against the text limit.
    /// </summary>
    /// <param name="node">The sequence with the <c>/ActualText</c> entry.</param>
    /// <returns>The span, or null when the replacement cannot be read or exceeds the text limit.</returns>
    private ActualTextSpan? OpenSpan(PdfMarkedContent node) =>
        ReadActualText(node) is { } text && TryCountText(text.Length) ? new ActualTextSpan(node, text, _spanCount++) : null;

    /// <summary>
    ///     Counts text about to be kept against the text limit, marking the result truncated when it would exceed it.
    /// </summary>
    /// <param name="length">The number of UTF-16 code units.</param>
    /// <returns><see langword="true"/> when the text may be kept; <see langword="false"/> after the limit.</returns>
    private bool TryCountText(int length)
    {
        if (!_truncated && _textLength + length <= _options.MaxTextLength)
        {
            _textLength += length;
            return true;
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
    }
}
