namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     What a signing or document timestamp operation wrote: the field, the byte range, the reserved and used space,
///     the file length, and the times.
/// </summary>
/// <remarks>
///     Immutable and thread-safe.
/// </remarks>
public sealed class PdfSigningResult
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfSigningResult"/> class.
    /// </summary>
    /// <param name="fieldName">The fully qualified field name.</param>
    /// <param name="byteRange">The four byte range values.</param>
    /// <param name="contentsSize">The reserved bytes.</param>
    /// <param name="signatureSize">The bytes used by the CMS signature or token.</param>
    /// <param name="length">The length of the signed file.</param>
    /// <param name="signingTime">The signing time.</param>
    /// <param name="timestampTime">The timestamp time, or null.</param>
    internal PdfSigningResult(
        string fieldName,
        IReadOnlyList<long> byteRange,
        int contentsSize,
        int signatureSize,
        long length,
        DateTimeOffset signingTime,
        DateTimeOffset? timestampTime)
    {
        FieldName = fieldName;
        ByteRange = byteRange;
        ContentsSize = contentsSize;
        SignatureSize = signatureSize;
        Length = length;
        SigningTime = signingTime;
        TimestampTime = timestampTime;
    }

    /// <summary>
    ///     Gets the fully qualified name of the signature field.
    /// </summary>
    public string FieldName { get; }

    /// <summary>
    ///     Gets the byte range the signature covers: <c>[0, a, b, c]</c>, the whole file except the <c>/Contents</c>
    ///     string between offsets a and b.
    /// </summary>
    public IReadOnlyList<long> ByteRange { get; }

    /// <summary>
    ///     Gets the number of bytes reserved for the signature (half the length of the hexadecimal string).
    /// </summary>
    public int ContentsSize { get; }

    /// <summary>
    ///     Gets the number of bytes the CMS signature (or timestamp token) uses.
    /// </summary>
    public int SignatureSize { get; }

    /// <summary>
    ///     Gets the length of the signed file in bytes.
    /// </summary>
    public long Length { get; }

    /// <summary>
    ///     Gets the signing time recorded in <c>/M</c>, or for a document timestamp the authority's time.
    /// </summary>
    public DateTimeOffset SigningTime { get; }

    /// <summary>
    ///     Gets the time certified by the timestamp (signature timestamp or document timestamp), or null when there is
    ///     none.
    /// </summary>
    public DateTimeOffset? TimestampTime { get; }
}
