using System.Globalization;

namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     A PDF integer object.
/// </summary>
/// <remarks>
///     The value is held as a 64-bit integer so that byte offsets and lengths of large files are represented
///     exactly. Instances are immutable and thread-safe.
/// </remarks>
public sealed class PdfInteger : PdfNumber
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfInteger"/> class.
    /// </summary>
    /// <param name="value">The integer value; any 64-bit value is accepted.</param>
    public PdfInteger(long value)
    {
        Value = value;
    }

    /// <summary>
    ///     Gets the integer value.
    /// </summary>
    public long Value { get; }

    /// <inheritdoc />
    public override double ToDouble() => Value;

    /// <summary>
    ///     Returns the value in PDF syntax (invariant culture).
    /// </summary>
    /// <returns>The decimal digits of the value, with a leading minus sign when negative.</returns>
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
