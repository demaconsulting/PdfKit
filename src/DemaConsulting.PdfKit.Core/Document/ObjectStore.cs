using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;
using DemaConsulting.PdfKit.Security;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Loads, decrypts, and caches the indirect objects of one document.
/// </summary>
/// <remarks>
///     <para>
///         The store is the document's engine. <see cref="Open(ReadOnlyMemory{byte}, string?)"/> reads the cross-reference data with
///         <see cref="CrossReferenceReader"/>, or rebuilds it with <see cref="CrossReferenceRepair"/> when it is
///         missing or damaged or does not lead to a catalog dictionary; it then authenticates the password with
///         <see cref="StandardSecurityHandler"/> when the trailer names an encryption dictionary.
///     </para>
///     <para>
///         <see cref="GetObject"/> loads an object on first use and caches it by object number, so the same
///         instance is returned every time and changes made to it persist. An object stored in the file body is
///         parsed at its cross-reference entry and decrypted with its own identifier; when the entry's offset
///         does not hold the object, the object is parsed where a scan of the file finds it instead (the
///         per-object repair fallback). An object stored in an object stream is parsed from the decoded,
///         already decrypted container, which is cached per stream (see below), and is never decrypted again.
///         Free and missing object numbers, and references whose generation differs from the entry, are the null
///         object (ISO 32000-2 §7.3.10).
///     </para>
///     <para>
///         A loading guard detects an object that is needed while it is itself being loaded, such as a stream
///         whose <c>/Length</c> refers to the stream, and reports it instead of recursing; it also refuses to
///         nest more than <see cref="MaxLoadDepth"/> loads, so a chain of distinct objects each needed to load the
///         previous one (for example streams whose <c>/Length</c> refers to the next stream) cannot exhaust the
///         stack. An object whose load fails is remembered and fails again at once when requested later, so a
///         damaged chain cannot multiply the parsing work. Errors other than PDF exceptions that escape the
///         parsing units are reported as <see cref="PdfFormatException"/>, so callers only see the documented
///         exception types.
///     </para>
///     <para>
///         Decoded object streams are cached until their total size reaches <see cref="MaxObjectStreamCacheBytes"/>;
///         an object stream beyond that budget is decoded for each object loaded from it and then released, which
///         costs time but never keeps more memory. An object stream that cannot be opened is remembered as well.
///         The store is not thread-safe.
///     </para>
/// </remarks>
internal sealed class ObjectStore : IPdfObjectResolver
{
    /// <summary>
    ///     The deepest nesting of object loads: an object needed while loading another, such as an indirect
    ///     <c>/Length</c> or the object stream that holds a compressed object.
    /// </summary>
    /// <remarks>
    ///     A well-formed file nests a few loads at most (an object, its object stream, and the stream's indirect
    ///     <c>/Length</c>); 32 leaves ample room while keeping the recursion far from exhausting the stack on a
    ///     hostile chain of distinct objects. A load refused by the limit is reported as
    ///     <see cref="PdfFormatException"/>, which the parser treats like any unresolvable <c>/Length</c>.
    /// </remarks>
    public const int MaxLoadDepth = 32;

    /// <summary>
    ///     The default limit on the total decoded size of the object streams kept in the cache: 512 MiB, the
    ///     same as the decoded size limit of one stream.
    /// </summary>
    public const long MaxObjectStreamCacheBytes = PdfStream.MaxDecodedBytes;

    /// <summary>
    ///     The complete file data.
    /// </summary>
    private readonly ReadOnlyMemory<byte> _data;

    /// <summary>
    ///     The loaded objects by object number, with the generation they were loaded for.
    /// </summary>
    private readonly Dictionary<int, (int Generation, PdfObject Value)> _cache = [];

    /// <summary>
    ///     The failed loads by object number, with the error each one reported.
    /// </summary>
    private readonly Dictionary<int, PdfException> _failed = [];

    /// <summary>
    ///     The opened object streams kept in the cache, by object number.
    /// </summary>
    private readonly Dictionary<int, ObjectStreamReader> _objectStreams = [];

    /// <summary>
    ///     The object streams that could not be opened, by object number, with the error each one reported.
    /// </summary>
    private readonly Dictionary<int, PdfException> _failedObjectStreams = [];

    /// <summary>
    ///     The largest total decoded size of the object streams kept in the cache.
    /// </summary>
    private readonly long _maxObjectStreamCacheBytes;

    /// <summary>
    ///     The object numbers currently being loaded, which detect an object needed by its own loading; the
    ///     count is the current nesting depth of loads.
    /// </summary>
    private readonly HashSet<int> _loading = [];

    /// <summary>
    ///     The cross-reference table objects are located with.
    /// </summary>
    private readonly CrossReferenceTable _table;

    /// <summary>
    ///     The security handler of an encrypted document; <see langword="null"/> for an unencrypted document and
    ///     while the handler is being created.
    /// </summary>
    private readonly StandardSecurityHandler? _handler;

    /// <summary>
    ///     The table from a scan of the file, used by the per-object fallback; created on first need.
    /// </summary>
    private CrossReferenceTable? _scan;

    /// <summary>
    ///     A value indicating whether the file has been scanned for the per-object fallback.
    /// </summary>
    private bool _scanned;

    /// <summary>
    ///     A value indicating whether an object was found by the per-object fallback.
    /// </summary>
    private bool _usedFallback;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ObjectStore"/> class and sets up decryption.
    /// </summary>
    /// <param name="data">The complete file data.</param>
    /// <param name="table">The cross-reference table read or rebuilt from the data.</param>
    /// <param name="password">The password; null for the empty password.</param>
    /// <param name="maxObjectStreamCacheBytes">The largest total decoded size of the cached object streams.</param>
    /// <exception cref="PdfFormatException">Thrown when the encryption dictionary is malformed.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the password is wrong.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the encryption is not supported.</exception>
    private ObjectStore(ReadOnlyMemory<byte> data, CrossReferenceTable table, string? password, long maxObjectStreamCacheBytes)
    {
        _data = data;
        _table = table;
        _maxObjectStreamCacheBytes = maxObjectStreamCacheBytes;

        // Create the security handler; the objects it loads meanwhile are read without decryption, so only
        // the encryption dictionary (stored in the clear) may stay cached afterwards
        _handler = StandardSecurityHandler.FromTrailer(table.Trailer, password, this);
        if (_handler is not null)
        {
            ClearCache();
        }

        // A rebuilt table learns the compressed objects by opening the object streams, decrypted as needed
        if (table.IsRepaired)
        {
            _table = CrossReferenceRepair.AddObjectStreams(table, OpenObjectStreamForRepair);
            ClearCache();
        }
    }

    /// <summary>
    ///     Gets the trailer dictionary: the newest trailer, or the trailer assembled by repair.
    /// </summary>
    public PdfDictionary Trailer => _table.Trailer;

    /// <summary>
    ///     Gets the document catalog, found when the store was opened.
    /// </summary>
    public PdfDictionary Catalog { get; private set; } = new();

    /// <summary>
    ///     Gets the cross-reference sections, oldest first; empty when the table was rebuilt by repair.
    /// </summary>
    public IReadOnlyList<CrossReferenceSection> Sections => _table.Sections;

    /// <summary>
    ///     Gets a value indicating whether the document is encrypted.
    /// </summary>
    public bool IsEncrypted => _handler is not null;

    /// <summary>
    ///     Gets a value indicating whether the cross-reference table was rebuilt by repair, or an object has been
    ///     found by the per-object fallback.
    /// </summary>
    public bool IsRepaired => _table.IsRepaired || _usedFallback;

    /// <summary>
    ///     Gets the total decoded size of the object streams kept in the cache.
    /// </summary>
    public long CachedObjectStreamBytes { get; private set; }

    /// <summary>
    ///     Opens the objects of a file, with the default object stream cache budget.
    /// </summary>
    /// <param name="data">The complete file data.</param>
    /// <param name="password">The password; null for the empty password.</param>
    /// <returns>The store, with its catalog found.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when neither the cross-reference data nor a scan of the file leads to a catalog dictionary, or
    ///     the encryption dictionary is malformed.
    /// </exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static ObjectStore Open(ReadOnlyMemory<byte> data, string? password) =>
        Open(data, password, MaxObjectStreamCacheBytes);

    /// <summary>
    ///     Opens the objects of a file.
    /// </summary>
    /// <remarks>
    ///     The cross-reference data is read first. When reading fails, or the data does not lead to a catalog
    ///     dictionary, the table is rebuilt by scanning the file, and the store is set up again from the rebuilt
    ///     table. Password and unsupported-encryption errors are reported at once, because repair cannot help.
    /// </remarks>
    /// <param name="data">The complete file data.</param>
    /// <param name="password">The password; null for the empty password.</param>
    /// <param name="maxObjectStreamCacheBytes">
    ///     The largest total decoded size of the object streams kept in the cache; not negative.
    /// </param>
    /// <returns>The store, with its catalog found.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxObjectStreamCacheBytes"/> is negative.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when neither the cross-reference data nor a scan of the file leads to a catalog dictionary, or
    ///     the encryption dictionary is malformed.
    /// </exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static ObjectStore Open(ReadOnlyMemory<byte> data, string? password, long maxObjectStreamCacheBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxObjectStreamCacheBytes);

        // Use the file's own cross-reference data when it reads and leads to a catalog
        var table = TryReadTable(data);
        if (table is not null)
        {
            try
            {
                var store = new ObjectStore(data, table, password, maxObjectStreamCacheBytes);
                if (store.TryFindCatalog())
                {
                    return store;
                }
            }
            catch (PdfFormatException)
            {
                // Damaged objects reached through the cross-reference data are retried with a rebuilt table
            }
        }

        // Rebuild the table by scanning the file
        var repaired = new ObjectStore(data, CrossReferenceRepair.Scan(data), password, maxObjectStreamCacheBytes);
        return repaired.TryFindCatalog()
            ? repaired
            : throw new PdfFormatException("The document has no catalog dictionary.");
    }

    /// <summary>
    ///     Determines whether an exception is an unexpected failure of the parsing code on malformed data, which
    ///     must be reported as <see cref="PdfFormatException"/> rather than escape.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns><see langword="true"/> for argument, index, cast, overflow, and similar exceptions.</returns>
    public static bool IsUnexpectedFailure(Exception exception) =>
        exception is ArgumentException or IndexOutOfRangeException or InvalidCastException or OverflowException
            or KeyNotFoundException or FormatException or NotSupportedException ||
        (exception is InvalidOperationException && exception is not ObjectDisposedException);

    /// <summary>
    ///     Loads an indirect object.
    /// </summary>
    /// <param name="id">The object identifier.</param>
    /// <returns>
    ///     The object, decrypted; the same instance on every call. <see cref="PdfNull.Instance"/> when the number
    ///     is free or not in the table, or the generation differs from the table's.
    /// </returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the object cannot be parsed at its entry or anywhere a scan finds it, its object stream
    ///     cannot be read, it is needed while it is itself being loaded, loading it would nest more than
    ///     <see cref="MaxLoadDepth"/> loads, or an earlier attempt to load it failed this way.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the object's object stream uses an unknown filter or its crypt filter is not supported.
    /// </exception>
    public PdfObject GetObject(PdfObjectId id)
    {
        // Return the cached instance when it was loaded for the same generation
        if (_cache.TryGetValue(id.Number, out var cached))
        {
            return cached.Generation == id.Generation ? cached.Value : PdfNull.Instance;
        }

        // Free and unknown numbers, and stale generations, are the null object
        if (!_table.Entries.TryGetValue(id.Number, out var entry) ||
            entry.Type == CrossReferenceEntryType.Free ||
            (entry.Type == CrossReferenceEntryType.Compressed ? 0 : entry.Generation) != id.Generation)
        {
            return PdfNull.Instance;
        }

        // An object that failed before fails again at once, so a damaged chain is parsed only once
        if (_failed.TryGetValue(id.Number, out var failure))
        {
            throw Repeat($"Object {id} cannot be read; an earlier attempt failed.", failure);
        }

        // Guard against an object needed while it is itself being loaded, and against deep chains of loads
        if (_loading.Contains(id.Number))
        {
            throw new PdfFormatException($"Object {id} is needed while it is itself being loaded.");
        }

        if (_loading.Count >= MaxLoadDepth)
        {
            throw new PdfFormatException($"Object {id} is needed more than {MaxLoadDepth} loads deep.");
        }

        _loading.Add(id.Number);
        try
        {
            var value = entry.Type == CrossReferenceEntryType.InUse ? LoadDirect(id, entry) : LoadCompressed(id, entry);
            _cache[id.Number] = (id.Generation, value);
            return value;
        }
        catch (Exception exception) when (IsUnexpectedFailure(exception))
        {
            var wrapped = new PdfFormatException($"Object {id} cannot be read.", exception);
            _failed[id.Number] = wrapped;
            throw wrapped;
        }
        catch (PdfException exception)
        {
            _failed[id.Number] = exception;
            throw;
        }
        finally
        {
            _loading.Remove(id.Number);
        }
    }

    /// <summary>
    ///     Follows references until a non-reference object is reached.
    /// </summary>
    /// <param name="value">The value; may be null.</param>
    /// <returns>The resolved object; <see cref="PdfNull.Instance"/> for null.</returns>
    /// <exception cref="PdfFormatException">Thrown when the references form a cycle or loading fails.</exception>
    public PdfObject Resolve(PdfObject? value) => PdfReference.ResolveChain(this, value);

    /// <summary>
    ///     Reads the cross-reference data of the file.
    /// </summary>
    /// <param name="data">The complete file data.</param>
    /// <returns>The table, or <see langword="null"/> when the data is missing or malformed.</returns>
    private static CrossReferenceTable? TryReadTable(ReadOnlyMemory<byte> data)
    {
        try
        {
            return CrossReferenceReader.Read(data);
        }
        catch (Exception exception) when (exception is PdfException || IsUnexpectedFailure(exception))
        {
            // Any failure to read the cross-reference data is handled by rebuilding the table
            return null;
        }
    }

    /// <summary>
    ///     Finds the catalog named by the trailer's <c>/Root</c> entry.
    /// </summary>
    /// <returns><see langword="true"/> when <c>/Root</c> leads to a dictionary, now in <see cref="Catalog"/>.</returns>
    /// <exception cref="PdfFormatException">Thrown when loading the catalog fails.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the catalog cannot be decoded or decrypted.</exception>
    private bool TryFindCatalog()
    {
        if (Resolve(Trailer.Get(PdfName.Root)) is not PdfDictionary catalog)
        {
            return false;
        }

        Catalog = catalog;
        return true;
    }

    /// <summary>
    ///     Empties the object caches, keeping only the encryption dictionary, which is stored in the clear.
    /// </summary>
    /// <remarks>
    ///     The remembered failures are forgotten too, because loading may behave differently once decryption is
    ///     set up or the table is complete.
    /// </remarks>
    private void ClearCache()
    {
        var keep = _handler?.EncryptDictionaryId?.Number;
        foreach (var number in _cache.Keys.Where(key => key != keep).ToList())
        {
            _cache.Remove(number);
        }

        _failed.Clear();
        _objectStreams.Clear();
        _failedObjectStreams.Clear();
        CachedObjectStreamBytes = 0;
    }

    /// <summary>
    ///     Creates the exception reported when a load that failed before is requested again.
    /// </summary>
    /// <param name="message">The message describing the repeated request.</param>
    /// <param name="failure">The error the first attempt reported, kept as the cause.</param>
    /// <returns>
    ///     A <see cref="PdfUnsupportedFeatureException"/> when the first attempt reported one; otherwise a
    ///     <see cref="PdfFormatException"/>.
    /// </returns>
    private static PdfException Repeat(string message, PdfException failure) =>
        failure is PdfUnsupportedFeatureException
            ? new PdfUnsupportedFeatureException(message, failure)
            : new PdfFormatException(message, failure);

    /// <summary>
    ///     Loads and decrypts an object stored in the file body.
    /// </summary>
    /// <param name="id">The object identifier.</param>
    /// <param name="entry">The object's in-use cross-reference entry.</param>
    /// <returns>The decrypted object.</returns>
    /// <exception cref="PdfFormatException">Thrown when the object cannot be parsed at its entry or by the fallback.</exception>
    private PdfObject LoadDirect(PdfObjectId id, CrossReferenceEntry entry)
    {
        IndirectObject parsed;
        try
        {
            parsed = ParseAt(entry.Offset, id.Number);
        }
        catch (PdfFormatException)
        {
            // The entry does not hold the object; parse it where a scan of the file found it, if elsewhere
            if (FindByScan(id.Number) is not { } offset || offset == entry.Offset)
            {
                throw;
            }

            parsed = ParseAt(offset, id.Number);
            _usedFallback = true;
        }

        return _handler?.DecryptObject(id, parsed.Value) ?? parsed.Value;
    }

    /// <summary>
    ///     Parses the indirect object at an offset.
    /// </summary>
    /// <param name="offset">The byte offset of the object header.</param>
    /// <param name="number">The expected object number.</param>
    /// <returns>The parsed object, not yet decrypted.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the offset is outside the file or does not hold a valid object with that number.
    /// </exception>
    private IndirectObject ParseAt(long offset, int number)
    {
        if (offset < 0 || offset >= _data.Length)
        {
            throw new PdfFormatException($"The offset of object {number} is outside the file.", offset);
        }

        return new ObjectParser(new Lexer(_data, (int)offset), this).ParseIndirectObject(number);
    }

    /// <summary>
    ///     Finds an object's offset with a scan of the file, scanning once on first need.
    /// </summary>
    /// <param name="number">The object number.</param>
    /// <returns>The offset of the newest object with that number, or <see langword="null"/>.</returns>
    private long? FindByScan(int number)
    {
        // A rebuilt table already is the scan
        if (_table.IsRepaired)
        {
            return null;
        }

        if (!_scanned)
        {
            _scanned = true;
            try
            {
                _scan = CrossReferenceRepair.Scan(_data);
            }
            catch (PdfFormatException)
            {
                // A file without any object has nothing to fall back on
                _scan = null;
            }
        }

        return _scan is not null &&
               _scan.Entries.TryGetValue(number, out var entry) &&
               entry.Type == CrossReferenceEntryType.InUse
            ? entry.Offset
            : null;
    }

    /// <summary>
    ///     Loads an object stored in an object stream.
    /// </summary>
    /// <param name="id">The object identifier.</param>
    /// <param name="entry">The object's compressed cross-reference entry.</param>
    /// <returns>The object, parsed from the decrypted container.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the object stream cannot be read or holds no object with that number, directly or in the
    ///     streams it extends.
    /// </exception>
    private PdfObject LoadCompressed(PdfObjectId id, CrossReferenceEntry entry)
    {
        var reader = GetObjectStream(entry.StreamNumber);
        try
        {
            return reader.ReadObject(entry.StreamIndex, id.Number);
        }
        catch (PdfFormatException) when (reader.Extends is not null)
        {
            // The object may live in a stream this one extends
            return ObjectStreamReader.ReadObjectFromChain(reader, id.Number, streamId => GetObjectStream(streamId.Number));
        }
    }

    /// <summary>
    ///     Opens an object stream, keeping the reader in the cache while the cache budget allows.
    /// </summary>
    /// <param name="number">The object number of the object stream.</param>
    /// <returns>The reader over the decoded stream.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the object is not a valid object stream, or an earlier attempt to open it failed this way.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the object stream uses an unknown filter.</exception>
    private ObjectStreamReader GetObjectStream(int number)
    {
        if (_objectStreams.TryGetValue(number, out var reader))
        {
            return reader;
        }

        if (_failedObjectStreams.TryGetValue(number, out var failure))
        {
            throw Repeat($"Object stream {number} cannot be read; an earlier attempt failed.", failure);
        }

        // Load the container through the normal path, which decrypts it
        var generation = _table.Entries.TryGetValue(number, out var entry) && entry.Type == CrossReferenceEntryType.InUse
            ? entry.Generation
            : 0;
        var id = new PdfObjectId(number, generation);
        if (GetObject(id) is not PdfStream stream)
        {
            throw new PdfFormatException($"Object stream {id} is missing or is not a stream.");
        }

        // Decode the stream once; remember a failure so the stream is not decoded again for every object in it
        try
        {
            reader = new ObjectStreamReader(id, stream, this);
        }
        catch (PdfException exception)
        {
            _failedObjectStreams[number] = exception;
            throw;
        }
        catch (Exception exception) when (IsUnexpectedFailure(exception))
        {
            var wrapped = new PdfFormatException($"Object stream {id} cannot be read.", exception);
            _failedObjectStreams[number] = wrapped;
            throw wrapped;
        }

        // Keep the reader only while the decoded streams in the cache stay within the budget
        if (reader.DecodedLength <= _maxObjectStreamCacheBytes - CachedObjectStreamBytes)
        {
            _objectStreams[number] = reader;
            CachedObjectStreamBytes += reader.DecodedLength;
        }

        return reader;
    }

    /// <summary>
    ///     Opens an object stream found by a repair scan.
    /// </summary>
    /// <param name="id">The identifier of the object stream.</param>
    /// <returns>The reader, or <see langword="null"/> when the object is not a stream.</returns>
    /// <exception cref="PdfException">Thrown when the stream cannot be read; repair then skips it.</exception>
    private ObjectStreamReader? OpenObjectStreamForRepair(PdfObjectId id) =>
        GetObject(id) is PdfStream stream ? new ObjectStreamReader(id, stream, this) : null;
}
