namespace DemaConsulting.PdfKit;

/// <summary>
///     Decides why a glyph or image is hidden, so that the text extractor and the image extractor apply the same rules.
/// </summary>
/// <remarks>
///     The rules are conservative: a definite reason is reported only when nothing of the glyph or image can be seen,
///     and an undetermined one only when the content alone cannot decide. Stateless and thread-safe.
/// </remarks>
internal static class ExtractionVisibility
{
    /// <summary>
    ///     Computes the reasons a glyph or image is hidden.
    /// </summary>
    /// <param name="state">The graphics state in effect (alpha and clip).</param>
    /// <param name="bounds">The page-space bounds of the glyph or image.</param>
    /// <param name="optionalContentHidden">Whether the interpreter found the content in hidden optional content.</param>
    /// <param name="cropBox">The page's crop box in page space.</param>
    /// <param name="renderMode">The text rendering mode of a glyph, or null for an image.</param>
    /// <param name="zeroSize">Whether the glyph's point size or the image's placement is degenerate.</param>
    /// <returns>The reasons; <see cref="PdfHiddenReasons.None"/> when the glyph or image is not hidden.</returns>
    internal static PdfHiddenReasons Classify(
        PdfGraphicsState state,
        PdfRectangle bounds,
        bool optionalContentHidden,
        PdfRectangle cropBox,
        PdfTextRenderingMode? renderMode,
        bool zeroSize)
    {
        var reasons = PdfHiddenReasons.None;

        // Rendering modes 3 (invisible) and 7 (clip only) paint nothing
        if (renderMode is PdfTextRenderingMode.Invisible or PdfTextRenderingMode.Clip)
        {
            reasons |= PdfHiddenReasons.InvisibleRenderMode;
        }

        // Fully transparent: every channel the glyph paints has alpha 0 (an image paints with the fill alpha)
        if (IsTransparent(state, renderMode))
        {
            reasons |= PdfHiddenReasons.Transparent;
        }

        // Entirely outside the clip, entirely outside the crop box (boundary contact counts as inside)
        if (state.IsOutsideClip(bounds))
        {
            reasons |= PdfHiddenReasons.ClippedOut;
        }

        if (bounds.Right < cropBox.Left || bounds.Left > cropBox.Right || bounds.Top < cropBox.Bottom || bounds.Bottom > cropBox.Top)
        {
            reasons |= PdfHiddenReasons.OutsideCropBox;
        }

        if (optionalContentHidden)
        {
            reasons |= PdfHiddenReasons.OptionalContentHidden;
        }

        if (zeroSize)
        {
            reasons |= PdfHiddenReasons.ZeroSize;
        }

        return reasons;
    }

    /// <summary>
    ///     The largest difference of one RGB channel, 0 to 1, at which a glyph color matches its background (about 8 of
    ///     255 levels).
    /// </summary>
    internal const double ColorTolerance = 0.03;

    /// <summary>
    ///     How far from white or black, per sRGB channel, a color still counts as extreme for
    ///     <see cref="PdfHiddenReasons.BackdropUnknown"/>: near white is at least 0.9 in every channel, near black at
    ///     most 0.1.
    /// </summary>
    internal const double ExtremeColorLimit = 0.1;

    /// <summary>
    ///     How well a painted color matches its background.
    /// </summary>
    private enum BackgroundMatch
    {
        /// <summary>
        ///     The color stands out from the background.
        /// </summary>
        None,

        /// <summary>
        ///     The colors differ, but their contrast ratio is below the minimum.
        /// </summary>
        LowContrast,

        /// <summary>
        ///     The colors are the same within the tolerance.
        /// </summary>
        SameColor,
    }

    /// <summary>
    ///     Computes the heuristic reasons a glyph is hidden: below the minimum size, soft masked, and the color of the
    ///     background. The reasons that depend on later paint (<see cref="PdfHiddenReasons.Occluded"/>) are decided
    ///     after the run.
    /// </summary>
    /// <param name="e">The glyph event.</param>
    /// <param name="certain">The reasons already found; the color check is skipped when the glyph is already hidden.</param>
    /// <param name="options">The extraction options: the minimum size and the minimum contrast.</param>
    /// <param name="tracker">The paint recorded so far.</param>
    /// <returns>The reasons that apply; <see cref="PdfHiddenReasons.None"/> when none does.</returns>
    internal static PdfHiddenReasons ClassifyHeuristic(in PdfGlyphEvent e, PdfHiddenReasons certain, PdfTextExtractionOptions options, PaintTracker tracker)
    {
        var reasons = PdfHiddenReasons.None;
        if (IsBelowMinimumSize(e.TextRenderingMatrix, options.MinimumVisibleFontSize))
        {
            reasons |= PdfHiddenReasons.BelowMinimumSize;
        }

        if (PaintTracker.HasSoftMask(e.State) || tracker.InSoftMaskedGroup)
        {
            reasons |= PdfHiddenReasons.SoftMasked;
        }

        if (certain == PdfHiddenReasons.None)
        {
            var background = ClassifyBackground(e.State, e.RenderingMode, PaintBox.From(e.Bounds), tracker, options.MinimumContrast);

            // A glyph that is already definitely hidden (too small) gets no undetermined background reason: a
            // renderer could not show it either, so there is nothing to render for
            if ((reasons & PdfHiddenReasons.Definite) != 0)
            {
                background &= ~PdfHiddenReasons.Undetermined;
            }

            reasons |= background;
        }

        return reasons;
    }

    /// <summary>
    ///     Determines whether a glyph as rendered is too small to read: the smaller of its horizontal and vertical em
    ///     sizes is below the minimum.
    /// </summary>
    /// <remarks>
    ///     The vertical size is the length of the vertical unit vector of the text rendering matrix (c, d), the font
    ///     size times the vertical scale of the text matrix and the graphics transformation; the horizontal size is the
    ///     length of the horizontal unit vector (a, b), the font size times the horizontal scaling <c>Tz</c> (as a
    ///     fraction of 100) times the horizontal scale of the same matrices, in any rotation. The glyph's own advance
    ///     width and the character and word spacing are not used, so a condensed font at an ordinary size is not
    ///     flagged. A vertical size of zero is a zero size, not this reason.
    /// </remarks>
    /// <param name="matrix">The glyph's text rendering matrix.</param>
    /// <param name="minimum">The minimum size in points; 0 for no check.</param>
    /// <returns><see langword="true"/> when the glyph is below the minimum size.</returns>
    internal static bool IsBelowMinimumSize(PdfMatrix matrix, double minimum)
    {
        var vertical = double.Hypot(matrix.C, matrix.D);
        if (minimum <= 0 || vertical <= double.Epsilon)
        {
            return false;
        }

        return Math.Min(double.Hypot(matrix.A, matrix.B), vertical) < minimum;
    }

    /// <summary>
    ///     Decides whether a glyph shows, in every channel it paints, the color of what lies behind it
    ///     (<see cref="PdfHiddenReasons.SameColorAsBackground"/>) or a color too close to it
    ///     (<see cref="PdfHiddenReasons.LowContrast"/>), or whether what lies behind it or the blend mode makes that
    ///     unknowable (<see cref="PdfHiddenReasons.BlendModeUnevaluated"/>, <see cref="PdfHiddenReasons.BackdropUnknown"/>).
    /// </summary>
    /// <remarks>
    ///     The background is the opaque solid fill painted before the glyph that covers the largest share of its box,
    ///     or the white of the page when nothing covers most of it; strokes that cover more than half of the box and
    ///     paint of an unknown kind (images, shadings, curves, translucent fills) that covers more than a tenth make it
    ///     unknown (<see cref="PaintTracker.FindBackdrop"/>), as does a tracker that overflowed. Colors are compared in sRGB
    ///     (<see cref="ExtractionColors"/>). The color a glyph shows is its fill or stroke color composited over the
    ///     background under the blend mode in effect (<see cref="BlendModes"/>) with the constant alpha of that channel
    ///     (<c>ca</c> for fill, <c>CA</c> for stroke); a color that cannot be reduced and a mode that paints nothing
    ///     give no reason. A blend mode other than Normal whose name is not recognized, or whose background is
    ///     unknown, gives <see cref="PdfHiddenReasons.BlendModeUnevaluated"/>. Normal paint over an unknown background
    ///     gives <see cref="PdfHiddenReasons.BackdropUnknown"/> when every channel the glyph paints has an extreme
    ///     color (<see cref="IsExtremeColor"/>), and no reason otherwise. Soft masks are not evaluated
    ///     (<see cref="PdfHiddenReasons.SoftMasked"/>). The constant alpha and the blend mode of the enclosing
    ///     transparency groups apply to the glyph as if it were painted directly with them (<see cref="PaintTracker.Group"/>):
    ///     the alphas multiply, and the group's mode is the glyph's when it has none; a group mode together with a mode
    ///     of the glyph's own, nested non-Normal group modes, and a mode in a knockout or isolated context give
    ///     <see cref="PdfHiddenReasons.BlendModeUnevaluated"/>. The weakest of the painted channels decides: the same color only when
    ///     every channel is, low contrast when every channel is at least that, and a glyph is never given both reasons.
    /// </remarks>
    /// <param name="state">The graphics state of the glyph.</param>
    /// <param name="renderMode">The text rendering mode.</param>
    /// <param name="glyph">The page-space bounds of the glyph.</param>
    /// <param name="tracker">The paint recorded so far.</param>
    /// <param name="minimumContrast">The contrast ratio below which colors are too close; 1 for none.</param>
    /// <returns>The reason, or <see cref="PdfHiddenReasons.None"/>.</returns>
    internal static PdfHiddenReasons ClassifyBackground(PdfGraphicsState state, PdfTextRenderingMode renderMode, PaintBox glyph, PaintTracker tracker, double minimumContrast)
    {
        var fills = renderMode is PdfTextRenderingMode.Fill or PdfTextRenderingMode.FillStroke or PdfTextRenderingMode.FillClip or PdfTextRenderingMode.FillStrokeClip;
        var strokes = renderMode is PdfTextRenderingMode.Stroke or PdfTextRenderingMode.FillStroke or PdfTextRenderingMode.StrokeClip or PdfTextRenderingMode.FillStrokeClip;
        if ((!fills && !strokes) || !glyph.HasArea)
        {
            return PdfHiddenReasons.None;
        }

        // The enclosing transparency groups: their constant alphas multiply the glyph's own
        var group = tracker.Group;
        var fillAlpha = state.FillAlpha * group.FillAlpha;
        var strokeAlpha = state.StrokeAlpha * group.StrokeAlpha;
        if ((!fills || fillAlpha <= 0) && (!strokes || strokeAlpha <= 0))
        {
            // Every painted channel has alpha 0: nothing is shown whatever the blend mode (even one that is not
            // recognized) or the backdrop, so the glyph is the color of the page
            return PdfHiddenReasons.SameColorAsBackground;
        }

        // A mode that is not one of the sixteen cannot be evaluated
        if (!BlendModes.TryResolve(state.RawBlendMode, out var mode))
        {
            return PdfHiddenReasons.BlendModeUnevaluated;
        }

        // The group's blend mode is the glyph's when it has none of its own; the two cannot be combined
        if (group.Unevaluated || (group.Mode != PdfBlendMode.Normal && mode != PdfBlendMode.Normal))
        {
            return PdfHiddenReasons.BlendModeUnevaluated;
        }

        if (group.Mode != PdfBlendMode.Normal)
        {
            mode = group.Mode;
        }

        var backdrop = tracker.FindBackdrop(glyph, out var solid);
        if (backdrop == BackdropKind.Unknown)
        {
            // Any other mode may make the glyph vanish; Normal paint is judged by its color: only white or black
            // paint could match something behind it that is not known, so only that is reported
            if (mode != PdfBlendMode.Normal)
            {
                return PdfHiddenReasons.BlendModeUnevaluated;
            }

            var candidate = (!fills || IsExtremeColor(tracker.Colors.Resolve(state.FillColor))) &&
                (!strokes || IsExtremeColor(tracker.Colors.Resolve(state.StrokeColor)));
            return candidate ? PdfHiddenReasons.BackdropUnknown : PdfHiddenReasons.None;
        }

        // Nothing painted behind the glyph shows the white page
        var background = backdrop == BackdropKind.Solid ? solid : ResolvedColor.White;
        var match = BackgroundMatch.SameColor;
        if (fills)
        {
            match = Weakest(match, Compare(tracker.Colors.Resolve(state.FillColor), fillAlpha, mode, background, minimumContrast));
        }

        if (strokes)
        {
            match = Weakest(match, Compare(tracker.Colors.Resolve(state.StrokeColor), strokeAlpha, mode, background, minimumContrast));
        }

        return match switch
        {
            BackgroundMatch.SameColor => PdfHiddenReasons.SameColorAsBackground,
            BackgroundMatch.LowContrast => PdfHiddenReasons.LowContrast,
            _ => PdfHiddenReasons.None,
        };
    }

    /// <summary>
    ///     Gets a value indicating whether a color is extreme: known, and either near white (every sRGB channel at least
    ///     1 − <see cref="ExtremeColorLimit"/>) or near black (every channel at most <see cref="ExtremeColorLimit"/>).
    ///     The <c>None</c> colorant counts as extreme (it paints nothing, so it could match anything). A pattern or a
    ///     color that cannot be converted is not.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns><see langword="true"/> when the color could match a white or a dark backdrop.</returns>
    internal static bool IsExtremeColor(ResolvedColor color)
    {
        if (color.PaintsNothing)
        {
            return true;
        }

        if (!color.IsSolid || !color.HasRgb)
        {
            return false;
        }

        const double Slack = 1e-9;
        var channels = new[] { color.Red, color.Green, color.Blue };
        return channels.All(channel => channel >= 1 - ExtremeColorLimit - Slack) || channels.All(channel => channel <= ExtremeColorLimit + Slack);
    }

    /// <summary>
    ///     Gets the region a reader can see on a page: the crop box within the bounds of the clip.
    /// </summary>
    /// <param name="state">The graphics state.</param>
    /// <param name="cropBox">The page's crop box.</param>
    /// <returns>The region; empty (no area) when the clip is empty.</returns>
    internal static PaintBox GetVisibleRegion(PdfGraphicsState state, PdfRectangle cropBox)
    {
        if (state.IsClipEmpty)
        {
            return default;
        }

        var region = PaintBox.From(cropBox);
        return state.ClipBounds is { } clip ? region.Intersect(PaintBox.From(clip)) : region;
    }

    /// <summary>
    ///     Computes the fraction of a glyph box that lies inside the crop box and the clip bounds.
    /// </summary>
    /// <param name="state">The graphics state of the glyph.</param>
    /// <param name="bounds">The page-space bounds of the glyph.</param>
    /// <param name="cropBox">The page's crop box.</param>
    /// <returns>The fraction, from 0 to 1; see <see cref="PdfLetter.VisibleFraction"/>.</returns>
    internal static double ComputeVisibleFraction(PdfGraphicsState state, PdfRectangle bounds, PdfRectangle cropBox)
    {
        if (state.IsClipEmpty)
        {
            return 0;
        }

        // The region a reader can see: the crop box within the clip bounds
        var box = PaintBox.From(bounds);
        var region = GetVisibleRegion(state, cropBox);
        if (box.HasArea)
        {
            var overlap = box.Intersect(region);
            return overlap.HasArea ? Math.Min(1, overlap.Width * overlap.Height / (box.Width * box.Height)) : 0;
        }

        // A box without area is wholly inside or not, boundary contact counting as inside
        return region.Contains(box) ? 1 : 0;
    }

    /// <summary>
    ///     Gives the weaker of two matches.
    /// </summary>
    /// <param name="first">The first match.</param>
    /// <param name="second">The second match.</param>
    /// <returns>The match that is less close.</returns>
    private static BackgroundMatch Weakest(BackgroundMatch first, BackgroundMatch second) => first < second ? first : second;

    /// <summary>
    ///     Compares a color painted with a constant alpha under a blend mode with a background.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <param name="alpha">The constant alpha.</param>
    /// <param name="mode">The blend mode.</param>
    /// <param name="background">The background.</param>
    /// <param name="minimumContrast">The contrast ratio below which the colors are too close; 1 for none.</param>
    /// <returns>How well the color, composited over the background, matches it.</returns>
    private static BackgroundMatch Compare(ResolvedColor color, double alpha, PdfBlendMode mode, ResolvedColor background, double minimumContrast)
    {
        // The None colorant leaves the background as it is
        if (color.PaintsNothing)
        {
            return BackgroundMatch.SameColor;
        }

        var shown = color.IsSolid ? color.Over(background, alpha, mode) : default;
        if (!shown.HasRgb)
        {
            return BackgroundMatch.None;
        }

        if (shown.Matches(background, ColorTolerance))
        {
            return BackgroundMatch.SameColor;
        }

        return minimumContrast > 1 && shown.ContrastWith(background) < minimumContrast ? BackgroundMatch.LowContrast : BackgroundMatch.None;
    }

    /// <summary>
    ///     Determines whether every channel a glyph or image paints has alpha zero.
    /// </summary>
    /// <param name="state">The graphics state.</param>
    /// <param name="renderMode">The rendering mode of a glyph, or null for an image.</param>
    /// <returns><see langword="true"/> when the glyph or image is fully transparent.</returns>
    private static bool IsTransparent(PdfGraphicsState state, PdfTextRenderingMode? renderMode) => renderMode switch
    {
        PdfTextRenderingMode.Stroke or PdfTextRenderingMode.StrokeClip => state.StrokeAlpha <= 0,
        PdfTextRenderingMode.FillStroke or PdfTextRenderingMode.FillStrokeClip => state.FillAlpha <= 0 && state.StrokeAlpha <= 0,
        PdfTextRenderingMode.Invisible or PdfTextRenderingMode.Clip => false,
        _ => state.FillAlpha <= 0,
    };

    /// <summary>
    ///     Determines whether a quadrilateral has no area, which makes an image placement degenerate.
    /// </summary>
    /// <param name="quad">The quadrilateral.</param>
    /// <returns><see langword="true"/> when its area is zero.</returns>
    internal static bool IsDegenerate(PdfQuadrilateral quad)
    {
        // The shoelace formula over the four corners
        var area =
            ((quad.BottomLeft.X * quad.BottomRight.Y) - (quad.BottomRight.X * quad.BottomLeft.Y)) +
            ((quad.BottomRight.X * quad.TopRight.Y) - (quad.TopRight.X * quad.BottomRight.Y)) +
            ((quad.TopRight.X * quad.TopLeft.Y) - (quad.TopLeft.X * quad.TopRight.Y)) +
            ((quad.TopLeft.X * quad.BottomLeft.Y) - (quad.BottomLeft.X * quad.TopLeft.Y));
        return Math.Abs(area) <= double.Epsilon;
    }
}
