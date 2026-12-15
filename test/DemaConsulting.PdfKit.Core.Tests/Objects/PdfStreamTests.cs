using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Objects;

/// <summary>
///     Unit tests for the PdfStream unit.
/// </summary>
public class PdfStreamTests
{
    /// <summary>
    ///     Proves that a stream keeps its dictionary and its encoded data exactly as given.
    /// </summary>
    [Fact]
    public void PdfStream_Constructor_DictionaryAndData_Retained()
    {
        // Arrange: a dictionary naming a filter and some encoded bytes
        var dictionary = new PdfDictionary { { PdfNames.Filter, new PdfName("FlateDecode") } };
        byte[] data = [0x78, 0x9C, 0x03, 0x00];

        // Act: create the stream
        var stream = new PdfStream(dictionary, data);

        // Assert: the same dictionary and the same bytes are exposed
        Assert.Same(dictionary, stream.Dictionary);
        Assert.Equal(data, stream.EncodedData.ToArray());
        Assert.Equal("stream (4 bytes)", stream.ToString());
    }

    /// <summary>
    ///     Proves that a stream may have no data.
    /// </summary>
    [Fact]
    public void PdfStream_Constructor_EmptyData_Allowed()
    {
        // Arrange / Act: create a stream with no data
        var stream = new PdfStream([], ReadOnlyMemory<byte>.Empty);

        // Assert: the data is empty
        Assert.True(stream.EncodedData.IsEmpty);
    }

    /// <summary>
    ///     Proves that the stream does not rewrite the length entry; the data length is authoritative.
    /// </summary>
    [Fact]
    public void PdfStream_Constructor_WrongLengthEntry_DataLengthIsAuthoritative()
    {
        // Arrange: a dictionary whose length entry disagrees with the data
        var dictionary = new PdfDictionary { { PdfNames.Length, new PdfInteger(99) } };

        // Act: create the stream with three bytes
        var stream = new PdfStream(dictionary, new byte[] { 1, 2, 3 });

        // Assert: the data is kept as given and the dictionary is untouched
        Assert.Equal(3, stream.EncodedData.Length);
        Assert.Equal(99, stream.Dictionary.Get<PdfInteger>(PdfNames.Length)?.Value);
    }

    /// <summary>
    ///     Proves that a change to the stream dictionary is visible through the stream.
    /// </summary>
    [Fact]
    public void PdfStream_Dictionary_Modified_VisibleThroughStream()
    {
        // Arrange: a stream with an empty dictionary
        var stream = new PdfStream([], ReadOnlyMemory<byte>.Empty);

        // Act: add an entry to the dictionary
        stream.Dictionary.Add(PdfNames.Type, PdfNames.XRef);

        // Assert: the stream sees the entry
        Assert.Same(PdfNames.XRef, stream.Dictionary.Get(PdfNames.Type));
    }

    /// <summary>
    ///     Proves that a stream requires a dictionary.
    /// </summary>
    [Fact]
    public void PdfStream_Constructor_NullDictionary_ThrowsArgumentNullException()
    {
        // Arrange / Act / Assert: the dictionary is mandatory
        Assert.Throws<ArgumentNullException>(() => new PdfStream(null!, ReadOnlyMemory<byte>.Empty));
    }

    /// <summary>
    ///     Proves that decoding a compressed stream returns its decoded data and leaves the stream unchanged.
    /// </summary>
    [Fact]
    public void PdfStream_Decode_FlateStream_ReturnsDecodedData()
    {
        // Arrange: a stream of compressed content
        var content = "BT /F1 12 Tf (Hello) Tj ET"u8.ToArray();
        var encoded = TestEncoders.ZlibCompress(content);
        var stream = new PdfStream(new PdfDictionary { { PdfNames.Filter, new PdfName("FlateDecode") } }, encoded);

        // Act: decode it
        var result = stream.Decode();

        // Assert: the content is decoded completely and the encoded data is untouched
        Assert.True(result.IsComplete);
        Assert.Equal(content, result.Data.ToArray());
        Assert.Equal(encoded, stream.EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that a stream without filters decodes to its encoded data.
    /// </summary>
    [Fact]
    public void PdfStream_Decode_NoFilter_ReturnsEncodedData()
    {
        // Arrange: a stream with no filter
        var stream = new PdfStream([], new byte[] { 1, 2, 3 });

        // Act: decode it
        var result = stream.Decode();

        // Assert: the data is the encoded data
        Assert.True(result.IsComplete);
        Assert.True(result.Data.Equals(stream.EncodedData));
    }

    /// <summary>
    ///     Proves that unfiltered and Crypt-only data larger than the output limit is refused, not copied.
    /// </summary>
    [Fact]
    public void PdfStream_DecodeToArray_UnfilteredOrCryptOnlyDataOverLimit_ThrowsPdfFormatException()
    {
        // Arrange: a stream without filters and one with only a Crypt filter, each larger than a 4-byte limit
        var plain = new PdfStream([], new byte[] { 1, 2, 3, 4, 5 });
        var crypt = new PdfStream(new PdfDictionary { { PdfNames.Filter, new PdfName("Crypt") } }, new byte[] { 1, 2, 3, 4, 5 });

        // Act and assert: both are refused at the limit, and accepted when they fit
        Assert.Throws<PdfFormatException>(() => plain.DecodeToArray(null, 4));
        Assert.Throws<PdfFormatException>(() => crypt.DecodeToArray(null, 4));
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, plain.DecodeToArray(null, 5));
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, crypt.DecodeToArray(null, 5));
    }

    /// <summary>
    ///     Proves that decoding stops before an image filter and reports the remaining filter and parameters.
    /// </summary>
    [Fact]
    public void PdfStream_Decode_ImageFilter_ReturnsRemainingFilters()
    {
        // Arrange: hexadecimal-encoded JPEG bytes with the JPEG parameters
        var parms = new PdfDictionary { { "ColorTransform", new PdfInteger(0) } };
        var stream = new PdfStream(
            new PdfDictionary
            {
                { PdfNames.Filter, new PdfArray([new PdfName("ASCIIHexDecode"), new PdfName("DCTDecode")]) },
                { PdfNames.DecodeParms, new PdfArray([PdfNull.Instance, parms]) },
            },
            "FFD8FFD9>"u8.ToArray());

        // Act: decode it
        var result = stream.Decode();

        // Assert: the hexadecimal was decoded and the image filter remains
        Assert.False(result.IsComplete);
        Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 }, result.Data.ToArray());
        Assert.Equal("DCTDecode", Assert.Single(result.RemainingFilters).Value);
        Assert.Same(parms, Assert.Single(result.RemainingDecodeParms));
    }

    /// <summary>
    ///     Proves that indirect decode parameters are followed through the resolver.
    /// </summary>
    [Fact]
    public void PdfStream_Decode_IndirectDecodeParms_UsesResolver()
    {
        // Arrange: a stream whose parameters (a TIFF predictor) are an indirect object
        var resolver = new TestObjectResolver();
        var parms = resolver.Add(
            7,
            new PdfDictionary { { "Predictor", new PdfInteger(2) }, { "Columns", new PdfInteger(3) } });
        var stream = new PdfStream(
            new PdfDictionary { { PdfNames.Filter, new PdfName("AHx") }, { PdfNames.DecodeParms, parms } },
            "010101>"u8.ToArray());

        // Act: decode it with the resolver
        var result = stream.Decode(resolver);

        // Assert: hexadecimal decoding is complete (the predictor applies only after compression filters)
        Assert.Equal(new byte[] { 1, 1, 1 }, result.Data.ToArray());
        Assert.True(resolver.GetObjectCalls > 0);
    }

    /// <summary>
    ///     Proves that a decoded size beyond the limit is reported with the dedicated decoded-size code on every path
    ///     (a filter that expands past it, and unfiltered data larger than it), so that a caller tells it from another
    ///     failure by code (GitHub issue 45, item 2a).
    /// </summary>
    [Fact]
    public void PdfStream_GetDecodedData_BeyondLimit_ThrowsLimitDecodedSize()
    {
        // Arrange: a Flate stream that expands to 10,000 bytes, and unfiltered data of 100 bytes
        var flate = new PdfStream(
            new PdfDictionary { { PdfNames.Filter, new PdfName("FlateDecode") } },
            TestEncoders.ZlibCompress(new byte[10_000]));
        var plain = new PdfStream(new PdfDictionary(), new byte[100]);

        // Act
        var expanded = Assert.Throws<PdfFormatException>(() => flate.GetDecodedData(null, 1_000));
        var unfiltered = Assert.Throws<PdfFormatException>(() => plain.GetDecodedData(null, 10));

        // Assert: one code for both, in the limit family because a budget was spent
        Assert.Equal(PdfErrorCodes.LimitDecodedSize, expanded.Code);
        Assert.Equal(PdfErrorCodes.LimitDecodedSize, unfiltered.Code);
    }

    /// <summary>
    ///     Proves that the fully decoded data of a compressed stream is returned as a new array.
    /// </summary>
    [Fact]
    public void PdfStream_GetDecodedData_FlateStream_ReturnsDecodedBytes()
    {
        // Arrange: a stream of compressed content
        var content = "q 1 0 0 1 0 0 cm Q"u8.ToArray();
        var stream = new PdfStream(
            new PdfDictionary { { PdfNames.Filter, new PdfName("FlateDecode") } },
            TestEncoders.ZlibCompress(content));

        // Act: get the decoded data twice
        var first = stream.GetDecodedData();
        var second = stream.GetDecodedData();

        // Assert: both are the content, in separate arrays
        Assert.Equal(content, first);
        Assert.Equal(content, second);
        Assert.NotSame(first, second);
    }

    /// <summary>
    ///     Proves that the public limit overload refuses a Flate bomb beyond the limit, accepts data that fits, and
    ///     checks the limit argument; and that the default limit is 64 MiB.
    /// </summary>
    [Fact]
    public void PdfStream_GetDecodedData_ExplicitLimit_RefusesBombBeyondLimit()
    {
        // Arrange: a Flate stream that inflates to 4 MiB, one beyond 64 MiB, and an unfiltered stream of five bytes
        var bomb = new PdfStream(
            new PdfDictionary { { PdfNames.Filter, new PdfName("FlateDecode") } },
            TestEncoders.ZlibCompress(new byte[4 * 1024 * 1024]));
        var beyondDefault = new PdfStream(
            new PdfDictionary { { PdfNames.Filter, new PdfName("FlateDecode") } },
            TestEncoders.ZlibCompress(new byte[(64 * 1024 * 1024) + 1]));
        var plain = new PdfStream([], new byte[] { 1, 2, 3, 4, 5 });

        // Act: decode with limits below and at the size, and with the default
        var tooLarge = Assert.Throws<PdfFormatException>(() => bomb.GetDecodedData(null, 1024 * 1024));
        var fits = bomb.GetDecodedData(null, 4 * 1024 * 1024);

        // Assert: refused below the size, complete at it; the unfiltered data is checked too; the default is 64 MiB
        Assert.Contains("1048576", tooLarge.Message, StringComparison.Ordinal);
        Assert.Equal(4 * 1024 * 1024, fits.Length);
        Assert.Throws<PdfFormatException>(() => plain.GetDecodedData(null, 4));
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, plain.GetDecodedData(null, 5));
        Assert.Throws<PdfFormatException>(() => beyondDefault.GetDecodedData());
        Assert.Throws<ArgumentOutOfRangeException>(() => plain.GetDecodedData(null, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => plain.GetDecodedData(null, (long)Array.MaxLength + 1));
    }

    /// <summary>
    ///     Proves that a stream using an image filter cannot be fully decoded.
    /// </summary>
    [Fact]
    public void PdfStream_GetDecodedData_ImageFilter_ThrowsPdfUnsupportedFeatureException()
    {
        // Arrange: a stream compressed with the JPEG 2000 image filter
        var stream = new PdfStream(
            new PdfDictionary { { PdfNames.Filter, new PdfName("JPXDecode") } },
            new byte[] { 0, 0, 0, 12 });

        // Act: request the fully decoded data
        var exception = Assert.Throws<PdfUnsupportedFeatureException>(() => stream.GetDecodedData());

        // Assert: the message names the image filter
        Assert.Contains("JPXDecode", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a stream created with one filter holds encoded data, names the filter, and decodes to the
    ///     original data.
    /// </summary>
    [Fact]
    public void PdfStream_Create_FlateFilter_DecodesToOriginal()
    {
        // Arrange: compressible content
        var content = "q 1 0 0 1 0 0 cm 0 0 m 100 100 l S Q\n"u8.ToArray();

        // Act: create a Flate-encoded stream
        var stream = PdfStream.Create(content, [PdfNames.FlateDecode]);

        // Assert: /Filter is the single name, the data is encoded, and it decodes back
        Assert.Equal(PdfNames.FlateDecode, stream.Dictionary.Get(PdfNames.Filter));
        Assert.NotEqual(content, stream.EncodedData.ToArray());
        Assert.Equal(content, stream.GetDecodedData());
    }

    /// <summary>
    ///     Proves that a stream created with two filters lists them in an array, in the given order.
    /// </summary>
    [Fact]
    public void PdfStream_Create_TwoFilters_WritesFilterArray()
    {
        // Arrange: binary data
        byte[] content = [0, 1, 2, 250, 251, 252];

        // Act: create a stream encoded with ASCII hexadecimal over Flate
        var stream = PdfStream.Create(content, [PdfNames.ASCIIHexDecode, PdfNames.FlateDecode]);

        // Assert: the filter array keeps the order and the data decodes back
        var filters = Assert.IsType<PdfArray>(stream.Dictionary.Get(PdfNames.Filter));
        Assert.Equal([PdfNames.ASCIIHexDecode, PdfNames.FlateDecode], filters.ToList());
        Assert.Equal(content, stream.GetDecodedData());
    }

    /// <summary>
    ///     Proves that a stream created without filters keeps the caller's dictionary, removes filter entries
    ///     that no longer apply, and holds a copy of the data.
    /// </summary>
    [Fact]
    public void PdfStream_Create_NoFiltersWithDictionary_StoresCopyAndRemovesFilterEntries()
    {
        // Arrange: a dictionary with a type and stale filter entries, and a data buffer
        var dictionary = new PdfDictionary
        {
            { PdfNames.Type, new PdfName("XObject") },
            { PdfNames.Filter, PdfNames.FlateDecode },
            { PdfNames.DecodeParms, new PdfDictionary() },
        };
        byte[] content = [1, 2, 3];

        // Act: create an unencoded stream, then change the caller's buffer
        var stream = PdfStream.Create(content, dictionary: dictionary);
        content[0] = 9;

        // Assert: the same dictionary, no filter entries, the other entry kept, and the original bytes
        Assert.Same(dictionary, stream.Dictionary);
        Assert.False(dictionary.ContainsKey(PdfNames.Filter));
        Assert.False(dictionary.ContainsKey(PdfNames.DecodeParms));
        Assert.True(dictionary.ContainsKey(PdfNames.Type));
        Assert.Equal(new byte[] { 1, 2, 3 }, stream.EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that a filter without an encoder is refused and the caller's dictionary is left unchanged.
    /// </summary>
    [Fact]
    public void PdfStream_Create_UnsupportedFilter_ThrowsAndLeavesDictionary()
    {
        // Arrange: a dictionary with an existing filter entry
        var dictionary = new PdfDictionary { { PdfNames.Filter, PdfNames.FlateDecode } };

        // Act / Assert: LZW encoding is not supported, and the dictionary keeps its entry
        Assert.Throws<PdfUnsupportedFeatureException>(
            () => PdfStream.Create([1, 2, 3], [new PdfName("LZWDecode")], dictionary));
        Assert.Equal(PdfNames.FlateDecode, dictionary.Get(PdfNames.Filter));
    }
}
