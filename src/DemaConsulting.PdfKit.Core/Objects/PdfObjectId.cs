using System.Globalization;

namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     The identity of an indirect PDF object: its object number and generation number.
/// </summary>
/// <remarks>
///     Indirect objects are addressed by this pair (ISO 32000-2 §7.3.10). It is a value type with value
///     equality so that it can key caches and visited sets without allocation. The default value
///     (<c>0 0</c>) is valid and denotes the head of the free list, which never holds an object. Instances
///     are immutable and thread-safe.
/// </remarks>
public readonly record struct PdfObjectId
{
    /// <summary>
    ///     The largest generation number PDF allows (ISO 32000-2 §7.5.4).
    /// </summary>
    public const int MaxGeneration = 65535;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfObjectId"/> struct.
    /// </summary>
    /// <param name="number">The object number; must not be negative.</param>
    /// <param name="generation">The generation number; must be between 0 and <see cref="MaxGeneration"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="number"/> is negative, or <paramref name="generation"/> is outside
    ///     0 to <see cref="MaxGeneration"/>.
    /// </exception>
    public PdfObjectId(int number, int generation)
    {
        // Reject identities that cannot appear in a PDF cross-reference table
        ArgumentOutOfRangeException.ThrowIfNegative(number);
        ArgumentOutOfRangeException.ThrowIfNegative(generation);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(generation, MaxGeneration);

        Number = number;
        Generation = generation;
    }

    /// <summary>
    ///     Gets the object number.
    /// </summary>
    public int Number { get; }

    /// <summary>
    ///     Gets the generation number.
    /// </summary>
    public int Generation { get; }

    /// <summary>
    ///     Returns the identity as PDF writes it in an object header, for diagnostics.
    /// </summary>
    /// <returns>The object number and generation number separated by a space, for example <c>12 0</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Number} {Generation}");
}
