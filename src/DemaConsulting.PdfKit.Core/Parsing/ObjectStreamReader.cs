using DemaConsulting.PdfKit.Filters;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Parsing;

/// <summary>
///     Reads the objects stored compressed inside an object stream (<c>/Type /ObjStm</c>).
/// </summary>
/// <remarks>
///     <para>
///         An object stream (ISO 32000-2 §7.5.7) holds <c>/N</c> objects: its decoded data starts with <c>/N</c>
///         pairs of object number and relative offset, and the objects follow from byte <c>/First</c>. The
///         reader decodes the stream once, reads the header, and then parses objects on request. Objects in an
///         object stream are never streams and always have generation 0.
///     </para>
///     <para>
///         The container stream must already be decrypted: objects inside an object stream are not encrypted
///         individually (ISO 32000-2 §7.6.2), so the caller decrypts the container like any other stream and the
///         reader never decrypts. When an entry's object number does not match the cross-reference entry, the
///         object is looked up by number in the header instead. An <c>/Extends</c> chain can be searched with
///         <see cref="ReadObjectFromChain"/>, which stops at a cycle.
///     </para>
///     <para>
///         Given the document's <see cref="ObjectParser.ValueBudget"/>, the reader refuses a stream whose
///         <c>/N</c> declares more header entries than the budget has room for, and charges every object it
///         parses to the budget, so a small compressed stream cannot expand into an unbounded number of objects.
///     </para>
///     <para>
///         Instances are immutable after construction, but each read creates its own lexer, so concurrent reads
///         are safe as long as the caller does not modify the returned objects concurrently and the reader was
///         created without a value budget (a shared budget is not thread-safe).
///     </para>
/// </remarks>
internal sealed class ObjectStreamReader
{
    /// <summary>
    ///     The decoded stream data.
    /// </summary>
    private readonly ReadOnlyMemory<byte> _data;

    /// <summary>
    ///     The offset of the first object in the decoded data (<c>/First</c>).
    /// </summary>
    private readonly int _first;

    /// <summary>
    ///     The header entries: object number and offset relative to <see cref="_first"/>.
    /// </summary>
    private readonly List<(int Number, long Offset)> _entries;

    /// <summary>
    ///     The index of the first header entry for each object number.
    /// </summary>
    private readonly Dictionary<int, int> _indexByNumber = [];

    /// <summary>
    ///     The value budget the parsed objects are charged to, or <see langword="null"/> for a private budget per
    ///     object.
    /// </summary>
    private readonly ObjectParser.ValueBudget? _budget;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ObjectStreamReader"/> class by decoding the stream and
    ///     reading its header.
    /// </summary>
    /// <param name="id">The identity of the object stream, used to report errors and detect cycles.</param>
    /// <param name="stream">The object stream, already decrypted; must not be null.</param>
    /// <param name="resolver">
    ///     The resolver for indirect <c>/N</c>, <c>/First</c>, and filter entries; must be supplied when any of
    ///     them is a reference.
    /// </param>
    /// <param name="maxDecodedBytes">
    ///     The largest decoded size accepted, whether the data passes through filters or is stored unfiltered;
    ///     the default is the pipeline default.
    /// </param>
    /// <param name="budget">
    ///     The value budget of the document, which limits the header entries (two values each) and is charged by
    ///     every object parsed from the stream; or <see langword="null"/> for no header limit beyond the data and
    ///     a private budget for each object parsed.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the stream has another <c>/Type</c>, <c>/N</c> or <c>/First</c> is missing or invalid,
    ///     <c>/N</c> declares more header entries than the budget has room for, the data cannot be decoded, is
    ///     larger than <paramref name="maxDecodedBytes"/>, or is shorter than <c>/First</c>, or the header holds
    ///     fewer than <c>/N</c> valid pairs.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the stream uses an unknown filter.</exception>
    public ObjectStreamReader(
        PdfObjectId id,
        PdfStream stream,
        IPdfObjectResolver? resolver = null,
        long maxDecodedBytes = FilterPipeline.DefaultMaxOutputBytes,
        ObjectParser.ValueBudget? budget = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        Id = id;
        _budget = budget;

        // Check the stream type and read the header parameters
        var dictionary = stream.Dictionary;
        if (dictionary.Get(PdfNames.Type) is PdfName type && type != PdfNames.ObjStm)
        {
            throw new PdfFormatException($"Object {id} is a {type} stream, not an object stream.") { Code = PdfErrorCodes.FormatObjectStreamInvalid };
        }

        var count = ReadInteger(dictionary, PdfNames.N, resolver, id);
        _first = ReadInteger(dictionary, PdfNames.First, resolver, id);
        Extends = dictionary.Get(PdfNames.Extends) as PdfReference;

        // The header entries are held for the life of the reader, so the document's budget must have room for
        // them before any memory is spent on decoding
        if (budget is not null && 2L * count > budget.Remaining)
        {
            throw new PdfFormatException(
                $"Object stream {id} declares {count} objects, more than the library's parsed-value resource " +
                "limit has room for.")
            {
                Code = PdfErrorCodes.LimitExceeded,
            };
        }

        // Decode the data; image filters cannot apply to an object stream
        var decoded = FilterPipeline.Decode(dictionary, stream.EncodedData, resolver, maxDecodedBytes);

        // The pipeline returns unfiltered data as given, so the limit is checked here as well; the reader keeps
        // the data for its whole life, so it must never hold more than the caller allowed
        if (decoded.Data.Length > maxDecodedBytes)
        {
            throw new PdfFormatException($"Object stream {id} decodes to more than {maxDecodedBytes} bytes.") { Code = PdfErrorCodes.LimitDecodedSize };
        }

        if (!decoded.IsComplete || _first > decoded.Data.Length)
        {
            throw new PdfFormatException($"Object stream {id} cannot be decoded or is shorter than its /First offset.") { Code = PdfErrorCodes.FormatObjectStreamInvalid };
        }

        _data = decoded.Data;
        _entries = ReadHeader(count);
    }

    /// <summary>
    ///     Gets the identity of the object stream.
    /// </summary>
    public PdfObjectId Id { get; }

    /// <summary>
    ///     Gets the number of objects in the stream (<c>/N</c>).
    /// </summary>
    public int Count => _entries.Count;

    /// <summary>
    ///     Gets the size of the decoded stream data in bytes, which the reader keeps in memory.
    /// </summary>
    public int DecodedLength => _data.Length;

    /// <summary>
    ///     Gets the object stream this one extends (<c>/Extends</c>), or <see langword="null"/>.
    /// </summary>
    public PdfReference? Extends { get; }

    /// <summary>
    ///     Searches an object stream and the streams it extends for an object.
    /// </summary>
    /// <remarks>
    ///     Used when an object's location is not known from a cross-reference entry. The <c>/Extends</c> chain is
    ///     followed through <paramref name="openStream"/>, which loads (and decrypts) a stream by identity; a
    ///     stream already visited ends the search, so a cyclic chain cannot loop.
    /// </remarks>
    /// <param name="start">The first object stream to search; must not be null.</param>
    /// <param name="objectNumber">The object number to find.</param>
    /// <param name="openStream">Opens the object stream with a given identity, or returns <see langword="null"/>.</param>
    /// <returns>The object.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="start"/> or <paramref name="openStream"/> is null.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the object is in none of the streams, or the chain ends in a cycle before it is found.
    /// </exception>
    public static PdfObject ReadObjectFromChain(
        ObjectStreamReader start,
        int objectNumber,
        Func<PdfObjectId, ObjectStreamReader?> openStream)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(openStream);

        // Walk the chain, refusing to visit a stream twice
        var visited = new HashSet<PdfObjectId>();
        var reader = start;
        while (reader is not null)
        {
            if (!visited.Add(reader.Id))
            {
                throw new PdfFormatException($"The /Extends chain of object stream {start.Id} is cyclic.") { Code = PdfErrorCodes.FormatObjectStreamInvalid };
            }

            if (reader.TryFindIndex(objectNumber, out var index))
            {
                return reader.ReadObject(index);
            }

            reader = reader.Extends is { } next ? openStream(next.Id) : null;
        }

        throw new PdfFormatException($"Object {objectNumber} is not in object stream {start.Id} or the streams it extends.") { Code = PdfErrorCodes.FormatObjectStreamInvalid };
    }

    /// <summary>
    ///     Gets the object number of the entry at an index.
    /// </summary>
    /// <param name="index">The entry index, from 0 to <see cref="Count"/> - 1.</param>
    /// <returns>The object number declared by the header.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is out of range.</exception>
    public int GetObjectNumber(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        return _entries[index].Number;
    }

    /// <summary>
    ///     Finds the index of an object number in the header.
    /// </summary>
    /// <param name="objectNumber">The object number.</param>
    /// <param name="index">The index of its first entry, or -1.</param>
    /// <returns><see langword="true"/> when the object number is in the header.</returns>
    public bool TryFindIndex(int objectNumber, out int index)
    {
        if (_indexByNumber.TryGetValue(objectNumber, out index))
        {
            return true;
        }

        index = -1;
        return false;
    }

    /// <summary>
    ///     Parses the object at an index.
    /// </summary>
    /// <param name="index">The entry index from the cross-reference entry.</param>
    /// <returns>The object, freshly parsed (the caller caches it).</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the index is out of range, its offset is outside the data, the object is malformed, or the
    ///     object holds more values than the budget has left.
    /// </exception>
    public PdfObject ReadObject(int index)
    {
        if (index < 0 || index >= Count)
        {
            throw new PdfFormatException($"Index {index} is out of range for object stream {Id}.") { Code = PdfErrorCodes.FormatObjectStreamInvalid };
        }

        var relative = _entries[index].Offset;
        if (relative > _data.Length - _first)
        {
            throw new PdfFormatException($"Entry {index} of object stream {Id} is outside the stream data.") { Code = PdfErrorCodes.FormatObjectStreamInvalid };
        }

        return new ObjectParser(new Lexer(_data, _first + (int)relative), budget: _budget).ParseObject();
    }

    /// <summary>
    ///     Parses an object, checking that the entry at the index is the expected object number.
    /// </summary>
    /// <remarks>
    ///     When the entry at the index declares another number (a damaged cross-reference entry), the object is
    ///     looked up by number in the header instead.
    /// </remarks>
    /// <param name="index">The entry index from the cross-reference entry.</param>
    /// <param name="expectedNumber">The object number being loaded.</param>
    /// <returns>The object.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the object number is not in the stream, or the object is malformed.
    /// </exception>
    public PdfObject ReadObject(int index, int expectedNumber)
    {
        if (index >= 0 && index < Count && _entries[index].Number == expectedNumber)
        {
            return ReadObject(index);
        }

        return TryFindIndex(expectedNumber, out var found)
            ? ReadObject(found)
            : throw new PdfFormatException($"Object {expectedNumber} is not in object stream {Id}.") { Code = PdfErrorCodes.FormatObjectStreamInvalid };
    }

    /// <summary>
    ///     Reads a non-negative integer parameter of the stream dictionary.
    /// </summary>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <param name="key">The entry name.</param>
    /// <param name="resolver">The resolver for an indirect value, or <see langword="null"/>.</param>
    /// <param name="id">The stream identity, for error reports.</param>
    /// <returns>The value.</returns>
    /// <exception cref="PdfFormatException">Thrown when the entry is missing or not a non-negative 32-bit integer.</exception>
    private static int ReadInteger(PdfDictionary dictionary, PdfName key, IPdfObjectResolver? resolver, PdfObjectId id)
    {
        var value = dictionary.Get(key);
        if (value is PdfReference && resolver is not null)
        {
            value = resolver.Resolve(value);
        }

        return value is PdfInteger { Value: >= 0 and <= int.MaxValue } integer
            ? (int)integer.Value
            : throw new PdfFormatException($"Object stream {id} has a missing or invalid {key} entry.") { Code = PdfErrorCodes.FormatObjectStreamInvalid };
    }

    /// <summary>
    ///     Reads the header pairs of object number and relative offset.
    /// </summary>
    /// <param name="count">The number of pairs declared by <c>/N</c>.</param>
    /// <returns>The entries; the index map is filled in as well.</returns>
    /// <exception cref="PdfFormatException">Thrown when the header holds fewer than <paramref name="count"/> valid pairs.</exception>
    private List<(int Number, long Offset)> ReadHeader(int count)
    {
        // The header occupies the bytes before /First, so it ends at the latest there
        var lexer = new Lexer(_data[.._first]);
        var entries = new List<(int Number, long Offset)>();
        for (var i = 0; i < count; i++)
        {
            var number = lexer.NextToken();
            var offset = lexer.NextToken();
            if (number.Kind != TokenKind.Integer || number.IntegerValue is < 0 or > int.MaxValue ||
                offset.Kind != TokenKind.Integer || offset.IntegerValue < 0)
            {
                throw new PdfFormatException($"The header of object stream {Id} has fewer than {count} valid entries.") { Code = PdfErrorCodes.FormatObjectStreamInvalid };
            }

            entries.Add(((int)number.IntegerValue, offset.IntegerValue));
            _indexByNumber.TryAdd((int)number.IntegerValue, i);
        }

        return entries;
    }
}
