namespace DemaConsulting.PdfKit;

/// <summary>
///     Decides why a glyph or image is hidden, so that the text extractor and the image extractor apply the same rules.
/// </summary>
/// <remarks>
///     The rules are conservative: a reason is reported only when nothing of the glyph or image can be seen. Stateless
///     and thread-safe.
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
    ///     The fraction of <see cref="PdfTextExtractionOptions.MinimumVisibleFontSize"/> below which the advance width
    ///     of a glyph as rendered makes it <see cref="PdfHiddenReasons.BelowMinimumSize"/>.
    /// </summary>
    internal const double MinimumWidthFraction = 0.25;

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
        if (IsBelowMinimumSize(e.TextRenderingMatrix, e.Width, options.MinimumVisibleFontSize))
        {
            reasons |= PdfHiddenReasons.BelowMinimumSize;
        }

        if (PaintTracker.HasSoftMask(e.State) || tracker.InSoftMaskedGroup)
        {
            reasons |= PdfHiddenReasons.SoftMasked;
        }

        if (certain == PdfHiddenReasons.None)
        {
            reasons |= ClassifyBackground(e.State, e.RenderingMode, PaintBox.From(e.Bounds), tracker, options.MinimumContrast);
        }

        return reasons;
    }

    /// <summary>
    ///     Determines whether a glyph as rendered is too small to read: its height or its advance width is below the
    ///     minimum (the width, below <see cref="MinimumWidthFraction"/> of it).
    /// </summary>
    /// <remarks>
    ///     The height is the length of the vertical unit vector of the text rendering matrix (c, d), the width is the
    ///     glyph's font width times the length of the horizontal unit vector (a, b), which includes the font size, the
    ///     horizontal scaling, the text matrix, and the graphics transformation, in any rotation; character and word
    ///     spacing are not in the matrix. A height of zero is a zero size, not this reason; a glyph of width zero has
    ///     no width to measure.
    /// </remarks>
    /// <param name="matrix">The glyph's text rendering matrix.</param>
    /// <param name="glyphWidth">The glyph's width in text space units at font size 1.</param>
    /// <param name="minimum">The minimum size in points; 0 for no check.</param>
    /// <returns><see langword="true"/> when the glyph is below the minimum size.</returns>
    internal static bool IsBelowMinimumSize(PdfMatrix matrix, double glyphWidth, double minimum)
    {
        var height = double.Hypot(matrix.C, matrix.D);
        if (minimum <= 0 || height <= double.Epsilon)
        {
            return false;
        }

        return height < minimum || (glyphWidth > 0 && glyphWidth * double.Hypot(matrix.A, matrix.B) < minimum * MinimumWidthFraction);
    }

    /// <summary>
    ///     Decides whether a glyph paints, in every channel it paints, the color of what lies behind it
    ///     (<see cref="PdfHiddenReasons.SameColorAsBackground"/>) or a color too close to it
    ///     (<see cref="PdfHiddenReasons.LowContrast"/>).
    /// </summary>
    /// <remarks>
    ///     The background is the opaque solid fill painted before the glyph that is the newest paint over its box and
    ///     covers the whole box, or the white of the page when nothing was painted over the box
    ///     (<see cref="PaintTracker.FindBackdrop"/>); anything else is unknown and gives no reason. Colors are compared
    ///     in sRGB (<see cref="ExtractionColors"/>). A fill or stroke color with a constant alpha below 1 is composited
    ///     over the background first; a blend mode other than Normal, a color that cannot be reduced, and a mode that
    ///     paints nothing give no reason. The weakest of the painted channels decides: the same color only when every
    ///     channel is, low contrast when every channel is at least that, and a glyph is never given both reasons.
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
        if ((!fills && !strokes) || !PaintTracker.IsNormalBlend(state))
        {
            return PdfHiddenReasons.None;
        }

        var backdrop = tracker.FindBackdrop(glyph, out var solid);
        if (backdrop == BackdropKind.Unknown)
        {
            return PdfHiddenReasons.None;
        }

        // Nothing painted behind the glyph shows the white page
        var background = backdrop == BackdropKind.Solid ? solid : ResolvedColor.White;
        var match = BackgroundMatch.SameColor;
        if (fills)
        {
            match = Weakest(match, Compare(tracker.Colors.Resolve(state.FillColor), state.FillAlpha, background, minimumContrast));
        }

        if (strokes)
        {
            match = Weakest(match, Compare(tracker.Colors.Resolve(state.StrokeColor), state.StrokeAlpha, background, minimumContrast));
        }

        return match switch
        {
            BackgroundMatch.SameColor => PdfHiddenReasons.SameColorAsBackground,
            BackgroundMatch.LowContrast => PdfHiddenReasons.LowContrast,
            _ => PdfHiddenReasons.None,
        };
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
    ///     Compares a color painted with a constant alpha with a background.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <param name="alpha">The constant alpha.</param>
    /// <param name="background">The background.</param>
    /// <param name="minimumContrast">The contrast ratio below which the colors are too close; 1 for none.</param>
    /// <returns>How well the color, composited over the background, matches it.</returns>
    private static BackgroundMatch Compare(ResolvedColor color, double alpha, ResolvedColor background, double minimumContrast)
    {
        // The None colorant leaves the background as it is
        if (color.PaintsNothing)
        {
            return BackgroundMatch.SameColor;
        }

        var shown = color.IsSolid ? color.Over(background, alpha) : default;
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
