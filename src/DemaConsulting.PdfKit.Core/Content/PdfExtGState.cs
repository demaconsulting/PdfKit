using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A graphics state parameter dictionary for transparency: fill and stroke opacity, the blend mode, and the soft
///     mask, set in page content with the <c>gs</c> operator.
/// </summary>
/// <remarks>
///     <para>
///         Transparency parameters have no operator of their own; content names an <c>/ExtGState</c> resource that
///         holds them (ISO 32000-2 §8.4.5). A property left <see langword="null"/> is not written, so it keeps the
///         value already in effect. The object is an immutable record with value equality, so two equal states used
///         anywhere in a document share one dictionary; the soft mask is compared by instance. Transparency needs PDF
///         1.4; the document version is not raised automatically.
///     </para>
///     <para>
///         The opacity values are checked when they are set; an object with no property set is valid and writes an
///         empty parameter dictionary. Thread-safe.
///     </para>
/// </remarks>
public sealed record PdfExtGState
{
    /// <summary>
    ///     The <c>/Type</c> value of a graphics state parameter dictionary.
    /// </summary>
    private static readonly PdfName ExtGStateType = new("ExtGState");

    /// <summary>
    ///     The key of the fill (nonstroking) opacity.
    /// </summary>
    private static readonly PdfName FillAlphaKey = new("ca");

    /// <summary>
    ///     The key of the stroke opacity.
    /// </summary>
    private static readonly PdfName StrokeAlphaKey = new("CA");

    /// <summary>
    ///     The key of the blend mode.
    /// </summary>
    private static readonly PdfName BlendModeKey = new("BM");

    /// <summary>
    ///     The key of the soft mask.
    /// </summary>
    private static readonly PdfName SoftMaskKey = new("SMask");

    /// <summary>
    ///     The fill opacity, or <see langword="null"/> when not set.
    /// </summary>
    private readonly double? _fillAlpha;

    /// <summary>
    ///     The stroke opacity, or <see langword="null"/> when not set.
    /// </summary>
    private readonly double? _strokeAlpha;

    /// <summary>
    ///     The blend mode, or <see langword="null"/> when not set.
    /// </summary>
    private readonly PdfBlendMode? _blendMode;

    /// <summary>
    ///     Gets the opacity of filled shapes, text, and images, from 0 (transparent) to 1 (opaque), written as
    ///     <c>/ca</c>; <see langword="null"/> to leave the opacity in effect.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is outside 0 to 1 or not a number.</exception>
    public double? FillAlpha
    {
        get => _fillAlpha;
        init => _fillAlpha = CheckAlpha(value, nameof(FillAlpha));
    }

    /// <summary>
    ///     Gets the opacity of stroked lines and outlines, from 0 (transparent) to 1 (opaque), written as
    ///     <c>/CA</c>; <see langword="null"/> to leave the opacity in effect.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is outside 0 to 1 or not a number.</exception>
    public double? StrokeAlpha
    {
        get => _strokeAlpha;
        init => _strokeAlpha = CheckAlpha(value, nameof(StrokeAlpha));
    }

    /// <summary>
    ///     Gets the blend mode, written as <c>/BM</c>; <see langword="null"/> to leave the blend mode in effect.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is not a defined blend mode.</exception>
    public PdfBlendMode? BlendMode
    {
        get => _blendMode;
        init => _blendMode = value is null || Enum.IsDefined(value.Value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(BlendMode), value, "The blend mode is not defined.");
    }

    /// <summary>
    ///     Gets the soft mask, written as <c>/SMask</c>: a mask drawn by a callback that fades what is painted after
    ///     the state is applied, or <see cref="PdfSoftMaskDefinition.None"/> to clear the mask in effect;
    ///     <see langword="null"/> to leave the mask in effect.
    /// </summary>
    /// <remarks>
    ///     Equal states share a dictionary only when they hold the same mask instance, so create a mask once and
    ///     reuse it. The mask is drawn when a state that uses it is first applied in a document.
    /// </remarks>
    public PdfSoftMaskDefinition? SoftMask { get; init; }

    /// <summary>
    ///     Builds the graphics state parameter dictionary that a document stores for this state.
    /// </summary>
    /// <remarks>
    ///     Called once per document by the resource cache, which adds the dictionary as an indirect object.
    /// </remarks>
    /// <param name="softMask">
    ///     The value of the <c>/SMask</c> entry that the cache built for <see cref="SoftMask"/> (the name
    ///     <c>/None</c> or a soft-mask dictionary); <see langword="null"/> omits the entry.
    /// </param>
    /// <returns>A new dictionary <c>&lt;&lt;/Type /ExtGState /ca … /CA … /BM … /SMask …&gt;&gt;</c> with the set entries.</returns>
    internal PdfDictionary ToDictionary(PdfObject? softMask = null)
    {
        // Write only the parameters that are set, so the others keep the values in effect
        var dictionary = new PdfDictionary { [PdfNames.Type] = ExtGStateType };
        if (_fillAlpha is { } fill)
        {
            dictionary[FillAlphaKey] = new PdfReal(fill);
        }

        if (_strokeAlpha is { } stroke)
        {
            dictionary[StrokeAlphaKey] = new PdfReal(stroke);
        }

        if (_blendMode is { } mode)
        {
            dictionary[BlendModeKey] = new PdfName(mode.ToString());
        }

        if (softMask is not null)
        {
            dictionary[SoftMaskKey] = softMask;
        }

        return dictionary;
    }

    /// <summary>
    ///     Returns an opacity after checking that it is unset or lies between 0 and 1.
    /// </summary>
    /// <param name="value">The opacity.</param>
    /// <param name="name">The property name reported for an invalid value.</param>
    /// <returns>The opacity.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is outside 0 to 1 or not a number.</exception>
    private static double? CheckAlpha(double? value, string name) =>
        value is null or (>= 0 and <= 1)
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "An opacity must be between 0 and 1.");
}
