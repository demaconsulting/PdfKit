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
///         An extractor belongs to one page and one run; it is not thread-safe.
///     </para>
/// </remarks>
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
    ///     The open outermost replacement-text span, or null.
    /// </summary>
    private ActualTextSpan? _span;

    /// <summary>
    ///     The number of replacement-text spans opened so far, which numbers the next one.
    /// </summary>
    private int _spanCount;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfTextExtractor"/> class for a page.
    /// </summary>
    /// <param name="page">The page whose content will be run into the extractor; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfTextExtractionOptions.Default"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> of <paramref name="options"/> is null.
    /// </exception>
    public PdfTextExtractor(PdfPage page, PdfTextExtractionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        options ??= PdfTextExtractionOptions.Default;
        if (options.UnmappedCharacter is null)
        {
            throw new ArgumentException("The unmapped character text must not be null.", nameof(options));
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
    public PdfPageText GetResult() => new([.. _letters], _text.ToString());

    /// <summary>
    ///     Opens a replacement-text span when an outermost sequence with <c>/ActualText</c> begins.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void BeginMarkedContent(in PdfMarkedContentEvent e)
    {
        // Marked content inside a Type 3 glyph procedure belongs to the glyph's drawing, whose glyphs are not
        // extracted; only the outermost sequence with replacement text opens a span: nested ones are covered by it
        if (IsInsideType3Glyph(e.Location.Scope) || _span is not null || e.MarkedContent is not { } node ||
            ReadActualText(node) is not { } text || FindOutermost(node.Parent) is not null)
        {
            return;
        }

        _span = new ActualTextSpan(node, text, _spanCount++);
    }

    /// <summary>
    ///     Closes the open replacement-text span when its sequence ends, writing the replacement when no letter of the
    ///     span wrote it.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void EndMarkedContent(in PdfMarkedContentEvent e)
    {
        if (_span is null || !ReferenceEquals(e.MarkedContent, _span.Node))
        {
            return;
        }

        if (_options.ApplyActualText && !_span.Written)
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
        // Glyphs drawn by Type 3 glyph procedures belong to the Type 3 glyph; invisible text is optional
        if (IsInsideType3Glyph(e.Location.Scope) || (e.IsInvisible && !_options.IncludeInvisibleText))
        {
            return;
        }

        // Build the letter with its page-space and display-space geometry and its replacement-text span
        var span = FindSpan(e.MarkedContent);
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

        // The open span applies when its sequence encloses the glyph
        if (_span is not null)
        {
            for (var node = markedContent; node is not null; node = node.Parent)
            {
                if (ReferenceEquals(node, _span.Node))
                {
                    return _span;
                }
            }
        }

        // Otherwise look for an enclosing sequence with replacement text
        if (FindOutermost(markedContent) is not { } outermost)
        {
            return null;
        }

        _span = new ActualTextSpan(outermost, ReadActualText(outermost)!, _spanCount++);
        return _span;
    }

    /// <summary>
    ///     Finds the outermost sequence with replacement text from a sequence up to the outermost open one.
    /// </summary>
    /// <param name="markedContent">The innermost sequence to consider, or null.</param>
    /// <returns>The outermost sequence whose <c>/ActualText</c> is a string, or null when there is none.</returns>
    private PdfMarkedContent? FindOutermost(PdfMarkedContent? markedContent)
    {
        PdfMarkedContent? outermost = null;
        for (var node = markedContent; node is not null; node = node.Parent)
        {
            if (ReadActualText(node) is not null)
            {
                outermost = node;
            }
        }

        return outermost;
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
