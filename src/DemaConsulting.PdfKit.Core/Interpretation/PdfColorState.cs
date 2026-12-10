using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The current color of a graphics state, for filling or for stroking, as the content states it: a color space
///     and its components (ISO 32000-2 §8.6).
/// </summary>
/// <remarks>
///     <para>
///         Content interpretation passes colors through without converting them: a renderer converts them with its
///         own color management, and text extraction reports them as they are. The color space operators
///         (<c>CS</c>/<c>cs</c>) set <see cref="ColorSpaceName"/>, resolve <see cref="ColorSpace"/> through the
///         resources' <c>/ColorSpace</c> dictionary (device spaces and <c>/Pattern</c> are names), and set the initial
///         components of the space; the color operators (<c>SC</c>/<c>sc</c>, <c>SCN</c>/<c>scn</c>) replace the
///         components; <c>G</c>/<c>g</c>, <c>RG</c>/<c>rg</c>, and <c>K</c>/<c>k</c> set a device space and its
///         components together.
///     </para>
///     <para>
///         Immutable and thread-safe; the objects belong to the document. The interpreter never checks that the
///         number of components matches the space.
///     </para>
/// </remarks>
public sealed record PdfColorState
{
    /// <summary>
    ///     Gets the initial color: <c>/DeviceGray</c> black, component 0.
    /// </summary>
    public static PdfColorState Initial { get; } = new()
    {
        ColorSpaceName = new PdfName("DeviceGray"),
        ColorSpace = new PdfName("DeviceGray"),
        Components = Array.AsReadOnly<PdfObject>([new PdfInteger(0)]),
    };

    /// <summary>
    ///     Gets the name of the color space as the content gives it: a device space (<c>/DeviceGray</c>,
    ///     <c>/DeviceRGB</c>, <c>/DeviceCMYK</c>), <c>/Pattern</c>, or a resource name of the <c>/ColorSpace</c>
    ///     dictionary.
    /// </summary>
    public required PdfName ColorSpaceName { get; init; }

    /// <summary>
    ///     Gets the color space itself: the name of a device space or of <c>/Pattern</c>, or the resource's value (a
    ///     name or an array such as <c>[/ICCBased 5 0 R]</c>) with its top-level reference resolved; null when the
    ///     resources do not define the name.
    /// </summary>
    public PdfObject? ColorSpace { get; init; }

    /// <summary>
    ///     Gets the color operands: numbers for the components, followed by a pattern name for <c>scn</c> and
    ///     <c>SCN</c> with a pattern; empty for a pattern color space before a pattern is set.
    /// </summary>
    public required IReadOnlyList<PdfObject> Components { get; init; }

    /// <summary>
    ///     Gets the pattern name the last <c>scn</c> or <c>SCN</c> operand gave, or null.
    /// </summary>
    public PdfName? PatternName => Components.Count > 0 ? Components[^1] as PdfName : null;

    /// <summary>
    ///     Gets the numeric components, in order, without the pattern name.
    /// </summary>
    /// <returns>A new array of the numbers among <see cref="Components"/>.</returns>
    public double[] GetValues() => Components.OfType<PdfNumber>().Select(number => number.ToDouble()).ToArray();

    /// <summary>
    ///     Describes the color, for diagnostics.
    /// </summary>
    /// <returns>For example <c>/DeviceRGB 1 0 0</c>.</returns>
    public override string ToString() => $"{ColorSpaceName} {string.Join(' ', Components)}".TrimEnd();
}
