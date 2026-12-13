using System.Text;
using DemaConsulting.PdfKit.Filters;

namespace DemaConsulting.PdfKit.Core.Tests.Filters;

/// <summary>
///     Unit tests for the RunLengthFilter unit.
/// </summary>
public class RunLengthFilterTests
{
    /// <summary>
    ///     A limit large enough for every test that does not test the limit itself.
    /// </summary>
    private const long Limit = 1024 * 1024;

    /// <summary>
    ///     Proves that a literal run copies its bytes.
    /// </summary>
    [Fact]
    public void RunLengthFilter_Decode_LiteralRun_CopiesBytes()
    {
        // Arrange: length byte 2 (three literal bytes), then end of data
        byte[] encoded = [2, (byte)'a', (byte)'b', (byte)'c', 128];

        // Act: decode it
        var decoded = RunLengthFilter.Decode(encoded, Limit);

        // Assert: the three bytes are copied
        Assert.Equal("abc", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that a repeat run repeats its byte.
    /// </summary>
    [Fact]
    public void RunLengthFilter_Decode_RepeatRun_RepeatsByte()
    {
        // Arrange: length byte 254 (257 - 254 = three copies), then end of data
        byte[] encoded = [254, (byte)'x', 128];

        // Act: decode it
        var decoded = RunLengthFilter.Decode(encoded, Limit);

        // Assert: the byte is repeated three times
        Assert.Equal("xxx", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that the longest literal (128 bytes) and repeat (128 copies) runs decode.
    /// </summary>
    [Fact]
    public void RunLengthFilter_Decode_LongestRuns_DecodeFully()
    {
        // Arrange: a 128-byte literal run and a 128-copy repeat run
        var literal = Enumerable.Range(0, 128).Select(i => (byte)i).ToArray();
        byte[] encoded = [127, .. literal, 129, 0xEE, 128];

        // Act: decode it
        var decoded = RunLengthFilter.Decode(encoded, Limit);

        // Assert: both runs are restored in full
        Assert.Equal([.. literal, .. Enumerable.Repeat((byte)0xEE, 128)], decoded);
    }

    /// <summary>
    ///     Proves that the end-of-data byte ends decoding, ignoring anything after it.
    /// </summary>
    [Fact]
    public void RunLengthFilter_Decode_EndMarker_StopsDecoding()
    {
        // Arrange: a literal run, end of data, then another run
        byte[] encoded = [0, (byte)'a', 128, 0, (byte)'b'];

        // Act: decode it
        var decoded = RunLengthFilter.Decode(encoded, Limit);

        // Assert: only the run before the marker is returned
        Assert.Equal("a", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that data without the end-of-data byte decodes every run.
    /// </summary>
    [Fact]
    public void RunLengthFilter_Decode_MissingEndMarker_DecodesAllRuns()
    {
        // Arrange: two runs and no marker
        byte[] encoded = [0, (byte)'a', 255, (byte)'b'];

        // Act: decode it
        var decoded = RunLengthFilter.Decode(encoded, Limit);

        // Assert: both runs are returned
        Assert.Equal("abb", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that a literal run cut short by the end of the data yields the bytes present.
    /// </summary>
    [Fact]
    public void RunLengthFilter_Decode_TruncatedLiteralRun_ReturnsAvailableBytes()
    {
        // Arrange: a six-byte literal run with only two bytes present
        byte[] encoded = [5, (byte)'a', (byte)'b'];

        // Act: decode it
        var decoded = RunLengthFilter.Decode(encoded, Limit);

        // Assert: the two bytes are returned
        Assert.Equal("ab", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that a repeat run with no byte to repeat yields nothing, keeping the earlier data.
    /// </summary>
    [Fact]
    public void RunLengthFilter_Decode_TruncatedRepeatRun_ReturnsPrecedingData()
    {
        // Arrange: a literal run, then a repeat length byte with nothing after it
        byte[] encoded = [0, (byte)'a', 200];

        // Act: decode it
        var decoded = RunLengthFilter.Decode(encoded, Limit);

        // Assert: only the literal run is returned
        Assert.Equal("a", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that data expanding beyond the limit is refused.
    /// </summary>
    [Fact]
    public void RunLengthFilter_Decode_OutputBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange: two repeat runs of 128 copies (256 bytes)
        byte[] encoded = [129, 0, 129, 0, 128];

        // Act / Assert: a limit one byte too small is reported as malformed input
        Assert.Throws<PdfFormatException>(() => RunLengthFilter.Decode(encoded, 255));
    }

    /// <summary>
    ///     Proves that refusing a run-length bomb allocates about the limit once, not a multiple of it.
    /// </summary>
    [Fact]
    public void RunLengthFilter_Decode_BombBeyondLimit_AllocatesNearLimit()
    {
        // Arrange: 128 KiB of repeat runs expand to 8 MiB each; the limit is 4 MiB
        const int limit = 4 * 1024 * 1024;
        var encoded = new byte[128 * 1024];
        for (var i = 0; i < encoded.Length; i += 2)
        {
            encoded[i] = 129;
        }

        // Act: refuse the bomb, measuring the bytes this thread allocates
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<PdfFormatException>(() => RunLengthFilter.Decode(encoded, limit));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // Assert: well under the two times the limit that a doubling buffer allocates
        Assert.True(allocated < (limit * 3L / 2) + (256 * 1024), $"Allocated {allocated} bytes for a limit of {limit}.");
    }

    /// <summary>
    ///     Proves that output of exactly the limit is accepted.
    /// </summary>
    [Fact]
    public void RunLengthFilter_Decode_OutputAtLimit_ReturnsData()
    {
        // Arrange: two repeat runs of 128 copies (256 bytes)
        byte[] encoded = [129, 0, 129, 0, 128];

        // Act: decode with a limit of exactly 256 bytes
        var decoded = RunLengthFilter.Decode(encoded, 256);

        // Assert: the data is returned
        Assert.Equal(256, decoded.Length);
    }
}
