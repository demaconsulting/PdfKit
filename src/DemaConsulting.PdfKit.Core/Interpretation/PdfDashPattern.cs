namespace DemaConsulting.PdfKit;

/// <summary>
///     The dash pattern of stroked lines (ISO 32000-2 §8.4.3.6): the operands of the <c>d</c> operator or the
///     <c>/D</c> entry of a graphics state parameter dictionary.
/// </summary>
/// <remarks>
///     The lengths alternate between dashes and gaps, in user space units; an empty list draws solid lines. The values
///     are reported as the content states them, without checking that they are positive. Immutable and thread-safe.
/// </remarks>
public sealed record PdfDashPattern
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfDashPattern"/> class.
    /// </summary>
    /// <param name="lengths">The dash and gap lengths; must not be null. The values are copied.</param>
    /// <param name="phase">The distance into the pattern at which the dash starts.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="lengths"/> is null.</exception>
    public PdfDashPattern(IEnumerable<double> lengths, double phase)
    {
        ArgumentNullException.ThrowIfNull(lengths);
        Lengths = Array.AsReadOnly(lengths.ToArray());
        Phase = phase;
    }

    /// <summary>
    ///     Gets the solid pattern <c>[] 0</c>, the initial value.
    /// </summary>
    public static PdfDashPattern Solid { get; } = new([], 0);

    /// <summary>
    ///     Gets the alternating dash and gap lengths; empty for solid lines.
    /// </summary>
    public IReadOnlyList<double> Lengths { get; }

    /// <summary>
    ///     Gets the dash phase: the distance into the pattern at which a stroke starts.
    /// </summary>
    public double Phase { get; }

    /// <summary>
    ///     Gets a value indicating whether the pattern draws solid lines (no lengths).
    /// </summary>
    public bool IsSolid => Lengths.Count == 0;

    /// <summary>
    ///     Returns the pattern as content writes it, for diagnostics.
    /// </summary>
    /// <returns>For example <c>[3 2] 0</c>.</returns>
    public override string ToString() =>
        string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"[{string.Join(' ', Lengths.Select(length => length.ToString(System.Globalization.CultureInfo.InvariantCulture)))}] {Phase}");

    /// <summary>
    ///     Compares the pattern with another by value.
    /// </summary>
    /// <param name="other">The other pattern, or null.</param>
    /// <returns><see langword="true"/> when both have the same lengths in the same order and the same phase.</returns>
    public bool Equals(PdfDashPattern? other) =>
        other is not null && BitConverter.DoubleToInt64Bits(Phase) == BitConverter.DoubleToInt64Bits(other.Phase) && Lengths.SequenceEqual(other.Lengths);

    /// <summary>
    ///     Computes a hash code consistent with <see cref="Equals(PdfDashPattern)"/>.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Phase);
        foreach (var length in Lengths)
        {
            hash.Add(length);
        }

        return hash.ToHashCode();
    }
}
