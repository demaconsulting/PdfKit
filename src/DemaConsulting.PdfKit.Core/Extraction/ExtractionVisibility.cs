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
    /// <returns>The reasons; <see cref="PdfHiddenReason.None"/> when the glyph or image is not hidden.</returns>
    internal static PdfHiddenReason Classify(
        PdfGraphicsState state,
        PdfRectangle bounds,
        bool optionalContentHidden,
        PdfRectangle cropBox,
        PdfTextRenderingMode? renderMode,
        bool zeroSize)
    {
        var reasons = PdfHiddenReason.None;

        // Rendering modes 3 (invisible) and 7 (clip only) paint nothing
        if (renderMode is PdfTextRenderingMode.Invisible or PdfTextRenderingMode.Clip)
        {
            reasons |= PdfHiddenReason.InvisibleRenderMode;
        }

        // Fully transparent: every channel the glyph paints has alpha 0 (an image paints with the fill alpha)
        if (IsTransparent(state, renderMode))
        {
            reasons |= PdfHiddenReason.Transparent;
        }

        // Entirely outside the clip, entirely outside the crop box (boundary contact counts as inside)
        if (state.IsOutsideClip(bounds))
        {
            reasons |= PdfHiddenReason.ClippedOut;
        }

        if (bounds.Right < cropBox.Left || bounds.Left > cropBox.Right || bounds.Top < cropBox.Bottom || bounds.Bottom > cropBox.Top)
        {
            reasons |= PdfHiddenReason.OutsideCropBox;
        }

        if (optionalContentHidden)
        {
            reasons |= PdfHiddenReason.OptionalContentHidden;
        }

        if (zeroSize)
        {
            reasons |= PdfHiddenReason.ZeroSize;
        }

        return reasons;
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
