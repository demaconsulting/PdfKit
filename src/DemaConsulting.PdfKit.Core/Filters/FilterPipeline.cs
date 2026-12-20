using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Filters;

/// <summary>
///     Decodes stream data by applying the filters named in a stream dictionary, in order, with their
///     parameters, and encodes data for a list of filters.
/// </summary>
/// <remarks>
///     <para>
///         A stream's <c>/Filter</c> entry is absent, one filter name, or an array of names applied in order
///         (ISO 32000-2 §7.3.8.2). <c>/DecodeParms</c> supplies the parameters: absent, one dictionary, or an
///         array aligned with the filters in which <c>null</c> means "no parameters". The pipeline turns these
///         entries into calls on the individual filter units and applies the predictor that may follow
///         <c>FlateDecode</c>, <c>LZWDecode</c>, and <c>BrotliDecode</c>.
///     </para>
///     <para>
///         <c>BrotliDecode</c> (the PDF Association's Brotli extension) is decode-only and is accepted under its full
///         name only: it has no abbreviation, and encoding with it is refused as an unsupported feature.
///     </para>
///     <para>
///         The pipeline is tolerant of the variations real files contain: the abbreviated names of inline
///         images (<c>AHx</c>, <c>A85</c>, <c>LZW</c>, <c>Fl</c>, <c>RL</c>, <c>DCT</c>, <c>CCF</c>) are accepted
///         anywhere; a single parameter dictionary given for an array of filters applies to every filter (each
///         filter reads only the entries it knows); a parameter array shorter than the filter array leaves the
///         remaining filters without parameters, and extra entries or entries that are not dictionaries are
///         ignored.
///     </para>
///     <para>
///         The image compression filters (<c>DCTDecode</c>, <c>JPXDecode</c>, <c>CCITTFaxDecode</c>,
///         <c>JBIG2Decode</c>) produce pixels and belong to an image decoder, so decoding stops at the first of
///         them and the result reports the filters and parameters still to apply. The <c>Crypt</c> filter passes
///         data through unchanged, because decryption has already happened when the object was loaded. Any
///         other filter name is reported as an unsupported feature.
///     </para>
///     <para>
///         Every decoding filter's output is limited to a maximum size (by default
///         <see cref="DefaultMaxOutputBytes"/>), and the limit is enforced before the output is allocated or
///         written, so that a decompression bomb is reported instead of exhausting memory. A <c>/Filter</c> array
///         may name at most <see cref="MaxFilters"/> filters, so that a chain cannot multiply that work. Data that no
///         filter changes (no <c>/Filter</c>, or only <c>Crypt</c>) is returned as given without any allocation, so a
///         caller that bounds the final size of a stream checks the length of the result. A
///         <see cref="DecodeBudget"/> lets a caller bound the output of many decodes together. The class is
///         stateless and thread-safe; it only reads the dictionary, which must not be modified concurrently.
///     </para>
///     <para>
///         Encoding is the inverse for the filters a writer needs: <c>FlateDecode</c>, <c>ASCIIHexDecode</c>,
///         and <c>ASCII85Decode</c>, full or abbreviated names, without parameters. Because a reader applies the
///         <c>/Filter</c> list first to last, the encoders run last to first.
///     </para>
///     <para>
///         For output, the pipeline also removes the <c>Crypt</c> filters from a <c>/Filter</c> and
///         <c>/DecodeParms</c> pair, keeping the remaining filters and their parameters aligned, and following
///         entries given as indirect references when a resolver is supplied. PdfKit never writes
///         encryption and holds stream data already decrypted, so a written <c>Crypt</c> filter would name a crypt
///         filter that the written file does not define.
///     </para>
/// </remarks>
internal static class FilterPipeline
{
    /// <summary>
    ///     The default limit on the output of each filter: 512 MiB, far larger than any legitimate stream and
    ///     well below the largest array .NET can allocate.
    /// </summary>
    public const long DefaultMaxOutputBytes = 512L * 1024 * 1024;

    /// <summary>
    ///     The largest number of filters a <c>/Filter</c> array may name: 16.
    /// </summary>
    /// <remarks>
    ///     Real streams name one to three filters. Each filter may produce up to the output limit, so a long chain
    ///     of filters that pass large data on (for example Flate data that decodes to more Flate data) would multiply
    ///     the work of one decode by the length of the chain; a longer chain is reported as malformed.
    /// </remarks>
    public const int MaxFilters = 16;

    /// <summary>
    ///     The <c>/Predictor</c> parameter name.
    /// </summary>
    private static readonly PdfName PredictorKey = new("Predictor");

    /// <summary>
    ///     The <c>/Colors</c> parameter name.
    /// </summary>
    private static readonly PdfName ColorsKey = new("Colors");

    /// <summary>
    ///     The <c>/BitsPerComponent</c> parameter name.
    /// </summary>
    private static readonly PdfName BitsPerComponentKey = new("BitsPerComponent");

    /// <summary>
    ///     The <c>/Columns</c> parameter name.
    /// </summary>
    private static readonly PdfName ColumnsKey = new("Columns");

    /// <summary>
    ///     The <c>/EarlyChange</c> parameter name.
    /// </summary>
    private static readonly PdfName EarlyChangeKey = new("EarlyChange");

    /// <summary>
    ///     The <c>/Crypt</c> stream filter, which is never written as stored, because the data is held decrypted and a save defines its own crypt filters.
    /// </summary>
    private static readonly PdfName CryptFilter = new("Crypt");

    /// <summary>
    ///     The known filters, keyed by every accepted spelling (full and abbreviated name).
    /// </summary>
    /// <remarks>Built once and only read afterwards, so concurrent lookups are safe.</remarks>
    private static readonly Dictionary<PdfName, FilterInfo> KnownFilters = CreateKnownFilters();

    /// <summary>
    ///     The kinds of filter the pipeline distinguishes.
    /// </summary>
    private enum FilterKind
    {
        /// <summary><c>FlateDecode</c>, optionally followed by a predictor.</summary>
        Flate,

        /// <summary><c>LZWDecode</c>, optionally followed by a predictor.</summary>
        Lzw,

        /// <summary><c>BrotliDecode</c>, optionally followed by a predictor; decode-only.</summary>
        Brotli,

        /// <summary><c>ASCIIHexDecode</c>.</summary>
        AsciiHex,

        /// <summary><c>ASCII85Decode</c>.</summary>
        Ascii85,

        /// <summary><c>RunLengthDecode</c>.</summary>
        RunLength,

        /// <summary><c>Crypt</c>, which passes data through.</summary>
        Crypt,

        /// <summary>An image compression filter, before which decoding stops.</summary>
        Image,
    }

    /// <summary>
    ///     Decodes data through the filters named in a stream dictionary.
    /// </summary>
    /// <param name="dictionary">The stream dictionary holding <c>/Filter</c> and <c>/DecodeParms</c>; must not be null.</param>
    /// <param name="data">The encoded (already decrypted) stream data.</param>
    /// <param name="resolver">
    ///     The resolver used to follow indirect references in <c>/Filter</c>, <c>/DecodeParms</c>, and the
    ///     parameter values; may be null when the entries hold no references.
    /// </param>
    /// <param name="maxOutputBytes">
    ///     The largest output any one decoding filter may produce; between zero and the maximum array length.
    ///     Data no filter changes is returned as given and is not checked against this limit.
    /// </param>
    /// <returns>
    ///     The decoded data. When no filter applies, the data is <paramref name="data"/> itself. When an image
    ///     filter is reached, the data decoded so far and the filters and parameters still to apply.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dictionary"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxOutputBytes"/> is negative or larger than the maximum array length.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an entry the pipeline needs is an indirect reference and <paramref name="resolver"/> is null.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when <c>/Filter</c> is not a name or an array of names, a decode parameter is not a number or
    ///     has an invalid value, the data is malformed for its filter, or a filter's output would exceed
    ///     <paramref name="maxOutputBytes"/>.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter that must be applied is not a filter PdfKit knows.
    /// </exception>
    public static PdfStreamDecodeResult Decode(
        PdfDictionary dictionary,
        ReadOnlyMemory<byte> data,
        IPdfObjectResolver? resolver,
        long maxOutputBytes = DefaultMaxOutputBytes)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        ArgumentOutOfRangeException.ThrowIfNegative(maxOutputBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxOutputBytes, Array.MaxLength);
        return DecodeCore(dictionary, data, resolver, maxOutputBytes, null);
    }

    /// <summary>
    ///     Decodes data through the filters named in a stream dictionary, charging every filter's output to a budget
    ///     shared by several decodes.
    /// </summary>
    /// <remarks>
    ///     Each filter may produce at most what the budget has left (and at most <see cref="DefaultMaxOutputBytes"/>),
    ///     and its output is charged when it completes, so the budget bounds the work of all the decodes together,
    ///     the outputs of the intermediate filters of a chain included. Data that no filter changes is charged its
    ///     length and refused when it exceeds what is left. A Flate, LZW, Brotli, or run-length filter that fails (they
    ///     tolerate damaged data and fail only when their output would not fit, or when their predictor parameters
    ///     are malformed) is charged everything the budget has left; another filter that fails is charged its input.
    /// </remarks>
    /// <param name="dictionary">The stream dictionary; must not be null.</param>
    /// <param name="data">The encoded (already decrypted) stream data.</param>
    /// <param name="resolver">The resolver for indirect entries; may be null when the entries hold no references.</param>
    /// <param name="budget">The budget charged; must not be null.</param>
    /// <returns>The decoded data, as <see cref="Decode(PdfDictionary, ReadOnlyMemory{byte}, IPdfObjectResolver?, long)"/> returns it.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dictionary"/> or <paramref name="budget"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an entry the pipeline needs is an indirect reference and <paramref name="resolver"/> is null.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the entries or the data are malformed, or the output would exceed what the budget has left.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter that must be applied is not a filter PdfKit knows.
    /// </exception>
    public static PdfStreamDecodeResult Decode(
        PdfDictionary dictionary,
        ReadOnlyMemory<byte> data,
        IPdfObjectResolver? resolver,
        DecodeBudget budget)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        ArgumentNullException.ThrowIfNull(budget);
        return DecodeCore(dictionary, data, resolver, DefaultMaxOutputBytes, budget);
    }

    /// <summary>
    ///     Decodes data through the filters named in a stream dictionary, with a limit on each filter's output and
    ///     an optional budget for all of them.
    /// </summary>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <param name="data">The encoded data.</param>
    /// <param name="resolver">The resolver for indirect entries; may be null.</param>
    /// <param name="maxOutputBytes">The largest output any one decoding filter may produce.</param>
    /// <param name="budget">The budget charged for every filter's output, or null for none.</param>
    /// <returns>The decoded data.</returns>
    /// <exception cref="InvalidOperationException">Thrown when an entry is a reference and no resolver is given.</exception>
    /// <exception cref="PdfFormatException">Thrown when the entries or data are malformed or an output is too large.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a filter is not one PdfKit knows.</exception>
    private static PdfStreamDecodeResult DecodeCore(
        PdfDictionary dictionary,
        ReadOnlyMemory<byte> data,
        IPdfObjectResolver? resolver,
        long maxOutputBytes,
        DecodeBudget? budget)
    {
        // Read the filter names and their aligned parameters
        var filters = ReadFilters(dictionary, resolver);
        var parms = ReadDecodeParms(dictionary, resolver, filters.Count);

        // Apply the filters in order, stopping before the first image filter
        var current = data;
        var decoded = false;
        for (var i = 0; i < filters.Count; i++)
        {
            var name = filters[i];
            if (!KnownFilters.TryGetValue(name, out var filter))
            {
                throw new PdfUnsupportedFeatureException($"The stream filter /{name.Value} is not supported.")
                {
                    Code = PdfErrorCodes.FilterUnsupported,
                    Feature = name.Value,
                };
            }

            if (filter.Kind == FilterKind.Image)
            {
                var remainingNames = filters.Skip(i).Select(CanonicalName).ToList();
                return new PdfStreamDecodeResult(current, remainingNames, parms[i..]);
            }

            if (budget is null || filter.Kind == FilterKind.Crypt)
            {
                current = ApplyFilter(filter.Kind, current, parms[i], resolver, maxOutputBytes);
                continue;
            }

            current = ApplyCharged(filter.Kind, current, parms[i], resolver, Math.Min(maxOutputBytes, budget.Remaining), budget);
            decoded = true;
        }

        // Data that no filter changed is charged as it is
        if (budget is not null && !decoded)
        {
            if (current.Length > budget.Remaining)
            {
                var message = $"The stream data of {current.Length} bytes exceeds the {budget.Remaining} bytes the decoding budget has left.";
                budget.Exhaust();
                throw new PdfFormatException(message) { Code = PdfErrorCodes.LimitDecodedSize };
            }

            if (!budget.Charge(current.Length))
            {
                budget.Exhaust();
                throw new PdfFormatException("The stream data exceeds what the decoding budget has left.") { Code = PdfErrorCodes.LimitDecodedSize };
            }
        }

        return new PdfStreamDecodeResult(current, [], []);
    }

    /// <summary>
    ///     Applies one non-image filter and charges its output, or its failure, to a budget.
    /// </summary>
    /// <param name="kind">The filter kind; not <see cref="FilterKind.Image"/> or <see cref="FilterKind.Crypt"/>.</param>
    /// <param name="data">The filter's input.</param>
    /// <param name="parms">The filter's parameters.</param>
    /// <param name="resolver">The resolver for indirect parameter values; may be null.</param>
    /// <param name="maxOutputBytes">The output limit: what the budget has left, at most the default limit.</param>
    /// <param name="budget">The budget.</param>
    /// <returns>The filter's output.</returns>
    /// <exception cref="InvalidOperationException">Thrown when a parameter is a reference and no resolver is given.</exception>
    /// <exception cref="PdfFormatException">Thrown when a parameter or the data is malformed, or the output is too large.</exception>
    private static ReadOnlyMemory<byte> ApplyCharged(
        FilterKind kind,
        ReadOnlyMemory<byte> data,
        PdfObject parms,
        IPdfObjectResolver? resolver,
        long maxOutputBytes,
        DecodeBudget budget)
    {
        ReadOnlyMemory<byte> output;
        try
        {
            output = ApplyFilter(kind, data, parms, resolver, maxOutputBytes);
        }
        catch (PdfFormatException)
        {
            // The expanding filters tolerate damage and fail when their output does not fit: what is left is spent.
            // The other filters produce less than their input, which bounds the work they did
            if (kind is FilterKind.Flate or FilterKind.Lzw or FilterKind.Brotli or FilterKind.RunLength)
            {
                budget.Exhaust();
            }
            else
            {
                budget.Charge(data.Length);
            }

            throw;
        }

        // Another thread sharing the budget may have taken what the output needed since the limit was read
        if (!budget.Charge(output.Length))
        {
            budget.Exhaust();
            throw new PdfFormatException("The filter output exceeds what the decoding budget has left.") { Code = PdfErrorCodes.LimitDecodedSize };
        }

        return output;
    }

    /// <summary>
    ///     Encodes data so that decoding it through the given filters, in order, yields the data again.
    /// </summary>
    /// <remarks>
    ///     Used to build stream data for a <c>/Filter</c> entry that lists <paramref name="filters"/>. The
    ///     encoders are applied from the last filter to the first; no predictor is applied, so the stream needs
    ///     no <c>/DecodeParms</c>. The method has no side effects and is thread-safe.
    /// </remarks>
    /// <param name="data">The data to encode; may be empty.</param>
    /// <param name="filters">
    ///     The filter names in <c>/Filter</c> order; must not be null and must not contain null; may be empty, in
    ///     which case the data is returned unchanged (as a copy).
    /// </param>
    /// <returns>A new array holding the encoded data.</returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="filters"/> is null or contains a null name.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter is not <c>FlateDecode</c>, <c>ASCIIHexDecode</c>, or <c>ASCII85Decode</c> (in
    ///     full or abbreviated form); the caller should choose a supported filter.
    /// </exception>
    public static byte[] Encode(ReadOnlySpan<byte> data, IReadOnlyList<PdfName> filters)
    {
        ArgumentNullException.ThrowIfNull(filters);

        // Validate every name before encoding, so an unsupported filter is reported without wasted work
        var kinds = new FilterKind[filters.Count];
        for (var i = 0; i < filters.Count; i++)
        {
            var name = filters[i] ?? throw new ArgumentNullException(nameof(filters), "A filter name is null.");
            if (!KnownFilters.TryGetValue(name, out var filter) ||
                filter.Kind is not (FilterKind.Flate or FilterKind.AsciiHex or FilterKind.Ascii85))
            {
                throw new PdfUnsupportedFeatureException($"Encoding with the stream filter /{name.Value} is not supported.")
                {
                    Code = PdfErrorCodes.FilterUnsupported,
                    Feature = name.Value,
                };
            }

            kinds[i] = filter.Kind;
        }

        // A reader undoes the first filter first, so the writer applies the last filter first
        var current = data.ToArray();
        for (var i = kinds.Length - 1; i >= 0; i--)
        {
            current = kinds[i] switch
            {
                FilterKind.Flate => FlateFilter.Encode(current),
                FilterKind.AsciiHex => AsciiHexFilter.Encode(current),
                _ => Ascii85Filter.Encode(current),
            };
        }

        return current;
    }

    /// <summary>
    ///     Computes a stream's <c>/Filter</c> and <c>/DecodeParms</c> without its <c>/Crypt</c> filters.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Used wherever a stream leaves PdfKit (written to a file, or copied into another document), because
    ///         the data is already decrypted and the target has no <c>/Encrypt</c> that could define the crypt
    ///         filter. The decode parameters stay aligned with the filters: an array loses the elements at the
    ///         positions of the removed filters, and a single dictionary, which belongs to the first filter, is
    ///         dropped when that filter is <c>/Crypt</c>. A filter list or parameter list that becomes empty, or
    ///         holds only nulls, is omitted.
    ///     </para>
    ///     <para>
    ///         When a resolver is given, a <c>/Filter</c> or <c>/DecodeParms</c> entry given as an indirect
    ///         reference, and each filter-array element given as one, is followed before the test, so that a crypt
    ///         filter named through a reference is removed too. A removal writes the changed lists as direct values
    ///         (inlined), while a kept element, and a kept single parameter dictionary, keep their stored form, so
    ///         an untouched reference stays a reference. When nothing is removed the stored values are returned
    ///         unchanged, references included. Without a resolver, references are not followed and are kept as
    ///         they are, for callers whose values hold no references.
    ///     </para>
    ///     <para>
    ///         Pure and thread-safe, provided the resolver is safe to read; the values passed in are not changed.
    ///     </para>
    /// </remarks>
    /// <param name="filter">The stored <c>/Filter</c> value, or <see langword="null"/>.</param>
    /// <param name="parameters">The stored <c>/DecodeParms</c> value, or <see langword="null"/>.</param>
    /// <param name="resolver">
    ///     The resolver used to follow indirect <c>/Filter</c>, <c>/DecodeParms</c>, and filter-array entries; may be
    ///     null, in which case references are not followed.
    /// </param>
    /// <param name="newFilter">Receives the filter to write, or <see langword="null"/> to omit it.</param>
    /// <param name="newParameters">Receives the decode parameters to write, or <see langword="null"/> to omit them.</param>
    /// <returns><see langword="true"/> when a crypt filter was removed; otherwise the outputs are the inputs.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown by the resolver when an indirect entry forms a reference cycle or cannot be read.
    /// </exception>
    public static bool TryRemoveCryptFilters(
        PdfObject? filter,
        PdfObject? parameters,
        IPdfObjectResolver? resolver,
        out PdfObject? newFilter,
        out PdfObject? newParameters)
    {
        // Unchanged entries are returned in their stored form, references included
        newFilter = filter;
        newParameters = parameters;

        // Follow indirect entries when a resolver is given, so a crypt filter named through a reference is found
        var resolvedFilter = Follow(filter, resolver);
        var resolvedParameters = Follow(parameters, resolver);
        switch (resolvedFilter)
        {
            case PdfName name when name == CryptFilter:
                // The only filter, together with its parameters
                newFilter = null;
                newParameters = null;
                return true;

            case PdfArray filters when filters.Any(element => IsCryptFilter(element, resolver)):
                (newFilter, newParameters) = RemoveCryptFromList(filters, parameters, resolvedParameters, resolver);
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    ///     Removes the <c>/Crypt</c> filters from a filter array, keeping the decode parameters aligned with the
    ///     remaining filters.
    /// </summary>
    /// <param name="filters">The filter array, which holds at least one crypt filter.</param>
    /// <param name="storedParameters">The stored <c>/DecodeParms</c> value, returned when it needs no change.</param>
    /// <param name="resolvedParameters">The <c>/DecodeParms</c> value with a reference followed.</param>
    /// <param name="resolver">The resolver used to follow indirect entries; may be null.</param>
    /// <returns>
    ///     The filter to write and the decode parameters to write; <see langword="null"/> omits either of them.
    /// </returns>
    /// <exception cref="PdfFormatException">Thrown by the resolver when an indirect entry cannot be followed.</exception>
    private static (PdfObject? Filter, PdfObject? Parameters) RemoveCryptFromList(
        PdfArray filters,
        PdfObject? storedParameters,
        PdfObject? resolvedParameters,
        IPdfObjectResolver? resolver)
    {
        // Keep the other filters and the parameters at their positions, each in its stored form
        var parameterList = resolvedParameters as PdfArray;
        var keptFilters = new PdfArray();
        var keptParameters = new PdfArray();
        for (var i = 0; i < filters.Count; i++)
        {
            if (IsCryptFilter(filters[i], resolver))
            {
                continue;
            }

            keptFilters.Add(filters[i]);
            if (parameterList is not null && i < parameterList.Count)
            {
                keptParameters.Add(parameterList[i]);
            }
        }

        PdfObject? newFilter = keptFilters.Count > 0 ? keptFilters : null;
        var newParameters = storedParameters;
        if (parameterList is not null)
        {
            // A parameter list holding only nulls says nothing, so it is omitted
            newParameters = keptParameters.Any(value => Follow(value, resolver) is not PdfNull)
                ? keptParameters
                : null;
        }
        else if (resolvedParameters is PdfDictionary && IsCryptFilter(filters[0], resolver))
        {
            // A single dictionary belongs to the first filter, which was removed
            newParameters = null;
        }

        return (newFilter, newParameters);
    }

    /// <summary>
    ///     Determines whether a filter entry is the <c>/Crypt</c> filter.
    /// </summary>
    /// <param name="value">A filter name, a reference to one, or another value.</param>
    /// <param name="resolver">The resolver used to follow a reference; may be null, in which case it is not followed.</param>
    /// <returns><see langword="true"/> for the name <c>/Crypt</c>, given directly or through a followed reference.</returns>
    /// <exception cref="PdfFormatException">Thrown by the resolver when the reference cannot be followed.</exception>
    private static bool IsCryptFilter(PdfObject value, IPdfObjectResolver? resolver) =>
        Follow(value, resolver) is PdfName name && name == CryptFilter;

    /// <summary>
    ///     Follows a value that may be an indirect reference, when a resolver is given.
    /// </summary>
    /// <remarks>
    ///     Unlike <see cref="Resolve"/>, a reference without a resolver is not an error: crypt-filter removal works
    ///     on the stored values alone when no resolver is available.
    /// </remarks>
    /// <param name="value">The value, or <see langword="null"/> for an absent entry.</param>
    /// <param name="resolver">The resolver; may be null.</param>
    /// <returns>
    ///     The direct value when <paramref name="value"/> is a reference and a resolver is given; otherwise
    ///     <paramref name="value"/> itself (including <see langword="null"/>).
    /// </returns>
    /// <exception cref="PdfFormatException">Thrown by the resolver when the reference cannot be followed.</exception>
    private static PdfObject? Follow(PdfObject? value, IPdfObjectResolver? resolver) =>
        value is PdfReference && resolver is not null ? resolver.Resolve(value) : value;

    /// <summary>
    ///     Applies one non-image filter (and its predictor, where one may follow).
    /// </summary>
    /// <param name="kind">The filter kind; not <see cref="FilterKind.Image"/>.</param>
    /// <param name="data">The filter's input.</param>
    /// <param name="parms">The filter's parameters (a dictionary or <see cref="PdfNull.Instance"/>).</param>
    /// <param name="resolver">The resolver for indirect parameter values; may be null.</param>
    /// <param name="maxOutputBytes">The output limit.</param>
    /// <returns>The filter's output.</returns>
    /// <exception cref="InvalidOperationException">Thrown when a parameter is a reference and no resolver is given.</exception>
    /// <exception cref="PdfFormatException">Thrown when a parameter or the data is malformed, or the output is too large.</exception>
    private static ReadOnlyMemory<byte> ApplyFilter(
        FilterKind kind,
        ReadOnlyMemory<byte> data,
        PdfObject parms,
        IPdfObjectResolver? resolver,
        long maxOutputBytes) =>
        kind switch
        {
            FilterKind.Flate => ApplyPredictor(FlateFilter.Decode(data.Span, maxOutputBytes), parms, resolver),
            FilterKind.Lzw => ApplyPredictor(
                LzwFilter.Decode(data.Span, ReadInteger(parms, EarlyChangeKey, 1, resolver) != 0, maxOutputBytes),
                parms,
                resolver),
            FilterKind.Brotli => ApplyPredictor(BrotliFilter.Decode(data.Span, maxOutputBytes), parms, resolver),
            FilterKind.AsciiHex => AsciiHexFilter.Decode(data.Span, maxOutputBytes),
            FilterKind.Ascii85 => Ascii85Filter.Decode(data.Span, maxOutputBytes),
            FilterKind.RunLength => RunLengthFilter.Decode(data.Span, maxOutputBytes),
            _ => data,
        };

    /// <summary>
    ///     Reverses the predictor named in a filter's parameters, if any.
    /// </summary>
    /// <param name="data">The output of <c>FlateDecode</c>, <c>LZWDecode</c>, or <c>BrotliDecode</c>.</param>
    /// <param name="parms">The filter's parameters (a dictionary or <see cref="PdfNull.Instance"/>).</param>
    /// <param name="resolver">The resolver for indirect parameter values; may be null.</param>
    /// <returns>The data with the predictor reversed; <paramref name="data"/> itself when there is none.</returns>
    /// <exception cref="InvalidOperationException">Thrown when a parameter is a reference and no resolver is given.</exception>
    /// <exception cref="PdfFormatException">Thrown when a predictor parameter is malformed.</exception>
    private static byte[] ApplyPredictor(byte[] data, PdfObject parms, IPdfObjectResolver? resolver)
    {
        // The defaults are those of ISO 32000-2 Table 8
        var predictor = ReadInteger(parms, PredictorKey, Predictor.None, resolver);
        if (predictor == Predictor.None)
        {
            return data;
        }

        return Predictor.Decode(
            data,
            predictor,
            ReadInteger(parms, ColorsKey, 1, resolver),
            ReadInteger(parms, BitsPerComponentKey, 8, resolver),
            ReadInteger(parms, ColumnsKey, 1, resolver));
    }

    /// <summary>
    ///     Reads the <c>/Filter</c> entry as a list of names.
    /// </summary>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <param name="resolver">The resolver for indirect values; may be null.</param>
    /// <returns>The filter names in order; empty when there is no filter.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the entry is a reference and no resolver is given.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the entry is not a name, an array of names, or null, or names more than <see cref="MaxFilters"/>
    ///     filters.
    /// </exception>
    private static List<PdfName> ReadFilters(PdfDictionary dictionary, IPdfObjectResolver? resolver)
    {
        var value = Resolve(dictionary.Get(PdfNames.Filter), resolver, "/Filter");
        switch (value)
        {
            case PdfNull:
                return [];

            case PdfName name:
                return [name];

            case PdfArray array:
                if (array.Count > MaxFilters)
                {
                    throw new PdfFormatException(
                        $"The stream /Filter array names {array.Count} filters, more than the limit of {MaxFilters}.")
                    {
                        Code = PdfErrorCodes.FormatStreamInvalid,
                    };
                }

                var names = new List<PdfName>(array.Count);
                foreach (var item in array)
                {
                    names.Add(Resolve(item, resolver, "/Filter") as PdfName ??
                              throw new PdfFormatException("The stream /Filter array contains an entry that is not a name.") { Code = PdfErrorCodes.FormatStreamInvalid });
                }

                return names;

            default:
                throw new PdfFormatException("The stream /Filter entry is neither a name nor an array of names.") { Code = PdfErrorCodes.FormatStreamInvalid };
        }
    }

    /// <summary>
    ///     Reads the <c>/DecodeParms</c> entry as one parameter entry per filter.
    /// </summary>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <param name="resolver">The resolver for indirect values; may be null.</param>
    /// <param name="filterCount">The number of filters.</param>
    /// <returns>
    ///     One entry per filter: its parameter dictionary, or <see cref="PdfNull.Instance"/> when it has none.
    /// </returns>
    /// <exception cref="InvalidOperationException">Thrown when an entry is a reference and no resolver is given.</exception>
    private static PdfObject[] ReadDecodeParms(PdfDictionary dictionary, IPdfObjectResolver? resolver, int filterCount)
    {
        var parms = new PdfObject[filterCount];
        Array.Fill<PdfObject>(parms, PdfNull.Instance);

        switch (Resolve(dictionary.Get(PdfNames.DecodeParms), resolver, "/DecodeParms"))
        {
            // One dictionary: the parameters of the single filter, or shared by every filter of an array
            case PdfDictionary shared:
                Array.Fill<PdfObject>(parms, shared);
                break;

            // An array aligned with the filters; missing, null, and non-dictionary entries mean no parameters
            case PdfArray array:
                for (var i = 0; i < Math.Min(filterCount, array.Count); i++)
                {
                    if (Resolve(array[i], resolver, "/DecodeParms") is PdfDictionary entry)
                    {
                        parms[i] = entry;
                    }
                }

                break;

            // Absent, null, or another type of value: no parameters
            default:
                break;
        }

        return parms;
    }

    /// <summary>
    ///     Reads an integer decode parameter.
    /// </summary>
    /// <param name="parms">The filter's parameters (a dictionary or <see cref="PdfNull.Instance"/>).</param>
    /// <param name="key">The parameter name.</param>
    /// <param name="defaultValue">The value when the parameter is absent or null.</param>
    /// <param name="resolver">The resolver for an indirect value; may be null.</param>
    /// <returns>The parameter value, truncated to an integer when written as a real number.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the value is a reference and no resolver is given.</exception>
    /// <exception cref="PdfFormatException">Thrown when the value is not a number in the integer range.</exception>
    private static int ReadInteger(PdfObject parms, PdfName key, int defaultValue, IPdfObjectResolver? resolver)
    {
        if (parms is not PdfDictionary dictionary)
        {
            return defaultValue;
        }

        var value = Resolve(dictionary.Get(key), resolver, $"/{key.Value}");
        return value switch
        {
            PdfNull => defaultValue,
            PdfNumber number when number.ToDouble() is >= int.MinValue and <= int.MaxValue =>
                (int)number.ToDouble(),
            _ => throw new PdfFormatException($"The decode parameter /{key.Value} is not an integer.") { Code = PdfErrorCodes.FormatStreamInvalid },
        };
    }

    /// <summary>
    ///     Resolves a value that may be an indirect reference.
    /// </summary>
    /// <param name="value">The value; null means absent.</param>
    /// <param name="resolver">The resolver; may be null.</param>
    /// <param name="what">The entry being read, for the error message.</param>
    /// <returns>The direct value; <see cref="PdfNull.Instance"/> for an absent value.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the value is a reference and no resolver is given.</exception>
    private static PdfObject Resolve(PdfObject? value, IPdfObjectResolver? resolver, string what)
    {
        if (value is not PdfReference)
        {
            return value ?? PdfNull.Instance;
        }

        if (resolver is null)
        {
            throw new InvalidOperationException(
                $"The stream {what} entry is an indirect reference; supply a resolver to decode the stream.");
        }

        return resolver.Resolve(value);
    }

    /// <summary>
    ///     Gets the full name of a filter, so abbreviated names are reported in one spelling.
    /// </summary>
    /// <param name="name">The name as written in the file.</param>
    /// <returns>The full name of a known filter; otherwise <paramref name="name"/> itself.</returns>
    private static PdfName CanonicalName(PdfName name) =>
        KnownFilters.TryGetValue(name, out var filter) ? filter.Name : name;

    /// <summary>
    ///     Builds the table of known filters.
    /// </summary>
    /// <returns>The table, keyed by full and abbreviated names.</returns>
    private static Dictionary<PdfName, FilterInfo> CreateKnownFilters()
    {
        var table = new Dictionary<PdfName, FilterInfo>();

        // Registers a filter under its full name and any abbreviations (ISO 32000-2 Table 92)
        void Add(string fullName, FilterKind kind, params string[] abbreviations)
        {
            var info = new FilterInfo(new PdfName(fullName), kind);
            table.Add(info.Name, info);
            foreach (var abbreviation in abbreviations)
            {
                table.Add(new PdfName(abbreviation), info);
            }
        }

        Add("FlateDecode", FilterKind.Flate, "Fl");
        Add("LZWDecode", FilterKind.Lzw, "LZW");

        // The PDF Association's Brotli extension defines no abbreviation
        Add("BrotliDecode", FilterKind.Brotli);
        Add("ASCIIHexDecode", FilterKind.AsciiHex, "AHx");
        Add("ASCII85Decode", FilterKind.Ascii85, "A85");
        Add("RunLengthDecode", FilterKind.RunLength, "RL");
        Add("Crypt", FilterKind.Crypt);
        Add("DCTDecode", FilterKind.Image, "DCT");
        Add("JPXDecode", FilterKind.Image);
        Add("CCITTFaxDecode", FilterKind.Image, "CCF");
        Add("JBIG2Decode", FilterKind.Image);
        return table;
    }

    /// <summary>
    ///     A known filter: its full name and its kind.
    /// </summary>
    /// <param name="Name">The full filter name.</param>
    /// <param name="Kind">The filter kind.</param>
    private readonly record struct FilterInfo(PdfName Name, FilterKind Kind);

    /// <summary>
    ///     A budget of decoded bytes shared by several decodes: every filter's output is charged to it.
    /// </summary>
    /// <remarks>
    ///     Lets a caller that decodes many streams for one task (a content interpreter decoding the forms of a page)
    ///     bound the work of all of them together. An instance is not thread-safe, but it may charge a
    ///     <see cref="PdfInterpreterBudget"/> counter that several instances on several threads share: every charge
    ///     is then also taken from that counter, and what is left is what both have left.
    /// </remarks>
    internal sealed class DecodeBudget
    {
        /// <summary>
        ///     The counter of a shared budget that every charge is also taken from, or null.
        /// </summary>
        private readonly BudgetCounter? _shared;

        /// <summary>
        ///     Initializes a new instance of the <see cref="DecodeBudget"/> class with nothing charged.
        /// </summary>
        /// <param name="limit">The largest number of bytes that may be charged; not negative.</param>
        /// <param name="shared">The counter of a shared budget that charges are also taken from, or null.</param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="limit"/> is negative.</exception>
        public DecodeBudget(long limit, BudgetCounter? shared = null)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(limit);
            Limit = limit;
            _shared = shared;
        }

        /// <summary>
        ///     Gets the largest number of bytes that may be charged.
        /// </summary>
        public long Limit { get; }

        /// <summary>
        ///     Gets the number of bytes charged (and taken from the shared counter).
        /// </summary>
        public long Used { get; private set; }

        /// <summary>
        ///     Gets the number of bytes that may still be charged: what is left of the limit and of the shared counter.
        /// </summary>
        public long Remaining => _shared is null ? Limit - Used : Math.Min(Limit - Used, _shared.Remaining);

        /// <summary>
        ///     Gets a value indicating whether the shared counter, not the limit of this budget, is what is spent.
        /// </summary>
        public bool IsSharedSpent => _shared is not null && Used < Limit && _shared.Remaining == 0;

        /// <summary>
        ///     Charges bytes, at most up to the limit and what the shared counter has left.
        /// </summary>
        /// <param name="bytes">The number of bytes; not negative.</param>
        /// <returns><see langword="true"/> when all the bytes were charged; <see langword="false"/> when less was left.</returns>
        public bool Charge(long bytes)
        {
            var amount = Math.Min(bytes, Limit - Used);
            if (_shared is not null)
            {
                amount = _shared.TakeUpTo(amount);
            }

            Used += amount;
            return amount == bytes;
        }

        /// <summary>
        ///     Charges everything that is left, after a decode that needed more.
        /// </summary>
        public void Exhaust() => Charge(Remaining);
    }
}
