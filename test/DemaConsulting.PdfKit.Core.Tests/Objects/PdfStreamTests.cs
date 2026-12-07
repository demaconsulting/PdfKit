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
        var dictionary = new PdfDictionary { { PdfName.Filter, new PdfName("FlateDecode") } };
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
        var stream = new PdfStream(new PdfDictionary(), ReadOnlyMemory<byte>.Empty);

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
        var dictionary = new PdfDictionary { { PdfName.Length, new PdfInteger(99) } };

        // Act: create the stream with three bytes
        var stream = new PdfStream(dictionary, new byte[] { 1, 2, 3 });

        // Assert: the data is kept as given and the dictionary is untouched
        Assert.Equal(3, stream.EncodedData.Length);
        Assert.Equal(99, stream.Dictionary.Get<PdfInteger>(PdfName.Length)?.Value);
    }

    /// <summary>
    ///     Proves that a change to the stream dictionary is visible through the stream.
    /// </summary>
    [Fact]
    public void PdfStream_Dictionary_Modified_VisibleThroughStream()
    {
        // Arrange: a stream with an empty dictionary
        var stream = new PdfStream(new PdfDictionary(), ReadOnlyMemory<byte>.Empty);

        // Act: add an entry to the dictionary
        stream.Dictionary.Add(PdfName.Type, PdfName.XRef);

        // Assert: the stream sees the entry
        Assert.Same(PdfName.XRef, stream.Dictionary.Get(PdfName.Type));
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
}
