using System.Globalization;

namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     A PDF real (fractional) number object.
/// </summary>
/// <remarks>
///     PDF has no syntax for not-a-number or infinity, so only finite values are accepted; this guarantees
///     that every <see cref="PdfReal"/> can be written back to a file. Instances are immutable and
///     thread-safe.
/// </remarks>
public sealed class PdfReal : PdfNumber
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfReal"/> class.
    /// </summary>
    /// <param name="value">The real value; must be finite.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="value"/> is not a number or an infinity.
    /// </exception>
    public PdfReal(double value)
    {
        // Reject values that have no PDF representation
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "A PDF real number must be finite.");
        }

        Value = value;
    }

    /// <summary>
    ///     Gets the real value.
    /// </summary>
    public double Value { get; }

    /// <inheritdoc />
    public override double ToDouble() => Value;

    /// <summary>
    ///     Returns the value as text (invariant culture) for diagnostics.
    /// </summary>
    /// <returns>The shortest text that round-trips the value.</returns>
    public override string ToString() => Value.ToString("R", CultureInfo.InvariantCulture);
}
