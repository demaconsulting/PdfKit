namespace DemaConsulting.PdfKit;

/// <summary>
///     A path built by content (ISO 32000-2 §8.5.2): its segments in page space, ready to be painted or used for
///     clipping.
/// </summary>
/// <remarks>
///     <para>
///         The interpreter transforms every point by the current transformation matrix as the path is built, so a
///         device receives geometry in one space, whatever <c>cm</c> operators and form matrices preceded it. The
///         shorthand curves <c>v</c> and <c>y</c> are reported as full curves with their implied control point.
///     </para>
///     <para>
///         Immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class PdfPath
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfPath"/> class.
    /// </summary>
    /// <param name="segments">The segments in order; must not be null. The list is copied.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="segments"/> is null.</exception>
    public PdfPath(IEnumerable<PdfPathSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        Segments = Array.AsReadOnly(segments.ToArray());
    }

    /// <summary>
    ///     Gets the empty path.
    /// </summary>
    public static PdfPath Empty { get; } = new([]);

    /// <summary>
    ///     Gets the segments in the order they were built.
    /// </summary>
    public IReadOnlyList<PdfPathSegment> Segments { get; }

    /// <summary>
    ///     Gets a value indicating whether the path has no segments.
    /// </summary>
    public bool IsEmpty => Segments.Count == 0;

    /// <summary>
    ///     Computes the bounding box of every point of the path, control points included.
    /// </summary>
    /// <remarks>
    ///     Including the control points makes the box contain every curve (a Bézier curve lies within the hull of its
    ///     points), so it may be larger than the curve itself. Line widths are not added.
    /// </remarks>
    /// <returns>The box, or null when the path has no points.</returns>
    public PdfRectangle? GetBounds()
    {
        var left = double.PositiveInfinity;
        var bottom = double.PositiveInfinity;
        var right = double.NegativeInfinity;
        var top = double.NegativeInfinity;
        foreach (var segment in Segments)
        {
            for (var index = 0; index < segment.PointCount; index++)
            {
                var (x, y) = segment.GetPoint(index);
                left = Math.Min(left, x);
                bottom = Math.Min(bottom, y);
                right = Math.Max(right, x);
                top = Math.Max(top, y);
            }
        }

        return double.IsFinite(left) ? new PdfRectangle(left, bottom, right, top) : null;
    }

    /// <summary>
    ///     Describes the path, for diagnostics.
    /// </summary>
    /// <returns>The segments separated by semicolons.</returns>
    public override string ToString() => string.Join("; ", Segments);
}
