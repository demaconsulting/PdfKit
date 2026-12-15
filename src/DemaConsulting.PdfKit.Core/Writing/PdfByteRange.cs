namespace DemaConsulting.PdfKit;

/// <summary>
///     A range of bytes in a saved file: where it starts and how many bytes it covers.
/// </summary>
/// <remarks>
///     Reported by <see cref="PdfSaveResult.GetPositions"/> for tracked values, delimiters included, so that a
///     caller can replace exactly those bytes with a value of the same length. Immutable and thread-safe.
/// </remarks>
/// <param name="Offset">The offset of the first byte, counted from the first byte the save wrote.</param>
/// <param name="Length">The number of bytes.</param>
public readonly record struct PdfByteRange(long Offset, long Length);
