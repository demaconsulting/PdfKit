namespace DemaConsulting.PdfKit;

/// <summary>
///     The blend modes that combine painted colors with the backdrop (ISO 32000-2 §11.3.5), written as the
///     <c>/BM</c> entry of a graphics state parameter dictionary.
/// </summary>
/// <remarks>
///     Each member's name is the PDF name of the mode. <see cref="Normal"/> paints over the backdrop; the separable
///     modes up to <see cref="Exclusion"/> combine each color component, and the last four non-separable modes
///     combine hue, saturation, and luminosity.
/// </remarks>
public enum PdfBlendMode
{
    /// <summary>
    ///     The source color replaces the backdrop (the default).
    /// </summary>
    Normal,

    /// <summary>
    ///     The colors are multiplied, which always darkens.
    /// </summary>
    Multiply,

    /// <summary>
    ///     The complements of the colors are multiplied, which always lightens.
    /// </summary>
    Screen,

    /// <summary>
    ///     Multiply or screen, depending on the backdrop.
    /// </summary>
    Overlay,

    /// <summary>
    ///     The darker of the two colors.
    /// </summary>
    Darken,

    /// <summary>
    ///     The lighter of the two colors.
    /// </summary>
    Lighten,

    /// <summary>
    ///     The backdrop is brightened to reflect the source.
    /// </summary>
    ColorDodge,

    /// <summary>
    ///     The backdrop is darkened to reflect the source.
    /// </summary>
    ColorBurn,

    /// <summary>
    ///     Multiply or screen, depending on the source.
    /// </summary>
    HardLight,

    /// <summary>
    ///     Darken or lighten, depending on the source, softly.
    /// </summary>
    SoftLight,

    /// <summary>
    ///     The darker color is subtracted from the lighter one.
    /// </summary>
    Difference,

    /// <summary>
    ///     Like <see cref="Difference"/>, with lower contrast.
    /// </summary>
    Exclusion,

    /// <summary>
    ///     The hue of the source with the saturation and luminosity of the backdrop.
    /// </summary>
    Hue,

    /// <summary>
    ///     The saturation of the source with the hue and luminosity of the backdrop.
    /// </summary>
    Saturation,

    /// <summary>
    ///     The hue and saturation of the source with the luminosity of the backdrop.
    /// </summary>
    Color,

    /// <summary>
    ///     The luminosity of the source with the hue and saturation of the backdrop.
    /// </summary>
    Luminosity,
}
