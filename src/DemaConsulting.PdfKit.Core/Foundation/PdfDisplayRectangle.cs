using System.Globalization;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An axis-aligned rectangle in a page's display space: the space of the page as a viewer shows it, with the
///     origin at the top-left corner of the visible page, x to the right, and y downward.
/// </summary>
/// <remarks>
///     <para>
///         Display space is what screen and image coordinates use, so extraction results expressed in it can be drawn
///         over a rendering of the page or compared with the output of other tools without knowing how the page is
///         cropped or rotated. <see cref="PdfPage.DisplayTransform"/> maps page space into it, accounting for the crop
///         box and <c>/Rotate</c>; <see cref="PdfPage.ToDisplay(PdfQuadrilateral)"/> gives the display rectangle of a
///         page-space shape (a <see cref="PdfRectangle"/> can be passed directly through its implicit conversion to
///         <see cref="PdfQuadrilateral"/>). Units are
///         the page's default user space units (1/72 inch, before <c>/UserUnit</c>; see
///         <see cref="PdfPage.UserUnit"/> and <see cref="PdfPage.GetDisplayTransform(bool)"/> for the scaled variant).
///     </para>
///     <para>
///         A <see cref="PdfRectangle"/> cannot hold such a rectangle because it orders its corners for a y-up space;
///         this type keeps the top-left corner and the size instead. An immutable value with value equality,
///         thread-safe. Every value is finite and the size is never negative.
///     </para>
/// </remarks>
public readonly record struct PdfDisplayRectangle
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfDisplayRectangle"/> struct from its top-left corner and size.
    /// </summary>
    /// <param name="x">The distance of the left edge from the left of the displayed page; must be finite.</param>
    /// <param name="y">The distance of the top edge from the top of the displayed page; must be finite.</param>
    /// <param name="width">The width; must be finite and not negative.</param>
    /// <param name="height">The height; must be finite and not negative.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when a value is NaN or infinite, or when <paramref name="width"/> or <paramref name="height"/> is
    ///     negative.
    /// </exception>
    public PdfDisplayRectangle(double x, double y, double width, double height)
    {
        // Reject values that cannot describe a region, then keep them as given
        X = RequireFinite(x, nameof(x));
        Y = RequireFinite(y, nameof(y));
        Width = RequireSize(width, nameof(width));
        Height = RequireSize(height, nameof(height));
    }

    /// <summary>
    ///     Gets the x coordinate of the left edge.
    /// </summary>
    public double X { get; }

    /// <summary>
    ///     Gets the y coordinate of the top edge (y grows downward).
    /// </summary>
    public double Y { get; }

    /// <summary>
    ///     Gets the width; never negative.
    /// </summary>
    public double Width { get; }

    /// <summary>
    ///     Gets the height; never negative.
    /// </summary>
    public double Height { get; }

    /// <summary>
    ///     Gets the x coordinate of the right edge, <see cref="X"/> plus <see cref="Width"/>.
    /// </summary>
    public double Right => X + Width;

    /// <summary>
    ///     Gets the y coordinate of the bottom edge, <see cref="Y"/> plus <see cref="Height"/>.
    /// </summary>
    public double Bottom => Y + Height;

    /// <summary>
    ///     Describes the rectangle, for diagnostics.
    /// </summary>
    /// <returns>The values in the form <c>{x y width height}</c>, in invariant culture.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{{{X} {Y} {Width} {Height}}}");

    /// <summary>
    ///     Creates the smallest display rectangle that contains a quadrilateral mapped by a transformation, without
    ///     throwing.
    /// </summary>
    /// <remarks>
    ///     Extraction maps glyph boxes and image outlines computed from untrusted numbers; this refuses results that
    ///     are not finite instead of throwing.
    /// </remarks>
    /// <param name="transform">The transformation, normally a page's display transformation.</param>
    /// <param name="quadrilateral">The quadrilateral.</param>
    /// <param name="rectangle">The bounding rectangle; the default value when a coordinate is not finite.</param>
    /// <returns><see langword="true"/> when every transformed coordinate is finite.</returns>
    internal static bool TryCreate(PdfMatrix transform, PdfQuadrilateral quadrilateral, out PdfDisplayRectangle rectangle)
    {
        var corners = new[]
        {
            transform.Transform(quadrilateral.BottomLeft.X, quadrilateral.BottomLeft.Y),
            transform.Transform(quadrilateral.BottomRight.X, quadrilateral.BottomRight.Y),
            transform.Transform(quadrilateral.TopRight.X, quadrilateral.TopRight.Y),
            transform.Transform(quadrilateral.TopLeft.X, quadrilateral.TopLeft.Y),
        };
        rectangle = default;
        if (corners.Any(corner => !double.IsFinite(corner.X) || !double.IsFinite(corner.Y)))
        {
            return false;
        }

        // The size of a box spanning nearly the whole range of doubles overflows; refuse it too
        var xs = corners.Select(corner => corner.X).ToArray();
        var ys = corners.Select(corner => corner.Y).ToArray();
        if (!double.IsFinite(xs.Max() - xs.Min()) || !double.IsFinite(ys.Max() - ys.Min()))
        {
            return false;
        }

        rectangle = FromPoints(corners[0], corners[1], corners[2], corners[3]);
        return true;
    }

    /// <summary>
    ///     Creates the smallest display rectangle that contains four points.
    /// </summary>
    /// <param name="first">The first point.</param>
    /// <param name="second">The second point.</param>
    /// <param name="third">The third point.</param>
    /// <param name="fourth">The fourth point.</param>
    /// <returns>The bounding rectangle.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a coordinate is not finite.</exception>
    internal static PdfDisplayRectangle FromPoints(
        PdfPoint first,
        PdfPoint second,
        PdfPoint third,
        PdfPoint fourth)
    {
        var left = Math.Min(Math.Min(first.X, second.X), Math.Min(third.X, fourth.X));
        var top = Math.Min(Math.Min(first.Y, second.Y), Math.Min(third.Y, fourth.Y));
        var right = Math.Max(Math.Max(first.X, second.X), Math.Max(third.X, fourth.X));
        var bottom = Math.Max(Math.Max(first.Y, second.Y), Math.Max(third.Y, fourth.Y));
        return new PdfDisplayRectangle(left, top, right - left, bottom - top);
    }

    /// <summary>
    ///     Returns a coordinate after checking that it is finite.
    /// </summary>
    /// <param name="value">The coordinate.</param>
    /// <param name="name">The parameter name reported when it is not finite.</param>
    /// <returns>The coordinate.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is NaN or infinite.</exception>
    private static double RequireFinite(double value, string name) =>
        double.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "A display rectangle coordinate must be a finite number.");

    /// <summary>
    ///     Returns a size after checking that it is finite and not negative.
    /// </summary>
    /// <param name="value">The size.</param>
    /// <param name="name">The parameter name reported when it is invalid.</param>
    /// <returns>The size.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is NaN, infinite, or negative.</exception>
    private static double RequireSize(double value, string name) =>
        double.IsFinite(value) && value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "A display rectangle size must be a finite number that is not negative.");
}
