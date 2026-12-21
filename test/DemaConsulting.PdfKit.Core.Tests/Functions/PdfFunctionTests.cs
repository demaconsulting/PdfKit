using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Functions;

/// <summary>
///     Unit tests for the PdfFunction unit of the Functions subsystem: <see cref="PdfFunction"/> with the sampled,
///     exponential, and stitching functions, its loader, and the hardening of the loading.
/// </summary>
/// <remarks>
///     Each test opens a hand-written document (<see cref="ExtractionTestFile"/>) that holds the function objects of its
///     case from object 10 on, written in PDF syntax so that the expected result of every entry is visible in the test,
///     independent of PdfKit's writer. The PostScript calculator functions are tested in
///     <see cref="PostScriptFunctionTests"/>.
/// </remarks>
public class PdfFunctionTests
{
    /// <summary>
    ///     The number of decimal places the results are compared to.
    /// </summary>
    private const int Precision = 6;

    /// <summary>
    ///     Proves that an exponential function blends its two ends with the exponent, clips the input to the domain and
    ///     the output to the range, and takes the documented defaults.
    /// </summary>
    [Fact]
    public void PdfFunction_Evaluate_Exponential_BlendsClipsAndDefaults()
    {
        // Arrange: a four-output blend with exponent 1, one with exponent 2 and the default ends, and one with a range
        using var document = Open(builder => builder
            .Object(10, "<< /FunctionType 2 /Domain [0 1] /C0 [0 0 0 0] /C1 [0 1 1 0] /N 1 >>")
            .Object(11, "<< /FunctionType 2 /Domain [0 1] /N 2 >>")
            .Object(12, "<< /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 1 /Range [0 0.5] >>"));
        var linear = Load(document, 10);
        var squared = Load(document, 11);
        var ranged = Load(document, 12);

        // Act: evaluate in the middle, beyond the domain, and below it
        var middle = Evaluate(linear, 0.5);
        var beyond = Evaluate(linear, 2);
        var below = Evaluate(squared, -3);
        var quarter = Evaluate(squared, 0.5);
        var clipped = Evaluate(ranged, 1);

        // Assert: the shape of the function and its results
        Assert.Equal((2, 1, 4), (linear.FunctionType, linear.InputCount, linear.OutputCount));
        Assert.Equal([0.0, 1.0], linear.Domain);
        Assert.Null(linear.Range);
        Assert.Equal([0.0, 0.5, 0.5, 0.0], middle);
        Assert.Equal([0.0, 1.0, 1.0, 0.0], beyond);
        Assert.Equal([0.0], below);
        Assert.Equal(0.25, quarter[0], Precision);
        Assert.Equal([0.0, 0.5], ranged.Range);
        Assert.Equal([0.5], clipped);
    }

    /// <summary>
    ///     Proves that a result that is not a finite number fails the evaluation, with outputs of 0, instead of
    ///     passing a NaN on, and that a failure does not throw.
    /// </summary>
    [Fact]
    public void PdfFunction_Evaluate_NonFiniteResult_FailsWithZeroOutputs()
    {
        // Arrange: a function over [-1, 1] whose exponent 0.5 has no real power of a negative input
        using var document = Open(builder => builder.Object(10, "<< /FunctionType 2 /Domain [-1 1] /N 0.5 >>"));
        var function = Load(document, 10);
        Span<double> output = [7.0];

        // Act: evaluate at a negative input and at a positive one
        var failed = function.Evaluate([-1.0], output);
        var failedOutput = output[0];
        var succeeded = function.Evaluate([0.25], output);

        // Assert: the failure is reported with zero, and the next evaluation is not affected
        Assert.False(failed);
        Assert.Equal(0.0, failedOutput);
        Assert.True(succeeded);
        Assert.Equal(0.5, output[0], Precision);
    }

    /// <summary>
    ///     Proves that a NaN input counts as the lower bound of the domain and an infinite one as the nearer bound, and
    ///     that buffers that are too short are rejected.
    /// </summary>
    [Fact]
    public void PdfFunction_Evaluate_NanInfinityAndShortBuffers_ClippedOrRejected()
    {
        // Arrange: a ramp over [2, 4] that starts at 10 and ends at 20
        using var document = Open(builder => builder.Object(10, "<< /FunctionType 2 /Domain [2 4] /C0 [10] /C1 [20] /N 1 >>"));
        var function = Load(document, 10);

        // Act: evaluate with NaN and both infinities
        var nan = Evaluate(function, double.NaN);
        var positive = Evaluate(function, double.PositiveInfinity);
        var negative = Evaluate(function, double.NegativeInfinity);

        // Assert: x^1 of the clipped input 2 or 4 gives the ends of 10 + x * 10
        Assert.Equal([30.0], nan);
        Assert.Equal([50.0], positive);
        Assert.Equal([30.0], negative);
        Assert.Throws<ArgumentException>(() => function.Evaluate(ReadOnlySpan<double>.Empty, new double[1]));
        Assert.Throws<ArgumentException>(() => function.Evaluate([3.0], Span<double>.Empty));
    }

    /// <summary>
    ///     Proves that a sampled function interpolates between its samples with the default encoding and decoding,
    ///     reads the samples exactly at the grid, and clips the input.
    /// </summary>
    [Fact]
    public void PdfFunction_Evaluate_SampledOneInput_InterpolatesBetweenSamples()
    {
        // Arrange: three samples of two outputs: (0, 255), (128, 128), (255, 0)
        using var document = Open(builder => builder.Stream(
            10,
            "/FunctionType 0 /Domain [0 1] /Size [3] /BitsPerSample 8 /Range [0 1 0 1]",
            [0, 255, 128, 128, 255, 0]));
        var function = Load(document, 10);

        // Act: evaluate at the samples, between them, and beyond the domain
        var first = Evaluate(function, 0);
        var middle = Evaluate(function, 0.5);
        var quarter = Evaluate(function, 0.25);
        var beyond = Evaluate(function, 9);

        // Assert: exact at the samples, linear between, clipped beyond
        Assert.Equal((0, 1, 2), (function.FunctionType, function.InputCount, function.OutputCount));
        Assert.Equal([0.0, 1.0], first);
        Assert.Equal(128 / 255.0, middle[0], Precision);
        Assert.Equal(128 / 255.0, middle[1], Precision);
        Assert.Equal(64 / 255.0, quarter[0], Precision);
        Assert.Equal(191.5 / 255.0, quarter[1], Precision);
        Assert.Equal([1.0, 0.0], beyond);
    }

    /// <summary>
    ///     Proves that every sample width the standard allows is read: a table of two samples of 0 and the largest
    ///     value gives 0 at the start and 1 at the end of the domain, and the middle is half.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(12)]
    [InlineData(16)]
    [InlineData(24)]
    [InlineData(32)]
    public void PdfFunction_Evaluate_SampledBitsPerSample_ReadsTheStoredValue(int bits)
    {
        // Arrange: two samples, 0 and 2^bits - 1, packed most significant bit first
        var largest = (1UL << bits) - 1;
        using var document = Open(builder => builder.Stream(
            10,
            $"/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample {bits} /Range [0 1]",
            Pack(bits, 0, largest)));
        var function = Load(document, 10);

        // Act: evaluate at both ends and in the middle
        var start = Evaluate(function, 0);
        var end = Evaluate(function, 1);
        var middle = Evaluate(function, 0.5);

        // Assert: the stored values decode to 0 and 1
        Assert.Equal(0.0, start[0], Precision);
        Assert.Equal(1.0, end[0], Precision);
        Assert.Equal(0.5, middle[0], Precision);
    }

    /// <summary>
    ///     Proves that a sampled function of two inputs interpolates multilinearly, with the first input varying
    ///     fastest in the table.
    /// </summary>
    [Fact]
    public void PdfFunction_Evaluate_SampledTwoInputs_MultilinearInterpolation()
    {
        // Arrange: a 2 by 2 table whose samples, first input fastest, are (0,0)=0, (1,0)=255, (0,1)=102, (1,1)=0
        using var document = Open(builder => builder.Stream(
            10,
            "/FunctionType 0 /Domain [0 1 0 1] /Size [2 2] /BitsPerSample 8 /Range [0 1]",
            [0, 255, 102, 0]));
        var function = Load(document, 10);

        // Act: evaluate at three corners and in the middle
        var corner10 = Evaluate(function, 1, 0);
        var corner01 = Evaluate(function, 0, 1);
        var corner11 = Evaluate(function, 1, 1);
        var middle = Evaluate(function, 0.5, 0.5);

        // Assert: the first input is the fast one, and the middle is the mean of the four samples
        Assert.Equal(2, function.InputCount);
        Assert.Equal(1.0, corner10[0], Precision);
        Assert.Equal(0.4, corner01[0], Precision);
        Assert.Equal(0.0, corner11[0], Precision);
        Assert.Equal((0 + 255 + 102 + 0) / 4.0 / 255.0, middle[0], Precision);
    }

    /// <summary>
    ///     Proves that <c>/Encode</c> and <c>/Decode</c> are applied, that the decoded value is clipped to the range,
    ///     and that stream filters of the samples are decoded.
    /// </summary>
    [Fact]
    public void PdfFunction_Evaluate_SampledEncodeDecodeAndFilters_Applied()
    {
        // Arrange: two samples (0 and 255) read backwards by Encode [1 0]; a Decode of 0 to 2 against a range to 1; and
        // the same samples compressed with Flate
        using var document = Open(builder => builder
            .Stream(10, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1] /Encode [1 0]", [0, 255])
            .Stream(11, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1] /Decode [0 2]", [0, 255])
            .Stream(12, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1] /Filter /FlateDecode", TestEncoders.ZlibCompress([0, 255])));
        var encoded = Load(document, 10);
        var decoded = Load(document, 11);
        var compressed = Load(document, 12);

        // Act / Assert: the encoding reverses the table, the decoded 2 is clipped to 1, the filter is undone
        Assert.Equal([1.0], Evaluate(encoded, 0));
        Assert.Equal([0.0], Evaluate(encoded, 1));
        Assert.Equal(0.5, Evaluate(decoded, 0.25)[0], Precision);
        Assert.Equal([1.0], Evaluate(decoded, 1));
        Assert.Equal(0.5, Evaluate(compressed, 0.5)[0], Precision);
    }

    /// <summary>
    ///     Proves that <c>/Order 3</c> is read and evaluated linearly, and that another order is damage.
    /// </summary>
    [Fact]
    public void PdfFunction_Load_SampledOrder_ThreeEvaluatedLinearlyOtherRejected()
    {
        // Arrange: the same two-sample table with order 3 and with order 2
        using var document = Open(builder => builder
            .Stream(10, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1] /Order 3", [0, 255])
            .Stream(11, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1] /Order 2", [0, 255]));

        // Act
        var cubic = Load(document, 10);
        var isInvalidLoaded = PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(11, 0)), out _, out var failure);

        // Assert: linear in the middle; order 2 is damage, not loaded
        Assert.Equal(0.5, Evaluate(cubic, 0.5)[0], Precision);
        Assert.False(isInvalidLoaded);
        Assert.Equal(PdfFunctionFailure.Malformed, failure);
    }

    /// <summary>
    ///     Proves that sampled functions with a missing or malformed entry, a table beyond the limits, or too few
    ///     samples are not loaded, and that none of it throws.
    /// </summary>
    [Fact]
    public void PdfFunction_Load_DamagedSampledFunctions_Null()
    {
        // Arrange: a missing range, an unsupported width, a size that does not match the domain, a table of 9 million
        // samples, nine inputs, a truncated table, a size of zero, and an array that is not numbers
        using var document = Open(builder => builder
            .Stream(10, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8", [0, 255])
            .Stream(11, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 5 /Range [0 1]", [0, 255])
            .Stream(12, "/FunctionType 0 /Domain [0 1] /Size [2 2] /BitsPerSample 8 /Range [0 1]", [0, 255, 0, 0])
            .Stream(13, "/FunctionType 0 /Domain [0 1 0 1] /Size [3000 3000] /BitsPerSample 8 /Range [0 1]", [0])
            .Stream(14, "/FunctionType 0 /Domain [0 1 0 1 0 1 0 1 0 1 0 1 0 1 0 1 0 1] /Size [2 2 2 2 2 2 2 2 2] /BitsPerSample 8 /Range [0 1]", new byte[512])
            .Stream(15, "/FunctionType 0 /Domain [0 1] /Size [4] /BitsPerSample 8 /Range [0 1]", [0, 255])
            .Stream(16, "/FunctionType 0 /Domain [0 1] /Size [0] /BitsPerSample 8 /Range [0 1]", [0, 255])
            .Stream(17, "/FunctionType 0 /Domain [0 1] /Size [/A] /BitsPerSample 8 /Range [0 1]", [0, 255])
            .Object(18, "<< /FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1] >>"));

        // Act / Assert: none is loaded
        for (var number = 10; number <= 18; number++)
        {
            Assert.False(PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(number, 0)), out _, out _));
        }
    }

    /// <summary>
    ///     Proves that a stitching function chooses the piece of the subdomain, rescales the input to the piece's
    ///     encoding, and includes the end of the domain in the last piece.
    /// </summary>
    [Fact]
    public void PdfFunction_Evaluate_Stitching_PiecesBoundsAndEncode()
    {
        // Arrange: pieces 0 to 1 and 1 to 0 on [0, 0.5) and [0.5, 1], the second encoded backwards
        using var document = Open(builder => builder
            .Object(10, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R 12 0 R] /Bounds [0.5] /Encode [0 1 1 0] >>")
            .Object(11, "<< /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 1 >>")
            .Object(12, "<< /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 1 >>"));
        var function = Load(document, 10);

        // Act: evaluate in both pieces, at the bound, and at the ends of the domain
        var results = new[] { 0.0, 0.25, 0.5, 0.75, 1.0 }.Select(x => Evaluate(function, x)[0]).ToArray();

        // Assert: the first piece rises to 0.5 at its middle, the second (encoded backwards) starts at 1 and falls to 0
        Assert.Equal((3, 1, 1), (function.FunctionType, function.InputCount, function.OutputCount));
        Assert.Equal([0.0, 0.5, 1.0, 0.5, 0.0], results.Select(value => Math.Round(value, Precision)));
    }

    /// <summary>
    ///     Proves that a stitching function with one piece may leave out its empty bounds, that nested stitching
    ///     functions work, and that pieces shared by reference are loaded once and cost no extra.
    /// </summary>
    [Fact]
    public void PdfFunction_Load_StitchingNestedAndShared_Evaluates()
    {
        // Arrange: a stitching function of one piece without /Bounds, which stitches a stitching function, and a
        // function of 256 pieces that all are one shared piece
        var pieces = string.Join(' ', Enumerable.Repeat("11 0 R", 256));
        var bounds = string.Join(' ', Enumerable.Range(1, 255).Select(index => (index / 256.0).ToString("0.########", System.Globalization.CultureInfo.InvariantCulture)));
        var encode = string.Join(' ', Enumerable.Repeat("0 1", 256));
        using var document = Open(builder => builder
            .Object(10, "<< /FunctionType 3 /Domain [0 1] /Functions [13 0 R] /Encode [0 1] >>")
            .Object(11, "<< /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 1 >>")
            .Object(12, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R] /Bounds [] /Encode [1 0] >>")
            .Object(13, "<< /FunctionType 3 /Domain [0 1] /Functions [12 0 R] /Bounds [] /Encode [0 1] >>")
            .Object(14, $"<< /FunctionType 3 /Domain [0 1] /Functions [{pieces}] /Bounds [{bounds}] /Encode [{encode}] >>"));

        // Act
        var nested = Load(document, 10);
        var shared = Load(document, 14);

        // Assert: the nesting inverts once (an Encode of 1 0), and the shared pieces ramp 256 times
        Assert.Equal(0.75, Evaluate(nested, 0.25)[0], Precision);
        Assert.Equal(0.5, Evaluate(shared, 0.5 / 256.0)[0], Precision);
    }

    /// <summary>
    ///     Proves that an optional entry that is present but malformed (an array that is not numbers, not an array, or
    ///     of the wrong length) makes the function unusable instead of being replaced by its default, while an absent
    ///     entry still gets the default.
    /// </summary>
    [Fact]
    public void PdfFunction_Load_MalformedOptionalEntries_NullWhileAbsentEntriesDefault()
    {
        // Arrange: each optional entry malformed in turn, and a function that leaves them out
        using var document = Open(builder => builder
            .Object(10, "<< /FunctionType 2 /Domain [0 1] /N 1 /C0 [0 /A] /C1 [1] >>")
            .Object(11, "<< /FunctionType 2 /Domain [0 1] /N 1 /C0 [0] /C1 /A >>")
            .Object(12, "<< /FunctionType 2 /Domain [0 1] /N 1 /C0 (text) >>")
            .Object(13, "<< /FunctionType 2 /Domain [0 1] /N 1 /C0 [] /C1 [] >>")
            .Stream(14, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1] /Encode [0 /A]", [0, 255])
            .Stream(15, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1] /Decode /A", [0, 255])
            .Object(16, "<< /FunctionType 2 /Domain [0 1] /N 1 >>")
            .Stream(17, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1]", [0, 255])
            .Object(20, "<< /FunctionType 2 /Domain [0 1] /N 1 >>")
            .Object(21, "<< /FunctionType 3 /Domain [0 1] /Functions [20 0 R] /Bounds [5] /Encode [0 1] >>")
            .Object(22, "<< /FunctionType 3 /Domain [0 1] /Functions [20 0 R] /Bounds /A /Encode [0 1] >>")
            .Object(23, "<< /FunctionType 3 /Domain [0 1] /Functions [20 0 R] /Encode [0 1] >>"));

        // Act / Assert: the malformed ones are not loaded
        foreach (var number in new[] { 10, 11, 12, 13, 14, 15, 21, 22 })
        {
            Assert.False(PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(number, 0)), out _, out _));
        }

        // The absent ones take their defaults
        Assert.Equal(0.25, Evaluate(Load(document, 16), 0.25)[0], Precision);
        Assert.Equal(0.5, Evaluate(Load(document, 17), 0.5)[0], Precision);
        Assert.Equal(0.25, Evaluate(Load(document, 23), 0.25)[0], Precision);
    }

    /// <summary>
    ///     Proves that an optional entry that is a reference to a missing object (present but unreadable) makes the
    ///     function unusable, not the same as an absent entry, while the null object written in place is absent.
    /// </summary>
    [Fact]
    public void PdfFunction_Load_DanglingOptionalEntries_NullWhileExplicitNullDefaults()
    {
        // Arrange: each optional entry a reference to a missing object in turn, and the null object in place
        using var document = Open(builder => builder
            .Object(10, "<< /FunctionType 2 /Domain [0 1] /N 1 /Range 99 0 R >>")
            .Object(11, "<< /FunctionType 2 /Domain [0 1] /N 1 /C0 99 0 R >>")
            .Object(12, "<< /FunctionType 2 /Domain [0 1] /N 1 /C1 99 0 R >>")
            .Stream(13, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range 99 0 R", [0, 255])
            .Stream(14, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1] /Encode 99 0 R", [0, 255])
            .Stream(15, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1] /Decode 99 0 R", [0, 255])
            .Stream(16, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1] /Order 99 0 R", [0, 255])
            .Object(20, "<< /FunctionType 2 /Domain [0 1] /N 1 >>")
            .Object(21, "<< /FunctionType 3 /Domain [0 1] /Functions [20 0 R] /Bounds [] /Encode [0 1] /Range 99 0 R >>")
            .Object(22, "<< /FunctionType 3 /Domain [0 1] /Functions [20 0 R] /Bounds 99 0 R /Encode [0 1] >>")
            .Object(23, "<< /FunctionType 2 /Domain [0 1] /N 1 /Range null /C0 null /C1 null >>"));

        // Act / Assert: the dangling ones are not loaded
        foreach (var number in new[] { 10, 11, 12, 13, 14, 15, 16, 21, 22 })
        {
            Assert.False(PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(number, 0)), out _, out _));
        }

        // The null objects are absent entries, so the defaults apply (and the output is not clipped)
        Assert.Equal(0.25, Evaluate(Load(document, 23), 0.25)[0], Precision);
    }

    /// <summary>
    ///     Proves that stitching functions with bad bounds, a piece with two inputs or another number of outputs, a
    ///     mismatched encoding, a missing piece, or a range that does not fit are not loaded.
    /// </summary>
    [Fact]
    public void PdfFunction_Load_DamagedStitching_Null()
    {
        // Arrange: pieces and the defects of the stitching function, one at a time
        using var document = Open(builder => builder
            .Object(9, "<< /FunctionType 2 /Domain [0 1] /C0 [0 0] /C1 [1 1] /N 1 >>")
            .Object(11, "<< /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 1 >>")
            .Stream(12, "/FunctionType 0 /Domain [0 1 0 1] /Size [2 2] /BitsPerSample 8 /Range [0 1]", [0, 0, 0, 0])
            .Object(20, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R 11 0 R] /Bounds [1.5] /Encode [0 1 0 1] >>")
            .Object(21, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R 11 0 R] /Bounds [0.6 0.4] /Encode [0 1 0 1] >>")
            .Object(22, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R 12 0 R] /Bounds [0.5] /Encode [0 1 0 1] >>")
            .Object(23, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R 9 0 R] /Bounds [0.5] /Encode [0 1 0 1] >>")
            .Object(24, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R 11 0 R] /Bounds [0.5] /Encode [0 1] >>")
            .Object(25, "<< /FunctionType 3 /Domain [0 1] /Functions [] /Bounds [] /Encode [] >>")
            .Object(26, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R 99 0 R] /Bounds [0.5] /Encode [0 1 0 1] >>")
            .Object(27, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R 11 0 R] /Bounds [0.5] /Encode [0 1 0 1] /Range [0 1 0 1] >>")
            .Object(28, "<< /FunctionType 3 /Domain [0 1 0 1] /Functions [11 0 R] /Bounds [] /Encode [0 1] >>"));

        // Act / Assert: none is loaded
        for (var number = 20; number <= 28; number++)
        {
            Assert.False(PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(number, 0)), out _, out _));
        }
    }

    /// <summary>
    ///     Proves that a stitching function that contains itself, directly or through another, and one nested beyond
    ///     the depth limit are not loaded, while a chain within the limit is.
    /// </summary>
    [Fact]
    public void PdfFunction_Load_CyclicAndTooDeepStitching_NullWithoutRecursionFailure()
    {
        // Arrange: a function that is its own piece, two that contain each other, a chain of 16 levels (15 stitching
        // functions over a leaf, the limit), and chains of 17 and 18 levels
        using var document = Open(builder =>
        {
            builder
                .Object(10, "<< /FunctionType 3 /Domain [0 1] /Functions [10 0 R] /Bounds [] /Encode [0 1] >>")
                .Object(11, "<< /FunctionType 3 /Domain [0 1] /Functions [12 0 R] /Bounds [] /Encode [0 1] >>")
                .Object(12, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R] /Bounds [] /Encode [0 1] >>")
                .Object(100, "<< /FunctionType 2 /Domain [0 1] /N 1 >>");
            for (var level = 1; level <= 17; level++)
            {
                builder.Object(100 + level, $"<< /FunctionType 3 /Domain [0 1] /Functions [{99 + level} 0 R] /Bounds [] /Encode [0 1] >>");
            }
        });

        // Act / Assert: the cycles and the deep chain are not loaded, the chain at the limit is
        Assert.False(PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(10, 0)), out _, out _));
        Assert.False(PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(11, 0)), out _, out _));
        Assert.NotNull(PdfFunction.Load(document, new PdfReference(new PdfObjectId(115, 0))));
        Assert.False(PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(116, 0)), out _, out _));
        Assert.False(PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(117, 0)), out _, out _));
    }

    /// <summary>
    ///     Proves that a stitching function of more pieces than the limit allows is not loaded.
    /// </summary>
    [Fact]
    public void PdfFunction_Load_MoreFunctionsThanTheLimit_Null()
    {
        // Arrange: a stitching function of 1,100 distinct pieces
        var pieces = string.Join(' ', Enumerable.Range(0, 1100).Select(index => $"{1000 + index} 0 R"));
        var bounds = string.Join(' ', Enumerable.Range(1, 1099).Select(index => (index / 1100.0).ToString("0.########", System.Globalization.CultureInfo.InvariantCulture)));
        var encode = string.Join(' ', Enumerable.Repeat("0 1", 1100));
        using var document = Open(builder =>
        {
            builder.Object(10, $"<< /FunctionType 3 /Domain [0 1] /Functions [{pieces}] /Bounds [{bounds}] /Encode [{encode}] >>");
            for (var index = 0; index < 1100; index++)
            {
                builder.Object(1000 + index, "<< /FunctionType 2 /Domain [0 1] /N 1 >>");
            }
        });

        // Act / Assert: more than 1,024 pieces are not accepted
        Assert.False(PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(10, 0)), out _, out _));
    }

    /// <summary>
    ///     Proves that objects that are not functions, unknown types, and damaged dictionaries give null, and that
    ///     the arguments are checked.
    /// </summary>
    [Fact]
    public void PdfFunction_Load_NotAFunction_NullAndArgumentsChecked()
    {
        // Arrange: a dictionary without a type, with an unknown type 1, with a type that is a name, with the wrong
        // domain, a type 2 with an exponent that is not a number, mismatching ends, a range for the wrong outputs, and a
        // stream where a dictionary is wanted (a type 2 function in a stream is accepted)
        using var document = Open(builder => builder
            .Object(10, "<< /Domain [0 1] >>")
            .Object(11, "<< /FunctionType 1 /Domain [0 1] >>")
            .Object(12, "<< /FunctionType /Two /Domain [0 1] >>")
            .Object(13, "<< /FunctionType 2 /Domain [1 0 1] /N 1 >>")
            .Object(14, "<< /FunctionType 2 /Domain [0 1] /N /One >>")
            .Object(15, "<< /FunctionType 2 /Domain [0 1] /C0 [0 0] /C1 [1] /N 1 >>")
            .Object(16, "<< /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 1 /Range [0 1 0 1] >>")
            .Object(17, "<< /FunctionType 2 /Domain [0 1 0 1] /N 1 >>")
            .Object(18, "[0 1]")
            .Object(19, "42")
            .Stream(20, "/FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 1", [0])
            .Stream(21, "/FunctionType 4 /Domain [0 1] /Range [0 1]", PdfTestFileBuilder.Latin1("{ 2 mul }")));

        // Act / Assert: only the stream-borne type 2 function and the stream-borne type 4 function load
        for (var number = 10; number <= 19; number++)
        {
            Assert.False(PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(number, 0)), out _, out _));
        }

        Assert.NotNull(PdfFunction.Load(document, new PdfReference(new PdfObjectId(20, 0))));
        Assert.NotNull(PdfFunction.Load(document, new PdfReference(new PdfObjectId(21, 0))));
        Assert.False(PdfFunction.TryLoad(document, null, out _, out _));
        Assert.False(PdfFunction.TryLoad(document, PdfNull.Instance, out _, out _));
        Assert.False(PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(99, 0)), out _, out _));
        Assert.Throws<ArgumentNullException>(() => PdfFunction.Load(null!, PdfNull.Instance));
        Assert.Throws<ArgumentNullException>(() => PdfFunction.LoadAll(null!, PdfNull.Instance));
    }

    /// <summary>
    ///     Proves that a single function and an array of functions are both loaded as a list, in order, and that one
    ///     function of the array that cannot be loaded makes the whole entry unusable.
    /// </summary>
    [Fact]
    public void PdfFunction_LoadAll_SingleAndArray_ListInOrder()
    {
        // Arrange: three one-output functions in an array, a single function, an array with a bad function, an empty
        // array, an array of more than 32 functions, and a missing entry
        var tooMany = string.Join(' ', Enumerable.Repeat("11 0 R", 33));
        using var document = Open(builder => builder
            .Object(10, "[11 0 R 12 0 R 13 0 R]")
            .Object(11, "<< /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 1 >>")
            .Object(12, "<< /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [0.5] /N 1 >>")
            .Object(13, "<< /FunctionType 2 /Domain [0 1] /C0 [1] /C1 [0] /N 1 >>")
            .Object(14, "[11 0 R 99 0 R]")
            .Object(15, "[]")
            .Object(16, $"[{tooMany}]"));
        var array = PdfFunction.LoadAll(document, new PdfReference(new PdfObjectId(10, 0)));
        var single = PdfFunction.LoadAll(document, new PdfReference(new PdfObjectId(11, 0)));

        // Act: evaluate every function of the array at one input
        var outputs = array.Select(function => Evaluate(function, 1.0)[0]).ToArray();

        // Assert: the order is kept, and the damaged entries are null
        Assert.Equal([1.0, 0.5, 0.0], outputs);
        Assert.Single(single);
        Assert.False(PdfFunction.TryLoadAll(document, new PdfReference(new PdfObjectId(14, 0)), out _, out _));
        Assert.False(PdfFunction.TryLoadAll(document, new PdfReference(new PdfObjectId(15, 0)), out _, out _));
        Assert.False(PdfFunction.TryLoadAll(document, new PdfReference(new PdfObjectId(16, 0)), out _, out _));
        Assert.False(PdfFunction.TryLoadAll(document, null, out _, out _));
    }

    /// <summary>
    ///     Proves that the breakpoints of a stitching function are its interior bounds together with the bounds of
    ///     nested stitching functions mapped back through the inverse of their piece's encoding (also a reversed one),
    ///     that a nested point outside its piece's subdomain is dropped, that repeated bounds and bounds at the ends of
    ///     the domain are not listed, and that other functions have none.
    /// </summary>
    [Fact]
    public void PdfFunction_Breakpoints_StitchingNestedAndOthers_MappedSortedAndDistinct()
    {
        // Arrange: three pieces on [0, 0.4), [0.4, 0.8), [0.8, 1] encoded [0 1], [1 0] (backwards), and [0 0.5], each a
        // stitching function with one bound of its own (0.5, 0.25, and 0.75); a function with repeated bounds and
        // bounds at both ends; a function whose second piece has a constant encoding; and one of each other type
        using var document = Open(builder => builder
            .Object(10, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R 12 0 R 13 0 R] /Bounds [0.4 0.8] /Encode [0 1 1 0 0 0.5] >>")
            .Object(11, "<< /FunctionType 3 /Domain [0 1] /Functions [20 0 R 20 0 R] /Bounds [0.5] /Encode [0 1 0 1] >>")
            .Object(12, "<< /FunctionType 3 /Domain [0 1] /Functions [20 0 R 20 0 R] /Bounds [0.25] /Encode [0 1 0 1] >>")
            .Object(13, "<< /FunctionType 3 /Domain [0 1] /Functions [20 0 R 20 0 R] /Bounds [0.75] /Encode [0 1 0 1] >>")
            .Object(14, "<< /FunctionType 3 /Domain [0 1] /Functions [20 0 R 20 0 R 20 0 R 20 0 R 20 0 R] /Bounds [0 0.5 0.5 1] /Encode [0 1 0 1 0 1 0 1 0 1] >>")
            .Object(15, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R 12 0 R] /Bounds [0.5] /Encode [0 1 0.5 0.5] >>")
            .Object(16, "<< /FunctionType 3 /Domain [0 1] /Functions [20 0 R 20 0 R 20 0 R] /Bounds [0.5 0.5] /Encode [0 1 0 1 0 1] >>")
            .Object(20, "<< /FunctionType 2 /Domain [0 1] /N 1 >>")
            .Stream(21, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1]", [0, 255])
            .Stream(22, "/FunctionType 4 /Domain [0 1] /Range [0 1]", PdfTestFileBuilder.Latin1("{ 2 mul }")));

        // Act
        var nested = Load(document, 10);
        var edges = Load(document, 14);
        var constant = Load(document, 15);
        var repeated = Load(document, 16);

        // Assert: 0.5 in the first piece lies at 0.2; 0.25 in the backwards second piece at 0.4 + 0.75 × 0.4 = 0.7; 0.75
        // in the third piece would lie at 1.1, beyond its subdomain, and is dropped
        Assert.Equal([0.2, 0.4, 0.7, 0.8], nested.Breakpoints.Select(point => Math.Round(point, Precision)));
        Assert.Equal([0.5], edges.Breakpoints);
        Assert.Equal([0.25, 0.5], constant.Breakpoints.Select(point => Math.Round(point, Precision)));
        Assert.Equal([0.5], repeated.Breakpoints);
        Assert.All([21, 22, 20], number => Assert.Empty(Load(document, number).Breakpoints));
    }

    /// <summary>
    ///     Proves that the estimated cost is the samples blended for a sampled function (2 to the inputs, times the
    ///     outputs), 1 plus the outputs for an exponential function, 1 plus the largest piece for a stitching
    ///     function, and the instruction count for a PostScript calculator.
    /// </summary>
    [Fact]
    public void PdfFunction_EstimatedCost_EachType_RelativeUnits()
    {
        // Arrange: a two-input three-output sampled function, a three-output exponential function, a stitching function
        // of an exponential and a sampled piece, one nested around it, and a calculator of two instructions
        using var document = Open(builder => builder
            .Stream(10, "/FunctionType 0 /Domain [0 1 0 1] /Size [2 2] /BitsPerSample 8 /Range [0 1 0 1 0 1]", new byte[12])
            .Object(11, "<< /FunctionType 2 /Domain [0 1] /C0 [0 0 0] /C1 [1 1 1] /N 1 >>")
            .Object(12, "<< /FunctionType 3 /Domain [0 1] /Functions [13 0 R 14 0 R] /Bounds [0.5] /Encode [0 1 0 1] >>")
            .Object(13, "<< /FunctionType 2 /Domain [0 1] /N 1 >>")
            .Stream(14, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1]", [0, 255])
            .Object(15, "<< /FunctionType 3 /Domain [0 1] /Functions [12 0 R] /Bounds [] /Encode [0 1] >>")
            .Stream(16, "/FunctionType 4 /Domain [0 1] /Range [0 1]", PdfTestFileBuilder.Latin1("{ 2 mul }")));

        // Act / Assert
        Assert.Equal(12, Load(document, 10).EstimatedCost);
        Assert.Equal(4, Load(document, 11).EstimatedCost);
        Assert.Equal(3, Load(document, 12).EstimatedCost);
        Assert.Equal(4, Load(document, 15).EstimatedCost);
        Assert.Equal(2, Load(document, 16).EstimatedCost);
    }

    /// <summary>
    ///     Proves that <see cref="PdfFunction.TryLoad"/> says why a function is not loaded: unsupported for an unknown
    ///     type, bits per sample, program operator, or filter; malformed for missing or wrong entries, a program that
    ///     does not parse, and a cycle; limit exceeded for too many inputs or samples, sample data beyond its limit,
    ///     and nesting too deep; and that a nested defect is the reason of the whole function.
    /// </summary>
    [Fact]
    public void PdfFunction_TryLoad_DamagedAndUnsupported_ReasonIsClassified()
    {
        // Arrange: each defect in turn; a stitching function over an unsupported piece; a chain nested 17 deep
        var bomb = TestEncoders.ZlibCompress(new byte[20 * 1024 * 1024]);
        using var document = Open(builder =>
        {
            builder
                .Object(10, "<< /FunctionType 1 /Domain [0 1] >>")
                .Stream(11, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 5 /Range [0 1]", [0, 255])
                .Object(12, "<< /Domain [0 1] >>")
                .Stream(13, "/FunctionType 0 /Domain [0 1] /Size [2 2] /BitsPerSample 8 /Range [0 1]", [0, 255, 0, 0])
                .Stream(14, "/FunctionType 0 /Domain [0 1 0 1] /Size [3000 3000] /BitsPerSample 8 /Range [0 1]", [0])
                .Stream(15, "/FunctionType 0 /Domain [0 1 0 1 0 1 0 1 0 1 0 1 0 1 0 1 0 1] /Size [2 2 2 2 2 2 2 2 2] /BitsPerSample 8 /Range [0 1]", new byte[512])
                .Stream(16, "/FunctionType 4 /Domain [0 1] /Range [0 1]", PdfTestFileBuilder.Latin1("{ undefined }"))
                .Stream(17, "/FunctionType 4 /Domain [0 1] /Range [0 1]", PdfTestFileBuilder.Latin1("{ 2 mul"))
                .Stream(18, "/FunctionType 4 /Domain [0 1] /Range [0 1]", PdfTestFileBuilder.Latin1("{ " + string.Concat(Enumerable.Repeat("{ ", 20)) + "1 " + string.Concat(Enumerable.Repeat("} if ", 20)) + "}"))
                .Stream(19, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1] /Filter /DCTDecode", [0, 255])
                .Stream(20, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1] /Filter /FlateDecode", bomb)
                .Object(21, "<< /FunctionType 3 /Domain [0 1] /Functions [22 0 R 10 0 R] /Bounds [0.5] /Encode [0 1 0 1] >>")
                .Object(22, "<< /FunctionType 2 /Domain [0 1] /N 1 >>")
                .Object(23, "<< /FunctionType 3 /Domain [0 1] /Functions [23 0 R] /Bounds [] /Encode [0 1] >>")
                .Object(24, "<< /FunctionType 2 /Domain [0 1] /N 1 /C0 [0 /A] >>")
                .Object(200, "<< /FunctionType 2 /Domain [0 1] /N 1 >>");
            for (var level = 1; level <= 17; level++)
            {
                builder.Object(200 + level, $"<< /FunctionType 3 /Domain [0 1] /Functions [{199 + level} 0 R] /Bounds [] /Encode [0 1] >>");
            }
        });

        // Act: the reason for each object
        PdfFunctionFailure Reason(int number)
        {
            Assert.False(PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(number, 0)), out var function, out var failure));
            Assert.Null(function);
            return failure;
        }

        // Assert
        Assert.Equal(PdfFunctionFailure.Unsupported, Reason(10));
        Assert.Equal(PdfFunctionFailure.Unsupported, Reason(11));
        Assert.Equal(PdfFunctionFailure.Malformed, Reason(12));
        Assert.Equal(PdfFunctionFailure.Malformed, Reason(13));
        Assert.Equal(PdfFunctionFailure.LimitExceeded, Reason(14));
        Assert.Equal(PdfFunctionFailure.LimitExceeded, Reason(15));
        Assert.Equal(PdfFunctionFailure.Unsupported, Reason(16));
        Assert.Equal(PdfFunctionFailure.Malformed, Reason(17));
        Assert.Equal(PdfFunctionFailure.LimitExceeded, Reason(18));
        Assert.Equal(PdfFunctionFailure.Unsupported, Reason(19));
        Assert.Equal(PdfFunctionFailure.LimitExceeded, Reason(20));
        Assert.Equal(PdfFunctionFailure.Unsupported, Reason(21));
        Assert.Equal(PdfFunctionFailure.Malformed, Reason(23));
        Assert.Equal(PdfFunctionFailure.Malformed, Reason(24));
        Assert.Equal(PdfFunctionFailure.LimitExceeded, Reason(217));
        Assert.False(PdfFunction.TryLoad(document, null, out _, out var missing));
        Assert.Equal(PdfFunctionFailure.Malformed, missing);
        Assert.Throws<ArgumentNullException>(() => PdfFunction.TryLoad(null!, PdfNull.Instance, out _, out _));
    }

    /// <summary>
    ///     Proves that an array that is longer than a limit of PdfKit (the 32 outputs of <c>/Range</c>, <c>/C0</c>, and
    ///     <c>/C1</c>, the 32 inputs of <c>/Domain</c>) is limit exceeded, while a malformed one and one of the wrong
    ///     length are malformed.
    /// </summary>
    [Fact]
    public void PdfFunction_TryLoad_OversizedArrays_LimitExceededNotMalformed()
    {
        // Arrange: 33 outputs and 33 inputs, in each entry that carries them; then the malformed counterparts
        var range33 = string.Join(' ', Enumerable.Repeat("0 1", 33));
        var values33 = string.Join(' ', Enumerable.Repeat("0", 33));
        var domain33 = string.Join(' ', Enumerable.Repeat("0 1", 33));
        using var document = Open(builder => builder
            .Stream(10, $"/FunctionType 4 /Domain [0 1] /Range [{range33}]", PdfTestFileBuilder.Latin1("{ }"))
            .Stream(11, $"/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [{range33}]", new byte[66])
            .Object(12, $"<< /FunctionType 2 /Domain [0 1] /N 1 /C0 [{values33}] /C1 [{values33}] >>")
            .Object(13, $"<< /FunctionType 2 /Domain [0 1] /N 1 /C0 [0] /C1 [1] /Range [{range33}] >>")
            .Object(14, $"<< /FunctionType 2 /Domain [{domain33}] /N 1 >>")
            .Stream(15, "/FunctionType 4 /Domain [0 1] /Range [0 1 0]", PdfTestFileBuilder.Latin1("{ }"))
            .Stream(16, "/FunctionType 4 /Domain [0 1] /Range [0 /A]", PdfTestFileBuilder.Latin1("{ }"))
            .Stream(17, "/FunctionType 0 /Domain [0 1] /Size [2 2] /BitsPerSample 8 /Range [0 1]", new byte[2])
            .Object(18, "<< /FunctionType 2 /Domain [0 1] /N 1 /C0 [0] /C1 [1] /Range [0 1 0 1] >>"));

        // Act: the reason for each object
        PdfFunctionFailure Reason(int number)
        {
            Assert.False(PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(number, 0)), out var function, out var failure));
            Assert.Null(function);
            return failure;
        }

        // Assert: too many is a limit, in every entry that is limited; damage and a wrong length are malformed
        Assert.Equal(PdfFunctionFailure.LimitExceeded, Reason(10));
        Assert.Equal(PdfFunctionFailure.LimitExceeded, Reason(11));
        Assert.Equal(PdfFunctionFailure.LimitExceeded, Reason(12));
        Assert.Equal(PdfFunctionFailure.LimitExceeded, Reason(13));
        Assert.Equal(PdfFunctionFailure.LimitExceeded, Reason(14));
        Assert.Equal(PdfFunctionFailure.Malformed, Reason(15));
        Assert.Equal(PdfFunctionFailure.Malformed, Reason(16));
        Assert.Equal(PdfFunctionFailure.Malformed, Reason(17));
        Assert.Equal(PdfFunctionFailure.Malformed, Reason(18));
    }

    /// <summary>
    ///     Proves that <see cref="PdfFunction.TryLoad"/> and <see cref="PdfFunction.TryLoadAll"/> give the function and
    ///     no failure when the function loads, and say why an array of functions does not.
    /// </summary>
    [Fact]
    public void PdfFunction_TryLoadAll_SuccessAndFailures_ReasonAndList()
    {
        // Arrange: an array of two functions, one with a bad member, an empty array, and one of 33 functions
        var tooMany = string.Join(' ', Enumerable.Repeat("11 0 R", 33));
        using var document = Open(builder => builder
            .Object(10, "[11 0 R 12 0 R]")
            .Object(11, "<< /FunctionType 2 /Domain [0 1] /N 1 >>")
            .Object(12, "<< /FunctionType 2 /Domain [0 1] /N 2 >>")
            .Object(13, "[11 0 R 99 0 R]")
            .Object(14, "[]")
            .Object(15, $"[{tooMany}]"));
        static PdfObject Reference(int number) => new PdfReference(new PdfObjectId(number, 0));

        // Act
        var loaded = PdfFunction.TryLoadAll(document, Reference(10), out var functions, out var none);
        var single = PdfFunction.TryLoad(document, Reference(11), out var function, out var singleFailure);
        var bad = PdfFunction.TryLoadAll(document, Reference(13), out var badList, out var badFailure);
        var empty = PdfFunction.TryLoadAll(document, Reference(14), out _, out var emptyFailure);
        var many = PdfFunction.TryLoadAll(document, Reference(15), out _, out var manyFailure);

        // Assert
        Assert.True(loaded);
        Assert.Equal(2, functions!.Count);
        Assert.Equal(PdfFunctionFailure.None, none);
        Assert.True(single);
        Assert.NotNull(function);
        Assert.Equal(PdfFunctionFailure.None, singleFailure);
        Assert.False(bad);
        Assert.Null(badList);
        Assert.Equal(PdfFunctionFailure.Malformed, badFailure);
        Assert.False(empty);
        Assert.Equal(PdfFunctionFailure.Malformed, emptyFailure);
        Assert.False(many);
        Assert.Equal(PdfFunctionFailure.LimitExceeded, manyFailure);
        Assert.Throws<ArgumentNullException>(() => PdfFunction.TryLoadAll(null!, PdfNull.Instance, out _, out _));
    }

    /// <summary>
    ///     Proves that <see cref="PdfFunction.TryEvaluate"/> agrees with <see cref="PdfFunction.Evaluate"/> and says
    ///     why a function failed: malformed for a non-finite result, a division by zero, and a stack underflow; limit
    ///     exceeded for a program that overflows its operand stack; none when it succeeds.
    /// </summary>
    [Fact]
    public void PdfFunction_TryEvaluate_RuntimeFailures_ReasonIsClassified()
    {
        // Arrange: a calculator that doubles, one that divides by zero, one that underflows, one that overflows the
        // stack with 120 duplicates, a stitching function over the dividing piece, and an exponential function with a
        // negative input and a fractional exponent
        var overflow = "{ " + string.Concat(Enumerable.Repeat("dup ", 120)) + "pop }";
        using var document = Open(builder => builder
            .Stream(10, "/FunctionType 4 /Domain [0 1] /Range [0 1]", PdfTestFileBuilder.Latin1("{ 2 mul }"))
            .Stream(11, "/FunctionType 4 /Domain [0 1] /Range [0 1]", PdfTestFileBuilder.Latin1("{ 0 div }"))
            .Stream(12, "/FunctionType 4 /Domain [0 1] /Range [0 1]", PdfTestFileBuilder.Latin1("{ pop pop }"))
            .Stream(13, "/FunctionType 4 /Domain [0 1] /Range [0 1]", PdfTestFileBuilder.Latin1(overflow))
            .Object(14, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R] /Bounds [] /Encode [0 1] >>")
            .Object(15, "<< /FunctionType 2 /Domain [-1 1] /N 0.5 >>"));

        // Act
        PdfFunctionFailure Reason(int number, double input, out bool agrees)
        {
            var function = Load(document, number);
            Span<double> output = stackalloc double[1];
            var succeeded = function.TryEvaluate([input], output, out var failure);
            agrees = succeeded == function.Evaluate([input], output) && succeeded == (failure == PdfFunctionFailure.None);
            return failure;
        }

        // Assert
        Assert.Equal(PdfFunctionFailure.None, Reason(10, 0.25, out var agreesDouble));
        Assert.Equal(PdfFunctionFailure.Malformed, Reason(11, 0.5, out var agreesDivide));
        Assert.Equal(PdfFunctionFailure.Malformed, Reason(12, 0.5, out var agreesUnderflow));
        Assert.Equal(PdfFunctionFailure.LimitExceeded, Reason(13, 0.5, out var agreesOverflow));
        Assert.Equal(PdfFunctionFailure.Malformed, Reason(14, 0.5, out var agreesStitching));
        Assert.Equal(PdfFunctionFailure.Malformed, Reason(15, -1.0, out var agreesNan));
        Assert.True(agreesDouble && agreesDivide && agreesUnderflow && agreesOverflow && agreesStitching && agreesNan);
        Assert.Throws<ArgumentException>(() => Load(document, 10).TryEvaluate([], new double[1], out _));
    }

    /// <summary>
    ///     Proves that a loaded function keeps working after the document is disposed, and from many threads at once.
    /// </summary>
    [Fact]
    public async Task PdfFunction_Evaluate_AfterDisposalAndConcurrently_Works()
    {
        // Arrange: a sampled function loaded from a document that is then disposed
        PdfFunction function;
        using (var document = Open(builder => builder.Stream(
            10,
            "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1]",
            [0, 255])))
        {
            function = Load(document, 10);
        }

        // Act: evaluate from 8 tasks
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(task => Task.Run(
            () =>
            {
                var sum = 0.0;
                for (var step = 0; step <= 1000; step++)
                {
                    sum += Evaluate(function, step / 1000.0)[0];
                }

                return sum;
            },
            TestContext.Current.CancellationToken)));

        // Assert: every task saw the same ramp (the sum of 0 to 1 in 1,001 steps)
        Assert.All(results, sum => Assert.Equal(500.5, sum, 3));
    }

    /// <summary>
    ///     Proves the failure contract of loading: <c>Load</c> and <c>LoadAll</c> throw a <see cref="PdfException"/>
    ///     with the code of the reason <c>TryLoad</c> reports (malformed, unsupported, or a spent limit), and never
    ///     return null, while <c>TryLoad</c> and <c>TryLoadAll</c> never throw for damage.
    /// </summary>
    [Fact]
    public void PdfFunction_Load_Damage_ThrowsPdfExceptionWithCodeOfTheFailure()
    {
        // Arrange: a missing /Domain (malformed), an unknown function type (unsupported), a PostScript program with
        // too many nested blocks (a limit), an empty array, and an array with an unsupported function
        var deep = string.Concat(Enumerable.Repeat("{ ", 20)) + string.Concat(Enumerable.Repeat("} ", 20));
        using var document = Open(builder => builder
            .Object(10, "<< /FunctionType 2 /C0 [0] /C1 [1] /N 1 >>")
            .Object(11, "<< /FunctionType 9 /Domain [0 1] >>")
            .Stream(12, "/FunctionType 4 /Domain [0 1] /Range [0 1]", PdfTestFileBuilder.Latin1(deep))
            .Object(13, "[]")
            .Object(14, "[11 0 R]"));
        static PdfReference Reference(int number) => new(new PdfObjectId(number, 0));

        // Act
        var malformed = Assert.Throws<PdfFormatException>(() => PdfFunction.Load(document, Reference(10)));
        var unsupported = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfFunction.Load(document, Reference(11)));
        var limit = Assert.Throws<PdfFormatException>(() => PdfFunction.Load(document, Reference(12)));
        var missing = Assert.Throws<PdfFormatException>(() => PdfFunction.Load(document, null));
        var emptyArray = Assert.Throws<PdfFormatException>(() => PdfFunction.LoadAll(document, Reference(13)));
        var arrayWithUnsupported = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfFunction.LoadAll(document, Reference(14)));

        // Assert: the codes, and no exception from the Try forms
        Assert.Equal(PdfErrorCodes.FormatMalformed, malformed.Code);
        Assert.Equal(PdfErrorCodes.FeatureUnsupported, unsupported.Code);
        Assert.Equal(PdfErrorCodes.LimitExceeded, limit.Code);
        Assert.Equal(PdfErrorCodes.FormatMalformed, missing.Code);
        Assert.Equal(PdfErrorCodes.FormatMalformed, emptyArray.Code);
        Assert.Equal(PdfErrorCodes.FeatureUnsupported, arrayWithUnsupported.Code);
        Assert.False(PdfFunction.TryLoad(document, Reference(11), out var function, out var failure));
        Assert.Null(function);
        Assert.Equal(PdfFunctionFailure.Unsupported, failure);
        Assert.False(PdfFunction.TryLoadAll(document, Reference(13), out var functions, out var arrayFailure));
        Assert.Null(functions);
        Assert.Equal(PdfFunctionFailure.Malformed, arrayFailure);
    }

    /// <summary>
    ///     Opens a one-page document with the function objects a test writes from object 10 on.
    /// </summary>
    /// <param name="objects">Adds the objects.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    private static PdfDocument Open(Action<PdfTestFileBuilder> objects) =>
        ExtractionTestFile.Open(string.Empty, objects: objects);

    /// <summary>
    ///     Loads the function an object of a document holds, asserting that there is one.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="number">The object number.</param>
    /// <returns>The function.</returns>
    private static PdfFunction Load(PdfDocument document, int number)
    {
        var function = PdfFunction.Load(document, new PdfReference(new PdfObjectId(number, 0)));
        Assert.NotNull(function);
        return function;
    }

    /// <summary>
    ///     Evaluates a function, asserting that it succeeds.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="input">The inputs.</param>
    /// <returns>The outputs.</returns>
    private static double[] Evaluate(PdfFunction function, params double[] input)
    {
        var output = new double[function.OutputCount];
        Assert.True(function.Evaluate(input, output));
        return output;
    }

    /// <summary>
    ///     Packs samples of a width into bytes, most significant bit first, padding the last byte with zero bits.
    /// </summary>
    /// <param name="bits">The width of a sample.</param>
    /// <param name="values">The samples.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Pack(int bits, params ulong[] values)
    {
        var bytes = new byte[((values.Length * bits) + 7) / 8];
        var position = 0;
        foreach (var value in values)
        {
            for (var bit = bits - 1; bit >= 0; bit--)
            {
                if (((value >> bit) & 1) == 1)
                {
                    bytes[position >> 3] |= (byte)(0x80 >> (position & 7));
                }

                position++;
            }
        }

        return bytes;
    }
}
