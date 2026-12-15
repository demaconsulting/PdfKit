using System.Text;

namespace DemaConsulting.PdfKit;

/// <content>
///     The paint-dependent hidden-text detection of the text extractor: the paint tracker the content events feed, and
///     the post-pass that decides <see cref="PdfHiddenReasons.Occluded"/> once the later content has run.
/// </content>
public sealed partial class PdfTextExtractor
{
    /// <summary>
    ///     The paint of the page's own content recorded so far, which tells what lies behind a glyph and what covers
    ///     it later.
    /// </summary>
    private readonly PaintTracker _paint;

    /// <summary>
    ///     For each letter, the number of paints recorded when it was shown (the paints with a higher index are later),
    ///     or -1 for the letter of an annotation appearance, which is never occluded.
    /// </summary>
    private readonly List<int> _letterPaintCount = [];

    /// <summary>
    ///     The pieces of the page's plain text, in order, when hidden text is excluded; late exclusion rebuilds the
    ///     text from them.
    /// </summary>
    private readonly List<TextSegment> _segments = [];

    /// <summary>
    ///     Gets the number of paint records the paint tracker examined (a work counter of the heuristics).
    /// </summary>
    internal long PaintProbes => _paint.Probes;

    /// <summary>
    ///     Records the transparency and Type 3 context of a form that begins running.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void BeginContent(in PdfContentScopeEvent e) => _paint.BeginContent(e);

    /// <summary>
    ///     Restores the context of the content that ends.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void EndContent(in PdfContentScopeEvent e) => _paint.EndContent(e);

    /// <summary>
    ///     Mirrors the graphics state stack for the exactness of the clip.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void SaveState(in PdfStateEvent e) => _paint.SaveState(e);

    /// <summary>
    ///     Mirrors the graphics state stack for the exactness of the clip.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void RestoreState(in PdfStateEvent e) => _paint.RestoreState(e);

    /// <summary>
    ///     Notes whether a clip is an axis-aligned rectangle.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void Clip(in PdfClipEvent e) => _paint.Clip(e);

    /// <summary>
    ///     Records a painted path of the page's content (annotation appearances are not recorded).
    /// </summary>
    /// <param name="e">The event.</param>
    public override void PaintPath(in PdfPathEvent e)
    {
        if (_currentAnnotation is null)
        {
            _paint.PaintPath(e);
        }
    }

    /// <summary>
    ///     Records a painted image of the page's content (annotation appearances are not recorded).
    /// </summary>
    /// <param name="e">The event.</param>
    public override void PaintImage(in PdfImageEvent e)
    {
        if (_currentAnnotation is null)
        {
            _paint.PaintImage(e);
        }
    }

    /// <summary>
    ///     Records a painted shading of the page's content (annotation appearances are not recorded).
    /// </summary>
    /// <param name="e">The event.</param>
    public override void PaintShading(in PdfShadingEvent e)
    {
        if (_currentAnnotation is null)
        {
            _paint.PaintShading(e);
        }
    }

    /// <summary>
    ///     Appends text to the plain text, remembering its piece when hidden text is excluded so that letters found
    ///     occluded later can take their text out again.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="letter">The index of the letter that owns the text, or -1 for the replacement text of a span.</param>
    /// <param name="span">The number of the span whose replacement the text is, or -1.</param>
    private void AppendText(string text, int letter, int span)
    {
        if (_options.HiddenText == PdfHiddenTextHandling.Exclude && _currentAnnotation is null)
        {
            _segments.Add(new TextSegment(_text.Length, text.Length, letter, span));
        }

        _text.Append(text);
    }

    /// <summary>
    ///     Finds the letters a later opaque paint covers, on a snapshot of what was recorded.
    /// </summary>
    /// <remarks>
    ///     Each letter is looked up once against the paint recorded after it (a bounded number of probes, see
    ///     <see cref="PaintTracker"/>), so the cost is linear in the letters. The letters found get
    ///     <see cref="PdfHiddenReasons.Occluded"/>; when hidden text is excluded they are also taken out of the letters
    ///     and the plain text, and a replacement text whose letters are all taken out goes with them.
    /// </remarks>
    /// <returns>The letters, text, and tallies after the late reason; null when no letter is occluded.</returns>
    private LateResult? FindOccluded()
    {
        if (_paint.Count == 0)
        {
            return null;
        }

        var occluded = new List<int>();
        for (var index = 0; index < _letters.Count; index++)
        {
            var count = _letterPaintCount[index];
            if (count >= 0 && count < _paint.Count && _paint.IsCoveredAfter(PaintBox.From(_letters[index].Bounds), count))
            {
                occluded.Add(index);
            }
        }

        if (occluded.Count == 0)
        {
            return null;
        }

        // Tally the late reason like ShowGlyph tallies the others: a letter once in total, once per reason
        var letters = _letters.ToArray();
        var counts = new Dictionary<PdfHiddenReasons, int>(_hiddenReasonCounts);
        var hidden = _hiddenCount;
        foreach (var index in occluded)
        {
            var letter = letters[index];
            hidden += letter.HiddenReasons == PdfHiddenReasons.None ? 1 : 0;
            letters[index] = letter with { HiddenReasons = letter.HiddenReasons | PdfHiddenReasons.Occluded };
        }

        counts[PdfHiddenReasons.Occluded] = occluded.Count;
        if (_options.HiddenText != PdfHiddenTextHandling.Exclude)
        {
            return new LateResult(letters, _text.ToString(), hidden, counts);
        }

        var drop = new bool[letters.Length];
        foreach (var index in occluded)
        {
            drop[index] = true;
        }

        return new LateResult([.. letters.Where((_, index) => !drop[index])], RebuildText(drop), hidden, counts);
    }

    /// <summary>
    ///     Rebuilds the plain text without the pieces of the letters taken out; text of annotations is kept as it is.
    /// </summary>
    /// <param name="drop">For each letter, whether it is taken out.</param>
    /// <returns>The plain text.</returns>
    private string RebuildText(bool[] drop)
    {
        // A replacement text stays while a letter of its span stays
        var alive = new HashSet<int>();
        for (var index = 0; index < _letters.Count; index++)
        {
            if (!drop[index] && _letters[index].ActualTextSpan is { } span)
            {
                alive.Add(span);
            }
        }

        var builder = new StringBuilder(_text.Length);
        var end = 0;
        foreach (var segment in _segments)
        {
            end = segment.Start + segment.Length;
            var keep = segment.Letter >= 0 ? !drop[segment.Letter] : segment.Span < 0 || alive.Contains(segment.Span);
            if (keep)
            {
                builder.Append(_text, segment.Start, segment.Length);
            }
        }

        // What follows the page's own text is the text of the annotations, with the line break that separated it
        var tail = _text.ToString(end, _text.Length - end);
        if (builder.Length == 0 && tail.StartsWith('\n'))
        {
            tail = tail[1..];
        }

        return builder.Append(tail).ToString();
    }

    /// <summary>
    ///     One piece of the page's plain text.
    /// </summary>
    /// <param name="Start">The offset in the text builder.</param>
    /// <param name="Length">The length.</param>
    /// <param name="Letter">The index of the letter that owns the piece, or -1.</param>
    /// <param name="Span">The number of the span whose replacement the piece is, or -1.</param>
    private readonly record struct TextSegment(int Start, int Length, int Letter, int Span);

    /// <summary>
    ///     The result of the late decision of the occluded letters.
    /// </summary>
    /// <param name="Letters">The letters.</param>
    /// <param name="Text">The plain text, before normalization.</param>
    /// <param name="HiddenCount">The number of hidden glyphs.</param>
    /// <param name="ReasonCounts">The number of hidden glyphs per single reason.</param>
    private sealed record LateResult(PdfLetter[] Letters, string Text, int HiddenCount, Dictionary<PdfHiddenReasons, int> ReasonCounts);
}
