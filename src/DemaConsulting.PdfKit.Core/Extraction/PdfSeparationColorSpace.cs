using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A separation or DeviceN color space (<c>[/Separation name alternate tint]</c> and
///     <c>[/DeviceN names alternate tint]</c>, ISO 32000-2 §8.6.6.4 and §8.6.6.5): samples are tints of one or more
///     named colorants, converted to an alternate color space by a tint transform function.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="PdfColorSpaceInfo.Family"/> tells the two apart: <see cref="PdfColorSpaceFamily.Separation"/> has
///         one colorant, <see cref="PdfColorSpaceFamily.DeviceN"/> one or more. PdfKit has no function model, so the
///         tint transform is the function object as it is stored.
///     </para>
///     <para>
///         Immutable; the objects belong to the document.
///     </para>
/// </remarks>
public sealed class PdfSeparationColorSpace : PdfColorSpaceInfo
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfSeparationColorSpace"/> class.
    /// </summary>
    /// <param name="family">Separation or DeviceN.</param>
    /// <param name="definition">The color space array.</param>
    /// <param name="colorants">The colorant names.</param>
    /// <param name="alternate">The alternate color space.</param>
    /// <param name="tintTransform">The tint transform function.</param>
    internal PdfSeparationColorSpace(
        PdfColorSpaceFamily family,
        PdfObject definition,
        IReadOnlyList<PdfName> colorants,
        PdfColorSpaceInfo alternate,
        PdfObject tintTransform)
        : base(family, colorants.Count, definition)
    {
        Colorants = colorants;
        Alternate = alternate;
        TintTransform = tintTransform;
    }

    /// <summary>
    ///     Gets the names of the colorants: one for a separation space, the names of the <c>/DeviceN</c> array
    ///     otherwise (such as <c>/Cyan</c>, <c>/PANTONE 185 C</c>, <c>/All</c>, or <c>/None</c>).
    /// </summary>
    public IReadOnlyList<PdfName> Colorants { get; }

    /// <summary>
    ///     Gets the alternate color space the tint transform converts to.
    /// </summary>
    public PdfColorSpaceInfo Alternate { get; }

    /// <summary>
    ///     Gets the tint transform: the function object (a function dictionary, or a stream for a sampled or
    ///     PostScript calculator function) with its top-level reference resolved; it maps the colorant tints to the
    ///     components of <see cref="Alternate"/>.
    /// </summary>
    public PdfObject TintTransform { get; }
}
