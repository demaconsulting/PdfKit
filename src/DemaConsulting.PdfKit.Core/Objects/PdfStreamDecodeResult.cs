namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     The outcome of decoding a stream's data through its filters.
/// </summary>
/// <remarks>
///     <para>
///         PdfKit decodes every general-purpose stream filter but not the image compression filters
///         (<c>DCTDecode</c>, <c>JPXDecode</c>, <c>CCITTFaxDecode</c>, and <c>JBIG2Decode</c>), whose output
///         is pixels that an image library must interpret. Decoding stops at the first image filter: the
///         result then holds the data as that filter expects it, together with the filters still to be applied
///         and their parameters, so the caller can hand both to an image decoder. When every filter was
///         applied, <see cref="IsComplete"/> is <see langword="true"/> and the remaining lists are empty.
///     </para>
///     <para>
///         Instances are immutable and thread-safe. The parameter dictionaries in
///         <see cref="RemainingDecodeParms"/> are the stream's own (mutable) objects, not copies.
///     </para>
/// </remarks>
public sealed class PdfStreamDecodeResult
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfStreamDecodeResult"/> class.
    /// </summary>
    /// <param name="data">The decoded data.</param>
    /// <param name="remainingFilters">The filters not applied, in order; must not be null.</param>
    /// <param name="remainingDecodeParms">
    ///     The parameters of each remaining filter (a dictionary or <see cref="PdfNull.Instance"/>); must not be
    ///     null and must be as long as <paramref name="remainingFilters"/>.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when either list is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the lists differ in length.</exception>
    internal PdfStreamDecodeResult(
        ReadOnlyMemory<byte> data,
        IReadOnlyList<PdfName> remainingFilters,
        IReadOnlyList<PdfObject> remainingDecodeParms)
    {
        ArgumentNullException.ThrowIfNull(remainingFilters);
        ArgumentNullException.ThrowIfNull(remainingDecodeParms);
        if (remainingFilters.Count != remainingDecodeParms.Count)
        {
            throw new ArgumentException(
                "Each remaining filter needs exactly one parameters entry.",
                nameof(remainingDecodeParms));
        }

        Data = data;
        RemainingFilters = remainingFilters;
        RemainingDecodeParms = remainingDecodeParms;
    }

    /// <summary>
    ///     Gets the decoded data: fully decoded when <see cref="IsComplete"/> is <see langword="true"/>,
    ///     otherwise the input expected by the first of <see cref="RemainingFilters"/>.
    /// </summary>
    /// <remarks>
    ///     When the stream has no filters to apply this is the stream's encoded data itself, not a copy, so it
    ///     must not be modified.
    /// </remarks>
    public ReadOnlyMemory<byte> Data { get; }

    /// <summary>
    ///     Gets a value indicating whether every filter was applied.
    /// </summary>
    public bool IsComplete => RemainingFilters.Count == 0;

    /// <summary>
    ///     Gets the filters that were not applied, in the order they must be applied, starting with an image
    ///     filter; empty when <see cref="IsComplete"/> is <see langword="true"/>.
    /// </summary>
    /// <remarks>
    ///     Abbreviated names in the file (for example <c>/DCT</c>) are reported by their full names
    ///     (<c>/DCTDecode</c>), so a caller needs to recognize only one spelling.
    /// </remarks>
    public IReadOnlyList<PdfName> RemainingFilters { get; }

    /// <summary>
    ///     Gets the decode parameters of each remaining filter, aligned with <see cref="RemainingFilters"/>:
    ///     the filter's parameter dictionary, or <see cref="PdfNull.Instance"/> when it has none.
    /// </summary>
    public IReadOnlyList<PdfObject> RemainingDecodeParms { get; }
}
