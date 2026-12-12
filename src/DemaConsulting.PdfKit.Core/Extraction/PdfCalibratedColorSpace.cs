using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A CIE-based color space with its parameters (<c>[/CalGray dict]</c>, <c>[/CalRGB dict]</c>, and
///     <c>[/Lab dict]</c>, ISO 32000-2 §8.6.5.2 to §8.6.5.4).
/// </summary>
/// <remarks>
///     <para>
///         The values are those of the color space dictionary with the defaults of the specification applied where an
///         entry is absent: <see cref="BlackPoint"/> <c>[0 0 0]</c>, <see cref="Gamma"/> 1 for each component,
///         <see cref="Matrix"/> the identity, and <see cref="Range"/> <c>[-100 100 -100 100]</c>. A member that does
///         not exist for the family is null (<see cref="Gamma"/> for Lab, <see cref="Matrix"/> for anything but CalRGB,
///         <see cref="Range"/> for anything but Lab). A color space whose <c>/WhitePoint</c> is missing or not three
///         numbers (a required entry) is not read as this type: it is reported as
///         <see cref="PdfColorSpaceFamily.Unknown"/>.
///     </para>
///     <para>
///         Immutable.
///     </para>
/// </remarks>
public sealed class PdfCalibratedColorSpace : PdfColorSpaceInfo
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfCalibratedColorSpace"/> class.
    /// </summary>
    /// <param name="family">CalGray, CalRGB, or Lab.</param>
    /// <param name="definition">The color space array.</param>
    /// <param name="components">The number of components.</param>
    /// <param name="whitePoint">The white point.</param>
    /// <param name="blackPoint">The black point.</param>
    internal PdfCalibratedColorSpace(
        PdfColorSpaceFamily family,
        PdfObject definition,
        int components,
        IReadOnlyList<double> whitePoint,
        IReadOnlyList<double> blackPoint)
        : base(family, components, definition)
    {
        WhitePoint = whitePoint;
        BlackPoint = blackPoint;
    }

    /// <summary>
    ///     Gets the diffuse white point (<c>/WhitePoint</c>): the CIE XYZ values X, Y, and Z.
    /// </summary>
    public IReadOnlyList<double> WhitePoint { get; }

    /// <summary>
    ///     Gets the diffuse black point (<c>/BlackPoint</c>): the CIE XYZ values, <c>[0 0 0]</c> when absent.
    /// </summary>
    public IReadOnlyList<double> BlackPoint { get; }

    /// <summary>
    ///     Gets the gamma (<c>/Gamma</c>): one number for CalGray, three (R, G, and B) for CalRGB, each 1 when absent;
    ///     null for Lab.
    /// </summary>
    public IReadOnlyList<double>? Gamma { get; internal init; }

    /// <summary>
    ///     Gets the matrix (<c>/Matrix</c>) of a CalRGB space: nine numbers (X<sub>A</sub> Y<sub>A</sub> Z<sub>A</sub>
    ///     X<sub>B</sub> Y<sub>B</sub> Z<sub>B</sub> X<sub>C</sub> Y<sub>C</sub> Z<sub>C</sub>), the identity when
    ///     absent; null for CalGray and Lab.
    /// </summary>
    public IReadOnlyList<double>? Matrix { get; internal init; }

    /// <summary>
    ///     Gets the range of the a and b components of a Lab space (<c>/Range</c>): the minimum and maximum of a, then
    ///     the minimum and maximum of b; <c>[-100 100 -100 100]</c> when absent; null for CalGray and CalRGB.
    /// </summary>
    public IReadOnlyList<double>? Range { get; internal init; }
}
