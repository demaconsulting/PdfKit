namespace DemaConsulting.PdfKit;

/// <summary>
///     The optional parameters of a luminosity soft mask created with
///     <see cref="PdfSoftMaskDefinition.Luminosity(PdfRectangle, Action{PdfContentBuilder}, PdfSoftMaskOptions?)"/>.
/// </summary>
/// <remarks>
///     <para>
///         A luminosity mask turns the colors that its group paints into mask values (ISO 32000-2 §11.6.5.2): the
///         group is composited over a backdrop color, and the luminosity of the result, computed in the color space of
///         the group, is the mask value. <see cref="ColorSpace"/> chooses that color space and <see cref="Backdrop"/>
///         the backdrop; where the group paints nothing the mask value is the luminosity of the backdrop, so the
///         default backdrop (black) masks everything that the group does not paint.
///     </para>
///     <para>
///         An immutable record with value equality, thread-safe to read; use <see langword="with"/> to change a copy.
///         An alpha mask has no options: its values are the opacities that its group paints.
///     </para>
/// </remarks>
/// <example>
///     A luminosity mask whose group blends in DeviceRGB and whose backdrop is white, so the mask is opaque wherever
///     the group paints nothing:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     var options = new PdfSoftMaskOptions
///     {
///         ColorSpace = PdfDeviceColorSpace.DeviceRgb,
///         Backdrop = PdfColor.FromRgb(1, 1, 1),
///     };
///     var mask = PdfSoftMaskDefinition.Luminosity(
///         PdfRectangle.FromSize(0, 0, 200, 100),
///         group => group.SetFillColor(PdfColor.FromRgb(0.5, 0.5, 0.5)).Rectangle(20, 20, 100, 60).Fill(),
///         options);
///     </code>
/// </example>
public sealed record PdfSoftMaskOptions
{
    /// <summary>
    ///     The color space of the mask group.
    /// </summary>
    private PdfDeviceColorSpace _colorSpace = PdfDeviceColorSpace.DeviceGray;

    /// <summary>
    ///     Gets the default options: a DeviceGray mask group and no backdrop color (black).
    /// </summary>
    public static PdfSoftMaskOptions Default { get; } = new();

    /// <summary>
    ///     Gets the color space in which the mask group blends and in which its luminosity is computed, written as
    ///     the <c>/CS</c> of the group; <see cref="PdfDeviceColorSpace.DeviceGray"/> by default.
    /// </summary>
    /// <remarks>
    ///     In a PDF/A document the color space is subject to the same output intent rules as every device color:
    ///     DeviceGray is accepted with any output intent, DeviceRGB needs the RGB intent that
    ///     <see cref="PdfDocument.EnablePdfA(PdfAConformance)"/> adds, and DeviceCMYK needs a CMYK intent.
    ///     <see cref="PdfAChecker"/> does not examine soft-mask groups, as veraPDF 1.30 does not, so it reports no
    ///     <see cref="PdfAIssueKind.DeviceColorSpace"/> issue for the mask group. A strict reading of ISO 19005 applies
    ///     the rule to all content, including the mask group, so keep the mask in DeviceGray or in the color space of
    ///     the output intent.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is not a defined color space.</exception>
    public PdfDeviceColorSpace ColorSpace
    {
        get => _colorSpace;
        init => _colorSpace = Enum.IsDefined(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The color space is not defined.");
    }

    /// <summary>
    ///     Gets the backdrop color the group is composited over, written as <c>/BC</c>; <see langword="null"/> (the
    ///     default) for black. The color must be in <see cref="ColorSpace"/>;
    ///     <see cref="PdfSoftMaskDefinition.Luminosity(PdfRectangle, Action{PdfContentBuilder}, PdfSoftMaskOptions?)"/>
    ///     refuses another color space.
    /// </summary>
    public PdfColor? Backdrop { get; init; }
}
