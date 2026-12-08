namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     A PDF numeric object: the common base of <see cref="PdfInteger"/> and <see cref="PdfReal"/>.
/// </summary>
/// <remarks>
///     Many PDF entries accept either an integer or a real (for example the coordinates of a rectangle), so
///     callers that only need the magnitude can read <see cref="ToDouble"/> without testing the concrete
///     type. Numbers are immutable and thread-safe.
/// </remarks>
public abstract class PdfNumber : PdfObject
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfNumber"/> class.
    /// </summary>
    /// <remarks>
    ///     <c>private protected</c> keeps the numeric types closed to this assembly.
    /// </remarks>
    private protected PdfNumber()
    {
    }

    /// <summary>
    ///     Returns the value as a double-precision number.
    /// </summary>
    /// <returns>
    ///     The value; an integer larger than 2^53 in magnitude is rounded to the nearest representable double.
    /// </returns>
    public abstract double ToDouble();
}
