using System.Globalization;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A rectangle in default user space units (1/72 inch), such as a page's media box or crop box.
/// </summary>
/// <remarks>
///     PDF writes a rectangle as an array of two opposite corners, <c>[llx lly urx ury]</c>, but does not require
///     a particular pair of corners (ISO 32000-2 §7.9.5). The rectangle is therefore normalized on construction:
///     <see cref="Left"/> and <see cref="Bottom"/> are the smaller coordinates and <see cref="Right"/> and
///     <see cref="Top"/> the larger, so <see cref="Width"/> and <see cref="Height"/> are never negative. The type
///     is an immutable value and thread-safe.
/// </remarks>
public readonly record struct PdfRectangle
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfRectangle"/> struct from two opposite corners.
    /// </summary>
    /// <param name="left">The x coordinate of one corner; must be finite.</param>
    /// <param name="bottom">The y coordinate of the same corner; must be finite.</param>
    /// <param name="right">The x coordinate of the opposite corner; must be finite.</param>
    /// <param name="top">The y coordinate of the opposite corner; must be finite.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a coordinate is NaN or infinite.</exception>
    public PdfRectangle(double left, double bottom, double right, double top)
    {
        // Reject coordinates that cannot describe a region, then order each pair
        ThrowIfNotFinite(left, nameof(left));
        ThrowIfNotFinite(bottom, nameof(bottom));
        ThrowIfNotFinite(right, nameof(right));
        ThrowIfNotFinite(top, nameof(top));
        Left = Math.Min(left, right);
        Right = Math.Max(left, right);
        Bottom = Math.Min(bottom, top);
        Top = Math.Max(bottom, top);
    }

    /// <summary>
    ///     Creates a rectangle from its lower-left corner and its size.
    /// </summary>
    /// <remarks>
    ///     This is the same shape as <see cref="PdfContentBuilder.Rectangle(double, double, double, double)"/> and
    ///     <see cref="PdfDisplayRectangle"/> take (<c>x, y, width, height</c>), where the constructor takes the four
    ///     edges. A negative width or height extends the rectangle to the left or down, like the constructor orders
    ///     its edges.
    /// </remarks>
    /// <param name="x">The x coordinate of the corner; must be finite.</param>
    /// <param name="y">The y coordinate of the corner; must be finite.</param>
    /// <param name="width">The width; must be finite.</param>
    /// <param name="height">The height; must be finite.</param>
    /// <returns>The rectangle.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is NaN or infinite.</exception>
    public static PdfRectangle FromSize(double x, double y, double width, double height)
    {
        ThrowIfNotFinite(x, nameof(x));
        ThrowIfNotFinite(y, nameof(y));
        ThrowIfNotFinite(width, nameof(width));
        ThrowIfNotFinite(height, nameof(height));
        return new PdfRectangle(x, y, x + width, y + height);
    }

    /// <summary>
    ///     Gets the smaller x coordinate.
    /// </summary>
    public double Left { get; }

    /// <summary>
    ///     Gets the smaller y coordinate.
    /// </summary>
    public double Bottom { get; }

    /// <summary>
    ///     Gets the larger x coordinate.
    /// </summary>
    public double Right { get; }

    /// <summary>
    ///     Gets the larger y coordinate.
    /// </summary>
    public double Top { get; }

    /// <summary>
    ///     Gets the width, <see cref="Right"/> minus <see cref="Left"/>; never negative.
    /// </summary>
    public double Width => Right - Left;

    /// <summary>
    ///     Gets the height, <see cref="Top"/> minus <see cref="Bottom"/>; never negative.
    /// </summary>
    public double Height => Top - Bottom;

    /// <summary>
    ///     Returns the rectangle as PDF writes it, for diagnostics.
    /// </summary>
    /// <returns>The coordinates in the form <c>[left bottom right top]</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"[{Left} {Bottom} {Right} {Top}]");

    /// <summary>
    ///     Reads a rectangle from a PDF array of four numbers.
    /// </summary>
    /// <remarks>
    ///     The value and its elements may be indirect references. Anything other than an array of exactly four
    ///     numbers is rejected, so the caller can fall back to the inherited or default rectangle.
    /// </remarks>
    /// <param name="value">The value of the rectangle entry; may be null.</param>
    /// <param name="resolver">The resolver for indirect references; must not be null.</param>
    /// <param name="rectangle">The normalized rectangle; the default value when the value is not a rectangle.</param>
    /// <returns><see langword="true"/> when the value is a valid rectangle.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resolver"/> is null.</exception>
    /// <exception cref="PdfFormatException">Thrown when resolving a reference fails.</exception>
    internal static bool TryRead(PdfObject? value, IPdfObjectResolver resolver, out PdfRectangle rectangle)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        rectangle = default;

        // Require an array of four numbers, following references
        if (resolver.Resolve(value) is not PdfArray { Count: 4 } array)
        {
            return false;
        }

        Span<double> coordinates = stackalloc double[4];
        for (var index = 0; index < 4; index++)
        {
            if (resolver.Resolve(array[index]) is not PdfNumber number)
            {
                return false;
            }

            coordinates[index] = number.ToDouble();
        }

        rectangle = new PdfRectangle(coordinates[0], coordinates[1], coordinates[2], coordinates[3]);
        return true;
    }

    /// <summary>
    ///     Computes the overlap of this rectangle with another.
    /// </summary>
    /// <param name="other">The other rectangle.</param>
    /// <returns>The overlap, or <see langword="null"/> when the rectangles do not overlap in a region.</returns>
    internal PdfRectangle? Intersect(PdfRectangle other)
    {
        var left = Math.Max(Left, other.Left);
        var bottom = Math.Max(Bottom, other.Bottom);
        var right = Math.Min(Right, other.Right);
        var top = Math.Min(Top, other.Top);
        return left < right && bottom < top ? new PdfRectangle(left, bottom, right, top) : null;
    }

    /// <summary>
    ///     Writes the rectangle as a PDF array <c>[left bottom right top]</c>.
    /// </summary>
    /// <remarks>
    ///     Whole coordinates are written as integers, which every reader accepts and which keeps saved files
    ///     compact; other coordinates are written as reals.
    /// </remarks>
    /// <returns>A new array of four numbers.</returns>
    internal PdfArray ToPdfArray() => [Number(Left), Number(Bottom), Number(Right), Number(Top)];

    /// <summary>
    ///     Creates the PDF number for a coordinate: an integer when the coordinate is whole, otherwise a real.
    /// </summary>
    /// <param name="value">The finite coordinate.</param>
    /// <returns>The number object.</returns>
    private static PdfNumber Number(double value) =>
        double.IsInteger(value) && Math.Abs(value) < 1e15 ? new PdfInteger((long)value) : new PdfReal(value);

    /// <summary>
    ///     Throws when a coordinate is not a finite number.
    /// </summary>
    /// <param name="value">The coordinate.</param>
    /// <param name="name">The parameter name to report.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="value"/> is NaN or infinite.</exception>
    private static void ThrowIfNotFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(name, value, "A rectangle coordinate must be a finite number.");
        }
    }
}
