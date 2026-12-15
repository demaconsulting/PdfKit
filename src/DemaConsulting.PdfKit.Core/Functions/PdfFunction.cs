using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A PDF function (ISO 32000-2 §7.10): a mapping from <see cref="InputCount"/> numbers to
///     <see cref="OutputCount"/> numbers that a document uses for tint transforms of separation and DeviceN color
///     spaces, shadings, transfer functions, and halftones, read into a typed model that can be evaluated.
/// </summary>
/// <remarks>
///     <para>
///         <b>Why it exists.</b> A function is PDF semantics with well-defined domain and range clipping and a small
///         PostScript-subset interpreter. Every consumer that turns a Separation or DeviceN sample into a color, or
///         samples a shading, needs the same evaluator; one hardened implementation next to the typed color space
///         model (<see cref="PdfSeparationColorSpace.TintTransformFunction"/>) serves them all. Like the rest of
///         PdfKit it works on component values only: it never decodes pixels and does no color management.
///     </para>
///     <para>
///         <b>Types.</b> <see cref="Load"/> reads function types 0 (sampled), 2 (exponential interpolation), 3
///         (stitching), and 4 (PostScript calculator) and gives a function of that kind; <see cref="FunctionType"/>
///         tells which. A sampled function interpolates multilinearly between its samples, which is exact for
///         <c>/Order 1</c>; <c>/Order 3</c> (cubic spline interpolation) is read but evaluated linearly, so its
///         results between samples can differ slightly from a viewer that uses splines. A function that is not any of
///         these, or is damaged, is not loaded.
///     </para>
///     <para>
///         <b>Evaluation.</b> <see cref="Evaluate"/> clips each input to its <see cref="Domain"/> (ISO 32000-2
///         §7.10.1; a NaN input counts as the lower bound) and each output to its <see cref="Range"/> when there is
///         one, and never allocates. Defects that only show at run time (a PostScript program that underflows its
///         stack, divides by zero, or leaves a boolean as its result; a sample table shorter than its
///         <c>/Size</c> says; a result that is NaN or infinite) do not throw: <see cref="Evaluate"/> returns
///         <see langword="false"/> and writes outputs of 0 clipped to the range.
///     </para>
///     <para>
///         <b>Limits.</b> A function is loaded with bounded work and memory: at most 32 inputs and 32 outputs; a
///         sampled function has at most 8 inputs and 4,194,304 samples (<c>product(Size) × outputs</c>, at most 16 MiB
///         of decoded sample data, decoded through the stream's filters with a limit on the output); a stitching
///         function nests at most 16 deep and a loaded function holds at most 1,024 functions in all, a function that
///         contains itself is not loaded; a PostScript program is at most 256 KiB, 8,192 instructions, and 16 blocks
///         deep, its operand stack holds at most 100 values (the limit of the standard), and an evaluation runs at
///         most 65,536 instructions.
///     </para>
///     <para>
///         <b>Reasons, breakpoints, and cost.</b> <see cref="Load"/> throws a <see cref="PdfException"/> for a
///         function that cannot be loaded, and <see cref="Evaluate"/> only says that it failed; <see cref="TryLoad"/>,
///         <see cref="TryLoadAll"/>, and <see cref="TryEvaluate"/> never throw for damage and also give a
///         <see cref="PdfFunctionFailure"/> (unsupported, malformed, or a limit), returned and never stored, so the
///         function stays immutable. <see cref="Breakpoints"/> lists where a stitching function changes piece, and
///         <see cref="EstimatedCost"/> is a relative hint of the work of one evaluation.
///     </para>
///     <para>
///         Immutable and safe for concurrent use: a function can be loaded once and evaluated from many threads.
///         It holds copies of what it needs (the samples are decoded when it is loaded), so it stays usable after the
///         document is disposed.
///     </para>
/// </remarks>
public abstract class PdfFunction
{
    /// <summary>
    ///     The most inputs a function can have: the largest number of values that fit the PostScript operand stack
    ///     comfortably, and the bound of the domain array.
    /// </summary>
    internal const int MaxInputs = 32;

    /// <summary>
    ///     The most outputs a function can have.
    /// </summary>
    internal const int MaxOutputs = 32;

    /// <summary>
    ///     The input domain as stored: a minimum and a maximum for each input.
    /// </summary>
    private readonly double[] _domain;

    /// <summary>
    ///     The output range as stored, or null when the function has none.
    /// </summary>
    private readonly double[]? _range;

    /// <summary>
    ///     The read-only view of <see cref="_domain"/>, made once.
    /// </summary>
    private readonly ReadOnlyCollection<double> _domainView;

    /// <summary>
    ///     The read-only view of <see cref="_range"/>, made once, or null.
    /// </summary>
    private readonly ReadOnlyCollection<double>? _rangeView;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFunction"/> class. Only the functions of this library derive
    ///     from it, which keeps the set of types closed.
    /// </summary>
    /// <param name="functionType">The <c>/FunctionType</c>: 0, 2, 3, or 4.</param>
    /// <param name="domain">The validated domain: pairs of finite numbers, 1 to <see cref="MaxInputs"/> pairs.</param>
    /// <param name="range">The validated range, 1 to <see cref="MaxOutputs"/> pairs of finite numbers, or null.</param>
    /// <param name="outputCount">The number of outputs.</param>
    /// <param name="estimatedCost">The relative cost of one evaluation, at least 1 (see <see cref="EstimatedCost"/>).</param>
    private protected PdfFunction(int functionType, double[] domain, double[]? range, int outputCount, int estimatedCost)
    {
        FunctionType = functionType;
        OutputCount = outputCount;
        EstimatedCost = estimatedCost;
        _domain = domain;
        _range = range;
        _domainView = Array.AsReadOnly(domain);
        _rangeView = range is null ? null : Array.AsReadOnly(range);
    }

    /// <summary>
    ///     Gets the function type (<c>/FunctionType</c>): 0 for a sampled function, 2 for exponential interpolation,
    ///     3 for stitching, and 4 for a PostScript calculator.
    /// </summary>
    public int FunctionType { get; }

    /// <summary>
    ///     Gets the input domain (<c>/Domain</c>): a minimum and a maximum for each input, <c>2 × InputCount</c>
    ///     finite numbers; each input is clipped to its pair before the function is evaluated.
    /// </summary>
    public IReadOnlyList<double> Domain => _domainView;

    /// <summary>
    ///     Gets the output range (<c>/Range</c>): a minimum and a maximum for each output, <c>2 × OutputCount</c>
    ///     finite numbers; each output is clipped to its pair. Null for an exponential or stitching function that has
    ///     none (the entry is optional for types 2 and 3 and required for types 0 and 4).
    /// </summary>
    public IReadOnlyList<double>? Range => _rangeView;

    /// <summary>
    ///     Gets the number of inputs <c>m</c>: 1 for an exponential or stitching function, 1 to 8 for a sampled
    ///     function, 1 to 32 for a PostScript calculator.
    /// </summary>
    public int InputCount => _domain.Length / 2;

    /// <summary>
    ///     Gets the number of outputs <c>n</c>, from 1 to 32.
    /// </summary>
    public int OutputCount { get; }

    /// <summary>
    ///     Gets a hint of what one evaluation costs, in relative units (not time): use it to compare functions and to
    ///     budget evaluations, for example per pixel, never as a measure of seconds.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The unit is roughly one primitive step (a sample read, an arithmetic operation, an instruction run), and
    ///         the value is an upper bound for the work of one <see cref="Evaluate"/>, at least 1:
    ///     </para>
    ///     <list type="bullet">
    ///         <item>type 0 (sampled): <c>2<sup>m</sup> × n</c>, the samples blended for one result, with <c>m</c>
    ///         inputs and <c>n</c> outputs (the size of the table does not matter);</item>
    ///         <item>type 2 (exponential): <c>1 + n</c>, the power and one blend for each output;</item>
    ///         <item>type 3 (stitching): 1 plus the largest cost of its pieces (one piece is evaluated), nested ones
    ///         included;</item>
    ///         <item>type 4 (PostScript calculator): the number of compiled instructions (a program has only forward
    ///         jumps, so each runs at most once).</item>
    ///     </list>
    /// </remarks>
    public int EstimatedCost { get; }

    /// <summary>
    ///     Gets the interior points of the input domain at which a stitching function changes from one piece to the
    ///     next, in ascending order and without duplicates; empty for every other type.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         For a type 3 function these are the numbers of its <c>/Bounds</c> that lie strictly inside its
    ///         <see cref="Domain"/>, plus the breakpoints of nested type 3 pieces. A nested piece's bounds are in the
    ///         piece's own input, so each is mapped back into this function's domain through the inverse of the
    ///         piece's linear map (the subdomain of the piece to its <c>/Encode</c> pair, which may be reversed); a
    ///         mapped point outside the piece's subdomain is dropped, and a piece with an empty subdomain or a
    ///         constant encoding (the two <c>/Encode</c> numbers are equal) contributes none. Points that differ by
    ///         less than a relative 10<sup>−12</sup> count as one. A shading uses them for hard stops in a gradient.
    ///     </para>
    ///     <para>
    ///         The sampled, exponential, and PostScript calculator functions have no breakpoints, although their
    ///         values need not be smooth. The list is computed when the function is loaded and shared by every call.
    ///     </para>
    /// </remarks>
    public virtual IReadOnlyList<double> Breakpoints => [];

    /// <summary>
    ///     Loads a function from the object a document stores it as.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The object is the value of a <c>/Function</c> entry (of a shading), the tint transform of a color space
    ///         (<see cref="PdfSeparationColorSpace.TintTransform"/>), or any other function: a function dictionary, or a
    ///         stream for a sampled or PostScript calculator function, given directly or as a reference. Loading
    ///         decodes the stream data of a sampled function and parses a PostScript program once, so that
    ///         <see cref="Evaluate"/> only computes.
    ///     </para>
    ///     <para>
    ///         A function that cannot be loaded throws: a missing or unreadable object, an unknown type, missing or
    ///         malformed entries (<c>/Domain</c>, <c>/Range</c>, <c>/Size</c>, <c>/Bounds</c>, and the like, or arrays of
    ///         the wrong length), a sample table or program that is too large, a stream that cannot be decoded, a
    ///         program that does not parse, and a stitching function that contains itself or is nested too deep. The
    ///         exception is a <see cref="PdfFormatException"/> with the code <see cref="PdfErrorCodes.FormatMalformed"/>,
    ///         a <see cref="PdfUnsupportedFeatureException"/> with <see cref="PdfErrorCodes.FeatureUnsupported"/>, or
    ///         a <see cref="PdfFormatException"/> with <see cref="PdfErrorCodes.LimitExceeded"/>, by the
    ///         <see cref="PdfFunctionFailure"/> that <see cref="TryLoad"/> reports. The limits are listed in the
    ///         remarks of <see cref="PdfFunction"/>. Use <see cref="TryLoad"/> when damage is an ordinary result; it
    ///         never throws for it.
    ///     </para>
    ///     <para>
    ///         Reads the objects it needs through <paramref name="resolver"/> and is not safe against concurrent
    ///         changes of the document.
    ///     </para>
    /// </remarks>
    /// <param name="resolver">The document, or another resolver of the references in the function; must not be null.</param>
    /// <param name="function">The function object, a reference to it, or null.</param>
    /// <returns>The function; never null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resolver"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and a reference must be resolved.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when <paramref name="function"/> is null, is not a function, is damaged, or is beyond a limit.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the function uses something PdfKit does not support.</exception>
    public static PdfFunction Load(IPdfObjectResolver resolver, PdfObject? function)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        var loader = new FunctionLoader(resolver);
        return loader.Load(function) ?? throw CreateLoadException(loader.Failure);
    }

    /// <summary>
    ///     Loads the functions of an entry that may hold one function or an array of functions, as a shading's
    ///     <c>/Function</c> does.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A shading may give one function with <c>n</c> outputs (one color component per output), or an array of
    ///         <c>n</c> functions of one output each (ISO 32000-2 §8.7.4.3). This method gives both shapes as a list:
    ///         a single function is a list of one; an array is the list of its functions in order, each loaded like
    ///         <see cref="Load"/>. A consumer evaluates every function of the list at the same input and takes the
    ///         outputs in order. The array is not checked against the color space: a consumer verifies that the
    ///         outputs add up to the components it needs. At most 32 functions are read from an array.
    ///     </para>
    ///     <para>
    ///         As <see cref="Load"/>, damage throws: one function of the array that cannot be loaded makes the whole
    ///         entry unusable, because dropping it would shift the components.
    ///     </para>
    /// </remarks>
    /// <param name="resolver">The document, or another resolver of the references in the functions; must not be null.</param>
    /// <param name="functions">A function, an array of functions, a reference to either, or null.</param>
    /// <returns>The functions, at least one; never null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resolver"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and a reference must be resolved.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when <paramref name="functions"/> is null, is empty, has a function that cannot be loaded, or is beyond
    ///     a limit.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a function uses something PdfKit does not support.</exception>
    public static IReadOnlyList<PdfFunction> LoadAll(IPdfObjectResolver resolver, PdfObject? functions)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        var loader = new FunctionLoader(resolver);
        return loader.LoadAll(functions) ?? throw CreateLoadException(loader.Failure);
    }

    /// <summary>
    ///     Creates the exception for a function that could not be loaded.
    /// </summary>
    /// <param name="failure">The reason the loader reports.</param>
    /// <returns>The exception to throw: unsupported, limit, or malformed.</returns>
    private static PdfException CreateLoadException(PdfFunctionFailure failure) => failure switch
    {
        PdfFunctionFailure.Unsupported => new PdfUnsupportedFeatureException("The function uses a type, sample size, operator, or filter that is not supported.")
        {
            Feature = "function",
        },
        PdfFunctionFailure.LimitExceeded => new PdfFormatException("The function is beyond a limit on its size, nesting, or number of functions.")
        {
            Code = PdfErrorCodes.LimitExceeded,
        },
        _ => new PdfFormatException("The function is missing, is not a function, or is damaged."),
    };

    /// <summary>
    ///     Loads a function as <see cref="Load"/> does and, when that is not possible, says why instead of throwing.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Unlike <see cref="Load"/>, damage never throws. The reason is the first defect found: for a stitching
    ///         function, the defect of the piece that failed. A missing or non-function object, a missing or wrong
    ///         entry, a stream that cannot be decoded, a program that does not parse, and a function that contains
    ///         itself are <see cref="PdfFunctionFailure.Malformed"/>; a <c>/FunctionType</c> other than 0, 2, 3, and
    ///         4, an unsupported <c>/BitsPerSample</c>, an unknown operator of a program, and function data that uses
    ///         a filter PdfKit does not know are <see cref="PdfFunctionFailure.Unsupported"/>; a limit listed in the
    ///         remarks of <see cref="PdfFunction"/> is <see cref="PdfFunctionFailure.LimitExceeded"/>.
    ///     </para>
    ///     <para>
    ///         Only an <see cref="ObjectDisposedException"/> is passed on, as for <see cref="Load"/>.
    ///     </para>
    /// </remarks>
    /// <param name="resolver">The document, or another resolver of the references in the function; must not be null.</param>
    /// <param name="source">The function object, a reference to it, or null.</param>
    /// <param name="function">Receives the function; null when it could not be loaded.</param>
    /// <param name="failure">Receives <see cref="PdfFunctionFailure.None"/> when the function was loaded, otherwise the reason.</param>
    /// <returns><see langword="true"/> when the function was loaded.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resolver"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and a reference must be resolved.</exception>
    public static bool TryLoad(
        IPdfObjectResolver resolver,
        PdfObject? source,
        [NotNullWhen(true)] out PdfFunction? function,
        out PdfFunctionFailure failure)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        var loader = new FunctionLoader(resolver);
        function = loader.Load(source);
        failure = function is null ? loader.Failure : PdfFunctionFailure.None;
        return function is not null;
    }

    /// <summary>
    ///     Loads the functions of an entry that may hold one function or an array of them as <see cref="LoadAll"/>
    ///     does and, when that is not possible, says why.
    /// </summary>
    /// <remarks>
    ///     The reason is the first defect found, classified as for <see cref="TryLoad"/>; an empty array is
    ///     <see cref="PdfFunctionFailure.Malformed"/> and one with more than 32 functions is
    ///     <see cref="PdfFunctionFailure.LimitExceeded"/>.
    /// </remarks>
    /// <param name="resolver">The document, or another resolver of the references in the functions; must not be null.</param>
    /// <param name="source">A function, an array of functions, a reference to either, or null.</param>
    /// <param name="functions">Receives the functions, at least one; null when they could not be loaded.</param>
    /// <param name="failure">Receives <see cref="PdfFunctionFailure.None"/> when the functions were loaded, otherwise the reason.</param>
    /// <returns><see langword="true"/> when the functions were loaded.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resolver"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and a reference must be resolved.</exception>
    public static bool TryLoadAll(
        IPdfObjectResolver resolver,
        PdfObject? source,
        [NotNullWhen(true)] out IReadOnlyList<PdfFunction>? functions,
        out PdfFunctionFailure failure)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        var loader = new FunctionLoader(resolver);
        functions = loader.LoadAll(source);
        failure = functions is null ? loader.Failure : PdfFunctionFailure.None;
        return functions is not null;
    }

    /// <summary>
    ///     Evaluates the function.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Each input is clipped to its pair of <see cref="Domain"/> (a NaN input counts as the lower bound, an
    ///         infinite one as the nearer bound), the function is computed, and each output is clipped to its pair of
    ///         <see cref="Range"/> when there is one. Nothing is allocated, and the method is safe for concurrent use.
    ///     </para>
    ///     <para>
    ///         When the function cannot give a result (see the remarks of <see cref="PdfFunction"/>), the outputs are
    ///         0 clipped to the range and the result is <see langword="false"/>; the outputs are always written. A
    ///         caller that must not use a wrong color checks the result.
    ///     </para>
    /// </remarks>
    /// <param name="input">The input values; at least <see cref="InputCount"/> (more are ignored).</param>
    /// <param name="output">Receives the output values; at least <see cref="OutputCount"/> (more are left alone).</param>
    /// <returns><see langword="true"/> when the outputs are the result of the function; <see langword="false"/> when it failed at run time.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="input"/> holds fewer than <see cref="InputCount"/> values or
    ///     <paramref name="output"/> has room for fewer than <see cref="OutputCount"/> values: a call that cannot be
    ///     right (it is a defect of the caller, not of the document).
    /// </exception>
    public bool Evaluate(ReadOnlySpan<double> input, Span<double> output) =>
        EvaluateChecked(input, output) == PdfFunctionFailure.None;

    /// <summary>
    ///     Evaluates the function as <see cref="Evaluate"/> does and, when it cannot give a result, says why.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The outputs, the clipping, and the buffer checks are those of <see cref="Evaluate"/>, which this method
    ///         agrees with: it returns <see langword="true"/> exactly when <see cref="Evaluate"/> does. The reason is
    ///         <see cref="PdfFunctionFailure.LimitExceeded"/> when a PostScript program runs out of its 65,536
    ///         instructions or 100 stack values, and <see cref="PdfFunctionFailure.Malformed"/> for every other defect
    ///         that shows at run time (a stack underflow, a division by zero, an operand of the wrong type, a boolean
    ///         or too few values left as the result, a result that is NaN or infinite). The failure is returned, not
    ///         stored, so the function stays immutable and the method is safe for concurrent use. Nothing is allocated.
    ///     </para>
    /// </remarks>
    /// <param name="input">The input values; at least <see cref="InputCount"/> (more are ignored).</param>
    /// <param name="output">Receives the output values; at least <see cref="OutputCount"/> (more are left alone).</param>
    /// <param name="failure">Receives <see cref="PdfFunctionFailure.None"/> when the outputs are the result, otherwise the reason.</param>
    /// <returns><see langword="true"/> when the outputs are the result of the function; <see langword="false"/> when it failed at run time.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="input"/> holds fewer than <see cref="InputCount"/> values or
    ///     <paramref name="output"/> has room for fewer than <see cref="OutputCount"/> values.
    /// </exception>
    public bool TryEvaluate(ReadOnlySpan<double> input, Span<double> output, out PdfFunctionFailure failure)
    {
        failure = EvaluateChecked(input, output);
        return failure == PdfFunctionFailure.None;
    }

    /// <summary>
    ///     Describes the function, for diagnostics.
    /// </summary>
    /// <returns>For example <c>function type 2 (in: 1, out: 3)</c>.</returns>
    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"function type {FunctionType} (in: {InputCount}, out: {OutputCount})");

    /// <summary>
    ///     Evaluates the function: clips the inputs, computes, and clips the outputs.
    /// </summary>
    /// <param name="input">The input values; at least <see cref="InputCount"/>.</param>
    /// <param name="output">Receives the output values; at least <see cref="OutputCount"/>.</param>
    /// <returns><see cref="PdfFunctionFailure.None"/> when the outputs are the result; otherwise why not.</returns>
    /// <exception cref="ArgumentException">Thrown when a buffer is too short.</exception>
    internal PdfFunctionFailure EvaluateChecked(ReadOnlySpan<double> input, Span<double> output)
    {
        // The spans must be large enough: a short buffer is a caller defect and would otherwise give wrong colors
        var inputCount = InputCount;
        if (input.Length < inputCount)
        {
            throw new ArgumentException($"The input must hold {inputCount} value(s).", nameof(input));
        }

        if (output.Length < OutputCount)
        {
            throw new ArgumentException($"The output must have room for {OutputCount} value(s).", nameof(output));
        }

        // Clip the inputs to the domain
        Span<double> clipped = stackalloc double[MaxInputs];
        clipped = clipped[..inputCount];
        for (var index = 0; index < inputCount; index++)
        {
            clipped[index] = Clip(input[index], _domain[2 * index], _domain[(2 * index) + 1]);
        }

        // Compute; a result that is not a finite number is a failure, so that no color is made of it
        var result = output[..OutputCount];
        var failure = EvaluateCore(clipped, result);
        if (failure == PdfFunctionFailure.None && !AllFinite(result))
        {
            failure = PdfFunctionFailure.Malformed;
        }

        if (failure != PdfFunctionFailure.None)
        {
            result.Clear();
        }

        // Clip the outputs to the range
        if (_range is not null)
        {
            for (var index = 0; index < result.Length; index++)
            {
                result[index] = Clip(result[index], _range[2 * index], _range[(2 * index) + 1]);
            }
        }

        return failure;
    }

    /// <summary>
    ///     Computes the function for inputs that are already clipped to the domain.
    /// </summary>
    /// <param name="input">The clipped inputs, exactly <see cref="InputCount"/>.</param>
    /// <param name="output">Receives the outputs, exactly <see cref="OutputCount"/>; the range is applied afterwards.</param>
    /// <returns><see cref="PdfFunctionFailure.None"/> when the outputs are valid; otherwise the kind of failure at run time.</returns>
    internal abstract PdfFunctionFailure EvaluateCore(ReadOnlySpan<double> input, Span<double> output);

    /// <summary>
    ///     Clips a value to the interval between two bounds, given in either order.
    /// </summary>
    /// <param name="value">The value; NaN gives the lower bound.</param>
    /// <param name="first">One bound.</param>
    /// <param name="second">The other bound.</param>
    /// <returns>The value within the bounds.</returns>
    internal static double Clip(double value, double first, double second)
    {
        var low = Math.Min(first, second);
        return double.IsNaN(value) ? low : Math.Clamp(value, low, Math.Max(first, second));
    }

    /// <summary>
    ///     Maps a value linearly from one interval to another, the Interpolate function of ISO 32000-2 §7.10.2.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="inputMin">The start of the source interval.</param>
    /// <param name="inputMax">The end of the source interval.</param>
    /// <param name="outputMin">The start of the target interval.</param>
    /// <param name="outputMax">The end of the target interval.</param>
    /// <returns>The mapped value; the start of the target interval when the source interval is empty.</returns>
    internal static double Interpolate(double value, double inputMin, double inputMax, double outputMin, double outputMax)
    {
        var span = inputMax - inputMin;
        return Math.Abs(span) < double.Epsilon ? outputMin : outputMin + ((value - inputMin) * (outputMax - outputMin) / span);
    }

    /// <summary>
    ///     Determines whether every value is a finite number.
    /// </summary>
    /// <param name="values">The values.</param>
    /// <returns><see langword="true"/> when none is NaN or infinite.</returns>
    private static bool AllFinite(ReadOnlySpan<double> values)
    {
        foreach (var value in values)
        {
            if (!double.IsFinite(value))
            {
                return false;
            }
        }

        return true;
    }
}
