namespace DemaConsulting.PdfKit;

/// <summary>
///     A range of bytes in a saved file: where it starts and how many bytes it covers.
/// </summary>
/// <remarks>
///     Reported by <see cref="PdfSaveResult.GetPositions"/> for tracked values, delimiters included, so that a
///     caller can replace exactly those bytes with a value of the same length. Experimental (the diagnostic
///     <c>PDFKIT0001</c>, low-level access): it may change before 1.0. Immutable and thread-safe.
/// </remarks>
/// <param name="Offset">The offset of the first byte, counted from the first byte the save wrote.</param>
/// <param name="Length">The number of bytes.</param>
[System.Diagnostics.CodeAnalysis.Experimental(ExperimentalIds.LowLevelAccess)]
public readonly record struct PdfByteRange(long Offset, long Length);
