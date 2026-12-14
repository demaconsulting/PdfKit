namespace DemaConsulting.PdfKit;

/// <summary>
///     A function of type 0, sampled (ISO 32000-2 §7.10.2): a table of output samples on a regular grid over the
///     inputs, evaluated by interpolation between the nearest samples.
/// </summary>
/// <remarks>
///     <para>
///         Each input is mapped from its domain to a position in the grid with <c>Encode</c> (clipped to the grid), the
///         <c>2<sup>m</sup></c> samples around the position are blended by multilinear interpolation (the weight of a
///         sample is the product, over the inputs, of the nearness of the position in that dimension), and each blended
///         output is mapped from the sample range to its output range with <c>Decode</c> and clipped to <c>Range</c>.
///         That is exact for <c>/Order 1</c>; for <c>/Order 3</c> the standard asks for cubic spline interpolation,
///         which is not done: the function is evaluated linearly, and the result is slightly different between the
///         samples (never at them).
///     </para>
///     <para>
///         The samples are packed most significant bit first, with the first input varying fastest and the outputs of a
///         sample next to each other, with no padding but at the end of the table. The loader decodes the stream once,
///         checks that it holds every sample the <c>Size</c> array declares, and keeps the bytes (reading a sample
///         costs a few shifts), so the table never exceeds the limit on its size and no evaluation can read past it.
///         Immutable and thread-safe.
///     </para>
/// </remarks>
internal sealed class PdfSampledFunction : PdfFunction
{
    /// <summary>
    ///     The most inputs of a sampled function, which bounds the <c>2<sup>m</sup></c> samples read for one result.
    /// </summary>
    internal const int MaxSampledInputs = 8;

    /// <summary>
    ///     The most samples (<c>product(Size) × outputs</c>) a table may have.
    /// </summary>
    internal const long MaxSamples = 1L << 22;

    /// <summary>
    ///     The most bytes of sample data: <see cref="MaxSamples"/> samples of 32 bits.
    /// </summary>
    internal const long MaxSampleBytes = MaxSamples * 4;

    /// <summary>
    ///     The number of samples along each input (<c>/Size</c>).
    /// </summary>
    private readonly int[] _size;

    /// <summary>
    ///     The distance in samples between neighbors along each input: 1 for the first input, then the running product
    ///     of the sizes.
    /// </summary>
    private readonly long[] _stride;

    /// <summary>
    ///     The mapping of each input from its domain to the grid (<c>/Encode</c>): two numbers for each input.
    /// </summary>
    private readonly double[] _encode;

    /// <summary>
    ///     The mapping of each output from the sample range to the output range (<c>/Decode</c>): two numbers for each
    ///     output.
    /// </summary>
    private readonly double[] _decode;

    /// <summary>
    ///     The number of bits of a sample (<c>/BitsPerSample</c>).
    /// </summary>
    private readonly int _bitsPerSample;

    /// <summary>
    ///     The largest raw sample value, <c>2<sup>bits</sup> − 1</c>.
    /// </summary>
    private readonly double _maxRaw;

    /// <summary>
    ///     The decoded sample bytes; at least the table's size.
    /// </summary>
    private readonly byte[] _samples;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfSampledFunction"/> class.
    /// </summary>
    /// <param name="domain">The domain, one pair for each input.</param>
    /// <param name="range">The range, one pair for each output.</param>
    /// <param name="size">The number of samples along each input; each at least 1.</param>
    /// <param name="bitsPerSample">The bits of a sample: 1, 2, 4, 8, 12, 16, 24, or 32.</param>
    /// <param name="encode">The encoding, two numbers for each input.</param>
    /// <param name="decode">The decoding, two numbers for each output.</param>
    /// <param name="samples">The sample bytes, at least as many as the table needs.</param>
    internal PdfSampledFunction(
        double[] domain,
        double[] range,
        int[] size,
        int bitsPerSample,
        double[] encode,
        double[] decode,
        byte[] samples)
        : base(0, domain, range, range.Length / 2, (1 << size.Length) * (range.Length / 2))
    {
        _size = size;
        _encode = encode;
        _decode = decode;
        _bitsPerSample = bitsPerSample;
        _maxRaw = (double)((1UL << bitsPerSample) - 1);
        _samples = samples;

        // The distance between neighbors along each input, the first varying fastest
        _stride = new long[size.Length];
        long running = 1;
        for (var index = 0; index < size.Length; index++)
        {
            _stride[index] = running;
            running *= size[index];
        }
    }

    /// <inheritdoc/>
    internal override PdfFunctionFailure EvaluateCore(ReadOnlySpan<double> input, Span<double> output)
    {
        // Place each input in the grid: the lower neighbor, the upper neighbor, and how far between them
        var inputCount = _size.Length;
        Span<int> low = stackalloc int[MaxSampledInputs];
        Span<int> high = stackalloc int[MaxSampledInputs];
        Span<double> fraction = stackalloc double[MaxSampledInputs];
        for (var index = 0; index < inputCount; index++)
        {
            var encoded = Interpolate(input[index], Domain[2 * index], Domain[(2 * index) + 1], _encode[2 * index], _encode[(2 * index) + 1]);
            encoded = Math.Clamp(encoded, 0, _size[index] - 1);
            low[index] = (int)Math.Floor(encoded);
            high[index] = Math.Min(low[index] + 1, _size[index] - 1);
            fraction[index] = encoded - low[index];
        }

        // Blend the samples at the corners of the cell around the position
        var outputCount = OutputCount;
        output[..outputCount].Clear();
        for (var corner = 0; corner < (1 << inputCount); corner++)
        {
            var weight = CornerWeight(corner, inputCount, fraction, low, high, out var group);
            if (weight.Equals(0d))
            {
                continue;
            }

            for (var index = 0; index < outputCount; index++)
            {
                output[index] += weight * ReadSample((group * outputCount) + index);
            }
        }

        // Map each blended output from the sample range to the output range
        for (var index = 0; index < outputCount; index++)
        {
            output[index] = Interpolate(output[index], 0, _maxRaw, _decode[2 * index], _decode[(2 * index) + 1]);
        }

        return PdfFunctionFailure.None;
    }

    /// <summary>
    ///     Computes the weight of one corner of the cell around the position and the number of its sample.
    /// </summary>
    /// <param name="corner">The corner: bit <c>i</c> set takes the upper neighbor along input <c>i</c>.</param>
    /// <param name="inputCount">The number of inputs.</param>
    /// <param name="fraction">How far the position lies between the neighbors along each input.</param>
    /// <param name="low">The lower neighbor along each input.</param>
    /// <param name="high">The upper neighbor along each input.</param>
    /// <param name="group">Receives the number of the sample (its outputs are next to each other).</param>
    /// <returns>The product of the nearness along every input.</returns>
    private double CornerWeight(
        int corner,
        int inputCount,
        ReadOnlySpan<double> fraction,
        ReadOnlySpan<int> low,
        ReadOnlySpan<int> high,
        out long group)
    {
        var weight = 1.0;
        group = 0;
        for (var index = 0; index < inputCount; index++)
        {
            var upper = ((corner >> index) & 1) == 1;
            weight *= upper ? fraction[index] : 1.0 - fraction[index];
            group += (upper ? high[index] : low[index]) * _stride[index];
        }

        return weight;
    }

    /// <summary>
    ///     Reads one raw sample value.
    /// </summary>
    /// <remarks>
    ///     The loader checked that the table is complete and the grid position is clipped to the grid, so the bytes
    ///     read are in range. Whole bytes (8, 16, 24, and 32 bits) are read directly, the other widths bit by bit.
    /// </remarks>
    /// <param name="index">The number of the value: the sample number times the outputs, plus the output.</param>
    /// <returns>The value, from 0 to <c>2<sup>bits</sup> − 1</c>.</returns>
    private double ReadSample(long index)
    {
        var bitOffset = index * _bitsPerSample;
        long value = 0;
        if ((_bitsPerSample & 7) == 0)
        {
            var at = (int)(bitOffset >> 3);
            for (var part = 0; part < _bitsPerSample >> 3; part++)
            {
                value = (value << 8) | _samples[at + part];
            }

            return value;
        }

        for (var bit = 0; bit < _bitsPerSample; bit++)
        {
            var position = bitOffset + bit;
            value = (value << 1) | (long)((_samples[(int)(position >> 3)] >> (7 - (int)(position & 7))) & 1);
        }

        return value;
    }
}
