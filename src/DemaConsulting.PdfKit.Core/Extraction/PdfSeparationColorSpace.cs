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
///         one colorant, <see cref="PdfColorSpaceFamily.DeviceN"/> one or more. The tint transform is available as
///         the function object as it is stored (<see cref="TintTransform"/>) and as a typed function that can be
///         evaluated (<see cref="TintTransformFunction"/>); <see cref="PdfColorSpaceInfo.TryToAlternate"/> applies it to
///         one sample.
///     </para>
///     <para>
///         Immutable apart from the typed function, which is loaded on first use (thread-safe); the objects belong to
///         the document, so a first use needs the document to be open if the function has references.
///     </para>
/// </remarks>
public sealed class PdfSeparationColorSpace : PdfColorSpaceInfo
{
    /// <summary>
    ///     Guards <see cref="_tintTransformFunction"/> and <see cref="_isTintTransformFunctionLoaded"/>.
    /// </summary>
#if NET9_0_OR_GREATER
    private readonly Lock _lock = new();
#else
    private readonly object _lock = new();
#endif

    /// <summary>
    ///     The document that resolves the references of the tint transform.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     The typed tint transform, once loaded; null when it cannot be loaded.
    /// </summary>
    private PdfFunction? _tintTransformFunction;

    /// <summary>
    ///     Whether the tint transform has been loaded (whatever the result).
    /// </summary>
    private bool _isTintTransformFunctionLoaded;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfSeparationColorSpace"/> class.
    /// </summary>
    /// <param name="family">Separation or DeviceN.</param>
    /// <param name="definition">The color space array.</param>
    /// <param name="colorants">The colorant names.</param>
    /// <param name="alternate">The alternate color space.</param>
    /// <param name="tintTransform">The tint transform function.</param>
    /// <param name="resolver">The document of the tint transform.</param>
    internal PdfSeparationColorSpace(
        PdfColorSpaceFamily family,
        PdfObject definition,
        IReadOnlyList<PdfName> colorants,
        PdfColorSpaceInfo alternate,
        PdfObject tintTransform,
        IPdfObjectResolver resolver)
        : base(family, colorants.Count, definition)
    {
        Colorants = colorants;
        Alternate = alternate;
        TintTransform = tintTransform;
        _resolver = resolver;
    }

    /// <summary>
    ///     Gets the names of the colorants: one for a separation space, the names of the <c>/DeviceN</c> array
    ///     otherwise (such as <c>/Cyan</c>, <c>/Black</c>, <c>/All</c>, or <c>/None</c>).
    /// </summary>
    public IReadOnlyList<PdfName> Colorants { get; }

    /// <summary>
    ///     Gets the alternate color space the tint transform converts to.
    /// </summary>
    public PdfColorSpaceInfo Alternate { get; }

    /// <summary>
    ///     Gets the tint transform: the function object (a function dictionary, or a stream for a sampled or
    ///     PostScript calculator function) with its top-level reference resolved; it maps the colorant tints to the
    ///     components of <see cref="Alternate"/>. See <see cref="TintTransformFunction"/> for the same function as a
    ///     typed, evaluable model.
    /// </summary>
    public PdfObject TintTransform { get; }

    /// <summary>
    ///     Gets the tint transform as a typed function that can be evaluated, or null when it cannot be loaded.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The function is loaded from <see cref="TintTransform"/> by <see cref="PdfFunction.Load"/> the first time
    ///         the property is read, and kept: every read returns the same instance, and concurrent first reads load it
    ///         once. Null when the transform is not a supported function or is damaged or beyond a limit (see
    ///         <see cref="PdfFunction"/>); it does not throw for damage. Its input count should be the number of
    ///         colorants (<see cref="PdfColorSpaceInfo.ComponentCount"/>) and its output count the number of
    ///         components of <see cref="Alternate"/>; the property does not check that, but
    ///         <see cref="PdfColorSpaceInfo.TryToAlternate"/> does.
    ///     </para>
    ///     <para>
    ///         Evaluating it at a tint gives the components of the alternate space, for example
    ///         <c>TintTransformFunction.Evaluate([0.75], alternate)</c> for a 75 % tint.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">
    ///     Thrown on the first read when the document has been disposed and the function has references that must be
    ///     resolved; the next read then tries again.
    /// </exception>
    public PdfFunction? TintTransformFunction
    {
        get
        {
            lock (_lock)
            {
                if (!_isTintTransformFunctionLoaded)
                {
                    _tintTransformFunction = PdfFunction.Load(_resolver, TintTransform);
                    _isTintTransformFunctionLoaded = true;
                }

                return _tintTransformFunction;
            }
        }
    }

    /// <inheritdoc/>
    internal override int? GetAlternateComponentCount() => Alternate.ComponentCount;

    /// <inheritdoc/>
    internal override bool ConvertToAlternate(ReadOnlySpan<double> components, Span<double> alternate)
    {
        // The function must exist and fit the color space: one input for each colorant, one output for each component
        // of the alternate space, and room in both spans
        var function = TintTransformFunction;
        return function is not null &&
            function.InputCount == Colorants.Count &&
            function.OutputCount == Alternate.ComponentCount &&
            components.Length >= function.InputCount &&
            alternate.Length >= function.OutputCount &&
            function.Evaluate(components, alternate);
    }
}
