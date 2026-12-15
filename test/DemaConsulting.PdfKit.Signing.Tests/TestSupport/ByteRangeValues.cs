namespace DemaConsulting.PdfKit.Signing.Tests.TestSupport;

/// <summary>
///     Converts the byte ranges of a signature back to the four integers of the <c>/ByteRange</c> entry, which the tests
///     of hostile signatures write and read as numbers.
/// </summary>
/// <remarks>
///     Stateless and thread-safe.
/// </remarks>
internal static class ByteRangeValues
{
    /// <summary>
    ///     Gets the four values <c>[offset1, length1, offset2, length2]</c> of two byte ranges.
    /// </summary>
    /// <param name="ranges">The two ranges.</param>
    /// <returns>The four values.</returns>
    public static long[] ToValues(this IReadOnlyList<PdfByteRange> ranges) =>
        [ranges[0].Offset, ranges[0].Length, ranges[1].Offset, ranges[1].Length];
}
