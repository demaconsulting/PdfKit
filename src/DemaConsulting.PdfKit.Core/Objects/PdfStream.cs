using System.Globalization;
using System.Runtime.InteropServices;
using DemaConsulting.PdfKit.Filters;

namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     A PDF stream object: a dictionary that describes a sequence of bytes, and the bytes themselves.
/// </summary>
/// <remarks>
///     <para>
///         A stream (ISO 32000-2 §7.3.8) carries content such as page descriptions, images, and fonts. Its
///         data is normally compressed or otherwise encoded by the filters named in the <c>/Filter</c> entry of
///         <see cref="Dictionary"/>. <see cref="EncodedData"/> holds the data exactly as those filters left it:
///         in an encrypted document it is already decrypted, but it is still filter-encoded.
///         <see cref="Decode"/> and <see cref="GetDecodedData(IPdfObjectResolver?)"/> apply the filters on demand.
///     </para>
///     <para>
///         The stream does not keep <c>/Length</c> in step with <see cref="EncodedData"/>; the data length is
///         authoritative, and a writer derives <c>/Length</c> from it. The data memory is not copied, so the
///         caller must not modify it afterwards. The reference to <see cref="Dictionary"/> never changes, but
///         the dictionary itself is mutable and unsynchronized: concurrent reads are safe, modification needs
///         exclusive access.
///     </para>
/// </remarks>
public sealed class PdfStream : PdfObject
{
    /// <summary>
    ///     The limit on the output of each filter when the stream is decoded: 512 MiB, far larger than any
    ///     legitimate stream. Callers that hold several decoded streams at once use it as their total budget too.
    /// </summary>
    internal const long MaxDecodedBytes = FilterPipeline.DefaultMaxOutputBytes;

    /// <summary>
    ///     The default limit on the decoded output of a stream or of a page's joined content for the public decoding
    ///     methods and for the content interpreter: 64 MiB.
    /// </summary>
    /// <remarks>
    ///     <see cref="PdfPage.GetContentData()"/>, <see cref="PdfPage.GetContentOperations()"/>,
    ///     <see cref="GetDecodedData(IPdfObjectResolver?)"/>, <see cref="PdfContentParser.Parse(PdfStream, IPdfObjectResolver?)"/>,
    ///     and the default of <see cref="PdfInterpreterOptions.MaxContentBytes"/> all use this one value, so a page
    ///     read through any of them has the same budget.
    /// </remarks>
    internal const long DefaultMaxDecodedBytes = 64L * 1024 * 1024;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfStream"/> class.
    /// </summary>
    /// <param name="dictionary">The stream dictionary; must not be null. It is used as given, not copied.</param>
    /// <param name="encodedData">
    ///     The filter-encoded data; may be empty. The memory is not copied, so the caller must not modify it
    ///     afterwards.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dictionary"/> is null.</exception>
    public PdfStream(PdfDictionary dictionary, ReadOnlyMemory<byte> encodedData)
    {
        ArgumentNullException.ThrowIfNull(dictionary);

        Dictionary = dictionary;
        EncodedData = encodedData;
    }

    /// <summary>
    ///     Creates a stream that holds the given data, encoded with the given filters.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This is how new content (page descriptions, embedded files, images already in their final
    ///         form) enters a document: the caller passes the decoded bytes and chooses the filters, and the
    ///         stream receives the encoded bytes together with a matching <c>/Filter</c> entry, so that
    ///         <see cref="GetDecodedData(IPdfObjectResolver?)"/> returns the original data. <c>FlateDecode</c>,
    ///         <c>ASCIIHexDecode</c>, and <c>ASCII85Decode</c> are supported, in full or abbreviated form; they
    ///         are applied so that a reader undoing them in <c>/Filter</c> order recovers the data.
    ///     </para>
    ///     <para>
    ///         <c>/Filter</c> is a single name for one filter, an array for several, and removed for none.
    ///         <c>/DecodeParms</c> is removed, because no predictor is applied. <c>/Length</c> is left alone; a
    ///         writer always derives it from the data. The data is copied, so the caller may reuse its buffer.
    ///         The method is thread-safe as long as nobody else uses <paramref name="dictionary"/> concurrently.
    ///     </para>
    /// </remarks>
    /// <param name="data">The decoded data; may be empty.</param>
    /// <param name="filters">
    ///     The filters in <c>/Filter</c> order; <see langword="null"/> or empty for unencoded data. Must not
    ///     contain null.
    /// </param>
    /// <param name="dictionary">
    ///     The stream dictionary to use, for example with <c>/Type</c> or <c>/Subtype</c> entries; it is used as
    ///     given (not copied) and its <c>/Filter</c> and <c>/DecodeParms</c> entries are replaced as described.
    ///     <see langword="null"/> for a new, empty dictionary.
    /// </param>
    /// <returns>A new stream whose decoded data equals <paramref name="data"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="filters"/> contains a null name.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter cannot be used for encoding; choose <c>FlateDecode</c>, <c>ASCIIHexDecode</c>, or
    ///     <c>ASCII85Decode</c> instead.
    /// </exception>
    public static PdfStream Create(
        ReadOnlySpan<byte> data,
        IReadOnlyList<PdfName>? filters = null,
        PdfDictionary? dictionary = null)
    {
        // Encode first, so an unsupported filter leaves the caller's dictionary untouched
        filters ??= [];
        var encoded = FilterPipeline.Encode(data, filters);

        // Describe exactly the filters applied: one name, an array of names, or no entry at all
        dictionary ??= [];
        dictionary.Remove(PdfName.DecodeParms);
        switch (filters.Count)
        {
            case 0:
                dictionary.Remove(PdfName.Filter);
                break;
            case 1:
                dictionary[PdfName.Filter] = filters[0];
                break;
            default:
                dictionary[PdfName.Filter] = new PdfArray(filters);
                break;
        }

        return new PdfStream(dictionary, encoded);
    }

    /// <summary>
    ///     Gets the stream dictionary, which describes the data (for example <c>/Filter</c> and
    ///     <c>/DecodeParms</c>).
    /// </summary>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets the stream data after decryption and before the stream filters are applied.
    /// </summary>
    public ReadOnlyMemory<byte> EncodedData { get; }

    /// <summary>
    ///     Decodes the stream data through the filters named in <see cref="Dictionary"/>, stopping before the
    ///     first image compression filter.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The <c>/Filter</c> entry names the filters to apply in order and <c>/DecodeParms</c> their
    ///         parameters. <c>FlateDecode</c> (with PNG or TIFF predictors), <c>LZWDecode</c>,
    ///         <c>ASCIIHexDecode</c>, <c>ASCII85Decode</c>, and <c>RunLengthDecode</c> are applied, abbreviated
    ///         names included; <c>Crypt</c> passes the data through because it is already decrypted. Decoding
    ///         stops before <c>DCTDecode</c>, <c>JPXDecode</c>, <c>CCITTFaxDecode</c>, or <c>JBIG2Decode</c>,
    ///         whose output is pixels: the result then holds the data that filter expects together with the
    ///         remaining filters and parameters (see <see cref="PdfStreamDecodeResult"/>).
    ///     </para>
    ///     <para>
    ///         Damaged data is decoded as far as it goes: compressed data that ends early or becomes invalid,
    ///         a wrong checksum, and a missing end-of-data marker all yield the data decoded before that point.
    ///         Each filter's output is limited in size so that a decompression bomb is reported rather than
    ///         exhausting memory. Every call decodes afresh; nothing is cached and the stream is not changed.
    ///         The call is safe to make concurrently while nobody modifies the dictionary.
    ///     </para>
    /// </remarks>
    /// <param name="resolver">
    ///     The resolver used when <c>/Filter</c>, <c>/DecodeParms</c>, or a parameter value is an indirect
    ///     reference, normally the document that holds the stream; may be null when there are no references.
    /// </param>
    /// <returns>The decoded data and any filters that remain to be applied.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an entry needed for decoding is an indirect reference and <paramref name="resolver"/> is
    ///     null.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the filter entries or parameters are malformed, the data is not valid for its filter (for
    ///     example a character outside the alphabet of <c>ASCII85Decode</c>), or the decoded data exceeds the
    ///     size limit.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter that must be applied is not one PdfKit knows.
    /// </exception>
    public PdfStreamDecodeResult Decode(IPdfObjectResolver? resolver = null) =>
        FilterPipeline.Decode(Dictionary, EncodedData, resolver);

    /// <summary>
    ///     Decodes the stream data through all of its filters.
    /// </summary>
    /// <remarks>
    ///     This is the convenient form of <see cref="Decode"/> for streams that carry content rather than
    ///     compressed images, for example page content streams, fonts, and metadata. A stream that uses an
    ///     image compression filter cannot be fully decoded by PdfKit; use <see cref="Decode"/> to obtain its
    ///     partially decoded data instead. Every call decodes afresh and returns a new array that the caller
    ///     owns; the decoded data is not copied a second time. The output of each filter is limited to 64 MiB (it
    ///     was 512 MiB in 0.1.0-beta.2); use <see cref="GetDecodedData(IPdfObjectResolver?, long)"/> to choose
    ///     another limit.
    /// </remarks>
    /// <param name="resolver">
    ///     The resolver used when <c>/Filter</c>, <c>/DecodeParms</c>, or a parameter value is an indirect
    ///     reference; may be null when there are no references.
    /// </param>
    /// <returns>A new array holding the fully decoded data.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an entry needed for decoding is an indirect reference and <paramref name="resolver"/> is
    ///     null.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the filter entries, parameters, or data are malformed, or the decoded data exceeds the
    ///     size limit (64 MiB; see <see cref="GetDecodedData(IPdfObjectResolver?, long)"/> to choose another).
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter is not one PdfKit knows, or the stream uses an image compression filter.
    /// </exception>
    public byte[] GetDecodedData(IPdfObjectResolver? resolver = null) => DecodeToArray(resolver, DefaultMaxDecodedBytes);

    /// <summary>
    ///     Decodes the stream data through all of its filters, with a given limit on the output.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         As <see cref="GetDecodedData(IPdfObjectResolver?)"/>, which uses a limit of 64 MiB. The limit applies
    ///         to the output of each filter and is checked while decoding, so a decompression bomb is refused as soon
    ///         as it would exceed the limit, without being fully inflated; a stream that no filter changes is checked
    ///         against it as well.
    ///     </para>
    ///     <para>
    ///         The same limit applies to <see cref="PdfPage.GetContentData(long)"/>, <see cref="PdfPage.GetContentOperations(long)"/>,
    ///         and <see cref="PdfInterpreterOptions.MaxContentBytes"/>, so one number can budget all of them.
    ///     </para>
    /// </remarks>
    /// <param name="resolver">
    ///     The resolver used when <c>/Filter</c>, <c>/DecodeParms</c>, or a parameter value is an indirect
    ///     reference; may be null when there are no references.
    /// </param>
    /// <param name="maxBytes">
    ///     The largest output any one filter may produce, between zero and <see cref="Array.MaxLength"/>.
    /// </param>
    /// <returns>A new array holding the fully decoded data.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxBytes"/> is negative or larger than <see cref="Array.MaxLength"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an entry needed for decoding is an indirect reference and <paramref name="resolver"/> is
    ///     null.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the filter entries, parameters, or data are malformed, or the decoded data would exceed
    ///     <paramref name="maxBytes"/>.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter is not one PdfKit knows, or the stream uses an image compression filter.
    /// </exception>
    public byte[] GetDecodedData(IPdfObjectResolver? resolver, long maxBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxBytes, Array.MaxLength);
        return DecodeToArray(resolver, maxBytes);
    }

    /// <summary>
    ///     Decodes the stream data through all of its filters into a new array, with a given output limit.
    /// </summary>
    /// <remarks>
    ///     The array the last filter produced is returned as it is when it holds exactly the decoded data, so the
    ///     data is not copied a second time; data that no filter changed (the stream's own encoded data) is copied.
    /// </remarks>
    /// <param name="resolver">The resolver for indirect filter entries; may be null when there are no references.</param>
    /// <param name="maxOutputBytes">
    ///     The largest output any one filter may produce; between zero and the maximum array length.
    /// </param>
    /// <returns>A new array holding the fully decoded data, which the caller owns.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxOutputBytes"/> is negative or larger than the maximum array length.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an entry needed for decoding is an indirect reference and <paramref name="resolver"/> is
    ///     null.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the filter entries, parameters, or data are malformed, or a filter's output would exceed
    ///     <paramref name="maxOutputBytes"/>.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter is not one PdfKit knows, or the stream uses an image compression filter.
    /// </exception>
    internal byte[] DecodeToArray(IPdfObjectResolver? resolver, long maxOutputBytes)
    {
        var data = DecodeCompletely(resolver, maxOutputBytes);
        var owned = MemoryMarshal.TryGetArray(data, out var segment) && segment.Array is { } array &&
                    segment.Offset == 0 && segment.Count == array.Length &&
                    !(MemoryMarshal.TryGetArray(EncodedData, out var encoded) && ReferenceEquals(encoded.Array, array));
        return owned ? segment.Array! : data.ToArray();
    }

    /// <summary>
    ///     Decodes the stream data through all of its filters, with a given output limit.
    /// </summary>
    /// <remarks>
    ///     The shared implementation of <see cref="GetDecodedData(IPdfObjectResolver?, long)"/>, also used where the caller enforces a
    ///     smaller limit, such as the remaining budget of a page's joined content. Unfiltered data is returned
    ///     without copying.
    /// </remarks>
    /// <param name="resolver">The resolver for indirect filter entries; may be null when there are no references.</param>
    /// <param name="maxOutputBytes">
    ///     The largest output any one filter may produce; between zero and the maximum array length.
    /// </param>
    /// <returns>The fully decoded data.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxOutputBytes"/> is negative or larger than the maximum array length.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an entry needed for decoding is an indirect reference and <paramref name="resolver"/> is
    ///     null.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the filter entries, parameters, or data are malformed, or a filter's output would exceed
    ///     <paramref name="maxOutputBytes"/>.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter is not one PdfKit knows, or the stream uses an image compression filter.
    /// </exception>
    internal ReadOnlyMemory<byte> DecodeCompletely(IPdfObjectResolver? resolver, long maxOutputBytes)
    {
        // Decode as far as possible, then refuse when an image filter is left over
        var result = FilterPipeline.Decode(Dictionary, EncodedData, resolver, maxOutputBytes);
        if (!result.IsComplete)
        {
            throw new PdfUnsupportedFeatureException(
                $"The stream uses the image filter /{result.RemainingFilters[0].Value}, which PdfKit does not " +
                "decode; use Decode to obtain the partially decoded data.")
            {
                Code = PdfErrorCodes.FilterUnsupported,
                Feature = result.RemainingFilters[0].Value,
            };
        }

        // Unfiltered and Crypt-only data is returned as given by the pipeline, so bound it here
        if (result.Data.Length > maxOutputBytes)
        {
            throw new PdfFormatException(
                $"The stream data of {result.Data.Length} bytes exceeds the decoded-output limit of {maxOutputBytes} bytes.")
            {
                Code = PdfErrorCodes.LimitDecodedSize,
            };
        }

        return result.Data;
    }

    /// <summary>
    ///     Decodes the data through every filter, charging each filter's output to a budget shared by several
    ///     decodes, and refuses image filters.
    /// </summary>
    /// <param name="resolver">The resolver for indirect filter entries; may be null when there are no references.</param>
    /// <param name="budget">The budget charged (see <see cref="FilterPipeline.Decode(PdfDictionary, ReadOnlyMemory{byte}, IPdfObjectResolver?, FilterPipeline.DecodeBudget)"/>).</param>
    /// <returns>The fully decoded data.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an entry needed for decoding is an indirect reference and <paramref name="resolver"/> is
    ///     null.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the filter entries, parameters, or data are malformed, or the output would exceed what the
    ///     budget has left.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a filter is not one PdfKit knows, or the stream uses an image compression filter.
    /// </exception>
    internal ReadOnlyMemory<byte> DecodeCompletely(IPdfObjectResolver? resolver, FilterPipeline.DecodeBudget budget)
    {
        var result = FilterPipeline.Decode(Dictionary, EncodedData, resolver, budget);
        if (!result.IsComplete)
        {
            throw new PdfUnsupportedFeatureException(
                $"The stream uses the image filter /{result.RemainingFilters[0].Value}, which PdfKit does not " +
                "decode; use Decode to obtain the partially decoded data.")
            {
                Code = PdfErrorCodes.FilterUnsupported,
                Feature = result.RemainingFilters[0].Value,
            };
        }

        return result.Data;
    }

    /// <summary>
    ///     Returns a short summary of the stream, for diagnostics.
    /// </summary>
    /// <returns>The encoded data length, for example <c>stream (120 bytes)</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"stream ({EncodedData.Length} bytes)");
}
