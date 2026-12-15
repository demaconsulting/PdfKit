using System.Globalization;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A point, or a displacement, in a two-dimensional space of the library: a position on a page, a corner of a
///     shape, the origin or advance of a glyph, or the offset of a glyph in a shaped run.
/// </summary>
/// <remarks>
///     <para>
///         The coordinate system and the unit are those of the member that returns the point: points (1/72 inch) in
///         default user space, or in display space after rotation and <c>UserUnit</c>, for positions on a page; glyph
///         space units (1/1000 em) for the offsets of a <see cref="PdfGlyphRun"/>. A positive <see cref="X"/> is to the
///         right; the direction of a positive <see cref="Y"/> is the one of the space (up in page space, down in
///         display space).
///     </para>
///     <para>
///         A point converts implicitly from and to the tuple <c>(double X, double Y)</c>, so that code that builds a
///         tuple or names the tuple type keeps compiling; deconstruction (<c>var (x, y) = point;</c>) works as for any
///         positional record. Nothing is checked here; the members that accept a point say what they require. An
///         immutable value with value equality, thread-safe; the default value is the origin of the space.
///     </para>
/// </remarks>
/// <param name="X">The horizontal coordinate.</param>
/// <param name="Y">The vertical coordinate.</param>
public readonly record struct PdfPoint(double X, double Y)
{
    /// <summary>
    ///     Converts a tuple of two coordinates to a point.
    /// </summary>
    /// <param name="point">The tuple.</param>
    /// <returns>The point.</returns>
    public static implicit operator PdfPoint((double X, double Y) point) => new(point.X, point.Y);

    /// <summary>
    ///     Converts a point to a tuple of two coordinates.
    /// </summary>
    /// <param name="point">The point.</param>
    /// <returns>The tuple.</returns>
    public static implicit operator (double X, double Y)(PdfPoint point) => (point.X, point.Y);

    /// <summary>
    ///     Converts a tuple of two coordinates to a point.
    /// </summary>
    /// <param name="point">The tuple.</param>
    /// <returns>The point.</returns>
    public static PdfPoint FromTuple((double X, double Y) point) => new(point.X, point.Y);

    /// <summary>
    ///     Converts the point to a tuple of two coordinates.
    /// </summary>
    /// <returns>The tuple.</returns>
    public (double X, double Y) ToTuple() => (X, Y);

    /// <summary>
    ///     Returns the point as <c>(X, Y)</c> with the invariant culture.
    /// </summary>
    /// <returns>The text.</returns>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"({X}, {Y})");
}
