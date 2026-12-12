using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An indexed color space (<c>[/Indexed base hival lookup]</c>, ISO 32000-2 §8.6.6.3): samples are indexes into a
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
    ///     Gets the highest index (<c>hival</c>), from 0 to 255; the palette has <c>HighValue + 1</c> entries.
    /// </summary>
    public int HighValue { get; }

    /// <summary>
    ///     Gets the palette: the components of every entry in order, one byte for each component, as the lookup string
    ///     holds them or the lookup stream holds them after decoding.
    /// </summary>
    public ReadOnlyMemory<byte> Lookup { get; }
}
