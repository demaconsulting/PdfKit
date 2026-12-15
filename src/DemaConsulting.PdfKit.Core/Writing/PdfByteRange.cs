namespace DemaConsulting.PdfKit;

/// <summary>
///     A range of bytes in a saved file: where it starts and how many bytes it covers.
/// </summary>
/// <remarks>
///     <para>
///         Reported by <see cref="PdfSaveResult.GetPositions"/> for tracked values, delimiters included, so that a
///         caller can replace exactly those bytes with a value of the same length. The signing library also reports
///         the two covered ranges of a signature as <see cref="PdfByteRange"/> values
///         (<c>PdfSignatureInfo.ByteRange</c>); a verifier concatenates the bytes of the ranges to get the data that
///         the signature digest covers.
///     </para>
///     <para>
///         The end of the range is <c>Offset + Length</c> (exclusive). Immutable and thread-safe.
///     </para>
/// </remarks>
/// <param name="Offset">The offset of the first byte, counted from the first byte the save wrote.</param>
/// <param name="Length">The number of bytes.</param>
public readonly record struct PdfByteRange(long Offset, long Length);
