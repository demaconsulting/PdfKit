namespace DemaConsulting.PdfKit;

/// <summary>
///     The family of a color space (ISO 32000-2 §8.6.3 to §8.6.8): the kind of space a
///     <see cref="PdfColorSpaceInfo"/> describes.
/// </summary>
public enum PdfColorSpaceFamily
{
    /// <summary>
    ///     A color space that is not one of the families below, or whose definition is damaged (a missing required
    ///     entry, a cycle, or nesting beyond the depth limit); <see cref="PdfColorSpaceInfo.Definition"/> still holds
    ///     the object as it was found.
    /// </summary>
    Unknown,

    /// <summary>
    ///     <c>/DeviceGray</c>: one component.
    /// </summary>
    DeviceGray,

    /// <summary>
    ///     <c>/DeviceRGB</c>: three components.
    /// </summary>
    DeviceRgb,

    /// <summary>
    ///     <c>/DeviceCMYK</c>: four components.
    /// </summary>
    DeviceCmyk,

    /// <summary>
    ///     <c>[/CalGray …]</c>: one component, calibrated; described by a <see cref="PdfCalibratedColorSpace"/>.
    /// </summary>
    CalGray,

    /// <summary>
    ///     <c>[/CalRGB …]</c>: three components, calibrated; described by a <see cref="PdfCalibratedColorSpace"/>.
    /// </summary>
    CalRgb,

    /// <summary>
    ///     <c>[/Lab …]</c>: three components (lightness, a, b); described by a <see cref="PdfCalibratedColorSpace"/>.
    /// </summary>
    Lab,

    /// <summary>
    ///     <c>[/ICCBased …]</c>: 1, 3, or 4 components defined by an ICC profile; described by a
    ///     <see cref="PdfIccBasedColorSpace"/>.
    /// </summary>
    IccBased,

    /// <summary>
    ///     <c>[/Indexed …]</c>: one component, an index into a palette of colors of a base space; described by a
    ///     <see cref="PdfIndexedColorSpace"/>.
    /// </summary>
    Indexed,

    /// <summary>
    ///     <c>[/Separation …]</c>: one component, the tint of one colorant; described by a
    ///     <see cref="PdfSeparationColorSpace"/>.
    /// </summary>
    Separation,

    /// <summary>
    ///     <c>[/DeviceN …]</c>: one component for each of several colorants; described by a
    ///     <see cref="PdfSeparationColorSpace"/>.
    /// </summary>
    DeviceN,

    /// <summary>
    ///     <c>/Pattern</c> or <c>[/Pattern …]</c>: painting with a pattern; it has no number of components of its own.
    /// </summary>
    Pattern,
}
