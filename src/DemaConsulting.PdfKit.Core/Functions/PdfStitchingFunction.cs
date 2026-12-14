using System.Collections.ObjectModel;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A function of type 3, stitching (ISO 32000-2 §7.10.4): one input whose domain is divided into subdomains, each
///     served by another one-input function whose input is rescaled to its own domain.
/// </summary>
/// <remarks>
///     <para>
///         Stitching builds the piecewise gradients of axial and radial shadings from simple exponential pieces. The
///         subdomain <c>i</c> is <c>[Bounds[i−1], Bounds[i])</c> (the first starts at the domain's start and the last
///         includes its end); the input there is mapped from the subdomain to the two numbers of <c>Encode</c> for
///         that piece and handed to the piece, which clips it to its own domain. The pieces all have the same number
///         of outputs. The loader limits the depth of nested stitching functions and the number of functions of a
///         document, and rejects a function that contains itself, so the evaluation depth is bounded.
///     </para>
///     <para>
///         A piece that fails at run time makes this function fail. <see cref="PdfFunction.Breakpoints"/> are the
///         bounds that lie strictly inside the domain together with the breakpoints of nested stitching pieces, each
///         mapped back through the inverse of its piece's linear map (a reversed <c>/Encode</c> pair reverses the
///         map); a nested point that falls outside its piece's subdomain is dropped, and so are all the points of a
///         piece whose subdomain is empty or whose encoding is constant. Immutable and thread-safe.
///     </para>
/// </remarks>
internal sealed class PdfStitchingFunction : PdfFunction
{
    /// <summary>
    ///     The functions of the subdomains (<c>/Functions</c>), at least one.
    /// </summary>
    private readonly PdfFunction[] _functions;

    /// <summary>
    ///     The bounds between the subdomains (<c>/Bounds</c>): one fewer than the functions.
    /// </summary>
    private readonly double[] _bounds;

    /// <summary>
    ///     The encoding of each subdomain (<c>/Encode</c>): two numbers for each function.
    /// </summary>
    private readonly double[] _encode;

    /// <summary>
    ///     The interior stitching bounds, including those of nested stitching functions mapped into this function's
    ///     domain, sorted and without duplicates.
    /// </summary>
    private readonly ReadOnlyCollection<double> _breakpoints;

    /// <summary>
    ///     The largest relative distance at which two stitching points count as one (a nested bound mapped back
    ///     through <c>/Encode</c> is rounded).
    /// </summary>
    private const double BreakpointTolerance = 1e-12;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfStitchingFunction"/> class.
    /// </summary>
    /// <param name="domain">The domain, one pair.</param>
    /// <param name="range">The range with one pair for each output, or null.</param>
    /// <param name="functions">The functions of the subdomains: one input each and the same number of outputs; at least one.</param>
    /// <param name="bounds">The bounds, one fewer than the functions, not decreasing and within the domain.</param>
    /// <param name="encode">The encoding, two numbers for each function.</param>
    internal PdfStitchingFunction(double[] domain, double[]? range, PdfFunction[] functions, double[] bounds, double[] encode)
        : base(3, domain, range, functions[0].OutputCount, 1 + functions.Max(piece => piece.EstimatedCost))
    {
        _functions = functions;
        _bounds = bounds;
        _encode = encode;
        _breakpoints = Array.AsReadOnly(FindBreakpoints(domain, functions, bounds, encode));
    }

    /// <inheritdoc/>
    public override IReadOnlyList<double> Breakpoints => _breakpoints;

    /// <inheritdoc/>
    internal override PdfFunctionFailure EvaluateCore(ReadOnlySpan<double> input, Span<double> output)
    {
        // Find the subdomain: the first whose upper bound is above the input; the last takes the rest
        var x = input[0];
        var piece = 0;
        while (piece < _bounds.Length && x >= _bounds[piece])
        {
            piece++;
        }

        // The subdomain's edges: the domain's edges at the ends, the bounds between
        var low = piece == 0 ? Domain[0] : _bounds[piece - 1];
        var high = piece == _bounds.Length ? Domain[1] : _bounds[piece];

        // Rescale the input to the piece's encoding and let the piece compute (it clips to its own domain)
        Span<double> encoded = stackalloc double[1];
        encoded[0] = Interpolate(x, low, high, _encode[2 * piece], _encode[(2 * piece) + 1]);
        return _functions[piece].EvaluateChecked(encoded, output);
    }

    /// <summary>
    ///     Finds the interior points at which the function changes piece: the bounds, and the bounds of nested
    ///     stitching functions mapped back into the domain.
    /// </summary>
    /// <param name="domain">The domain, one pair.</param>
    /// <param name="functions">The functions of the subdomains.</param>
    /// <param name="bounds">The bounds between the subdomains.</param>
    /// <param name="encode">The encoding of each subdomain.</param>
    /// <returns>The points, strictly inside the domain, ascending, and without duplicates.</returns>
    private static double[] FindBreakpoints(double[] domain, PdfFunction[] functions, double[] bounds, double[] encode)
    {
        var start = Math.Min(domain[0], domain[1]);
        var end = Math.Max(domain[0], domain[1]);
        var points = new List<double>();
        for (var piece = 0; piece < functions.Length; piece++)
        {
            // The bound after the piece (the last piece has none)
            if (piece < bounds.Length && bounds[piece] > start && bounds[piece] < end)
            {
                points.Add(bounds[piece]);
            }

            // The nested bounds of the piece, mapped out of its encoding
            if (functions[piece].Breakpoints.Count > 0)
            {
                var low = piece == 0 ? domain[0] : bounds[piece - 1];
                var high = piece == bounds.Length ? domain[1] : bounds[piece];
                MapNested(points, functions[piece].Breakpoints, low, high, encode[2 * piece], encode[(2 * piece) + 1]);
            }
        }

        points.Sort();
        var distinct = new List<double>(points.Count);
        foreach (var point in points)
        {
            if (distinct.Count == 0 || point - distinct[^1] > BreakpointTolerance * Math.Max(1.0, Math.Abs(point)))
            {
                distinct.Add(point);
            }
        }

        return [.. distinct];
    }

    /// <summary>
    ///     Maps the breakpoints of a piece back to the domain through the inverse of the piece's linear map from its
    ///     subdomain to its encoding (which may run backward), keeping those inside the subdomain.
    /// </summary>
    /// <param name="points">Receives the mapped points.</param>
    /// <param name="nested">The breakpoints of the piece, in its own input.</param>
    /// <param name="low">The start of the subdomain.</param>
    /// <param name="high">The end of the subdomain.</param>
    /// <param name="encodeStart">The encoding of the start of the subdomain.</param>
    /// <param name="encodeEnd">The encoding of the end of the subdomain.</param>
    private static void MapNested(List<double> points, IReadOnlyList<double> nested, double low, double high, double encodeStart, double encodeEnd)
    {
        // An empty subdomain or a constant encoding gives the piece one input value, so its bounds are never crossed
        var encodeSpan = encodeEnd - encodeStart;
        if (Math.Abs(encodeSpan) < double.Epsilon || Math.Abs(high - low) < double.Epsilon)
        {
            return;
        }

        foreach (var point in nested)
        {
            var mapped = low + ((point - encodeStart) * (high - low) / encodeSpan);
            if (mapped > Math.Min(low, high) && mapped < Math.Max(low, high))
            {
                points.Add(mapped);
            }
        }
    }
}
