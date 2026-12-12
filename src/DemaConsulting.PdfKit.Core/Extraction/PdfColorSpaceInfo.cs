using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A color space read into a typed form: its <see cref="Family"/>, its number of components, and, for the
///     families that have parameters, the subclass that holds them (<see cref="PdfIndexedColorSpace"/>,
///     <see cref="PdfIccBasedColorSpace"/>, <see cref="PdfSeparationColorSpace"/>, and
///     <see cref="PdfCalibratedColorSpace"/>).
/// </summary>
/// <remarks>
///     <para>
///         Returned by <see cref="PdfPageImage.ColorSpaceInfo"/>, which describes the color space of an image so that
///         a decoder does not have to read the raw color space arrays. An instance of this class itself describes a
///         color space without parameters: a device space, a pattern, or one that is not known or is damaged (see
///         <see cref="PdfColorSpaceFamily.Unknown"/>); read from a name, it carries no further information.
///     </para>
///     <para>
///         <b>Boundary.</b> PdfKit never decodes pixels or converts colors: the model exposes the parameters and bytes
///         that PDF object semantics define, and a decoder applies them. A tint transform is the function object as it
///         is stored (a function dictionary or stream), not an evaluator.
///     </para>
///     <para>
///         Names of color spaces that a resource dictionary defines are resolved through the <c>/ColorSpace</c>
///         resources of the content that draws the image, also where a color space is nested in another (the base of an
///         indexed space or the alternate of a separation space). The reading never throws for damage and is bounded:
///         nesting deeper than 8 levels, and a color space that contains itself, are reported as
///         <see cref="PdfColorSpaceFamily.Unknown"/>. Immutable; the objects it refers to belong to the document.
///     </para>
/// </remarks>
public class PdfColorSpaceInfo
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfColorSpaceInfo"/> class.
    /// </summary>
    /// <param name="family">The family.</param>
    /// <param name="componentCount">The number of components, or null when the space has none of its own.</param>
    /// <param name="definition">The resolved color space object.</param>
    internal PdfColorSpaceInfo(PdfColorSpaceFamily family, int? componentCount, PdfObject definition)
    {
        Family = family;
        ComponentCount = componentCount;
        Definition = definition;
    }

    /// <summary>
    ///     Gets the family of the color space.
    /// </summary>
    public PdfColorSpaceFamily Family { get; }

    /// <summary>
    ///     Gets the number of color components of a sample: 1 for gray, calibrated gray, indexed, and separation
    ///     spaces; 3 for RGB, calibrated RGB, and Lab; 4 for CMYK; the <c>/N</c> of an ICC profile; the number of
    ///     colorants of a DeviceN space. Null for a pattern and for a space that is unknown or damaged.
    /// </summary>
    public int? ComponentCount { get; }

    /// <summary>
    ///     Gets the color space object as it was found, with its top-level reference resolved and a resource name
    ///     replaced by the resource's value: a name such as <c>/DeviceRGB</c> or an array such as
    ///     <c>[/ICCBased 7 0 R]</c>.
    /// </summary>
    public PdfObject Definition { get; }

    /// <summary>
    ///     Describes the color space, for diagnostics.
    /// </summary>
    /// <returns>For example <c>Indexed (components: 1)</c>.</returns>
    public override string ToString() =>
        ComponentCount is { } count ? $"{Family} (components: {count})" : Family.ToString();
}
