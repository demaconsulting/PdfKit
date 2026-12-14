namespace DemaConsulting.PdfKit;

/// <summary>
///     A function of type 2, exponential interpolation (ISO 32000-2 §7.10.3): one input and a straight blend, shaped by
///     an exponent, from one color to another.
/// </summary>
/// <remarks>
///     <para>
///         <c>y<sub>j</sub> = C0<sub>j</sub> + x<sup>N</sup> × (C1<sub>j</sub> − C0<sub>j</sub>)</c>. It is the function
///         of nearly every separation color space, with <c>N</c> of 1, which is why it is computed in a few operations
///         without a table. The range is optional.
///     </para>
///     <para>
///         A result that is not a finite number (a negative input with a fractional exponent, zero to a negative
///         power, an overflow) is a failure of <see cref="PdfFunction.Evaluate"/>, as for every function. Immutable and
///         thread-safe.
///     </para>
/// </remarks>
internal sealed class PdfExponentialFunction : PdfFunction
{
    /// <summary>
    ///     The outputs at input 0 (<c>/C0</c>).
    /// </summary>
    private readonly double[] _start;

    /// <summary>
    ///     The outputs at input 1 (<c>/C1</c>).
    /// </summary>
    private readonly double[] _end;

    /// <summary>
    ///     The exponent (<c>/N</c>).
    /// </summary>
    private readonly double _exponent;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfExponentialFunction"/> class.
    /// </summary>
    /// <param name="domain">The domain, one pair.</param>
    /// <param name="range">The range with one pair for each output, or null.</param>
    /// <param name="start">The outputs at input 0, at least one.</param>
    /// <param name="end">The outputs at input 1, as many as <paramref name="start"/>.</param>
    /// <param name="exponent">The exponent.</param>
    internal PdfExponentialFunction(double[] domain, double[]? range, double[] start, double[] end, double exponent)
        : base(2, domain, range, start.Length, 1 + start.Length)
    {
        _start = start;
        _end = end;
        _exponent = exponent;
    }

    /// <inheritdoc/>
    internal override PdfFunctionFailure EvaluateCore(ReadOnlySpan<double> input, Span<double> output)
    {
        // x^N once, then a blend of every output
        var weight = Math.Pow(input[0], _exponent);
        for (var index = 0; index < _start.Length; index++)
        {
            output[index] = _start[index] + (weight * (_end[index] - _start[index]));
        }

        return PdfFunctionFailure.None;
    }
}
