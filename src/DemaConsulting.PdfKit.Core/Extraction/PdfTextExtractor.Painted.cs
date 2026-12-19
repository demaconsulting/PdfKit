using System.Globalization;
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
    ///     The largest number of verdicts kept for glyphs (Type 3 glyph procedures and font outlines); past it a
    ///     glyph is examined again each time it is shown.
    /// </summary>
    internal const int MaxGlyphVerdicts = 8192;

    /// <summary>
    ///     The reasons found after a glyph was shown, by the index of its letter (a Type 3 glyph procedure that
    ///     painted nothing), which the result adds to the letters.
    /// </summary>
    private readonly Dictionary<int, PdfHiddenReasons> _lateReasons = [];

    /// <summary>
    ///     Whether the glyph procedure of a Type 3 glyph draws nothing, per glyph of a font and per alpha context,
    ///     once the procedure ran: true when it painted nothing visible.
    /// </summary>
    private readonly Dictionary<Type3Key, bool> _type3DrawsNothing = [];

    /// <summary>
    ///     Whether the embedded program of a font gives a glyph no outline, per font and glyph.
    /// </summary>
    private readonly Dictionary<(PdfDocumentFont Font, int GlyphId), bool> _emptyOutlines = [];

    /// <summary>
    ///     The Type 3 letter whose glyph procedure runs next, or null.
    /// </summary>
    private PendingType3? _pendingType3;

    /// <summary>
    ///     The Type 3 glyph procedure that is running for a letter whose verdict is awaited, or null.
    /// </summary>
    private Type3Run? _type3Run;

    /// <summary>
    ///     Decides whether the structure of a glyph says it draws nothing, so that its letter is hidden as the glyph is
    ///     shown: an embedded font's glyph without an outline, or a Type 3 glyph that an earlier occurrence showed
    ///     paints nothing. White space and control characters are exempt.
    /// </summary>
    /// <param name="e">The glyph event.</param>
    /// <returns><see cref="PdfHiddenReasons.GlyphDrawsNothing"/>, or <see cref="PdfHiddenReasons.None"/>.</returns>
    private PdfHiddenReasons ClassifyGlyphContent(in PdfGlyphEvent e)
    {
        if (!HasVisibleText(e.Unicode))
        {
            return PdfHiddenReasons.None;
        }

        var nothing = e.IsType3
            ? _type3DrawsNothing.TryGetValue(Type3KeyOf(e), out var known) && known
            : e.GlyphId is { } glyph && HasEmptyOutline(e.Font, glyph);
        return nothing ? PdfHiddenReasons.GlyphDrawsNothing : PdfHiddenReasons.None;
    }

    /// <summary>
    ///     Determines whether the embedded program of a font gives a glyph no outline, remembering the answer.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="glyphId">The glyph ID.</param>
    /// <returns><see langword="true"/> when the glyph has no outline to draw.</returns>
    private bool HasEmptyOutline(PdfDocumentFont font, int glyphId)
    {
        if (_emptyOutlines.TryGetValue((font, glyphId), out var empty))
        {
            return empty;
        }

        empty = font.IsGlyphOutlineEmpty(glyphId);
        if (_emptyOutlines.Count < MaxGlyphVerdicts)
        {
            _emptyOutlines[(font, glyphId)] = empty;
        }

        return empty;
    }

    /// <summary>
    ///     Determines whether text has a character a reader would see: one that is not white space, a control
    ///     character, a format character, or a combining mark.
    /// </summary>
    /// <param name="text">The text, or null.</param>
    /// <returns><see langword="true"/> for text with a visible character.</returns>
    private static bool HasVisibleText(string? text) =>
        text is not null &&
        text.EnumerateRunes().Any(rune => !Rune.IsWhiteSpace(rune) && !Rune.IsControl(rune) && !IsInvisibleCategory(Rune.GetUnicodeCategory(rune)));

    /// <summary>
    ///     Determines whether a Unicode category is one whose characters may legitimately have an empty glyph: format
    ///     characters (such as zero-width joiners) and combining marks (non-spacing, spacing combining, and enclosing).
    /// </summary>
    /// <param name="category">The category.</param>
    /// <returns><see langword="true"/> for a format or mark category.</returns>
    private static bool IsInvisibleCategory(UnicodeCategory category) =>
        category is UnicodeCategory.Format or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;

    /// <summary>
    ///     Gets the key of a Type 3 glyph's verdict: the font, the code, and which of the fill and stroke alphas are
    ///     above zero (a procedure inherits them, so they change whether its paint can show).
    /// </summary>
    /// <param name="e">The glyph event.</param>
    /// <returns>The key.</returns>
    private static Type3Key Type3KeyOf(in PdfGlyphEvent e) =>
        new(e.Font, e.CharacterCode, (e.State.FillAlpha > 0 ? 1 : 0) | (e.State.StrokeAlpha > 0 ? 2 : 0));

    /// <summary>
    ///     Notes that a Type 3 glyph just shown has a procedure that runs next, when its verdict is not known yet and
    ///     its letter has text a reader would see. A glyph shown where nothing can show (hidden optional content, an
    ///     empty clip, outside the clip) is not watched: its procedure's paint is hidden by that context, which says
    ///     nothing about the glyph when it is shown elsewhere.
    /// </summary>
    /// <param name="e">The glyph event.</param>
    /// <param name="letter">The index of the glyph's letter.</param>
    private void NoteType3Letter(in PdfGlyphEvent e, int letter)
    {
        if (!e.IsType3 || !HasVisibleText(e.Unicode) || e.RenderingMode is PdfTextRenderingMode.Invisible or PdfTextRenderingMode.Clip ||
            e.IsOptionalContentHidden || e.State.IsClipEmpty || e.IsClippedOut)
        {
            return;
        }

        var key = Type3KeyOf(e);
        if (!_type3DrawsNothing.ContainsKey(key))
        {
            _pendingType3 = new PendingType3(letter, key);
        }
    }

    /// <summary>
    ///     Notes that text shown inside a Type 3 glyph procedure paints something, when it can show: it paints in a
    ///     visible mode, is not clipped out or transparent, and is not a glyph whose embedded program gives it no outline.
    ///     Its Unicode value does not matter, since a glyph mapped to white space may still be drawn.
    /// </summary>
    /// <param name="e">The glyph event.</param>
    private void NotePaintedGlyph(in PdfGlyphEvent e)
    {
        if (_type3Run is { Painted: false } run && Type3Paint.IsVisible(e) &&
            !(!e.IsType3 && e.GlyphId is { } glyph && HasEmptyOutline(e.Font, glyph)))
        {
            run.Painted = true;
        }
    }

    /// <summary>
    ///     Ends the watch of a Type 3 glyph procedure: remembers whether it painted anything and, when it did not,
    ///     adds <see cref="PdfHiddenReasons.GlyphDrawsNothing"/> to its letter at the result.
    /// </summary>
    /// <param name="run">The run.</param>
    private void FinishType3Run(Type3Run run)
    {
        _type3Run = null;

        // A run the interpreter or the text limit stopped is incomplete, so it proves nothing
        if (_truncated)
        {
            return;
        }

        var nothing = !run.Painted;
        if (_type3DrawsNothing.Count < MaxGlyphVerdicts)
        {
            _type3DrawsNothing[run.Key] = nothing;
        }

        if (nothing)
        {
            _lateReasons[run.Letter] = PdfHiddenReasons.GlyphDrawsNothing;
        }
    }

    /// <summary>
    ///     The key of the verdict on a Type 3 glyph.
    /// </summary>
    /// <param name="Font">The Type 3 font.</param>
    /// <param name="Code">The character code.</param>
    /// <param name="Alpha">Bit 0 when the fill alpha is above zero, bit 1 when the stroke alpha is.</param>
    private readonly record struct Type3Key(PdfDocumentFont Font, int Code, int Alpha);

    /// <summary>
    ///     A Type 3 letter whose glyph procedure runs next.
    /// </summary>
    /// <param name="Letter">The index of the letter.</param>
    /// <param name="Key">The key of the verdict.</param>
    private readonly record struct PendingType3(int Letter, Type3Key Key);

    /// <summary>
    ///     The watch of one running Type 3 glyph procedure.
    /// </summary>
    /// <param name="letter">The index of the letter of the glyph.</param>
    /// <param name="key">The key of the verdict.</param>
    /// <param name="scope">The scope of the procedure.</param>
    private sealed class Type3Run(int letter, Type3Key key, PdfContentScope scope)
    {
        /// <summary>
        ///     Gets the index of the letter of the glyph.
        /// </summary>
        public int Letter { get; } = letter;

        /// <summary>
        ///     Gets the key of the verdict.
        /// </summary>
        public Type3Key Key { get; } = key;

        /// <summary>
        ///     Gets the scope of the procedure.
        /// </summary>
        public PdfContentScope Scope { get; } = scope;

        /// <summary>
        ///     Gets or sets a value indicating whether the procedure painted something that can show.
        /// </summary>
        public bool Painted { get; set; }
    }

    /// <summary>
    ///     Records the transparency and Type 3 context of a form that begins running, and starts watching a Type 3
    ///     glyph procedure whose letter awaits its verdict.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void BeginContent(in PdfContentScopeEvent e)
    {
        _paint.BeginContent(e);
        if (_pendingType3 is { } pending && e.Scope.Kind == PdfContentScopeKind.Type3Glyph)
        {
            _type3Run = new Type3Run(pending.Letter, pending.Key, e.Scope);
            _pendingType3 = null;
        }
    }

    /// <summary>
    ///     Restores the context of the content that ends, and decides whether the Type 3 glyph procedure that ends
    ///     painted anything.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void EndContent(in PdfContentScopeEvent e)
    {
        _paint.EndContent(e);
        if (_type3Run is { } run && ReferenceEquals(run.Scope, e.Scope))
        {
            FinishType3Run(run);
        }
    }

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
    ///     Records a painted path of the page's content (annotation appearances are not recorded), and notes a path
    ///     a Type 3 glyph procedure paints.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void PaintPath(in PdfPathEvent e)
    {
        if (_type3Run is { Painted: false } run && Type3Paint.IsVisible(e))
        {
            run.Painted = true;
        }

        if (_currentAnnotation is null)
        {
            _paint.PaintPath(e);
        }
    }

    /// <summary>
    ///     Records a painted image of the page's content (annotation appearances are not recorded), and notes an
    ///     image a Type 3 glyph procedure paints.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void PaintImage(in PdfImageEvent e)
    {
        if (_type3Run is { Painted: false } run && Type3Paint.IsVisible(e))
        {
            run.Painted = true;
        }

        if (_currentAnnotation is null)
        {
            _paint.PaintImage(e);
        }
    }

    /// <summary>
    ///     Records a painted shading of the page's content (annotation appearances are not recorded), and notes a
    ///     shading a Type 3 glyph procedure paints.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void PaintShading(in PdfShadingEvent e)
    {
        if (_type3Run is { Painted: false } run && Type3Paint.IsVisible(e))
        {
            run.Painted = true;
        }

        if (_currentAnnotation is null)
        {
            _paint.PaintShading(e);
        }
    }

    /// <summary>
    ///     Decides whether what a Type 3 glyph procedure paints can show: paint that is fully transparent, entirely
    ///     clipped out, in hidden optional content, a fill without area, or a stroke of nothing does not.
    /// </summary>
    private static class Type3Paint
    {
        /// <summary>
        ///     Determines whether a painted path can show.
        /// </summary>
        /// <param name="e">The event.</param>
        /// <returns><see langword="true"/> when the fill or the stroke of the path can show.</returns>
        internal static bool IsVisible(in PdfPathEvent e)
        {
            var state = e.State;
            if (e.IsOptionalContentHidden || state.IsClipEmpty || !PaintTracker.TryGetBounds(e.Path, out var bounds))
            {
                return false;
            }

            // A fill needs an area inside the clip (not a collinear path); a stroke, any line, curve, or rectangle (a hairline still draws)
            var fills = e.IsFilled && state.FillAlpha > 0 && IsInsideClip(state, bounds) && HasFillArea(e.Path);
            var strokes = e.IsStroked && state.StrokeAlpha > 0 &&
                e.Path.Segments.Any(segment => segment.Kind is PdfPathSegmentKind.LineTo or PdfPathSegmentKind.CurveTo or PdfPathSegmentKind.Rectangle) &&
                IsInsideClip(state, new PaintBox(bounds.Left - 0.5, bounds.Bottom - 0.5, bounds.Right + 0.5, bounds.Top + 0.5));
            return fills || strokes;
        }

        /// <summary>
        ///     Determines whether a painted image can show.
        /// </summary>
        /// <param name="e">The event.</param>
        /// <returns><see langword="true"/> when the image has an area inside the clip and is not fully transparent.</returns>
        internal static bool IsVisible(in PdfImageEvent e) =>
            !e.IsOptionalContentHidden && !e.State.IsClipEmpty && e.State.FillAlpha > 0 &&
            !ExtractionVisibility.IsDegenerate(e.Quad) && IsInsideClip(e.State, PaintBox.From(e.Bounds));

        /// <summary>
        ///     Determines whether a painted shading can show.
        /// </summary>
        /// <param name="e">The event.</param>
        /// <returns><see langword="true"/> when the clip has an area and the shading is not fully transparent.</returns>
        internal static bool IsVisible(in PdfShadingEvent e) =>
            !e.IsOptionalContentHidden && !e.State.IsClipEmpty && e.State.FillAlpha > 0 &&
            (e.State.ClipBounds is null || PaintBox.From(e.State.ClipBounds.Value).HasArea);

        /// <summary>
        ///     Determines whether a glyph shown by a glyph procedure can show.
        /// </summary>
        /// <param name="e">The event.</param>
        /// <returns><see langword="true"/> when the glyph paints and is not clipped out.</returns>
        internal static bool IsVisible(in PdfGlyphEvent e)
        {
            var fills = e.RenderingMode is PdfTextRenderingMode.Fill or PdfTextRenderingMode.FillStroke or PdfTextRenderingMode.FillClip or PdfTextRenderingMode.FillStrokeClip;
            var strokes = e.RenderingMode is PdfTextRenderingMode.Stroke or PdfTextRenderingMode.FillStroke or PdfTextRenderingMode.StrokeClip or PdfTextRenderingMode.FillStrokeClip;
            return !e.IsOptionalContentHidden && !e.State.IsClipEmpty && !e.IsClippedOut &&
                ((fills && e.State.FillAlpha > 0) || (strokes && e.State.StrokeAlpha > 0));
        }

        /// <summary>
        ///     Determines whether the fill of a path can have an area: a path of straight lines needs a subpath whose points
        ///     are not all on one line (a diagonal line has bounds with an area but fills nothing); a path with a curve or
        ///     a rectangle is taken to have one, since its bounds do.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <returns><see langword="false"/> when every subpath of straight lines is a point or lies on one line.</returns>
        private static bool HasFillArea(PdfPath path)
        {
            if (path.Segments.Any(segment => segment.Kind is PdfPathSegmentKind.CurveTo or PdfPathSegmentKind.Rectangle))
            {
                return true;
            }

            var points = new List<PdfPoint>();
            foreach (var segment in path.Segments)
            {
                if (segment.Kind == PdfPathSegmentKind.MoveTo)
                {
                    if (AreOffOneLine(points))
                    {
                        return true;
                    }

                    points.Clear();
                }

                for (var index = 0; index < segment.PointCount; index++)
                {
                    points.Add(segment.GetPoint(index));
                }
            }

            return AreOffOneLine(points);
        }

        /// <summary>
        ///     Determines whether points are not all on one line.
        /// </summary>
        /// <param name="points">The points.</param>
        /// <returns><see langword="true"/> when some point is off the line through the first point and the farthest one.</returns>
        private static bool AreOffOneLine(List<PdfPoint> points)
        {
            if (points.Count < 3)
            {
                return false;
            }

            var origin = points[0];
            var far = points[0];
            var farDistance = 0.0;
            foreach (var point in points)
            {
                var distance = double.Hypot(point.X - origin.X, point.Y - origin.Y);
                if (distance > farDistance)
                {
                    far = point;
                    farDistance = distance;
                }
            }

            // All points coincide
            if (farDistance <= 1e-9)
            {
                return false;
            }

            // The distance of a point from the line through the origin and the farthest point
            var dx = far.X - origin.X;
            var dy = far.Y - origin.Y;
            return points.Exists(point => Math.Abs((dx * (point.Y - origin.Y)) - (dy * (point.X - origin.X))) / farDistance > 1e-9 * Math.Max(1, farDistance));
        }

        /// <summary>
        ///     Determines whether a box has an area inside the bounds of the clip.
        /// </summary>
        /// <param name="state">The graphics state.</param>
        /// <param name="box">The box.</param>
        /// <returns><see langword="true"/> when the part of the box inside the clip has an area.</returns>
        private static bool IsInsideClip(PdfGraphicsState state, PaintBox box) =>
            (state.ClipBounds is { } clip ? box.Intersect(PaintBox.From(clip)) : box).HasArea;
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
        if (_options.HiddenText == PdfHiddenTextHandling.Exclude)
        {
            // The text of an annotation's appearance is remembered with the position its entry will have, so that
            // late exclusion keeps the entry and the plain text in step
            _segments.Add(new TextSegment(_text.Length, text.Length, letter, span, _currentAnnotation is null ? -1 : _annotationTexts.Count));
        }

        _text.Append(text);
    }

    /// <summary>
    ///     Finds the reasons that are known only after later content ran, on a snapshot of what was recorded: the
    ///     letters a later opaque paint covers (<see cref="PdfHiddenReasons.Occluded"/>), and the letters of Type 3
    ///     glyphs whose procedure painted nothing (<see cref="PdfHiddenReasons.GlyphDrawsNothing"/>).
    /// </summary>
    /// <remarks>
    ///     Each letter is looked up once against the paint recorded after it (a bounded number of probes, see
    ///     <see cref="PaintTracker"/>), so the cost is linear in the letters. The letters found get the reason; when
    ///     hidden text is excluded they are also taken out of the letters and the plain text, and a replacement text
    ///     whose letters are all taken out goes with them.
    /// </remarks>
    /// <returns>The letters, text, and tallies after the late reasons; null when no letter gets one.</returns>
    private LateResult? FindLate()
    {
        var late = new Dictionary<int, PdfHiddenReasons>(_lateReasons);
        if (_paint.Count > 0)
        {
            for (var index = 0; index < _letters.Count; index++)
            {
                var count = _letterPaintCount[index];
                if (count >= 0 && count < _paint.Count && _paint.IsCoveredAfter(PaintBox.From(_letters[index].Bounds), count))
                {
                    late[index] = late.GetValueOrDefault(index) | PdfHiddenReasons.Occluded;
                }
            }
        }

        if (late.Count == 0)
        {
            return null;
        }

        // Tally the late reasons like ShowGlyph tallies the others: a letter once in total, once per reason. A letter
        // that was only undetermined becomes hidden: it moves from the undetermined tallies to the hidden ones, with
        // all its flags; a letter that was hidden gets only the new flags counted
        var letters = _letters.ToArray();
        var counts = new Dictionary<PdfHiddenReasons, int>(_hiddenReasonCounts);
        var hidden = _hiddenCount;
        var undetermined = _undeterminedCount;
        var undeterminedCounts = new Dictionary<PdfHiddenReasons, int>(_undeterminedReasonCounts);
        foreach (var (index, reasons) in late)
        {
            var letter = letters[index];
            var before = letter.HiddenReasons;
            // A late reason is definite: like the early path, the flags that must not accompany a definite reason go
            // (SoftMasked stays, as it does when the definite reason is found at once)
            var after = (before | reasons) & ~NotWithDefinite;
            letters[index] = letter with { HiddenReasons = after };
            if ((before & PdfHiddenReasons.Definite) != 0)
            {
                foreach (var reason in SingleReasons.Where(reason => (reasons & reason) != 0 && (before & reason) == 0))
                {
                    counts[reason] = counts.GetValueOrDefault(reason) + 1;
                }

                continue;
            }

            hidden++;
            if (before != PdfHiddenReasons.None)
            {
                undetermined--;
                foreach (var reason in SingleReasons.Where(reason => (before & reason) != 0))
                {
                    undeterminedCounts[reason]--;
                }
            }

            foreach (var reason in SingleReasons.Where(reason => (after & reason) != 0))
            {
                counts[reason] = counts.GetValueOrDefault(reason) + 1;
            }
        }

        foreach (var reason in undeterminedCounts.Where(pair => pair.Value <= 0).Select(pair => pair.Key).ToList())
        {
            undeterminedCounts.Remove(reason);
        }

        if (_options.HiddenText != PdfHiddenTextHandling.Exclude)
        {
            return new LateResult(letters, _text.ToString(), hidden, counts, undetermined, undeterminedCounts, [.. _annotationTexts]);
        }

        var drop = new bool[letters.Length];
        foreach (var index in late.Keys)
        {
            drop[index] = true;
        }

        var (text, annotationTexts) = RebuildText(drop);
        return new LateResult([.. letters.Where((_, index) => !drop[index])], text, hidden, counts, undetermined, undeterminedCounts, annotationTexts);
    }

    /// <summary>
    ///     Rebuilds the plain text and the annotation texts without the pieces of the letters taken out. The text of an
    ///     annotation appearance loses the pieces of its letters like the page's text does, and an annotation whose
    ///     letters are all taken out gives no entry and no line of text; the values of form fields are kept as they are.
    /// </summary>
    /// <param name="drop">For each letter, whether it is taken out.</param>
    /// <returns>The plain text and the annotation texts.</returns>
    private (string Text, PdfAnnotationText[] AnnotationTexts) RebuildText(bool[] drop)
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

        // The pieces that stay, of the page and of each annotation appearance (by the position of its entry)
        var page = new StringBuilder();
        var appearances = new Dictionary<int, StringBuilder>();
        foreach (var segment in _segments)
        {
            var keep = segment.Letter >= 0 ? !drop[segment.Letter] : segment.Span < 0 || alive.Contains(segment.Span);
            if (!keep)
            {
                continue;
            }

            if (segment.Annotation < 0)
            {
                page.Append(_text, segment.Start, segment.Length);
            }
            else
            {
                if (!appearances.TryGetValue(segment.Annotation, out var builder))
                {
                    builder = new StringBuilder();
                    appearances[segment.Annotation] = builder;
                }

                builder.Append(_text, segment.Start, segment.Length);
            }
        }

        // Each annotation's text is on a line of its own after what precedes it
        var annotationTexts = new List<PdfAnnotationText>();
        for (var entry = 0; entry < _annotationTexts.Count; entry++)
        {
            var original = _annotationTexts[entry];
            var text = original.Text;
            if (original.Source == PdfAnnotationTextSource.Appearance)
            {
                text = appearances.TryGetValue(entry, out var kept) ? kept.ToString() : string.Empty;
            }
            if (text.Length == 0)
            {
                continue;
            }

            annotationTexts.Add(text == original.Text ? original : new PdfAnnotationText(original.Annotation, original.FieldName, original.Field, text, original.Source));
            if (page.Length > 0)
            {
                page.Append('\n');
            }

            page.Append(text);
        }

        return (page.ToString(), [.. annotationTexts]);
    }

    /// <summary>
    ///     One piece of the plain text.
    /// </summary>
    /// <param name="Start">The offset in the text builder.</param>
    /// <param name="Length">The length.</param>
    /// <param name="Letter">The index of the letter that owns the piece, or -1.</param>
    /// <param name="Span">The number of the span whose replacement the piece is, or -1.</param>
    /// <param name="Annotation">The position of the entry of the annotation whose appearance wrote the piece, or -1 for the page.</param>
    private readonly record struct TextSegment(int Start, int Length, int Letter, int Span, int Annotation);

    /// <summary>
    ///     The result of the late decision of the hidden letters.
    /// </summary>
    /// <param name="Letters">The letters.</param>
    /// <param name="Text">The plain text, before normalization.</param>
    /// <param name="HiddenCount">The number of hidden glyphs.</param>
    /// <param name="ReasonCounts">The number of hidden glyphs per single reason.</param>
    /// <param name="UndeterminedCount">The number of glyphs with undetermined visibility.</param>
    /// <param name="UndeterminedReasonCounts">The number of those glyphs per single reason.</param>
    /// <param name="AnnotationTexts">The texts of the annotations.</param>
    private sealed record LateResult(
        PdfLetter[] Letters,
        string Text,
        int HiddenCount,
        Dictionary<PdfHiddenReasons, int> ReasonCounts,
        int UndeterminedCount,
        Dictionary<PdfHiddenReasons, int> UndeterminedReasonCounts,
        PdfAnnotationText[] AnnotationTexts);
}
