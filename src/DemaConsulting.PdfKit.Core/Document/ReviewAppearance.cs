using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Draws the appearance streams of the note and text markup annotations that <see cref="PdfPage"/> adds: an icon
///     for a note, and filled areas or lines along the marked quadrilaterals for the text markups.
/// </summary>
/// <remarks>
///     <para>
///         Each appearance is a form XObject whose bounding box is the annotation rectangle, so that it is drawn in page
///         space and needs no matrix. The icons are simple vector shapes drawn in a 20 by 20 unit box that is scaled to
///         fit the rectangle: a page with a folded corner for <c>Note</c> and for every icon other than
///         <c>Comment</c>, and a speech bubble for <c>Comment</c>. A highlight is filled with the Multiply blend mode so
///         that the text under it stays readable; the underline, strikeout, and squiggly underline are stroked lines.
///         Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class ReviewAppearance
{
    /// <summary>
    ///     The size of the box the icons are drawn in.
    /// </summary>
    private const double IconBox = 20;

    /// <summary>
    ///     The distance in points between the peaks of a squiggly underline.
    /// </summary>
    private const double SquigglyStep = 2;

    /// <summary>
    ///     Creates the appearance of a note: its icon filled with a color.
    /// </summary>
    /// <param name="document">The document that receives the form.</param>
    /// <param name="rectangle">The annotation rectangle, which must have an area.</param>
    /// <param name="icon">The name of the icon.</param>
    /// <param name="fill">The fill color of the icon.</param>
    /// <param name="opacity">The opacity.</param>
    /// <returns>The reference to the form.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public static PdfReference CreateIcon(PdfDocument document, PdfRectangle rectangle, string icon, PdfColor fill, double opacity)
    {
        var form = document.CreateFormXObject(rectangle);
        var content = form.BeginContent();
        ApplyOpacity(content, opacity, null);

        // Scale the icon box into the rectangle, centered
        var scale = Math.Min(rectangle.Width, rectangle.Height) / IconBox;
        content.SaveState()
            .Translate(rectangle.Left + ((rectangle.Width - (IconBox * scale)) / 2), rectangle.Bottom + ((rectangle.Height - (IconBox * scale)) / 2))
            .Scale(scale, scale)
            .SetFillColor(fill)
            .SetStrokeColor(PdfColor.Black)
            .SetLineWidth(1);
        if (icon == "Comment")
        {
            DrawBubble(content);
        }
        else
        {
            DrawPage(content);
        }

        content.RestoreState().Finish();
        return form.Reference!;
    }

    /// <summary>
    ///     Creates the appearance of a text markup annotation over its quadrilaterals.
    /// </summary>
    /// <param name="document">The document that receives the form.</param>
    /// <param name="subtype">The subtype: <c>Highlight</c>, <c>Underline</c>, <c>StrikeOut</c>, or <c>Squiggly</c>.</param>
    /// <param name="quadrilaterals">The marked areas.</param>
    /// <param name="bounds">The annotation rectangle, the bounds of the quadrilaterals.</param>
    /// <param name="color">The color of the markup.</param>
    /// <param name="opacity">The opacity.</param>
    /// <returns>The reference to the form.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public static PdfReference CreateMarkup(PdfDocument document, string subtype, IReadOnlyList<PdfQuadrilateral> quadrilaterals, PdfRectangle bounds, PdfColor color, double opacity)
    {
        var form = document.CreateFormXObject(bounds);
        var content = form.BeginContent();
        var highlight = subtype == "Highlight";
        ApplyOpacity(content, opacity, highlight ? PdfBlendMode.Multiply : null);
        content.SetFillColor(color).SetStrokeColor(color);
        foreach (var quadrilateral in quadrilaterals)
        {
            switch (subtype)
            {
                case "Highlight":
                    FillQuadrilateral(content, quadrilateral);
                    break;
                case "Underline":
                    StrokeLine(content, quadrilateral, 0.12);
                    break;
                case "StrikeOut":
                    StrokeLine(content, quadrilateral, 0.45);
                    break;
                default:
                    StrokeZigzag(content, quadrilateral);
                    break;
            }
        }

        content.Finish();
        return form.Reference!;
    }

    /// <summary>
    ///     Sets the opacity and blend mode of the appearance when they differ from the defaults.
    /// </summary>
    /// <param name="content">The builder.</param>
    /// <param name="opacity">The opacity.</param>
    /// <param name="blendMode">The blend mode, or <see langword="null"/> for normal.</param>
    private static void ApplyOpacity(PdfContentBuilder content, double opacity, PdfBlendMode? blendMode)
    {
        if (opacity < 1 || blendMode is not null)
        {
            content.SetGraphicsState(new PdfExtGState { FillAlpha = opacity, StrokeAlpha = opacity, BlendMode = blendMode });
        }
    }

    /// <summary>
    ///     Draws the note icon: a page with a folded corner and three lines of text.
    /// </summary>
    /// <param name="content">The builder, in the icon box.</param>
    private static void DrawPage(PdfContentBuilder content)
    {
        content.MoveTo(3, 1).LineTo(17, 1).LineTo(17, 13).LineTo(11, 19).LineTo(3, 19).ClosePath().FillAndStroke();
        content.MoveTo(11, 19).LineTo(11, 13).LineTo(17, 13).Stroke();
        content.SetLineWidth(0.8);
        foreach (var y in new[] { 9.5, 6.5, 3.5 })
        {
            content.MoveTo(5.5, y).LineTo(14.5, y).Stroke();
        }
    }

    /// <summary>
    ///     Draws the comment icon: a speech bubble with a tail and two lines of text.
    /// </summary>
    /// <param name="content">The builder, in the icon box.</param>
    private static void DrawBubble(PdfContentBuilder content)
    {
        content.RoundedRectangle(1.5, 5, 17, 13.5, 3).FillAndStroke();
        content.MoveTo(5, 5.5).LineTo(5, 1.5).LineTo(10, 5.5).ClosePath().FillAndStroke();
        content.SetLineWidth(0.8);
        foreach (var y in new[] { 13.0, 9.5 })
        {
            content.MoveTo(5, y).LineTo(15, y).Stroke();
        }
    }

    /// <summary>
    ///     Fills a quadrilateral.
    /// </summary>
    /// <param name="content">The builder.</param>
    /// <param name="quadrilateral">The area.</param>
    private static void FillQuadrilateral(PdfContentBuilder content, PdfQuadrilateral quadrilateral) =>
        content.MoveTo(quadrilateral.BottomLeft.X, quadrilateral.BottomLeft.Y)
            .LineTo(quadrilateral.BottomRight.X, quadrilateral.BottomRight.Y)
            .LineTo(quadrilateral.TopRight.X, quadrilateral.TopRight.Y)
            .LineTo(quadrilateral.TopLeft.X, quadrilateral.TopLeft.Y)
            .ClosePath()
            .Fill();

    /// <summary>
    ///     Strokes a line along a quadrilateral, at a fraction of its height above the bottom edge.
    /// </summary>
    /// <param name="content">The builder.</param>
    /// <param name="quadrilateral">The marked area.</param>
    /// <param name="fraction">The position between the bottom edge (0) and the top edge (1).</param>
    private static void StrokeLine(PdfContentBuilder content, PdfQuadrilateral quadrilateral, double fraction)
    {
        var (start, end) = GetEdge(quadrilateral, fraction);
        content.SetLineWidth(GetLineWidth(quadrilateral))
            .MoveTo(start.X, start.Y)
            .LineTo(end.X, end.Y)
            .Stroke();
    }

    /// <summary>
    ///     Strokes a zigzag line along the bottom of a quadrilateral.
    /// </summary>
    /// <param name="content">The builder.</param>
    /// <param name="quadrilateral">The marked area.</param>
    private static void StrokeZigzag(PdfContentBuilder content, PdfQuadrilateral quadrilateral)
    {
        var (start, end) = GetEdge(quadrilateral, 0.1);
        var height = Distance(quadrilateral.BottomLeft, quadrilateral.TopLeft);
        var length = Distance(start, end);
        if (height <= 0 || length <= 0)
        {
            return;
        }

        // The amplitude points up, perpendicular to the baseline side
        var amplitude = Math.Min(1.5, height * 0.1);
        var up = new PdfPoint(
            (quadrilateral.TopLeft.X - quadrilateral.BottomLeft.X) / height * amplitude,
            (quadrilateral.TopLeft.Y - quadrilateral.BottomLeft.Y) / height * amplitude);
        var steps = Math.Max(1, (int)Math.Ceiling(length / SquigglyStep));
        content.SetLineWidth(GetLineWidth(quadrilateral)).MoveTo(start.X, start.Y);
        for (var step = 1; step <= steps; step++)
        {
            var along = (double)step / steps;
            var peak = step % 2 == 1 ? 1.0 : 0.0;
            content.LineTo(
                start.X + ((end.X - start.X) * along) + (up.X * peak),
                start.Y + ((end.Y - start.Y) * along) + (up.Y * peak));
        }

        content.Stroke();
    }

    /// <summary>
    ///     Gets the ends of the line at a fraction of the height of a quadrilateral.
    /// </summary>
    /// <param name="quadrilateral">The quadrilateral.</param>
    /// <param name="fraction">The position between the bottom edge (0) and the top edge (1).</param>
    /// <returns>The start and end of the line.</returns>
    private static (PdfPoint Start, PdfPoint End) GetEdge(PdfQuadrilateral quadrilateral, double fraction) =>
        (Interpolate(quadrilateral.BottomLeft, quadrilateral.TopLeft, fraction),
            Interpolate(quadrilateral.BottomRight, quadrilateral.TopRight, fraction));

    /// <summary>
    ///     Gets the width of the lines of a quadrilateral: a fourteenth of its height, between half a point and one
    ///     and a half points.
    /// </summary>
    /// <param name="quadrilateral">The quadrilateral.</param>
    /// <returns>The line width.</returns>
    private static double GetLineWidth(PdfQuadrilateral quadrilateral) =>
        Math.Clamp(Distance(quadrilateral.BottomLeft, quadrilateral.TopLeft) / 14, 0.5, 1.5);

    /// <summary>
    ///     Interpolates between two points.
    /// </summary>
    /// <param name="from">The point at 0.</param>
    /// <param name="to">The point at 1.</param>
    /// <param name="fraction">The position.</param>
    /// <returns>The point.</returns>
    private static PdfPoint Interpolate(PdfPoint from, PdfPoint to, double fraction) =>
        new(from.X + ((to.X - from.X) * fraction), from.Y + ((to.Y - from.Y) * fraction));

    /// <summary>
    ///     Measures the distance between two points.
    /// </summary>
    /// <param name="first">The first point.</param>
    /// <param name="second">The second point.</param>
    /// <returns>The distance.</returns>
    private static double Distance(PdfPoint first, PdfPoint second) =>
        Math.Sqrt(Math.Pow(second.X - first.X, 2) + Math.Pow(second.Y - first.Y, 2));
}
