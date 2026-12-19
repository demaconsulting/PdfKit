namespace DemaConsulting.PdfKit;

/// <summary>
///     The kind of a <see cref="PdfShading"/>: how the color varies over the plane.
/// </summary>
public enum PdfShadingKind
{
    /// <summary>
    ///     Axial (linear): the color varies along the line between two points and is constant across it
    ///     (ShadingType 2, the SVG <c>linearGradient</c>).
    /// </summary>
    Axial,

    /// <summary>
    ///     Radial: the color varies between two circles, which may differ in center and radius
    ///     (ShadingType 3, the SVG <c>radialGradient</c>).
    /// </summary>
    Radial,
}
