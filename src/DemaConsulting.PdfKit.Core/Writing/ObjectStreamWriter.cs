using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Writing;

/// <summary>
///     Packs serialized objects into object streams (<c>/Type /ObjStm</c>, ISO 32000-2 §7.5.7).
/// </summary>
/// <remarks>
///     <para>
///         An object stream stores many small objects in one compressed stream, which makes files that are mostly
///         dictionaries much smaller. Its data is a header of <c>/N</c> pairs (object number and offset of the
///         object relative to <c>/First</c>) followed by the objects' bodies. The bodies are produced by
///         <see cref="ObjectSerializer.ToBytes"/>, so objects inside a stream use the same syntax as objects
///         written directly. Only objects with generation 0 that are not streams may be stored this way; the
///         caller chooses them.
///     </para>
///     <para>
///         The number of objects per stream is capped at <see cref="MaxObjectsPerStream"/> so that a reader
///         loading one object never has to decode a huge stream. The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class ObjectStreamWriter
{
    /// <summary>
    ///     The largest number of objects one object stream holds; callers split larger sets.
    /// </summary>
    public const int MaxObjectsPerStream = 100;

    /// <summary>
    ///     Builds an object stream holding the given object bodies.
    /// </summary>
    /// <param name="objects">
    ///     The objects, in the order they are stored: each object's number and its serialized body. Between 1 and
    ///     <see cref="MaxObjectsPerStream"/> objects.
    /// </param>
    /// <param name="compress">Whether to Flate-compress the stream data.</param>
    /// <returns>
    ///     A new stream with <c>/Type /ObjStm</c>, <c>/N</c>, <c>/First</c>, and (when compressed)
    ///     <c>/Filter /FlateDecode</c>; the object at position <c>i</c> of <paramref name="objects"/> has index
    ///     <c>i</c> within the stream.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="objects"/> or a body is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when there are no objects, more than <see cref="MaxObjectsPerStream"/>, an object number is
    ///     not positive, or an object number appears more than once (the number-to-index mapping must be unique).
    /// </exception>
    public static PdfStream Build(IReadOnlyList<(int Number, byte[] Body)> objects, bool compress)
    {
        ArgumentNullException.ThrowIfNull(objects);
        if (objects.Count is 0 or > MaxObjectsPerStream)
        {
            throw new ArgumentException(
                $"An object stream holds between 1 and {MaxObjectsPerStream} objects.",
                nameof(objects));
        }

        // Header: "number offset" pairs, where each offset counts from the start of the first body
        var header = new StringBuilder();
        var seen = new HashSet<int>();
        var bodyOffset = 0L;
        foreach (var (number, body) in objects)
        {
            if (body is null)
            {
                throw new ArgumentNullException(nameof(objects), "An object body is null.");
            }

            if (number <= 0)
            {
                throw new ArgumentException("Object numbers in an object stream must be positive.", nameof(objects));
            }

            if (!seen.Add(number))
            {
                throw new ArgumentException($"Object number {number} appears more than once in the object stream.", nameof(objects));
            }
            header.Append(CultureInfo.InvariantCulture, $"{number} {bodyOffset} ");
            bodyOffset += body.Length + 1;
        }

        // Data: the header, a line break, then the bodies each followed by a line break
        header.Length--;
        header.Append('\n');
        var headerBytes = Encoding.ASCII.GetBytes(header.ToString());
        var data = new byte[headerBytes.Length + bodyOffset];
        headerBytes.CopyTo(data, 0);
        var position = headerBytes.Length;
        foreach (var (_, body) in objects)
        {
            body.CopyTo(data, position);
            position += body.Length;
            data[position++] = (byte)'\n';
        }

        // Dictionary entries readers need to find the objects
        var dictionary = new PdfDictionary
        {
            { PdfNames.Type, PdfNames.ObjStm },
            { PdfNames.N, new PdfInteger(objects.Count) },
            { PdfNames.First, new PdfInteger(headerBytes.Length) },
        };
        return PdfStream.Create(data, compress ? [PdfNames.FlateDecode] : null, dictionary);
    }
}
