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
///         Returned by <see cref="PdfPageImage.ColorSpace"/>, which describes the color space of an image so that
///         a decoder does not have to read the raw color space arrays. An instance of this class itself describes a
///         color space without parameters: a device space, a pattern, or one that is not known or is damaged (see
///         <see cref="PdfColorSpaceFamily.Unknown"/>); read from a name, it carries no further information.
///     </para>
///     <para>
///         <b>Boundary.</b> PdfKit never decodes pixels or converts colors: the model exposes the parameters and bytes
///         that PDF object semantics define, and a decoder applies them. A tint transform is the function object as it
///         is stored (<see cref="PdfSeparationColorSpace.RawTintTransform"/>) and as a typed function that can be
///         evaluated (<see cref="PdfSeparationColorSpace.TintTransform"/>); <see cref="TryToAlternate"/> maps
///         the components of one sample to its alternate space, component values only.
///     </para>
///     <para>
///         Names of color spaces that a resource dictionary defines are resolved through the <c>/ColorSpace</c>
///         resources of the content that draws the image, also where a color space is nested in another (the base of an
///         indexed space or the alternate of a separation space). The reading never throws for damage and is bounded:
///         nesting deeper than 8 levels, and a color space that contains itself, are reported as
///         <see cref="PdfColorSpaceFamily.Unknown"/>. Immutable; the objects it refers to belong to the document.
///     </para>
///     <para>
///         <b>Colors that are not an image's.</b> Only an image's color space is typed (<see cref="PdfPageImage.ColorSpace"/>).
///         The fill or stroke color of a path or glyph names its space (<see cref="PdfColorState.ColorSpaceName"/>) and has
///         the components given to the color operators (<see cref="PdfColorState.GetValues"/>); for a space defined in the
///         resources, <see cref="PdfColorState.RawColorSpace"/> is the resolved object, for example
///         <c>[/Separation /Name /DeviceRGB tintTransform]</c>, whose tint transform
///         <see cref="PdfFunction.Load(IPdfObjectResolver, PdfObject)"/> turns into a function. The same holds for a shading
///         dictionary and for a transparency group (<see cref="PdfContentScope.RawGroupColorSpace"/>). The example shows
///         the conversion.
///     </para>
/// </remarks>
/// <example>
///     Convert the fill color of each painted path to RGB: the device spaces directly, and a separation space by
///     evaluating its tint transform:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Objects;
///
///     using var document = PdfDocument.Open("drawing.pdf");
///     new PdfContentInterpreter(new ColorConverter()).Run(document.Pages[0]);
///
///     // Converts the fill color of each painted path to RGB: what PdfKit gives is the components and the color space object;
///     // color management (ICC profiles, rendering intents) stays with the renderer
///     sealed class ColorConverter : PdfContentDevice
///     {
///         public override void PaintPath(in PdfPathEvent e)
///         {
///             var color = e.State.FillColor;
///             var values = color.GetValues(); // the numbers given to g, rg, k, sc, or scn
///             var rgb = new double[3];
///             switch (color.ColorSpaceName.Value)
///             {
///                 case "DeviceGray":
///                     rgb = [values[0], values[0], values[0]];
///                     break;
///                 case "DeviceRGB":
///                     rgb = [values[0], values[1], values[2]];
///                     break;
///                 case "DeviceCMYK":
///                     rgb = [(1 - values[0]) * (1 - values[3]), (1 - values[1]) * (1 - values[3]), (1 - values[2]) * (1 - values[3])];
///                     break;
///                 default:
///                     // A color space named in the resources: its object is [/Separation name alternate tintTransform]. The tint
///                     // transform is a PDF function that maps the tint to the components of the alternate space (here RGB)
///                     if (color.RawColorSpace is PdfArray { Count: 4 } space
///                         &amp;&amp; space[0] is PdfName { Value: "Separation" }
///                         &amp;&amp; space[2] is PdfName { Value: "DeviceRGB" })
///                     {
///                         var tint = PdfFunction.Load(e.Location.Scope.Resolver, space[3]);
///                         if (!tint.Evaluate(values, rgb))
///                         {
///                             Console.WriteLine("The tint transform could not be evaluated: use the alternate space's initial color");
///                         }
///                     }
///
///                     break;
///             }
///
///             Console.WriteLine($"{color.ColorSpaceName} [{string.Join(", ", values)}] -&gt; RGB ({string.Join(", ", rgb.Select(value =&gt; value.ToString("F2")))})");
///         }
///     }
///
///     // For an image, the color space is typed already: PdfPageImage.ColorSpace is a PdfColorSpace, and TryToAlternate maps the
///     // components of one sample (for Separation, DeviceN, ICCBased, and Indexed spaces) to the alternate space
///     //
///     //     Span&lt;double&gt; alternate = stackalloc double[image.ColorSpace.AlternateComponentCount ?? 0];
///     //     if (image.ColorSpace is { } space &amp;&amp; space.TryToAlternate([0.75], alternate)) { ... }
///     </code>
/// </example>
public class PdfColorSpace
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfColorSpace"/> class.
    /// </summary>
    /// <param name="family">The family.</param>
    /// <param name="componentCount">The number of components, or null when the space has none of its own.</param>
    /// <param name="definition">The resolved color space object.</param>
    internal PdfColorSpace(PdfColorSpaceFamily family, int? componentCount, PdfObject definition)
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
    ///     Gets the number of components of the color space that <see cref="TryToAlternate"/> converts to, or null when
    ///     the color space has no conversion: the number of components of <see cref="PdfSeparationColorSpace.Alternate"/>
    ///     for a separation or DeviceN space, of <see cref="PdfIndexedColorSpace.Base"/> for an indexed space, and
    ///     <see cref="PdfIccBasedColorSpace.N"/> for an ICC-based space; null for every other color space, and when the
    ///     alternate or base space is itself unknown or a pattern.
    /// </summary>
    /// <remarks>
    ///     It sizes the <c>alternate</c> span of <see cref="TryToAlternate"/>.
    /// </remarks>
    public int? AlternateComponentCount => GetAlternateComponentCount();

    /// <summary>
    ///     Converts the components of one sample of this color space to the components of its alternate space: the
    ///     tint transform for a separation or DeviceN space, the palette lookup for an indexed space, and the
    ///     components themselves for an ICC-based space.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <b>Why a bool.</b> A decoder calls this once per sample; a damaged color space (a tint transform that
    ///         does not load or does not match its alternate space, a palette that is too short) must not throw in that
    ///         loop and must not be mistaken for a color, so the result says whether the components are valid and the
    ///         method does not throw for any content of the document. Component values only: no pixels are read and
    ///         no color management is done.
    ///     </para>
    ///     <list type="bullet">
    ///         <item><description>
    ///             <b>Separation and DeviceN</b> (<see cref="PdfSeparationColorSpace"/>): <paramref name="components"/>
    ///             are the tints, one for each colorant (0 to 1, clipped by the function's domain), and
    ///             <paramref name="alternate"/> receives the components of the alternate space from
    ///             <see cref="PdfSeparationColorSpace.TintTransform"/>. False when the function cannot be
    ///             loaded, does not have as many inputs as colorants and as many outputs as the alternate space has
    ///             components, or fails (see <see cref="PdfFunction.Evaluate"/>).
    ///         </description></item>
    ///         <item><description>
    ///             <b>Indexed</b> (<see cref="PdfIndexedColorSpace"/>): <paramref name="components"/>[0] is the index
    ///             (rounded to the nearest integer and clipped to 0 to <see cref="PdfIndexedColorSpace.HighValue"/>) and
    ///             <paramref name="alternate"/> receives the components of the palette entry in the base space, each
    ///             byte scaled to the range of its component (0 to 1; 0 to 100 for the <c>L</c> and the <c>/Range</c> for
    ///             the <c>a</c> and <c>b</c> of Lab; the <c>/Range</c> of an ICC profile when it has one). False when the
    ///             index is NaN, the base space has no components, or the palette does not hold the entry.
    ///         </description></item>
    ///         <item><description>
    ///             <b>ICC-based</b> (<see cref="PdfIccBasedColorSpace"/>): the <see cref="PdfIccBasedColorSpace.N"/>
    ///             components are copied as they are; the profile is not read, so a consumer treats them as the
    ///             components of <see cref="PdfIccBasedColorSpace.Alternate"/>, or of the device space with that many
    ///             components when there is none.
    ///         </description></item>
    ///         <item><description>
    ///             <b>Every other color space</b> (device, calibrated, pattern, unknown) has no alternate: false.
    ///         </description></item>
    ///     </list>
    ///     <para>
    ///         Safe for concurrent use. A separation space loads its tint transform on the first call.
    ///     </para>
    /// </remarks>
    /// <param name="components">The components of the sample; at least <see cref="ComponentCount"/> (more are ignored).</param>
    /// <param name="alternate">Receives the components of the alternate space; at least <see cref="AlternateComponentCount"/>.</param>
    /// <returns>
    ///     <see langword="true"/> when <paramref name="alternate"/> holds the converted components; <see langword="false"/>
    ///     when the color space has no conversion, a span is too short, or the conversion failed (the contents of
    ///     <paramref name="alternate"/> are then not a color).
    /// </returns>
    /// <exception cref="ObjectDisposedException">
    ///     Thrown by a separation space the first time it is used when the document has been disposed and the tint
    ///     transform has references that must be resolved.
    /// </exception>
    public bool TryToAlternate(ReadOnlySpan<double> components, Span<double> alternate) =>
        ConvertToAlternate(components, alternate);

    /// <summary>
    ///     Describes the color space, for diagnostics.
    /// </summary>
    /// <returns>For example <c>Indexed (components: 1)</c>.</returns>
    public override string ToString() =>
        ComponentCount is { } count ? $"{Family} (components: {count})" : Family.ToString();

    /// <summary>
    ///     Gives the number of components of the alternate space; a color space that has one overrides it.
    /// </summary>
    /// <returns>Null for a color space without an alternate.</returns>
    internal virtual int? GetAlternateComponentCount() => null;

    /// <summary>
    ///     Converts a sample to the alternate space; a color space that has one overrides it.
    /// </summary>
    /// <param name="components">The components of the sample.</param>
    /// <param name="alternate">Receives the converted components.</param>
    /// <returns><see langword="false"/> for a color space without an alternate.</returns>
    internal virtual bool ConvertToAlternate(ReadOnlySpan<double> components, Span<double> alternate) => false;
}
