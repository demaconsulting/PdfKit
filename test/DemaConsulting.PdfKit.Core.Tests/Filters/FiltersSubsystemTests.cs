using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Filters;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Filters;

/// <summary>
///     Subsystem tests for the Filters subsystem.
/// </summary>
/// <remarks>
///     Each test drives the subsystem through its entry point, the filter pipeline, with a stream dictionary
///     built from the object model (a documented dependency), and checks the decoded data or the reported
///     error. The encoded data comes from the independent encoders in <see cref="TestEncoders"/>.
/// </remarks>
public class FiltersSubsystemTests
{
    /// <summary>
    ///     Text resembling a page content stream, used as the original data.
    /// </summary>
    private static readonly byte[] Content = Encoding.ASCII.GetBytes(
        string.Concat(Enumerable.Repeat("BT /F1 12 Tf 72 712 Td (Filters subsystem) Tj ET\n", 40)));

    /// <summary>
    ///     Proves that data encoded with each standard filter decodes to the original data.
    /// </summary>
    /// <param name="filterName">The filter name.</param>
    [Theory]
    [InlineData("FlateDecode")]
    [InlineData("LZWDecode")]
    [InlineData("ASCIIHexDecode")]
    [InlineData("ASCII85Decode")]
    [InlineData("RunLengthDecode")]
    [InlineData("BrotliDecode")]
    public void FiltersSubsystem_StandardFilters_EachFilter_DecodesOriginalData(string filterName)
    {
        // Arrange: content encoded for the filter
        var encoded = filterName switch
        {
            "FlateDecode" => TestEncoders.ZlibCompress(Content),
            "LZWDecode" => TestEncoders.LzwEncode(Content),
            "ASCIIHexDecode" => Encoding.ASCII.GetBytes(Convert.ToHexString(Content) + ">"),
            "ASCII85Decode" => TestEncoders.Ascii85Encode(Content),
            "BrotliDecode" => TestEncoders.BrotliCompress(Content),
            _ => [.. Content.Chunk(128).SelectMany(chunk => new[] { (byte)(chunk.Length - 1) }.Concat(chunk)), 128],
        };
        var dictionary = new PdfDictionary { { PdfNames.Filter, new PdfName(filterName) } };

        // Act: decode it through the subsystem
        var result = FilterPipeline.Decode(dictionary, encoded, null);

        // Assert: the content is restored completely
        Assert.True(result.IsComplete);
        Assert.Equal(Content, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that a chain of filters with aligned parameters, including a predictor, decodes in order.
    /// </summary>
    [Fact]
    public void FiltersSubsystem_FilterChain_Ascii85ThenFlateWithPngPredictor_DecodesOriginalData()
    {
        // Arrange: cross-reference-like rows (1, 2, and 1-byte fields) PNG-predicted with Up, compressed,
        // then base-85 encoded; the parameter array has a null entry for the first filter
        var rows = new byte[4 * 50];
        for (var row = 0; row < 50; row++)
        {
            rows[row * 4] = 1;
            rows[(row * 4) + 1] = (byte)((row * 37) >> 8);
            rows[(row * 4) + 2] = (byte)(row * 37);
            rows[(row * 4) + 3] = 0;
        }

        var encoded = TestEncoders.Ascii85Encode(TestEncoders.ZlibCompress(TestEncoders.PngPredict(rows, 4, 1, 2)));
        var dictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfArray([new PdfName("ASCII85Decode"), new PdfName("FlateDecode")]) },
            {
                PdfNames.DecodeParms,
                new PdfArray(
                [
                    PdfNull.Instance,
                    new PdfDictionary { { "Predictor", new PdfInteger(12) }, { "Columns", new PdfInteger(4) } },
                ])
            },
        };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, encoded, null);

        // Assert: the rows are restored
        Assert.Equal(rows, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that the PNG and TIFF predictors are reversed after the compression filters.
    /// </summary>
    [Fact]
    public void FiltersSubsystem_Predictors_PngAndTiff_DecodeOriginalData()
    {
        // Arrange: an RGB image row set, PNG-predicted (Paeth) under Flate and TIFF-predicted under LZW
        var pixels = TestEncoders.CreateSampleData(3 * 10 * 8);
        var tiffPredicted = (byte[])pixels.Clone();
        for (var i = tiffPredicted.Length - 1; i >= 0; i--)
        {
            if (i % 30 >= 3)
            {
                tiffPredicted[i] = (byte)(tiffPredicted[i] - tiffPredicted[i - 3]);
            }
        }

        var pngDictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfName("FlateDecode") },
            { PdfNames.DecodeParms, ImageParameters(15) },
        };
        var tiffDictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfName("LZWDecode") },
            { PdfNames.DecodeParms, ImageParameters(2) },
        };

        // Act: decode both
        var png = FilterPipeline.Decode(
            pngDictionary,
            TestEncoders.ZlibCompress(TestEncoders.PngPredict(pixels, 30, 3, 4)),
            null);
        var tiff = FilterPipeline.Decode(tiffDictionary, TestEncoders.LzwEncode(tiffPredicted), null);

        // Assert: both restore the pixels
        Assert.Equal(pixels, png.Data.ToArray());
        Assert.Equal(pixels, tiff.Data.ToArray());
    }

    /// <summary>
    ///     Proves that damaged data (a bad checksum, truncated compression, and missing end markers) decodes as far
    ///     as it goes.
    /// </summary>
    [Fact]
    public void FiltersSubsystem_DamagedData_ChecksumTruncationAndMissingMarkers_DecodeAvailableData()
    {
        // Arrange: Flate data with a corrupted checksum, Flate data cut in half, and ASCII data without markers
        var badChecksum = TestEncoders.ZlibCompress(Content);
        badChecksum[^1] ^= 0xFF;
        var truncated = TestEncoders.ZlibCompress(Content, System.IO.Compression.CompressionLevel.NoCompression);
        truncated = truncated[..(truncated.Length / 2)];
        var hexWithoutMarker = Encoding.ASCII.GetBytes(Convert.ToHexString(Content));
        var base85WithoutMarker = TestEncoders.Ascii85Encode(Content)[..^2];

        // Act: decode each
        var checksumResult = FilterPipeline.Decode(Dictionary("FlateDecode"), badChecksum, null);
        var truncatedResult = FilterPipeline.Decode(Dictionary("FlateDecode"), truncated, null);
        var hexResult = FilterPipeline.Decode(Dictionary("ASCIIHexDecode"), hexWithoutMarker, null);
        var base85Result = FilterPipeline.Decode(Dictionary("ASCII85Decode"), base85WithoutMarker, null);

        // Assert: complete data is restored, and the truncated data yields a prefix of the content
        Assert.Equal(Content, checksumResult.Data.ToArray());
        Assert.InRange(truncatedResult.Data.Length, 1, Content.Length - 1);
        Assert.Equal(Content[..truncatedResult.Data.Length], truncatedResult.Data.ToArray());
        Assert.Equal(Content, hexResult.Data.ToArray());
        Assert.Equal(Content, base85Result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that a decompression bomb is refused instead of exhausting memory.
    /// </summary>
    [Fact]
    public void FiltersSubsystem_OutputLimit_DecompressionBomb_ThrowsPdfFormatException()
    {
        // Arrange: four megabytes of zeros compress to a few kilobytes
        var bomb = TestEncoders.ZlibCompress(new byte[4 * 1024 * 1024]);

        // Act / Assert: with a one-megabyte limit the stream is reported as malformed input
        Assert.Throws<PdfFormatException>(() => FilterPipeline.Decode(Dictionary("FlateDecode"), bomb, null, 1024 * 1024));
    }

    /// <summary>
    ///     Proves that a chain of more filters than the limit is refused, and that a decoding budget shared by several
    ///     decodes bounds them together: bombs that each fit the per-filter limit are refused once the budget is
    ///     spent.
    /// </summary>
    [Fact]
    public void FiltersSubsystem_ChainAndBudgetLimits_ManyDecodesBounded()
    {
        // Arrange: a chain of 17 Flate filters, and a stream of one megabyte of zeros compressed
        var chain = new PdfDictionary { { PdfNames.Filter, new PdfArray(Enumerable.Repeat<PdfObject>(new PdfName("FlateDecode"), 17)) } };
        var stream = TestEncoders.ZlibCompress(new byte[1024 * 1024]);
        var budget = new FilterPipeline.DecodeBudget(3 * 1024 * 1024);

        // Act: decode the stream with the shared budget until it is refused (at most ten times)
        var decoded = 0;
        Exception? refused = null;
        for (var attempt = 0; attempt < 10 && refused is null; attempt++)
        {
            refused = Record.Exception(() => FilterPipeline.Decode(Dictionary("FlateDecode"), stream, null, budget));
            decoded += refused is null ? 1 : 0;
        }

        // Assert: the chain is refused; three decodes fit the budget, the fourth is refused and the budget is spent
        Assert.Throws<PdfFormatException>(() => FilterPipeline.Decode(chain, stream, null));
        Assert.IsType<PdfFormatException>(refused);
        Assert.Equal(3, decoded);
        Assert.Equal(0, budget.Remaining);
    }

    /// <summary>
    ///     Proves that decoding stops before an image filter, returning the partially decoded data, the remaining
    ///     filter, and its parameters.
    /// </summary>
    [Fact]
    public void FiltersSubsystem_ImageFilters_FlateThenDct_StopsWithRemainingFilter()
    {
        // Arrange: JPEG-like bytes compressed with Flate, followed by the abbreviated DCT filter
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0xFF, 0xD9];
        var dctParms = new PdfDictionary { { "ColorTransform", new PdfInteger(1) } };
        var dictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfArray([new PdfName("Fl"), new PdfName("DCT")]) },
            { PdfNames.DecodeParms, new PdfArray([PdfNull.Instance, dctParms]) },
        };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, TestEncoders.ZlibCompress(jpeg), null);

        // Assert: the JPEG bytes are returned with the image filter still to apply
        Assert.False(result.IsComplete);
        Assert.Equal(jpeg, result.Data.ToArray());
        Assert.Equal("DCTDecode", Assert.Single(result.RemainingFilters).Value);
        Assert.Same(dctParms, Assert.Single(result.RemainingDecodeParms));
    }

    /// <summary>
    ///     Proves that the Identity crypt filter passes data through to the next filter.
    /// </summary>
    [Fact]
    public void FiltersSubsystem_CryptFilter_IdentityCrypt_PassesThrough()
    {
        // Arrange: an Identity crypt filter before Flate
        var dictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfArray([new PdfName("Crypt"), new PdfName("FlateDecode")]) },
            {
                PdfNames.DecodeParms,
                new PdfArray([new PdfDictionary { { "Name", new PdfName("Identity") } }, PdfNull.Instance])
            },
        };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, TestEncoders.ZlibCompress(Content), null);

        // Assert: the content is restored
        Assert.Equal(Content, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that removing the crypt filters leaves a filter list and aligned parameters that still decode
    ///     the stream data to the original content.
    /// </summary>
    [Fact]
    public void FiltersSubsystem_RemoveCryptFilters_CryptBeforeFlate_RemainingFiltersDecode()
    {
        // Arrange: a named crypt filter before Flate with a PNG predictor, whose parameters must stay with Flate
        var flateParameters = new PdfDictionary
        {
            { "Predictor", new PdfInteger(12) },
            { "Columns", new PdfInteger(Content.Length) },
        };
        var filter = new PdfArray([new PdfName("Crypt"), new PdfName("FlateDecode")]);
        var parameters = new PdfArray([new PdfDictionary { { "Name", new PdfName("StdCF") } }, flateParameters]);
        var data = TestEncoders.ZlibCompress(TestEncoders.PngPredict(Content, Content.Length, 1, 2));

        // Act: remove the crypt filters, rebuild the stream dictionary, and decode the data through it
        var removed = FilterPipeline.TryRemoveCryptFilters(filter, parameters, null, out var newFilter, out var newParameters);
        var dictionary = new PdfDictionary { { PdfNames.Filter, newFilter! }, { PdfNames.DecodeParms, newParameters! } };
        var result = FilterPipeline.Decode(dictionary, data, null);

        // Assert: the crypt filter is gone and the remaining filter decodes the content with its predictor
        Assert.True(removed);
        Assert.DoesNotContain(new PdfName("Crypt"), Assert.IsType<PdfArray>(newFilter));
        Assert.True(result.IsComplete);
        Assert.Equal(Content, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that crypt filters named through indirect <c>/Filter</c> and <c>/DecodeParms</c> entries are
    ///     removed through the resolver, leaving direct entries that still decode the stream data to the original
    ///     content.
    /// </summary>
    [Fact]
    public void FiltersSubsystem_RemoveCryptFilters_IndirectEntries_RemainingFiltersDecode()
    {
        // Arrange: an indirect named crypt filter before Flate, with indirect parameters holding a PNG predictor
        var resolver = new TestObjectResolver();
        var flateParameters = new PdfDictionary
        {
            { "Predictor", new PdfInteger(12) },
            { "Columns", new PdfInteger(Content.Length) },
        };
        var filter = resolver.Add(8, new PdfArray([new PdfName("Crypt"), new PdfName("FlateDecode")]));
        var parameters = resolver.Add(9, new PdfArray([new PdfDictionary { { "Name", new PdfName("StdCF") } }, flateParameters]));
        var data = TestEncoders.ZlibCompress(TestEncoders.PngPredict(Content, Content.Length, 1, 2));

        // Act: remove the crypt filters, rebuild the stream dictionary, and decode the data through it
        var removed = FilterPipeline.TryRemoveCryptFilters(filter, parameters, resolver, out var newFilter, out var newParameters);
        var dictionary = new PdfDictionary { { PdfNames.Filter, newFilter! }, { PdfNames.DecodeParms, newParameters! } };
        var result = FilterPipeline.Decode(dictionary, data, null);

        // Assert: the entries are direct, the crypt filter is gone, and the remaining filter decodes the content
        Assert.True(removed);
        Assert.Equal([new PdfName("FlateDecode")], Assert.IsType<PdfArray>(newFilter));
        Assert.Same(flateParameters, Assert.Single(Assert.IsType<PdfArray>(newParameters)));
        Assert.True(result.IsComplete);
        Assert.Equal(Content, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that an unknown filter is reported as an unsupported feature.
    /// </summary>
    [Fact]
    public void FiltersSubsystem_UnsupportedFilter_UnknownName_ThrowsPdfUnsupportedFeatureException()
    {
        // Arrange / Act / Assert: a filter that is not defined
        Assert.Throws<PdfUnsupportedFeatureException>(
            () => FilterPipeline.Decode(Dictionary("FutureDecode"), Content, null));
    }

    /// <summary>
    ///     Proves that data that is not valid for its filter and invalid parameters are reported as malformed.
    /// </summary>
    [Fact]
    public void FiltersSubsystem_InvalidData_MalformedAsciiAndParameters_ThrowsPdfFormatException()
    {
        // Arrange: text that is not hexadecimal, and a predictor value that is not defined
        var badPredictor = new PdfDictionary
        {
            { PdfNames.Filter, new PdfName("FlateDecode") },
            { PdfNames.DecodeParms, new PdfDictionary { { "Predictor", new PdfInteger(7) } } },
        };

        // Act / Assert: both are malformed input
        Assert.Throws<PdfFormatException>(
            () => FilterPipeline.Decode(Dictionary("ASCIIHexDecode"), "not hex>"u8.ToArray(), null));
        Assert.Throws<PdfFormatException>(
            () => FilterPipeline.Decode(badPredictor, TestEncoders.ZlibCompress(Content), null));
    }

    /// <summary>
    ///     Creates a stream dictionary with a single filter.
    /// </summary>
    /// <param name="filterName">The filter name.</param>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary Dictionary(string filterName) =>
        new() { { PdfNames.Filter, new PdfName(filterName) } };

    /// <summary>
    ///     Creates predictor parameters for eight rows of ten 8-bit RGB samples.
    /// </summary>
    /// <param name="predictor">The predictor value.</param>
    /// <returns>The parameter dictionary.</returns>
    private static PdfDictionary ImageParameters(int predictor) => new()
    {
        { "Predictor", new PdfInteger(predictor) },
        { "Colors", new PdfInteger(3) },
        { "BitsPerComponent", new PdfInteger(8) },
        { "Columns", new PdfInteger(10) },
    };

    /// <summary>
    ///     Proves that data encoded by the subsystem for each encodable filter, and for a chain of them, decodes
    ///     through a matching stream dictionary to the original data.
    /// </summary>
    /// <param name="filterNames">The filter names in <c>/Filter</c> order, separated by spaces.</param>
    [Theory]
    [InlineData("FlateDecode")]
    [InlineData("ASCIIHexDecode")]
    [InlineData("ASCII85Decode")]
    [InlineData("A85 Fl")]
    [InlineData("ASCIIHexDecode ASCII85Decode FlateDecode")]
    public void FiltersSubsystem_Encode_EncodableFiltersAndChains_DecodeToOriginalData(string filterNames)
    {
        // Arrange: the filters and a stream dictionary that names them
        var filters = filterNames.Split(' ').Select(name => new PdfName(name)).ToList();
        var dictionary = new PdfDictionary { { PdfNames.Filter, new PdfArray(filters) } };

        // Act: encode through the subsystem, then decode through the same subsystem
        var encoded = FilterPipeline.Encode(Content, filters);
        var result = FilterPipeline.Decode(dictionary, encoded, null);

        // Assert: the round trip restores the content completely
        Assert.True(result.IsComplete);
        Assert.Equal(Content, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that a zlib stream larger than one decode chunk is inspected without keeping its output: the sink
    ///     receives every byte in order, the framing is reported, and the stored checksum is the Adler-32 of the data.
    /// </summary>
    [Fact]
    public void FiltersSubsystem_InspectFlate_MultiChunkStream_FeedsSinkAndReportsFraming()
    {
        // Arrange: 2.5 MiB of repeating sample data, compressed by the platform
        var original = new byte[(5 * (1 << 20)) / 2];
        var sample = TestEncoders.CreateSampleData(40_000);
        for (var offset = 0; offset < original.Length; offset += sample.Length)
        {
            sample.AsSpan(0, Math.Min(sample.Length, original.Length - offset)).CopyTo(original.AsSpan(offset));
        }

        var compressed = TestEncoders.ZlibCompress(original);
        var sink = new CollectingSink();

        // Act
        var result = FlateFilter.Inspect(compressed, original.Length, sink);

        // Assert: complete, the length and checksum of the original, and every byte delivered in order
        Assert.True(result.IsComplete);
        Assert.True(result.HasChecksum);
        Assert.Equal(original.LongLength, result.Length);
        Assert.Equal(0, result.TrailingBytes);
        Assert.True(original.AsSpan().SequenceEqual(sink.Bytes.ToArray()));
        Assert.Throws<PdfFormatException>(() => FlateFilter.Inspect(compressed, original.Length - 1, new CollectingSink()));
    }

    /// <summary>
    ///     A sink that collects what it is given.
    /// </summary>
    private sealed class CollectingSink : IDecodeSink
    {
        /// <summary>
        ///     Gets the bytes received so far.
        /// </summary>
        public List<byte> Bytes { get; } = [];

        /// <inheritdoc />
        public void Consume(ReadOnlySpan<byte> bytes) => Bytes.AddRange(bytes.ToArray());
    }
}
