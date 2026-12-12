namespace DemaConsulting.PdfKit;

/// <summary>
///     The kind of a soft mask (<c>/S</c> of a soft-mask dictionary, ISO 32000-2 Table 144).
/// </summary>
public enum PdfSoftMaskSubtype
{
    /// <summary>
    ///     The entry is absent or names neither subtype.
    /// </summary>
    Unknown = 0,

    /// <summary>
    ///     <c>/Alpha</c>: the mask values are the alpha values of the mask group.
    /// </summary>
    Alpha = 1,

    /// <summary>
    ///     <c>/Luminosity</c>: the mask values are the luminosity of the mask group composited over its backdrop.
    /// </summary>
    Luminosity = 2,
}
