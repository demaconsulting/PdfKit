using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An indexed color space (<c>[/Indexed base highValue lookup]</c>, ISO 32000-2 §8.6.6.3): samples are indexes into a
///     palette of colors of a base color space.
/// </summary>
/// <remarks>
///     Immutable. The palette is read when the color space is read: a string gives its bytes, a stream its bytes
///     decoded through its filters (an unreadable stream gives an empty <see cref="Lookup"/>). A palette holds
///     <c>(HighValue + 1) × Base.ComponentCount</c> bytes when it is complete; PdfKit does not pad or truncate it.
/// </remarks>
public sealed class PdfIndexedColorSpace : PdfColorSpaceInfo
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfIndexedColorSpace"/> class.
    /// </summary>
    /// <param name="definition">The color space array.</param>
    /// <param name="baseSpace">The base color space.</param>
    /// <param name="highValue">The highest index.</param>
    /// <param name="lookup">The palette bytes.</param>
    internal PdfIndexedColorSpace(PdfObject definition, PdfColorSpaceInfo baseSpace, int highValue, ReadOnlyMemory<byte> lookup)
        : base(PdfColorSpaceFamily.Indexed, 1, definition)
    {
        Base = baseSpace;
        HighValue = highValue;
        Lookup = lookup;
    }

    /// <summary>
    ///     Gets the base color space the palette entries are colors of.
    /// </summary>
    public PdfColorSpaceInfo Base { get; }

    /// <summary>
    ///     Gets the highest index, from 0 to 255; the palette has <c>HighValue + 1</c> entries.
    /// </summary>
    public int HighValue { get; }

    /// <summary>
    ///     Gets the palette: the components of every entry in order, one byte for each component, as the lookup string
    ///     holds them or the lookup stream holds them after decoding.
    /// </summary>
    public ReadOnlyMemory<byte> Lookup { get; }

    /// <inheritdoc/>
    internal override int? GetAlternateComponentCount() => Base.ComponentCount;

    /// <inheritdoc/>
    internal override bool ConvertToAlternate(ReadOnlySpan<double> components, Span<double> alternate)
    {
        // The base space must have components, the index must be a number, and both spans must have room
        if (Base.ComponentCount is not { } count ||
            components.Length < 1 ||
            double.IsNaN(components[0]) ||
            alternate.Length < count)
        {
            return false;
        }

        // The entry: the index rounded and clipped to the palette; the palette must hold all of its bytes
        var index = (int)Math.Clamp(Math.Round(components[0], MidpointRounding.AwayFromZero), 0, HighValue);
        var entry = Lookup.Span;
        if ((long)(index + 1) * count > entry.Length)
        {
            return false;
        }

        // Scale each byte to the range of its component of the base space
        for (var component = 0; component < count; component++)
        {
            var (minimum, maximum) = ComponentRange(Base, component);
            alternate[component] = minimum + (entry[(index * count) + component] / 255.0 * (maximum - minimum));
        }

        return true;
    }

    /// <summary>
    ///     Gets the range a palette byte is scaled to for one component of a base space: 0 to 1, except the <c>L</c>
    ///     of Lab (0 to 100), the <c>a</c> and <c>b</c> of Lab (its <c>/Range</c>), and the components of an ICC-based
    ///     space that has a <c>/Range</c>.
    /// </summary>
    /// <param name="space">The base space.</param>
    /// <param name="component">The component, from 0.</param>
    /// <returns>The value of a byte of 0 and of a byte of 255.</returns>
    private static (double Minimum, double Maximum) ComponentRange(PdfColorSpaceInfo space, int component) => space switch
    {
        PdfCalibratedColorSpace { Family: PdfColorSpaceFamily.Lab } when component == 0 => (0.0, 100.0),
        PdfCalibratedColorSpace { Family: PdfColorSpaceFamily.Lab, Range: { Count: >= 4 } labRange } =>
            (labRange[2 * (component - 1)], labRange[(2 * (component - 1)) + 1]),
        PdfIccBasedColorSpace { Range: { } iccRange } when iccRange.Count >= 2 * (component + 1) =>
            (iccRange[2 * component], iccRange[(2 * component) + 1]),
        _ => (0.0, 1.0),
    };
}
