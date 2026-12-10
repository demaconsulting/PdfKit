namespace DemaConsulting.PdfKit;

/// <summary>
///     The path construction, shape, painting, and clipping members of <see cref="PdfContentBuilder"/>.
/// </summary>
public sealed partial class PdfContentBuilder
{
    /// <summary>
    ///     The distance of the Bézier control points from the ends of a quarter circle of radius 1,
    ///     4·(√2 − 1)/3, which approximates the circle within 0.03 % of the radius.
    /// </summary>
    private const double Kappa = 0.5522847498;

    /// <summary>
    ///     Begins a new subpath at a point (<c>m</c>).
    /// </summary>
    /// <remarks>
    ///     Allowed at page level, where it starts a path, and in a path, where it starts another subpath.
    /// </remarks>
    /// <param name="x">The x coordinate; must be finite.</param>
    /// <param name="y">The y coordinate; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a coordinate is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a text object, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder MoveTo(double x, double y)
    {
        RequireFinite(x);
        RequireFinite(y);
        RequirePathStart("m");
        return WritePath("m", x, y);
    }

    /// <summary>
    ///     Appends a straight line from the current point to a point (<c>l</c>).
    /// </summary>
    /// <param name="x">The x coordinate of the end point; must be finite.</param>
    /// <param name="y">The y coordinate of the end point; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a coordinate is not finite.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no path is being constructed (no current point), or after <see cref="Finish"/>.
    /// </exception>
    public PdfContentBuilder LineTo(double x, double y)
    {
        RequireFinite(x);
        RequireFinite(y);
        RequirePath("l");
        return WritePath("l", x, y);
    }

    /// <summary>
    ///     Appends a cubic Bézier curve from the current point with two control points (<c>c</c>).
    /// </summary>
    /// <param name="x1">The x coordinate of the first control point; must be finite.</param>
    /// <param name="y1">The y coordinate of the first control point; must be finite.</param>
    /// <param name="x2">The x coordinate of the second control point; must be finite.</param>
    /// <param name="y2">The y coordinate of the second control point; must be finite.</param>
    /// <param name="x3">The x coordinate of the end point; must be finite.</param>
    /// <param name="y3">The y coordinate of the end point; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a coordinate is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no path is being constructed, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder CurveTo(double x1, double y1, double x2, double y2, double x3, double y3)
    {
        RequireFinite(x1);
        RequireFinite(y1);
        RequireFinite(x2);
        RequireFinite(y2);
        RequireFinite(x3);
        RequireFinite(y3);
        RequirePath("c");
        return WritePath("c", x1, y1, x2, y2, x3, y3);
    }

    /// <summary>
    ///     Appends a cubic Bézier curve whose first control point is the current point (<c>v</c>).
    /// </summary>
    /// <param name="x2">The x coordinate of the second control point; must be finite.</param>
    /// <param name="y2">The y coordinate of the second control point; must be finite.</param>
    /// <param name="x3">The x coordinate of the end point; must be finite.</param>
    /// <param name="y3">The y coordinate of the end point; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a coordinate is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no path is being constructed, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder CurveToFromCurrent(double x2, double y2, double x3, double y3)
    {
        RequireFinite(x2);
        RequireFinite(y2);
        RequireFinite(x3);
        RequireFinite(y3);
        RequirePath("v");
        return WritePath("v", x2, y2, x3, y3);
    }

    /// <summary>
    ///     Appends a cubic Bézier curve whose second control point is the end point (<c>y</c>).
    /// </summary>
    /// <param name="x1">The x coordinate of the first control point; must be finite.</param>
    /// <param name="y1">The y coordinate of the first control point; must be finite.</param>
    /// <param name="x3">The x coordinate of the end point; must be finite.</param>
    /// <param name="y3">The y coordinate of the end point; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a coordinate is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no path is being constructed, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder CurveToEnd(double x1, double y1, double x3, double y3)
    {
        RequireFinite(x1);
        RequireFinite(y1);
        RequireFinite(x3);
        RequireFinite(y3);
        RequirePath("y");
        return WritePath("y", x1, y1, x3, y3);
    }

    /// <summary>
    ///     Closes the current subpath with a straight line back to its start (<c>h</c>).
    /// </summary>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no path is being constructed, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder ClosePath()
    {
        RequirePath("h");
        return WritePath("h");
    }

    /// <summary>
    ///     Appends a rectangle as a complete subpath (<c>re</c>).
    /// </summary>
    /// <param name="x">The x coordinate of a corner; must be finite.</param>
    /// <param name="y">The y coordinate of the same corner; must be finite.</param>
    /// <param name="width">The width; finite, negative to extend to the left.</param>
    /// <param name="height">The height; finite, negative to extend downward.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a text object, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder Rectangle(double x, double y, double width, double height)
    {
        RequireFinite(x);
        RequireFinite(y);
        RequireFinite(width);
        RequireFinite(height);
        RequirePathStart("re");
        return WritePath("re", x, y, width, height);
    }

    /// <summary>
    ///     Appends a rectangle with rounded corners as a closed subpath of lines and Bézier curves.
    /// </summary>
    /// <remarks>
    ///     The radius is limited to half the smaller side, so a large radius gives a pill or circle shape; the
    ///     straight edges that such a radius shrinks to nothing are left out. A radius of zero writes a plain
    ///     rectangle (<c>re</c>). The subpath runs counterclockwise from the bottom edge.
    /// </remarks>
    /// <param name="x">The x coordinate of a corner; must be finite.</param>
    /// <param name="y">The y coordinate of the same corner; must be finite.</param>
    /// <param name="width">The width; finite, negative to extend to the left.</param>
    /// <param name="height">The height; finite, negative to extend downward.</param>
    /// <param name="radius">The corner radius; finite and not negative.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is not finite or the radius is negative.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a text object, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder RoundedRectangle(double x, double y, double width, double height, double radius)
    {
        RequireFinite(x);
        RequireFinite(y);
        RequireFinite(width);
        RequireFinite(height);
        RequireFinite(radius);
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        RequirePathStart("re");

        // Normalize the corners and limit the radius to half the smaller side
        var left = Math.Min(x, x + width);
        var right = Math.Max(x, x + width);
        var bottom = Math.Min(y, y + height);
        var top = Math.Max(y, y + height);
        var r = Math.Min(radius, Math.Min(right - left, top - bottom) / 2);
        if (r <= 0)
        {
            return WritePath("re", left, bottom, right - left, top - bottom);
        }

        // Straight edges joined by quarter-circle Bézier arcs, counterclockwise from the bottom edge; an edge
        // the limited radius shrinks to nothing (a pill or circle shape) is left out rather than written as a line
        // of zero length. The radius is at most half a side, so 2r equals the side exactly when it was limited.
        var k = r * Kappa;
        var horizontalEdges = right - left > 2 * r;
        var verticalEdges = top - bottom > 2 * r;
        WritePath("m", left + r, bottom);
        if (horizontalEdges)
        {
            WritePath("l", right - r, bottom);
        }

        WritePath("c", right - r + k, bottom, right, bottom + r - k, right, bottom + r);
        if (verticalEdges)
        {
            WritePath("l", right, top - r);
        }

        WritePath("c", right, top - r + k, right - r + k, top, right - r, top);
        if (horizontalEdges)
        {
            WritePath("l", left + r, top);
        }

        WritePath("c", left + r - k, top, left, top - r + k, left, top - r);
        if (verticalEdges)
        {
            WritePath("l", left, bottom + r);
        }

        WritePath("c", left, bottom + r - k, left + r - k, bottom, left + r, bottom);
        return WritePath("h");
    }

    /// <summary>
    ///     Appends an ellipse with axes parallel to the coordinate axes as a closed subpath of four Bézier curves.
    /// </summary>
    /// <remarks>
    ///     The subpath starts at the rightmost point and runs counterclockwise. Each quarter is a cubic Bézier curve
    ///     with control points at κ = 0.5522847498 of the radius, the usual approximation of a circular arc.
    /// </remarks>
    /// <param name="centerX">The x coordinate of the center; must be finite.</param>
    /// <param name="centerY">The y coordinate of the center; must be finite.</param>
    /// <param name="radiusX">The horizontal radius; finite and not negative.</param>
    /// <param name="radiusY">The vertical radius; finite and not negative.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is not finite or a radius is negative.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a text object, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder Ellipse(double centerX, double centerY, double radiusX, double radiusY)
    {
        RequireFinite(centerX);
        RequireFinite(centerY);
        RequireFinite(radiusX);
        RequireFinite(radiusY);
        ArgumentOutOfRangeException.ThrowIfNegative(radiusX);
        ArgumentOutOfRangeException.ThrowIfNegative(radiusY);
        RequirePathStart("m");

        // Four quarter arcs: right → top → left → bottom → right
        var kx = radiusX * Kappa;
        var ky = radiusY * Kappa;
        WritePath("m", centerX + radiusX, centerY);
        WritePath("c", centerX + radiusX, centerY + ky, centerX + kx, centerY + radiusY, centerX, centerY + radiusY);
        WritePath("c", centerX - kx, centerY + radiusY, centerX - radiusX, centerY + ky, centerX - radiusX, centerY);
        WritePath("c", centerX - radiusX, centerY - ky, centerX - kx, centerY - radiusY, centerX, centerY - radiusY);
        WritePath("c", centerX + kx, centerY - radiusY, centerX + radiusX, centerY - ky, centerX + radiusX, centerY);
        return WritePath("h");
    }

    /// <summary>
    ///     Appends a circle as a closed subpath of four Bézier curves (see <see cref="Ellipse"/>).
    /// </summary>
    /// <param name="centerX">The x coordinate of the center; must be finite.</param>
    /// <param name="centerY">The y coordinate of the center; must be finite.</param>
    /// <param name="radius">The radius; finite and not negative.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is not finite or the radius is negative.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a text object, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder Circle(double centerX, double centerY, double radius) =>
        Ellipse(centerX, centerY, radius, radius);

    /// <summary>
    ///     Strokes the path and ends it (<c>S</c>).
    /// </summary>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no path is being constructed, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder Stroke() => Paint("S");

    /// <summary>
    ///     Closes the current subpath, strokes the path, and ends it (<c>s</c>).
    /// </summary>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no path is being constructed, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder CloseAndStroke() => Paint("s");

    /// <summary>
    ///     Fills the path and ends it (<c>f</c> or <c>f*</c>).
    /// </summary>
    /// <param name="rule">The fill rule; nonzero winding by default.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not defined.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no path is being constructed, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder Fill(PdfFillRule rule = PdfFillRule.NonZeroWinding) => Paint(WithRule("f", rule));

    /// <summary>
    ///     Fills and then strokes the path and ends it (<c>B</c> or <c>B*</c>).
    /// </summary>
    /// <param name="rule">The fill rule; nonzero winding by default.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not defined.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no path is being constructed, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder FillAndStroke(PdfFillRule rule = PdfFillRule.NonZeroWinding) => Paint(WithRule("B", rule));

    /// <summary>
    ///     Closes the current subpath, fills and strokes the path, and ends it (<c>b</c> or <c>b*</c>).
    /// </summary>
    /// <param name="rule">The fill rule; nonzero winding by default.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not defined.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no path is being constructed, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder CloseFillAndStroke(PdfFillRule rule = PdfFillRule.NonZeroWinding) => Paint(WithRule("b", rule));

    /// <summary>
    ///     Ends the path without painting it (<c>n</c>), as used after <see cref="Clip"/> to clip without drawing.
    /// </summary>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no path is being constructed, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder EndPath() => Paint("n");

    /// <summary>
    ///     Intersects the clipping path with the current path (<c>W</c> or <c>W*</c>).
    /// </summary>
    /// <remarks>
    ///     The new clipping path takes effect after the painting operator that must follow, usually
    ///     <see cref="EndPath"/>. Clipping lasts until the graphics state is restored, so wrap it in
    ///     <see cref="SaveState"/> and <see cref="RestoreState"/>.
    /// </remarks>
    /// <param name="rule">The rule that decides the inside of the path; nonzero winding by default.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not defined.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no path is being constructed, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder Clip(PdfFillRule rule = PdfFillRule.NonZeroWinding)
    {
        var name = WithRule("W", rule);
        RequirePath(name);
        _writer.Operator(name);
        _object = GraphicsObject.ClipPending;
        return this;
    }

    /// <summary>
    ///     Appends the even-odd marker to an operator when the even-odd rule is chosen.
    /// </summary>
    /// <param name="name">The nonzero winding operator.</param>
    /// <param name="rule">The fill rule.</param>
    /// <returns>The operator, followed by <c>*</c> for the even-odd rule.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not defined.</exception>
    private static string WithRule(string name, PdfFillRule rule)
    {
        RequireDefined(rule);
        return rule == PdfFillRule.EvenOdd ? name + "*" : name;
    }

    /// <summary>
    ///     Throws unless a path can start or continue here: at page level or in a path.
    /// </summary>
    /// <param name="name">The operator, for the message.</param>
    /// <exception cref="InvalidOperationException">Thrown in a text object, after a clip, or after <see cref="Finish"/>.</exception>
    private void RequirePathStart(string name)
    {
        ThrowIfFinished();
        if (_object is not (GraphicsObject.PageLevel or GraphicsObject.Path))
        {
            throw NotAllowed(name);
        }
    }

    /// <summary>
    ///     Throws unless a path is being constructed (there is a current point).
    /// </summary>
    /// <param name="name">The operator, for the message.</param>
    /// <exception cref="InvalidOperationException">Thrown outside a path or after <see cref="Finish"/>.</exception>
    private void RequirePath(string name)
    {
        ThrowIfFinished();
        if (_object != GraphicsObject.Path)
        {
            throw NotAllowed(name);
        }
    }

    /// <summary>
    ///     Writes a path construction operator and enters the path object.
    /// </summary>
    /// <param name="name">The operator.</param>
    /// <param name="operands">The operands; already checked.</param>
    /// <returns>This builder.</returns>
    private PdfContentBuilder WritePath(string name, params ReadOnlySpan<double> operands)
    {
        _writer.Numbers(operands);
        _writer.Operator(name);
        _object = GraphicsObject.Path;
        return this;
    }

    /// <summary>
    ///     Writes a painting operator, which ends the path (and applies a pending clip).
    /// </summary>
    /// <param name="name">The operator.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown outside a path and clip, or after <see cref="Finish"/>.</exception>
    private PdfContentBuilder Paint(string name)
    {
        ThrowIfFinished();
        if (_object is not (GraphicsObject.Path or GraphicsObject.ClipPending))
        {
            throw NotAllowed(name);
        }

        // Every painting operator except the end-path operator puts marks on the page
        if (name != "n")
        {
            NoteDrawing();
        }

        _writer.Operator(name);
        _object = GraphicsObject.PageLevel;
        return this;
    }
}
