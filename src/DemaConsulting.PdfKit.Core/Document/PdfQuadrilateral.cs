using System.Globalization;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A four-cornered shape in page space: a rectangle after a transformation that may rotate, skew, or mirror it,
///     such as the box of a rotated glyph or the outline of a placed image.
/// </summary>
/// <remarks>
///     <para>
///         The corners are named after the rectangle they come from, before the transformation: for a glyph,
///         <see cref="BottomLeft"/> is at its origin on the descent line and <see cref="TopRight"/> at its advance on
///         the ascent line, wherever the transformation puts them. A <see cref="PdfRectangle"/> cannot keep that
///         orientation because it orders its corners; <see cref="GetBounds"/> gives the axis-aligned box.
///     </para>
///     <para>
///         An immutable value with value equality, thread-safe. Every coordinate is finite.
///     </para>
/// </remarks>
public readonly record struct PdfQuadrilateral
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfQuadrilateral"/> struct from its four corners.
    /// </summary>
    /// <param name="bottomLeft">The image of the rectangle's lower-left corner; must be finite.</param>
    /// <param name="bottomRight">The image of the rectangle's lower-right corner; must be finite.</param>
    /// <param name="topRight">The image of the rectangle's upper-right corner; must be finite.</param>
    /// <param name="topLeft">The image of the rectangle's upper-left corner; must be finite.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a coordinate is NaN or infinite.</exception>
    public PdfQuadrilateral((double X, double Y) bottomLeft, (double X, double Y) bottomRight, (double X, double Y) topRight, (double X, double Y) topLeft)
    {
        BottomLeft = RequireFinite(bottomLeft, nameof(bottomLeft));
        BottomRight = RequireFinite(bottomRight, nameof(bottomRight));
        TopRight = RequireFinite(topRight, nameof(topRight));
        TopLeft = RequireFinite(topLeft, nameof(topLeft));
    }

    /// <summary>
    ///     Gets the image of the rectangle's lower-left corner.
    /// </summary>
    public (double X, double Y) BottomLeft { get; }

    /// <summary>
    ///     Gets the image of the rectangle's lower-right corner.
    /// </summary>
    public (double X, double Y) BottomRight { get; }

    /// <summary>
    ///     Gets the image of the rectangle's upper-right corner.
    /// </summary>
    public (double X, double Y) TopRight { get; }

    /// <summary>
    ///     Gets the image of the rectangle's upper-left corner.
    /// </summary>
    public (double X, double Y) TopLeft { get; }

    /// <summary>
    ///     Creates the quadrilateral a rectangle becomes under a transformation.
    /// </summary>
    /// <param name="rectangle">The rectangle.</param>
    /// <param name="transform">The transformation.</param>
    /// <returns>The transformed corners.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a transformed coordinate is not finite.</exception>
    public static PdfQuadrilateral FromRectangle(PdfRectangle rectangle, PdfMatrix transform) =>
        TryCreate(transform, rectangle.Left, rectangle.Bottom, rectangle.Right, rectangle.Top, out var quadrilateral)
            ? quadrilateral
            : throw new ArgumentOutOfRangeException(nameof(transform), "The transformed rectangle has a coordinate that is not finite.");

    /// <summary>
    ///     Converts a rectangle to the quadrilateral with the same corners, so that a <see cref="PdfRectangle"/> can be
    ///     passed wherever a region is a quadrilateral (for example <see cref="PdfPageText.GetTextIn(PdfQuadrilateral, PdfOverlapRule)"/>).
    /// </summary>
    /// <param name="rectangle">The rectangle.</param>
    /// <returns>The quadrilateral of the rectangle; see <see cref="FromRectangle"/>.</returns>
    public static implicit operator PdfQuadrilateral(PdfRectangle rectangle) => FromRectangle(rectangle, PdfMatrix.Identity);

    /// <summary>
    ///     Gets the smallest axis-aligned rectangle that contains the four corners.
    /// </summary>
    /// <returns>The bounding rectangle.</returns>
    public PdfRectangle GetBounds() => new(
        Math.Min(Math.Min(BottomLeft.X, BottomRight.X), Math.Min(TopRight.X, TopLeft.X)),
        Math.Min(Math.Min(BottomLeft.Y, BottomRight.Y), Math.Min(TopRight.Y, TopLeft.Y)),
        Math.Max(Math.Max(BottomLeft.X, BottomRight.X), Math.Max(TopRight.X, TopLeft.X)),
        Math.Max(Math.Max(BottomLeft.Y, BottomRight.Y), Math.Max(TopRight.Y, TopLeft.Y)));

    /// <summary>
    ///     Describes the corners, for diagnostics.
    /// </summary>
    /// <returns>The corners from <see cref="BottomLeft"/> counterclockwise.</returns>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture,
        $"[({BottomLeft.X}, {BottomLeft.Y}) ({BottomRight.X}, {BottomRight.Y}) ({TopRight.X}, {TopRight.Y}) ({TopLeft.X}, {TopLeft.Y})]");

    /// <summary>
    ///     Creates the quadrilateral a rectangle given by its edges becomes under a transformation, without throwing.
    /// </summary>
    /// <remarks>
    ///     Content interpretation computes glyph and image outlines from untrusted numbers; this refuses results that
    ///     are not finite instead of throwing.
    /// </remarks>
    /// <param name="transform">The transformation.</param>
    /// <param name="left">The left edge.</param>
    /// <param name="bottom">The bottom edge.</param>
    /// <param name="right">The right edge.</param>
    /// <param name="top">The top edge.</param>
    /// <param name="quadrilateral">The transformed corners; the default value when out of range.</param>
    /// <returns><see langword="true"/> when every transformed coordinate is finite.</returns>
    internal static bool TryCreate(PdfMatrix transform, double left, double bottom, double right, double top, out PdfQuadrilateral quadrilateral)
    {
        var corners = new[]
        {
            transform.Transform(left, bottom),
            transform.Transform(right, bottom),
            transform.Transform(right, top),
            transform.Transform(left, top),
        };
        quadrilateral = default;
        if (corners.Any(corner => !double.IsFinite(corner.X) || !double.IsFinite(corner.Y)))
        {
            return false;
        }

        quadrilateral = new PdfQuadrilateral(corners[0], corners[1], corners[2], corners[3]);
        return true;
    }

    /// <summary>
    ///     Returns a corner after checking that it is finite.
    /// </summary>
    /// <param name="point">The corner.</param>
    /// <param name="name">The parameter name reported when it is not finite.</param>
    /// <returns>The corner.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a coordinate is NaN or infinite.</exception>
    private static (double X, double Y) RequireFinite((double X, double Y) point, string name) =>
        double.IsFinite(point.X) && double.IsFinite(point.Y)
            ? point
            : throw new ArgumentOutOfRangeException(name, point, "A corner coordinate must be a finite number.");
}
