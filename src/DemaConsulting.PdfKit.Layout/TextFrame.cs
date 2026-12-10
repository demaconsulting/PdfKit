using System.Globalization;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A text direction frame: display space rotated so that its first axis runs along the text baseline.
/// </summary>
/// <remarks>
///     <para>
///         Layout analysis works in the frame of the text it groups, so the same algorithm handles horizontal,
///         rotated, and vertical text: in the frame, <c>u</c> runs along the baseline in the writing direction and
///         <c>v</c> runs across it towards the next line (downward for upright text). Display space is the page as it
///         is shown (origin at the top-left corner, y down), so a direction angle is measured in display degrees
///         clockwise from the positive x axis, in [0, 360).
///     </para>
///     <para>
///         The frame of a multiple of 90 degrees uses exact cosine and sine values, so the common upright and
///         quarter-turned frames convert coordinates without rounding error. Instances are immutable values and safe
///         to share between threads.
///     </para>
/// </remarks>
internal readonly record struct TextFrame
{
    /// <summary>
    ///     The number of degrees in a full turn, used to normalize angles into [0, 360).
    /// </summary>
    private const double FullTurn = 360.0;

    /// <summary>
    ///     The number of decimal digits angles are rounded to, so that floating-point noise such as 359.9999999999
    ///     cannot create a separate frame.
    /// </summary>
    private const int AngleDigits = 9;

    /// <summary>
    ///     Initializes a new instance of the <see cref="TextFrame"/> struct.
    /// </summary>
    /// <param name="angle">The normalized angle in degrees, in [0, 360).</param>
    /// <param name="cos">The cosine of the angle.</param>
    /// <param name="sin">The sine of the angle.</param>
    private TextFrame(double angle, double cos, double sin)
    {
        Angle = angle;
        Cos = cos;
        Sin = sin;
    }

    /// <summary>
    ///     Gets the frame of upright horizontal text (angle 0), whose coordinates equal display coordinates.
    /// </summary>
    public static TextFrame Horizontal { get; } = new(0.0, 1.0, 0.0);

    /// <summary>
    ///     Gets the direction of the frame's baseline axis in display degrees clockwise, in [0, 360).
    /// </summary>
    public double Angle { get; }

    /// <summary>
    ///     Gets the cosine of <see cref="Angle"/>.
    /// </summary>
    public double Cos { get; }

    /// <summary>
    ///     Gets the sine of <see cref="Angle"/>.
    /// </summary>
    public double Sin { get; }

    /// <summary>
    ///     Creates the frame of an exact angle.
    /// </summary>
    /// <remarks>
    ///     Angles outside [0, 360) are wrapped; multiples of 90 degrees get exact cosine and sine values.
    /// </remarks>
    /// <param name="degrees">The angle in display degrees clockwise; a non-finite value is treated as 0.</param>
    /// <returns>The frame.</returns>
    public static TextFrame FromAngle(double degrees)
    {
        // Normalize into [0, 360), rounding away floating-point noise first
        var angle = Normalize(degrees);

        // Use exact values for the axis-aligned frames so that upright and quarter-turned text keeps exact coordinates
        return angle switch
        {
            0.0 => Horizontal,
            90.0 => new TextFrame(90.0, 0.0, 1.0),
            180.0 => new TextFrame(180.0, -1.0, 0.0),
            270.0 => new TextFrame(270.0, 0.0, -1.0),
            _ => new TextFrame(angle, Math.Cos(angle * Math.PI / 180.0), Math.Sin(angle * Math.PI / 180.0)),
        };
    }

    /// <summary>
    ///     Creates the frame of a direction rounded to a direction tolerance, so that letters whose directions fall in
    ///     the same bucket of that width share one frame.
    /// </summary>
    /// <remarks>
    ///     The direction is rounded to the nearest multiple of <paramref name="tolerance"/>, so with the default
    ///     tolerance of 1 degree every direction in [359.5, 0.5) shares the upright frame. Buckets are fixed, so two
    ///     directions less than the tolerance apart can still fall in neighboring buckets and have different frames.
    /// </remarks>
    /// <param name="degrees">The direction in display degrees clockwise; a non-finite value is treated as 0.</param>
    /// <param name="tolerance">The bucket width in degrees; must be finite and greater than 0.</param>
    /// <returns>The frame of the bucket the direction falls in.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="tolerance"/> is not finite and positive.</exception>
    public static TextFrame FromDirection(double degrees, double tolerance)
    {
        // Reject a tolerance that cannot define buckets
        if (!double.IsFinite(tolerance) || tolerance <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance), tolerance, "The direction tolerance must be finite and greater than 0.");
        }

        // Round the normalized direction to the nearest bucket and wrap 360 back to 0
        var angle = Normalize(degrees);
        return FromAngle(Math.Round(angle / tolerance, MidpointRounding.AwayFromZero) * tolerance);
    }

    /// <summary>
    ///     Converts a display point into this frame.
    /// </summary>
    /// <param name="x">The display x coordinate.</param>
    /// <param name="y">The display y coordinate.</param>
    /// <returns>The coordinate <c>U</c> along the baseline and <c>V</c> across it.</returns>
    public (double U, double V) ToFrame(double x, double y) => ((x * Cos) + (y * Sin), (y * Cos) - (x * Sin));

    /// <summary>
    ///     Converts a frame point back into display space; the exact inverse of <see cref="ToFrame"/>.
    /// </summary>
    /// <param name="u">The coordinate along the baseline.</param>
    /// <param name="v">The coordinate across the baseline.</param>
    /// <returns>The display point.</returns>
    public (double X, double Y) ToDisplay(double u, double v) => ((u * Cos) - (v * Sin), (u * Sin) + (v * Cos));

    /// <summary>
    ///     Converts a frame box into the smallest display rectangle that holds it.
    /// </summary>
    /// <param name="u0">The start of the box along the baseline.</param>
    /// <param name="v0">The top of the box across the baseline.</param>
    /// <param name="u1">The end of the box along the baseline.</param>
    /// <param name="v1">The bottom of the box across the baseline.</param>
    /// <returns>The display rectangle holding the four corners of the box.</returns>
    public PdfDisplayRectangle ToDisplayRectangle(double u0, double v0, double u1, double v1)
    {
        // Map the four corners and take their bounding box
        var a = ToDisplay(u0, v0);
        var b = ToDisplay(u1, v0);
        var c = ToDisplay(u1, v1);
        var d = ToDisplay(u0, v1);
        var left = Math.Min(Math.Min(a.X, b.X), Math.Min(c.X, d.X));
        var top = Math.Min(Math.Min(a.Y, b.Y), Math.Min(c.Y, d.Y));
        var right = Math.Max(Math.Max(a.X, b.X), Math.Max(c.X, d.X));
        var bottom = Math.Max(Math.Max(a.Y, b.Y), Math.Max(c.Y, d.Y));
        return new PdfDisplayRectangle(left, top, right - left, bottom - top);
    }

    /// <summary>
    ///     Returns a readable form of the frame for diagnostics.
    /// </summary>
    /// <returns>The angle in degrees.</returns>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Angle}°");

    /// <summary>
    ///     Wraps an angle into [0, 360) after rounding away floating-point noise.
    /// </summary>
    /// <param name="degrees">The angle; a non-finite value is treated as 0.</param>
    /// <returns>The normalized angle.</returns>
    internal static double Normalize(double degrees)
    {
        // Treat a non-finite angle as upright rather than failing on a hostile letter
        if (!double.IsFinite(degrees))
        {
            return 0.0;
        }

        // Wrap into [0, 360), then round so that values a hair below 360 wrap to 0
        var angle = Math.Round(((degrees % FullTurn) + FullTurn) % FullTurn, AngleDigits);
        return angle >= FullTurn ? 0.0 : angle;
    }
}
