namespace DemaConsulting.PdfKit;

/// <summary>
///     A PDF transformation matrix <c>[a b c d e f]</c>, which maps a point (x, y) to
///     (a·x + c·y + e, b·x + d·y + f).
/// </summary>
/// <remarks>
///     <para>
///         PDF writes the six numbers of a 3 × 3 affine matrix whose last column is always (0, 0, 1), and multiplies
///         row vectors from the left (ISO 32000-2 §8.3.4): a point is transformed by <c>[x y 1] × M</c>. The matrix
///         is the operand of the <c>cm</c> and <c>Tm</c> operators and the <c>/Matrix</c> of a form XObject.
///     </para>
///     <para>
///         The type is an immutable value with value equality and is thread-safe. Every element must be finite;
///         the default value has all elements zero, which maps every point to the origin, so use
///         <see cref="Identity"/> for "no transformation".
///     </para>
/// </remarks>
public readonly record struct PdfMatrix
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfMatrix"/> struct from its six elements.
    /// </summary>
    /// <param name="a">The horizontal scaling element; must be finite.</param>
    /// <param name="b">The rotation (shear) element that adds x to y; must be finite.</param>
    /// <param name="c">The rotation (shear) element that adds y to x; must be finite.</param>
    /// <param name="d">The vertical scaling element; must be finite.</param>
    /// <param name="e">The horizontal translation; must be finite.</param>
    /// <param name="f">The vertical translation; must be finite.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an element is NaN or infinite.</exception>
    public PdfMatrix(double a, double b, double c, double d, double e, double f)
    {
        // A non-finite element cannot be written as a PDF number, so it is refused here rather than at output
        A = RequireFinite(a, nameof(a));
        B = RequireFinite(b, nameof(b));
        C = RequireFinite(c, nameof(c));
        D = RequireFinite(d, nameof(d));
        E = RequireFinite(e, nameof(e));
        F = RequireFinite(f, nameof(f));
    }

    /// <summary>
    ///     Gets the identity matrix <c>[1 0 0 1 0 0]</c>, which leaves every point unchanged.
    /// </summary>
    public static PdfMatrix Identity { get; } = new(1, 0, 0, 1, 0, 0);

    /// <summary>
    ///     Gets element <c>a</c>: the horizontal scaling.
    /// </summary>
    public double A { get; }

    /// <summary>
    ///     Gets element <c>b</c>, which adds a multiple of x to y (rotation and shear).
    /// </summary>
    public double B { get; }

    /// <summary>
    ///     Gets element <c>c</c>, which adds a multiple of y to x (rotation and shear).
    /// </summary>
    public double C { get; }

    /// <summary>
    ///     Gets element <c>d</c>: the vertical scaling.
    /// </summary>
    public double D { get; }

    /// <summary>
    ///     Gets element <c>e</c>: the horizontal translation.
    /// </summary>
    public double E { get; }

    /// <summary>
    ///     Gets element <c>f</c>: the vertical translation.
    /// </summary>
    public double F { get; }

    /// <summary>
    ///     Creates a matrix that moves points by an offset.
    /// </summary>
    /// <param name="tx">The horizontal offset; must be finite.</param>
    /// <param name="ty">The vertical offset; must be finite.</param>
    /// <returns>The matrix <c>[1 0 0 1 tx ty]</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an offset is NaN or infinite.</exception>
    public static PdfMatrix Translation(double tx, double ty) => new(1, 0, 0, 1, tx, ty);

    /// <summary>
    ///     Creates a matrix that scales points about the origin.
    /// </summary>
    /// <param name="sx">The horizontal factor; must be finite.</param>
    /// <param name="sy">The vertical factor; must be finite.</param>
    /// <returns>The matrix <c>[sx 0 0 sy 0 0]</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a factor is NaN or infinite.</exception>
    public static PdfMatrix Scaling(double sx, double sy) => new(sx, 0, 0, sy, 0, 0);

    /// <summary>
    ///     Creates a matrix that rotates points counterclockwise about the origin.
    /// </summary>
    /// <remarks>
    ///     Multiples of 90 degrees produce exact elements (0, 1, or −1) instead of the rounding errors of the sine and
    ///     cosine functions, so rotated pages and labels are written with clean numbers.
    /// </remarks>
    /// <param name="degrees">The angle in degrees, counterclockwise; must be finite.</param>
    /// <returns>The matrix <c>[cos sin −sin cos 0 0]</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="degrees"/> is NaN or infinite.</exception>
    public static PdfMatrix Rotation(double degrees)
    {
        RequireFinite(degrees, nameof(degrees));

        // Quarter turns are exact; any other angle uses the trigonometric functions
        var normalized = degrees % 360;
        if (normalized < 0)
        {
            normalized += 360;
        }

        var (cos, sin) = normalized switch
        {
            0 => (1.0, 0.0),
            90 => (0.0, 1.0),
            180 => (-1.0, 0.0),
            270 => (0.0, -1.0),
            _ => (Math.Cos(degrees * Math.PI / 180), Math.Sin(degrees * Math.PI / 180)),
        };
        return new PdfMatrix(cos, sin, -sin, cos, 0, 0);
    }

    /// <summary>
    ///     Multiplies this matrix by another: the result applies this matrix first and then <paramref name="other"/>.
    /// </summary>
    /// <remarks>
    ///     With PDF's row-vector convention, <c>p × (this × other)</c> equals <c>(p × this) × other</c>. The
    ///     <c>cm</c> operator replaces the current transformation matrix CTM with <c>M × CTM</c>, so
    ///     <c>m.Multiply(ctm)</c> computes the matrix in effect after <c>m cm</c>. Pure and thread-safe.
    /// </remarks>
    /// <param name="other">The matrix applied second.</param>
    /// <returns>The product.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the product overflows to an infinite element.</exception>
    public PdfMatrix Multiply(PdfMatrix other) => new(
        (A * other.A) + (B * other.C),
        (A * other.B) + (B * other.D),
        (C * other.A) + (D * other.C),
        (C * other.B) + (D * other.D),
        (E * other.A) + (F * other.C) + other.E,
        (E * other.B) + (F * other.D) + other.F);

    /// <summary>
    ///     Computes the inverse of this matrix, the transformation that undoes it.
    /// </summary>
    /// <remarks>
    ///     Lets a caller map display-space coordinates back to page space with the inverse of
    ///     <see cref="PdfPage.DisplayTransform"/>. A matrix that squashes the plane onto a line or a point (zero
    ///     determinant) has no inverse. Pure and thread-safe.
    /// </remarks>
    /// <param name="inverse">The inverse; <see cref="Identity"/> when the matrix cannot be inverted.</param>
    /// <returns><see langword="true"/> when the matrix has an inverse with finite elements.</returns>
    public bool TryInvert(out PdfMatrix inverse)
    {
        inverse = Identity;
        var determinant = (A * D) - (B * C);
        // An exactly singular matrix (zero determinant) has no inverse
        if (!double.IsFinite(determinant) || determinant is 0.0)
        {
            return false;
        }

        var (a, b, c, d) = (D / determinant, -B / determinant, -C / determinant, A / determinant);
        var (e, f) = (((C * F) - (D * E)) / determinant, ((B * E) - (A * F)) / determinant);
        if (!double.IsFinite(a) || !double.IsFinite(b) || !double.IsFinite(c) || !double.IsFinite(d) || !double.IsFinite(e) || !double.IsFinite(f))
        {
            return false;
        }

        inverse = new PdfMatrix(a, b, c, d, e, f);
        return true;
    }

    /// <summary>
    ///     Transforms a point by this matrix.
    /// </summary>
    /// <remarks>
    ///     Lets layout code compute where content drawn under a transformation lands, for example the corners of a
    ///     rotated label. Pure and thread-safe.
    /// </remarks>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <returns>The transformed point (a·x + c·y + e, b·x + d·y + f).</returns>
    public (double X, double Y) Transform(double x, double y) =>
        ((A * x) + (C * y) + E, (B * x) + (D * y) + F);

    /// <summary>
    ///     Returns the matrix as PDF writes it, for diagnostics.
    /// </summary>
    /// <returns>The elements in the form <c>[a b c d e f]</c>, in invariant culture.</returns>
    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"[{A} {B} {C} {D} {E} {F}]");

    /// <summary>
    ///     Returns a value after checking that it is finite.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="name">The parameter name reported when the value is not finite.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="value"/> is NaN or infinite.</exception>
    private static double RequireFinite(double value, string name) =>
        double.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "A matrix element must be a finite number.");
}
