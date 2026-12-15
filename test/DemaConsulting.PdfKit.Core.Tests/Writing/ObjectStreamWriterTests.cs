using System.Text;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;
using DemaConsulting.PdfKit.Writing;

namespace DemaConsulting.PdfKit.Core.Tests.Writing;

/// <summary>
///     Unit tests for the ObjectStreamWriter unit.
/// </summary>
/// <remarks>
///     Object bodies are produced by the real <see cref="ObjectSerializer"/> (a documented dependency), and built
///     streams are read back with the Parsing subsystem's <see cref="ObjectStreamReader"/>, an independent
///     read-back oracle.
/// </remarks>
public class ObjectStreamWriterTests
{
    /// <summary>
    ///     Proves that packed objects are read back by number and index with their values.
    /// </summary>
    [Fact]
    public void ObjectStreamWriter_Build_ThreeObjects_ReadsBackEachObject()
    {
        // Arrange: three objects of different kinds
        (int, byte[])[] objects =
        [
            (4, Body(new PdfDictionary { { PdfNames.Type, PdfNames.Page } })),
            (7, Body(new PdfArray { new PdfInteger(1), new PdfInteger(2) })),
            (9, Body(new PdfString("text"u8.ToArray()))),
        ];

        // Act: build an uncompressed object stream and read it back
        var stream = ObjectStreamWriter.Build(objects, compress: false);
        var reader = new ObjectStreamReader(new PdfObjectId(20, 0), stream);

        // Assert: the dictionary entries and every object at its index
        Assert.Equal(PdfNames.ObjStm, stream.Dictionary[PdfNames.Type]);
        Assert.Equal(3L, ((PdfInteger)stream.Dictionary[PdfNames.N]).Value);
        Assert.Equal(3, reader.Count);
        Assert.Equal(PdfNames.Page, Assert.IsType<PdfDictionary>(reader.ReadObject(0, 4))[PdfNames.Type]);
        Assert.Equal(2, Assert.IsType<PdfArray>(reader.ReadObject(1, 7)).Count);
        Assert.Equal("text", Assert.IsType<PdfString>(reader.ReadObject(2, 9)).ToText());
    }

    /// <summary>
    ///     Proves that the number of objects per stream is between one and the maximum.
    /// </summary>
    [Fact]
    public void ObjectStreamWriter_Build_Capacity_AcceptsOneToMaximum()
    {
        // Arrange: the maximum, one more, and none
        var full = Enumerable.Range(1, ObjectStreamWriter.MaxObjectsPerStream).Select(i => (i, Body(new PdfInteger(i)))).ToList();
        var tooMany = Enumerable.Range(1, ObjectStreamWriter.MaxObjectsPerStream + 1).Select(i => (i, Body(new PdfInteger(i)))).ToList();

        // Act: build the full stream
        var stream = ObjectStreamWriter.Build(full, compress: true);

        // Assert: the full stream holds the maximum; one more and none are refused
        Assert.Equal(100, ObjectStreamWriter.MaxObjectsPerStream);
        Assert.Equal(ObjectStreamWriter.MaxObjectsPerStream, new ObjectStreamReader(new PdfObjectId(1, 0), stream).Count);
        Assert.Throws<ArgumentException>(() => ObjectStreamWriter.Build(tooMany, compress: true));
        Assert.Throws<ArgumentException>(() => ObjectStreamWriter.Build([], compress: true));
    }

    /// <summary>
    ///     Proves that compression adds the Flate filter and keeps the decoded content identical.
    /// </summary>
    [Fact]
    public void ObjectStreamWriter_Build_Compress_AddsFlateFilterWithSameContent()
    {
        // Arrange: a few repetitive objects
        var objects = Enumerable.Range(1, 20).Select(i => (i, Body(new PdfDictionary { { PdfNames.Type, PdfNames.Page }, { "N", new PdfInteger(i) } }))).ToList();

        // Act: build compressed and uncompressed streams
        var compressed = ObjectStreamWriter.Build(objects, compress: true);
        var plain = ObjectStreamWriter.Build(objects, compress: false);

        // Assert: only the compressed one has a filter, it is smaller, and both decode to the same data
        Assert.Equal(PdfNames.FlateDecode, compressed.Dictionary[PdfNames.Filter]);
        Assert.False(plain.Dictionary.ContainsKey(PdfNames.Filter));
        Assert.True(compressed.EncodedData.Length < plain.EncodedData.Length);
        Assert.Equal(plain.EncodedData.ToArray(), compressed.GetDecodedData());
    }

    /// <summary>
    ///     Proves that the header lists each object number with its offset from /First.
    /// </summary>
    [Fact]
    public void ObjectStreamWriter_Build_Header_ListsNumbersAndOffsets()
    {
        // Arrange: two bodies of known length
        (int, byte[])[] objects = [(3, "true"u8.ToArray()), (8, "null"u8.ToArray())];

        // Act: build the stream
        var stream = ObjectStreamWriter.Build(objects, compress: false);

        // Assert: the exact data and /First
        Assert.Equal("3 0 8 5\ntrue\nnull\n", Encoding.ASCII.GetString(stream.EncodedData.Span));
        Assert.Equal(8L, ((PdfInteger)stream.Dictionary[PdfNames.First]).Value);
    }

    /// <summary>
    ///     Proves that invalid object entries are refused.
    /// </summary>
    [Fact]
    public void ObjectStreamWriter_Build_InvalidObjects_Throws()
    {
        // Arrange: a non-positive number, a duplicate number, and a null body
        (int, byte[])[] zero = [(0, "1"u8.ToArray())];
        (int, byte[])[] duplicate = [(4, "1"u8.ToArray()), (5, "2"u8.ToArray()), (4, "3"u8.ToArray())];
        (int, byte[])[] nullBody = [(1, null!)];

        // Act / Assert: all are refused
        Assert.Throws<ArgumentException>(() => ObjectStreamWriter.Build(zero, compress: false));
        Assert.Throws<ArgumentException>(() => ObjectStreamWriter.Build(duplicate, compress: false));
        Assert.Throws<ArgumentNullException>(() => ObjectStreamWriter.Build(nullBody, compress: false));
        Assert.Throws<ArgumentNullException>(() => ObjectStreamWriter.Build(null!, compress: false));
    }

    /// <summary>
    ///     Serializes a value as an object body.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The body bytes.</returns>
    private static byte[] Body(PdfObject value) => ObjectSerializer.ToBytes(value, SerializerSettings.Plain);
}
