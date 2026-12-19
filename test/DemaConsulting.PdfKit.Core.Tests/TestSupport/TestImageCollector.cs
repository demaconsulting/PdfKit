using System.IO.Compression;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     A stand-in for a document that collects the objects an image adds, with helpers to inspect image streams.
/// </summary>
/// <remarks>
///     The image tests pass <see cref="Add"/> as the "add object" callback, the way the content building code passes
///     the document's own method, and then inspect the streams that were added. Sample data is inflated with the
///     .NET decompressor, independent of the library's Flate code. Not thread-safe; each test creates its own
///     instance.
/// </remarks>
internal sealed class TestImageCollector
{
    /// <summary>
    ///     Gets the added objects, in the order they were added; object number n is at index n − 1.
    /// </summary>
    public List<PdfObject> Objects { get; } = [];

    /// <summary>
    ///     Adds an object, as a document adds a new indirect object.
    /// </summary>
    /// <param name="value">The object.</param>
    /// <returns>A reference whose object number is the object's position in <see cref="Objects"/> plus one.</returns>
    public PdfReference Add(PdfObject value)
    {
        Objects.Add(value);
        return new PdfReference(Objects.Count, 0);
    }

    /// <summary>
    ///     Gets the object numbers that were discarded, the way a document drops the objects of a failed drawing callback.
    /// </summary>
    public HashSet<int> Discarded { get; } = [];

    /// <summary>
    ///     Gets the number of added objects that were not discarded.
    /// </summary>
    public int LiveCount => Objects.Count - Discarded.Count;

    /// <summary>
    ///     Discards an added object, as the change tracker of a document does: the object keeps its number (numbers are
    ///     never reused) but is no longer live.
    /// </summary>
    /// <param name="reference">A reference returned by <see cref="Add"/>.</param>
    public void Discard(PdfReference reference) => Discarded.Add(reference.Id.Number);

    /// <summary>
    ///     Gets the stream an added reference refers to.
    /// </summary>
    /// <param name="value">A reference returned by <see cref="Add"/>.</param>
    /// <returns>The stream.</returns>
    public PdfStream GetStream(PdfObject value) =>
        Assert.IsType<PdfStream>(Objects[((PdfReference)value).Id.Number - 1]);

    /// <summary>
    ///     Gets an integer entry of a dictionary.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The key.</param>
    /// <returns>The integer value.</returns>
    public static long GetInteger(PdfDictionary dictionary, string key) =>
        Assert.IsType<PdfInteger>(dictionary[key]).Value;

    /// <summary>
    ///     Gets the values of an array of integers.
    /// </summary>
    /// <param name="value">The array.</param>
    /// <returns>The integer values.</returns>
    public static long[] GetIntegers(PdfObject value) =>
        [.. Assert.IsType<PdfArray>(value).Select(item => Assert.IsType<PdfInteger>(item).Value)];

    /// <summary>
    ///     Inflates the Flate-encoded data of a stream with the .NET decompressor.
    /// </summary>
    /// <param name="stream">The stream, whose <c>/Filter</c> must be <c>/FlateDecode</c>.</param>
    /// <returns>The decoded samples.</returns>
    public static byte[] Inflate(PdfStream stream)
    {
        Assert.Equal(PdfNames.FlateDecode, stream.Dictionary[PdfNames.Filter]);
        using var zlib = new ZLibStream(new MemoryStream(stream.EncodedData.ToArray()), CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return output.ToArray();
    }
}
