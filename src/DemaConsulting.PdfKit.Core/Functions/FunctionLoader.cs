using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Reads function objects into the typed <see cref="PdfFunction"/> model, bounding the work and memory a hostile
///     document can make it spend.
/// </summary>
/// <remarks>
///     <para>
///         The loader never throws for damage: every entry that is missing, malformed, or beyond a limit gives null for
///         the function concerned (and so for every function that contains it). Only an
///         <see cref="ObjectDisposedException"/> (the document is disposed) is passed on. A function that is reached
///         through a reference is loaded once per loader (the result is remembered, also a failure), so a stitching
///         function that shares its pieces costs what its distinct pieces cost; a reference that is reached again
///         while it is being loaded is a cycle and gives null. Nesting deeper than <see cref="MaxDepth"/> levels, and
///         more than <see cref="MaxFunctions"/> functions in one load, also give null.
///     </para>
///     <para>
///         A loader serves one load at a time and is not thread-safe; <see cref="PdfFunction.TryLoad"/> makes a new one
///         for each call.
///     </para>
/// </remarks>
internal sealed class FunctionLoader
{
    /// <summary>
    ///     The deepest nesting of functions: a stitching function inside a stitching function, and so on.
    /// </summary>
    internal const int MaxDepth = 16;

    /// <summary>
    ///     The most functions one load reads, nested ones included.
    /// </summary>
    internal const int MaxFunctions = 1024;

    /// <summary>
    ///     The most functions an array given to <see cref="LoadAll"/> may hold.
    /// </summary>
    internal const int MaxArrayFunctions = PdfFunction.MaxOutputs;

    /// <summary>
    ///     The document that resolves references.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     The functions loaded through a reference, by identity of the reference (a failure is null).
    /// </summary>
    private readonly Dictionary<PdfObjectId, PdfFunction?> _loaded = [];

    /// <summary>
    ///     The references being loaded, which detects a function that contains itself.
    /// </summary>
    private readonly HashSet<PdfObjectId> _open = [];

    /// <summary>
    ///     The number of functions read so far.
    /// </summary>
    private int _count;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FunctionLoader"/> class.
    /// </summary>
    /// <param name="resolver">The document that resolves references.</param>
    public FunctionLoader(IPdfObjectResolver resolver)
    {
        _resolver = resolver;
    }

    /// <summary>
    ///     Gets the reason the last load gave null: the first defect found, which is the cause of every null that
    ///     follows from it. <see cref="PdfFunctionFailure.None"/> when nothing failed.
    /// </summary>
    public PdfFunctionFailure Failure { get; private set; }

    /// <summary>
    ///     Loads a function.
    /// </summary>
    /// <param name="value">The function object, a reference to it, or null.</param>
    /// <returns>The function; null when it is absent, not a function, or damaged.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfFunction? Load(PdfObject? value) => LoadAt(value, 1);

    /// <summary>
    ///     Loads one function or an array of functions.
    /// </summary>
    /// <param name="value">A function, an array of functions, a reference to either, or null.</param>
    /// <returns>The functions, at least one; null when the value is absent or a function cannot be loaded.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public IReadOnlyList<PdfFunction>? LoadAll(PdfObject? value)
    {
        if (Resolve(value) is not PdfArray array)
        {
            return Load(value) is { } single ? [single] : null;
        }

        if (array.Count == 0)
        {
            return Fail<IReadOnlyList<PdfFunction>>(PdfFunctionFailure.Malformed);
        }

        if (array.Count > MaxArrayFunctions)
        {
            return Fail<IReadOnlyList<PdfFunction>>(PdfFunctionFailure.LimitExceeded);
        }

        var functions = new List<PdfFunction>(array.Count);
        foreach (var item in array)
        {
            if (LoadAt(item, 1) is not { } function)
            {
                return null;
            }

            functions.Add(function);
        }

        return functions.AsReadOnly();
    }

    /// <summary>
    ///     Loads a function at a nesting depth, through the memory of references.
    /// </summary>
    /// <param name="value">The function object, possibly a reference.</param>
    /// <param name="depth">The nesting depth; 1 for the function asked for.</param>
    /// <returns>The function, or null.</returns>
    private PdfFunction? LoadAt(PdfObject? value, int depth)
    {
        if (value is not PdfReference reference)
        {
            return LoadResolved(Resolve(value), depth);
        }

        // A reference loaded before gives the same result; one being loaded is a cycle
        if (_loaded.TryGetValue(reference.Id, out var known))
        {
            return known;
        }

        if (!_open.Add(reference.Id))
        {
            // A function that contains itself
            return Fail<PdfFunction>(PdfFunctionFailure.Malformed);
        }

        var function = LoadResolved(Resolve(reference), depth);
        _open.Remove(reference.Id);
        _loaded[reference.Id] = function;
        return function;
    }

    /// <summary>
    ///     Records why a load gave null, keeping the first reason, which is the root cause of the nulls that follow.
    /// </summary>
    /// <typeparam name="T">The type of the null the caller returns.</typeparam>
    /// <param name="kind">The reason.</param>
    /// <returns>Always null.</returns>
    private T? Fail<T>(PdfFunctionFailure kind)
        where T : class
    {
        if (Failure == PdfFunctionFailure.None)
        {
            Failure = kind;
        }

        return null;
    }

    /// <summary>
    ///     Loads a function from its resolved object.
    /// </summary>
    /// <param name="resolved">The function dictionary or stream, or null.</param>
    /// <param name="depth">The nesting depth.</param>
    /// <returns>The function, or null.</returns>
    private PdfFunction? LoadResolved(PdfObject? resolved, int depth)
    {
        // Only dictionaries and streams are functions, and the work is bounded
        var dictionary = resolved switch
        {
            PdfStream stream => stream.Dictionary,
            PdfDictionary plain => plain,
            _ => null,
        };
        if (dictionary is null)
        {
            return Fail<PdfFunction>(PdfFunctionFailure.Malformed);
        }

        if (depth > MaxDepth || ++_count > MaxFunctions)
        {
            return Fail<PdfFunction>(PdfFunctionFailure.LimitExceeded);
        }

        // The type decides what is supported; only then is the rest of the dictionary read
        if (ReadInteger(dictionary.Get("FunctionType")) is not { } type)
        {
            return Fail<PdfFunction>(PdfFunctionFailure.Malformed);
        }

        if (type is not (0 or 2 or 3 or 4))
        {
            return Fail<PdfFunction>(PdfFunctionFailure.Unsupported);
        }

        if (ReadDomain(dictionary) is not { } domain)
        {
            return null;
        }

        return type switch
        {
            0 when resolved is PdfStream sampled => LoadSampled(sampled, dictionary, domain),
            2 => LoadExponential(dictionary, domain),
            3 => LoadStitching(dictionary, domain, depth),
            4 when resolved is PdfStream calculator => LoadPostScript(calculator, dictionary, domain),
            _ => Fail<PdfFunction>(PdfFunctionFailure.Malformed),
        };
    }

    /// <summary>
    ///     Reads the domain of a function.
    /// </summary>
    /// <param name="dictionary">The function dictionary.</param>
    /// <returns>The pairs; null (with the reason recorded) when the entry is missing, malformed, or has too many inputs.</returns>
    private double[]? ReadDomain(PdfDictionary dictionary)
    {
        return ReadNumbers(dictionary.Get("Domain"), 2 * PdfFunction.MaxInputs, isLimit: true) is { } domain && IsPairs(domain)
            ? domain
            : Fail<double[]>(PdfFunctionFailure.Malformed);
    }

    /// <summary>
    ///     Loads a sampled function (type 0).
    /// </summary>
    /// <param name="stream">The function stream, which holds the samples.</param>
    /// <param name="dictionary">The stream's dictionary.</param>
    /// <param name="domain">The domain, validated.</param>
    /// <returns>The function, or null when an entry is missing or malformed, the table is too large or incomplete, or the stream cannot be decoded.</returns>
    private PdfFunction? LoadSampled(PdfStream stream, PdfDictionary dictionary, double[] domain)
    {
        // The grid: a size for each input, the bits of a sample, and the range, which every sampled function has
        var inputCount = domain.Length / 2;
        if (inputCount > PdfSampledFunction.MaxSampledInputs)
        {
            return Fail<PdfFunction>(PdfFunctionFailure.LimitExceeded);
        }

        if (ReadRange(dictionary.Get("Range")) is not { } range ||
            ReadIntegers(dictionary.Get("Size"), inputCount) is not { } size ||
            ReadInteger(dictionary.Get("BitsPerSample")) is not { } bits ||
            !IsSupportedOrder(dictionary.Get("Order")))
        {
            return Fail<PdfFunction>(PdfFunctionFailure.Malformed);
        }

        if (!IsSampleWidth(bits))
        {
            return Fail<PdfFunction>(PdfFunctionFailure.Unsupported);
        }

        // The table must fit the limit: the product of the sizes times the outputs, with no overflow
        var outputCount = range.Length / 2;
        if (CountSamples(size, outputCount) is not { } samples)
        {
            return null;
        }

        // The mappings, with their defaults: encode to the whole grid, decode to the range
        var encode = ReadOptionalNumbers(dictionary.Get("Encode"), 2 * inputCount, 2 * inputCount, DefaultEncode(size));
        var decode = ReadOptionalNumbers(dictionary.Get("Decode"), 2 * outputCount, 2 * outputCount, range);
        if (encode is null || decode is null)
        {
            return Fail<PdfFunction>(PdfFunctionFailure.Malformed);
        }

        // The samples, which must be complete
        if (DecodeStream(stream, PdfSampledFunction.MaxSampleBytes) is not { } data)
        {
            return null;
        }

        return data.Length >= ((samples * bits) + 7) / 8
            ? new PdfSampledFunction(domain, range, size, (int)bits, encode, decode, data)
            : Fail<PdfFunction>(PdfFunctionFailure.Malformed);
    }

    /// <summary>
    ///     Counts the samples of a sampled function's table.
    /// </summary>
    /// <param name="size">The number of samples along each input.</param>
    /// <param name="outputCount">The number of outputs.</param>
    /// <returns>The product of the sizes and the outputs; null (with the reason recorded) when a size is below 1 or the table is too large.</returns>
    private long? CountSamples(int[] size, int outputCount)
    {
        long samples = outputCount;
        foreach (var length in size)
        {
            if (length < 1)
            {
                Fail<PdfFunction>(PdfFunctionFailure.Malformed);
                return null;
            }

            samples *= length;
            if (samples > PdfSampledFunction.MaxSamples)
            {
                Fail<PdfFunction>(PdfFunctionFailure.LimitExceeded);
                return null;
            }
        }

        return samples;
    }

    /// <summary>
    ///     Loads an exponential interpolation function (type 2).
    /// </summary>
    /// <param name="dictionary">The function dictionary.</param>
    /// <param name="domain">The domain, validated.</param>
    /// <returns>The function, or null when an entry is missing or malformed or the function has more than one input.</returns>
    private PdfFunction? LoadExponential(PdfDictionary dictionary, double[] domain)
    {
        // One input, the exponent, and the two ends (one output each) with their defaults
        if (domain.Length != 2 ||
            Resolve(dictionary.Get("N")) is not PdfNumber exponent ||
            !double.IsFinite(exponent.ToDouble()))
        {
            return Fail<PdfFunction>(PdfFunctionFailure.Malformed);
        }

        var start = ReadOptionalNumbers(dictionary.Get("C0"), 1, PdfFunction.MaxOutputs, [0.0], isLimit: true);
        var end = ReadOptionalNumbers(dictionary.Get("C1"), 1, PdfFunction.MaxOutputs, [1.0], isLimit: true);
        if (start is null || end is null || start.Length != end.Length)
        {
            return Fail<PdfFunction>(PdfFunctionFailure.Malformed);
        }

        var range = ReadOptionalRange(dictionary, start.Length);
        return range.IsValid
            ? new PdfExponentialFunction(domain, range.Values, start, end, exponent.ToDouble())
            : Fail<PdfFunction>(PdfFunctionFailure.Malformed);
    }

    /// <summary>
    ///     Loads a stitching function (type 3).
    /// </summary>
    /// <param name="dictionary">The function dictionary.</param>
    /// <param name="domain">The domain, validated.</param>
    /// <param name="depth">The nesting depth of the function.</param>
    /// <returns>The function, or null when an entry is missing or malformed, a piece cannot be loaded or does not fit, or the nesting is too deep.</returns>
    private PdfFunction? LoadStitching(PdfDictionary dictionary, double[] domain, int depth)
    {
        // The pieces: at least one, and the bounds and the encoding that match their number (a single piece may omit
        // its empty /Bounds)
        if (domain.Length != 2 || Resolve(dictionary.Get("Functions")) is not PdfArray { Count: > 0 } pieces)
        {
            return Fail<PdfFunction>(PdfFunctionFailure.Malformed);
        }

        if (pieces.Count > MaxFunctions)
        {
            return Fail<PdfFunction>(PdfFunctionFailure.LimitExceeded);
        }

        var bounds = pieces.Count == 1
            ? ReadOptionalNumbers(dictionary.Get("Bounds"), 0, 0, [])
            : ReadNumbers(dictionary.Get("Bounds"), pieces.Count - 1);
        var encode = ReadNumbers(dictionary.Get("Encode"), 2 * pieces.Count);
        if (bounds is null || bounds.Length != pieces.Count - 1 || encode is null || encode.Length != 2 * pieces.Count || !AreBounds(bounds, domain))
        {
            return Fail<PdfFunction>(PdfFunctionFailure.Malformed);
        }

        var functions = LoadPieces(pieces, depth);
        if (functions is null)
        {
            return null;
        }

        var range = ReadOptionalRange(dictionary, functions[0].OutputCount);
        return range.IsValid
            ? new PdfStitchingFunction(domain, range.Values, functions, bounds, encode)
            : Fail<PdfFunction>(PdfFunctionFailure.Malformed);
    }

    /// <summary>
    ///     Loads the pieces of a stitching function.
    /// </summary>
    /// <param name="pieces">The <c>/Functions</c> array.</param>
    /// <param name="depth">The nesting depth of the stitching function.</param>
    /// <returns>The pieces; null when one cannot be loaded, has more than one input, or has another number of outputs than the first.</returns>
    private PdfFunction[]? LoadPieces(PdfArray pieces, int depth)
    {
        var functions = new PdfFunction[pieces.Count];
        for (var index = 0; index < functions.Length; index++)
        {
            if (LoadAt(pieces[index], depth + 1) is not { } piece)
            {
                return null;
            }

            if (piece.InputCount != 1 || (index > 0 && piece.OutputCount != functions[0].OutputCount))
            {
                return Fail<PdfFunction[]>(PdfFunctionFailure.Malformed);
            }

            functions[index] = piece;
        }

        return functions;
    }

    /// <summary>
    ///     Loads a PostScript calculator function (type 4).
    /// </summary>
    /// <param name="stream">The function stream, which holds the program.</param>
    /// <param name="dictionary">The stream's dictionary.</param>
    /// <param name="domain">The domain, validated.</param>
    /// <returns>The function, or null when the range is missing or malformed, the stream cannot be decoded, or the program is malformed or too large.</returns>
    private PdfFunction? LoadPostScript(PdfStream stream, PdfDictionary dictionary, double[] domain)
    {
        if (ReadRange(dictionary.Get("Range")) is not { } range)
        {
            return Fail<PdfFunction>(PdfFunctionFailure.Malformed);
        }

        if (DecodeStream(stream, PostScriptCompiler.MaxSourceBytes) is not { } source)
        {
            return null;
        }

        var code = PostScriptCompiler.Compile(source, out var failure);
        return code is null ? Fail<PdfFunction>(failure) : new PostScriptFunction(domain, range, code);
    }

    /// <summary>
    ///     Decodes the data of a function stream through its filters, with a limit on the output.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <param name="limit">The largest decoded size in bytes.</param>
    /// <returns>The data; null (with the reason recorded) when the stream cannot be decoded or the data exceeds the limit.</returns>
    private byte[]? DecodeStream(PdfStream stream, long limit)
    {
        try
        {
            return stream.GetDecodedData(_resolver, limit);
        }
        catch (PdfException exception)
        {
            // A function whose data cannot be read is not usable: over the limit, in a filter PdfKit does not know, or damaged
            return Fail<byte[]>(exception.Code switch
            {
                PdfErrorCodes.LimitExceeded or PdfErrorCodes.LimitDecodedSize => PdfFunctionFailure.LimitExceeded,
                PdfErrorCodes.FilterUnsupported or PdfErrorCodes.FeatureUnsupported => PdfFunctionFailure.Unsupported,
                _ => PdfFunctionFailure.Malformed,
            });
        }
    }

    /// <summary>
    ///     Reads the optional range of an exponential or stitching function.
    /// </summary>
    /// <param name="dictionary">The function dictionary.</param>
    /// <param name="outputCount">The number of outputs the function has.</param>
    /// <returns>The range (null when the entry is absent) and whether the entry is acceptable: absent, or a pair for each output.</returns>
    private (double[]? Values, bool IsValid) ReadOptionalRange(PdfDictionary dictionary, int outputCount)
    {
        var entry = dictionary.Get("Range");
        if (IsAbsent(entry))
        {
            return (null, true);
        }

        var range = ReadRange(entry);
        return range is not null && range.Length == 2 * outputCount ? (range, true) : (null, false);
    }

    /// <summary>
    ///     Determines whether an optional entry is absent: missing, or the null object written in place. A reference
    ///     is present even when it cannot be resolved, so that a damaged entry is not mistaken for a missing one.
    /// </summary>
    /// <param name="value">The entry as stored in the dictionary, or null.</param>
    /// <returns><see langword="true"/> when there is no value.</returns>
    private static bool IsAbsent(PdfObject? value) => value is null or PdfNull;

    /// <summary>
    ///     Reads a range: a minimum and a maximum for each of 1 to 32 outputs.
    /// </summary>
    /// <param name="value">The <c>/Range</c> entry.</param>
    /// <returns>The numbers; null (with <see cref="PdfFunctionFailure.LimitExceeded"/> recorded for too many outputs) when the entry is not an array of finite numbers in pairs.</returns>
    private double[]? ReadRange(PdfObject? value) =>
        ReadNumbers(value, 2 * PdfFunction.MaxOutputs, isLimit: true) is { } range && IsPairs(range) ? range : null;

    /// <summary>
    ///     Reads an array of finite numbers.
    /// </summary>
    /// <param name="value">The entry, possibly a reference, or null.</param>
    /// <param name="maximum">The most numbers the array may have; a longer one is not read.</param>
    /// <param name="isLimit">
    ///     <see langword="true"/> when <paramref name="maximum"/> is a resource limit of PdfKit (the most inputs or
    ///     outputs), so that a longer array is recorded as <see cref="PdfFunctionFailure.LimitExceeded"/>; otherwise
    ///     it is the length the entry must have, and a longer array is simply malformed.
    /// </param>
    /// <returns>The numbers; null when the entry is not an array, has more than <paramref name="maximum"/> items, or has an item that is not a finite number.</returns>
    private double[]? ReadNumbers(PdfObject? value, int maximum, bool isLimit = false)
    {
        if (Resolve(value) is not PdfArray array)
        {
            return null;
        }

        if (array.Count > maximum)
        {
            return isLimit ? Fail<double[]>(PdfFunctionFailure.LimitExceeded) : null;
        }

        var numbers = new double[array.Count];
        for (var index = 0; index < numbers.Length; index++)
        {
            if (Resolve(array[index]) is not PdfNumber number || !double.IsFinite(number.ToDouble()))
            {
                return null;
            }

            numbers[index] = number.ToDouble();
        }

        return numbers;
    }

    /// <summary>
    ///     Reads an optional array of finite numbers: absent gives the default, but one that is present must be valid.
    /// </summary>
    /// <param name="value">The entry, possibly a reference, or null.</param>
    /// <param name="minimum">The fewest numbers the array may have.</param>
    /// <param name="maximum">The most numbers the array may have.</param>
    /// <param name="defaultValue">The numbers for an absent entry.</param>
    /// <param name="isLimit">Whether <paramref name="maximum"/> is a resource limit; see <see cref="ReadNumbers"/>.</param>
    /// <returns>The default when the entry is absent; the numbers when it is a valid array of an acceptable length; null when it is present but malformed.</returns>
    private double[]? ReadOptionalNumbers(PdfObject? value, int minimum, int maximum, double[] defaultValue, bool isLimit = false)
    {
        if (IsAbsent(value))
        {
            return defaultValue;
        }

        var numbers = ReadNumbers(value, maximum, isLimit);
        return numbers is not null && numbers.Length >= minimum ? numbers : null;
    }

    /// <summary>
    ///     Reads an array of exactly <paramref name="count"/> integers.
    /// </summary>
    /// <param name="value">The entry, possibly a reference, or null.</param>
    /// <param name="count">The number of integers required.</param>
    /// <returns>The integers; null when the entry is not an array of that many integers that fit 32 bits.</returns>
    private int[]? ReadIntegers(PdfObject? value, int count)
    {
        var numbers = ReadNumbers(value, count);
        if (numbers is null || numbers.Length != count)
        {
            return null;
        }

        var integers = new int[count];
        for (var index = 0; index < count; index++)
        {
            if (Math.Abs(numbers[index]) > int.MaxValue || !double.IsInteger(numbers[index]))
            {
                return null;
            }

            integers[index] = (int)numbers[index];
        }

        return integers;
    }

    /// <summary>
    ///     Reads an integer.
    /// </summary>
    /// <param name="value">The entry, possibly a reference, or null.</param>
    /// <returns>The integer; null when the entry is not a number without a fraction.</returns>
    private long? ReadInteger(PdfObject? value) => Resolve(value) switch
    {
        PdfInteger integer => integer.Value,
        PdfReal real when Math.Abs(real.Value) <= int.MaxValue && double.IsInteger(real.Value) => (long)real.Value,
        _ => null,
    };

    /// <summary>
    ///     Determines whether the numbers are a non-empty list of pairs.
    /// </summary>
    /// <param name="numbers">The numbers.</param>
    /// <returns><see langword="true"/> when there is an even number, at least two.</returns>
    private static bool IsPairs(double[] numbers) => numbers.Length >= 2 && numbers.Length % 2 == 0;

    /// <summary>
    ///     Determines whether a sample width is one the standard allows.
    /// </summary>
    /// <param name="bits">The bits of a sample.</param>
    /// <returns><see langword="true"/> for 1, 2, 4, 8, 12, 16, 24, and 32.</returns>
    private static bool IsSampleWidth(long bits) => bits is 1 or 2 or 4 or 8 or 12 or 16 or 24 or 32;

    /// <summary>
    ///     Determines whether the <c>/Order</c> entry of a sampled function is acceptable: absent, 1, or 3.
    /// </summary>
    /// <param name="value">The entry, possibly a reference, or null.</param>
    /// <returns><see langword="true"/> when the entry is absent, 1, or 3.</returns>
    private bool IsSupportedOrder(PdfObject? value) => IsAbsent(value) || ReadInteger(value) is 1 or 3;

    /// <summary>
    ///     Makes the default encoding of a sampled function: each input to the whole grid, <c>0</c> to
    ///     <c>Size − 1</c>.
    /// </summary>
    /// <param name="size">The number of samples along each input.</param>
    /// <returns>Two numbers for each input.</returns>
    private static double[] DefaultEncode(int[] size)
    {
        var encode = new double[2 * size.Length];
        for (var index = 0; index < size.Length; index++)
        {
            encode[(2 * index) + 1] = size[index] - 1;
        }

        return encode;
    }

    /// <summary>
    ///     Determines whether the bounds of a stitching function are acceptable: not decreasing and within the domain.
    /// </summary>
    /// <param name="bounds">The bounds.</param>
    /// <param name="domain">The domain, one pair.</param>
    /// <returns><see langword="true"/> when every bound is between the ends of the domain and not below the one before.</returns>
    private static bool AreBounds(double[] bounds, double[] domain)
    {
        var (first, second) = (Math.Min(domain[0], domain[1]), Math.Max(domain[0], domain[1]));
        var previous = first;
        foreach (var bound in bounds)
        {
            if (bound < previous || bound > second)
            {
                return false;
            }

            previous = bound;
        }

        return true;
    }

    /// <summary>
    ///     Resolves a value, without throwing for damaged objects.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <returns>The resolved value; null when it is absent, null, or unreadable.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfObject? Resolve(PdfObject? value)
    {
        if (value is null)
        {
            return null;
        }

        try
        {
            var resolved = _resolver.Resolve(value);
            return resolved is PdfNull ? null : resolved;
        }
        catch (PdfException)
        {
            // An object that cannot be read is treated as absent
            return null;
        }
    }
}
