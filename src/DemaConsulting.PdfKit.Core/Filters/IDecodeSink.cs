namespace DemaConsulting.PdfKit.Filters;

/// <summary>
///     Receives the decoded bytes of a filter that is run only to inspect its output, so that the output is never
///     held in memory as a whole.
/// </summary>
/// <remarks>
///     <see cref="DecodeOutput"/> hands the sink the bytes in order, in pieces of at most about 1 MiB, and
///     keeps only the window that a back-reference of the compressed data can still reach. A sink is owned by one
///     decode call and is not thread-safe.
/// </remarks>
internal interface IDecodeSink
{
    /// <summary>
    ///     Consumes the next bytes of the decoded output.
    /// </summary>
    /// <param name="bytes">The bytes; valid only for the duration of the call.</param>
    void Consume(ReadOnlySpan<byte> bytes);
}
