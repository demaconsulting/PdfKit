using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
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
///         nest more than <see cref="MaxLoadDepth"/> loads, and refuses any load when the stack space left on the
///         calling thread runs low, so a chain of distinct objects each needed to load the previous one (for
///         example streams whose <c>/Length</c> refers to the next stream) is cut off before it can exhaust the
///         stack of a thread of any size. Failures are recorded in exception filters and fallbacks run after
///         their handlers have finished, so a failure deep in a chain is dispatched once rather than once per
///         level. An object whose load fails because it is damaged is remembered and fails again at once when
///         requested later, so a damaged chain cannot multiply the parsing work; a load that failed only because
///         of a refusal (a cycle, the depth limit, or the stack) is not remembered, because the same object may
///         load when it is requested less deeply. Errors other than PDF exceptions that escape the parsing units
///         are reported as <see cref="PdfFormatException"/>, so callers only see the documented exception types.
///     </para>
///     <para>
///         Decoded object streams are cached until their total size reaches <see cref="MaxObjectStreamCacheBytes"/>;
///         an object stream beyond that budget is decoded for each object loaded from it and then released, which
///         costs time but never keeps more memory. An object stream that cannot be opened is remembered as well.
///         All parsing is charged to one <see cref="ObjectParser.ValueBudget"/> of <see cref="MaxParsedValues"/>
///         values per document: the values of every cached object and the header entries of every cached object
///         stream stay charged, the values of a failed load are returned, and parsing beyond the budget fails
///         with <see cref="PdfFormatException"/>. The store is not thread-safe.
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
    ///     <c>/Length</c>); 32 leaves ample room while keeping the work of a hostile chain of distinct objects
    ///     small. A load refused by the limit is reported as a <see cref="PdfFormatException"/> refusal, which the
    ///     parser treats like any unresolvable <c>/Length</c>. Each nested load costs a few kilobytes of stack, so
    ///     32 loads fit on any common thread; on a thread with an unusually small stack, the stack check refuses
    ///     a load before the limit is reached.
    /// </remarks>
    public const int MaxLoadDepth = 32;

    /// <summary>
    ///     The default limit on the total decoded size of the object streams kept in the cache: 512 MiB, the
    ///     same as the decoded size limit of one stream.
    /// </summary>
    public const long MaxObjectStreamCacheBytes = PdfStream.MaxDecodedBytes;

    /// <summary>
    ///     The default limit on the values parsed for one document: <see cref="ObjectParser.MaxParsedValues"/>
    ///     (16 Mi values, roughly 512 to 768 MiB of parsed objects).
    /// </summary>
    public const long MaxParsedValues = ObjectParser.MaxParsedValues;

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
    ///     The largest number of values parsed for the document.
    /// </summary>
    private readonly long _maxParsedValues;

    /// <summary>
    ///     The value budget shared by every parser of the store; replaced when the caches are cleared.
    /// </summary>
    private ObjectParser.ValueBudget _values;

    /// <summary>
    ///     The values kept by the loads (and cached object stream headers) completed inside the current load,
    ///     which a failure of the current load must not return to the budget because their objects stay cached.
    /// </summary>
    private long _keptByNested;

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
    /// <param name="maxParsedValues">The largest number of values parsed for the document.</param>
    /// <exception cref="PdfFormatException">Thrown when the encryption dictionary is malformed.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the password is wrong.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the encryption is not supported.</exception>
    private ObjectStore(
        ReadOnlyMemory<byte> data,
        CrossReferenceTable table,
        string? password,
        long maxObjectStreamCacheBytes,
        long maxParsedValues)
    {
        _data = data;
        _table = table;
        _maxObjectStreamCacheBytes = maxObjectStreamCacheBytes;
        _maxParsedValues = maxParsedValues;
        _values = new ObjectParser.ValueBudget(maxParsedValues);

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
    ///     Gets the number of parsed values charged to the document's budget: those of the cached objects and the
    ///     header entries of the cached object streams.
    /// </summary>
    public long ParsedValues => _values.Used;

    /// <summary>
    ///     Opens the objects of a file, with the default object stream cache budget and parsed-value limit.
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
        Open(data, password, MaxObjectStreamCacheBytes, MaxParsedValues);

    /// <summary>
    ///     Opens the objects of a file with chosen resource limits.
    /// </summary>
    /// <remarks>
    ///     The cross-reference data is read first. When reading fails, or the data does not lead to a catalog
    ///     dictionary, the table is rebuilt by scanning the file, and the store is set up again from the rebuilt
    ///     table. Password and unsupported-encryption errors are reported at once, because repair cannot help.
    ///     The limits are those of the library in normal use; tests pass smaller ones to exercise them with small
    ///     files.
    /// </remarks>
    /// <param name="data">The complete file data.</param>
    /// <param name="password">The password; null for the empty password.</param>
    /// <param name="maxObjectStreamCacheBytes">
    ///     The largest total decoded size of the object streams kept in the cache; not negative.
    /// </param>
    /// <param name="maxParsedValues">The largest number of values parsed for the document; not negative.</param>
    /// <returns>The store, with its catalog found.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxObjectStreamCacheBytes"/> or <paramref name="maxParsedValues"/> is
    ///     negative.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when neither the cross-reference data nor a scan of the file leads to a catalog dictionary, or
    ///     the encryption dictionary is malformed.
    /// </exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static ObjectStore Open(
        ReadOnlyMemory<byte> data,
        string? password,
        long maxObjectStreamCacheBytes,
        long maxParsedValues)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxObjectStreamCacheBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maxParsedValues);

        // Use the file's own cross-reference data when it reads and leads to a catalog
        var table = TryReadTable(data);
        if (table is not null)
        {
            try
            {
                var store = new ObjectStore(data, table, password, maxObjectStreamCacheBytes, maxParsedValues);
                if (store.TryFindCatalog())
                {
                    return store;
                }
            }
            catch (PdfFormatException)
            {
                // Damaged objects reached through the cross-reference data are retried with a rebuilt table,
                // after this handler has finished
            }
        }

        // Rebuild the table by scanning the file
        var repaired = new ObjectStore(
            data,
            CrossReferenceRepair.Scan(data),
            password,
            maxObjectStreamCacheBytes,
            maxParsedValues);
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
    ///     cannot be read, parsing it would exceed the document's parsed-value budget, or an earlier attempt to
    ///     load it failed this way; and, as a refusal that is not remembered, when it is needed while it is itself
    ///     being loaded, loading it would nest more than <see cref="MaxLoadDepth"/> loads, or the stack space left
    ///     on the calling thread runs low.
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

        // Refuse an object needed while it is itself being loaded, deep chains of loads, and loads the stack
        // of the calling thread has no more room for
        if (_loading.Contains(id.Number))
        {
            throw PdfFormatException.Refusal($"Object {id} is needed while it is itself being loaded.");
        }

        if (_loading.Count >= MaxLoadDepth)
        {
            throw PdfFormatException.Refusal($"Object {id} is needed more than {MaxLoadDepth} loads deep.");
        }

        PdfFormatException.EnsureSufficientStack();

        // Load the object, keeping the parsed values of this load apart from those of the enclosing load
        _loading.Add(id.Number);
        var usedBefore = _values.Used;
        var keptBefore = _keptByNested;
        _keptByNested = 0;
        var loaded = false;
        PdfFormatException unexpected;
        try
        {
            var value = entry.Type == CrossReferenceEntryType.InUse ? LoadDirect(id, entry) : LoadCompressed(id, entry);
            _cache[id.Number] = (id.Generation, value);
            loaded = true;
            return value;
        }
        catch (PdfException exception) when (RememberFailure(_failed, id.Number, exception))
        {
            // Never entered: the filter records the failure and returns false, so the exception passes on in
            // the dispatch that is already running instead of being thrown again from this handler
            throw;
        }
        catch (Exception exception) when (IsUnexpectedFailure(exception))
        {
            unexpected = new PdfFormatException($"Object {id} cannot be read.", exception);
        }
        finally
        {
            SettleValues(usedBefore, keptBefore, loaded);
            _loading.Remove(id.Number);
        }

        // Report an unexpected failure only now that its handler has finished, so the new exception is not
        // dispatched on top of the first one
        _failed[id.Number] = unexpected;
        throw unexpected;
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
    ///     set up or the table is complete, and the value budget starts afresh. The values of the encryption
    ///     dictionary, which stays cached, are not charged again: it is a single small dictionary.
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
        _values = new ObjectParser.ValueBudget(_maxParsedValues);
        _keptByNested = 0;
    }

    /// <summary>
    ///     Remembers a failed load, unless the failure was caused by a refusal; used as an exception filter.
    /// </summary>
    /// <remarks>
    ///     Recording in a filter, rather than in a handler that rethrows, keeps the stack use of a failure
    ///     constant: a handler runs on top of the frames of the throw and of the exception dispatch, so rethrowing
    ///     from a handler at every level of a deep chain of loads would stack one more dispatch per level, while a
    ///     filter runs and returns during the search for a handler and the exception continues in one dispatch. A
    ///     failure caused by a refusal (see <see cref="PdfFormatException.IsRefusal"/>) is not remembered, because
    ///     it depends on how the object was reached and the object may load when requested another way.
    /// </remarks>
    /// <param name="failures">The remembered failures to record in, by object number.</param>
    /// <param name="number">The object number of the failed object or object stream.</param>
    /// <param name="exception">The failure.</param>
    /// <returns>Always <see langword="false"/>, so the filter never catches the exception.</returns>
    private static bool RememberFailure(Dictionary<int, PdfException> failures, int number, PdfException exception)
    {
        if (!IsCausedByRefusal(exception))
        {
            failures[number] = exception;
        }

        return false;
    }

    /// <summary>
    ///     Determines whether a failure, or any failure that caused it, is a refusal.
    /// </summary>
    /// <param name="exception">The failure.</param>
    /// <returns><see langword="true"/> when the exception or one of its inner exceptions is a refusal.</returns>
    private static bool IsCausedByRefusal(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PdfFormatException { IsRefusal: true })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Settles the parsed values of a finished load with the value budget.
    /// </summary>
    /// <remarks>
    ///     A load that succeeded keeps every value charged since it started. A load that failed returns its own
    ///     values to the budget but keeps those of the nested loads and object stream headers that were cached
    ///     meanwhile, because those stay in memory. Either way, the values kept are added to what the enclosing
    ///     load keeps.
    /// </remarks>
    /// <param name="usedBefore">The budget's used count when the load started.</param>
    /// <param name="keptBefore">The values kept by the enclosing load's nested loads before this load started.</param>
    /// <param name="loaded">Whether the load succeeded.</param>
    private void SettleValues(long usedBefore, long keptBefore, bool loaded)
    {
        var charged = _values.Used - usedBefore;
        if (!loaded)
        {
            _values.Refund(charged - _keptByNested);
            charged = _keptByNested;
        }

        _keptByNested = keptBefore + charged;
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
        // Parse at the entry; when that fails, parse where a scan of the file found the object, if elsewhere.
        // The fallback runs after the handler of the first failure has finished, so the nested loads it may
        // cause do not stack on top of an exception dispatch
        if (!TryParseAt(entry.Offset, id.Number, out var parsed, out var failure))
        {
            if (FindByScan(id.Number) is { } offset && offset != entry.Offset)
            {
                parsed = ParseAt(offset, id.Number);
                _usedFallback = true;
            }
            else
            {
                ExceptionDispatchInfo.Throw(failure);
            }
        }

        return _handler?.DecryptObject(id, parsed.Value) ?? parsed.Value;
    }

    /// <summary>
    ///     Parses the indirect object at an offset, reporting a malformed object instead of throwing.
    /// </summary>
    /// <param name="offset">The byte offset of the object header.</param>
    /// <param name="number">The expected object number.</param>
    /// <param name="parsed">The parsed object, not yet decrypted; the default value on failure.</param>
    /// <param name="failure">The reason the object could not be parsed; <see langword="null"/> on success.</param>
    /// <returns><see langword="true"/> when the object was parsed.</returns>
    private bool TryParseAt(
        long offset,
        int number,
        out IndirectObject parsed,
        [NotNullWhen(false)] out PdfFormatException? failure)
    {
        try
        {
            parsed = ParseAt(offset, number);
            failure = null;
            return true;
        }
        catch (PdfFormatException exception)
        {
            parsed = default;
            failure = exception;
            return false;
        }
    }

    /// <summary>
    ///     Parses the indirect object at an offset.
    /// </summary>
    /// <param name="offset">The byte offset of the object header.</param>
    /// <param name="number">The expected object number.</param>
    /// <returns>The parsed object, not yet decrypted.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the offset is outside the file or does not hold a valid object with that number, or the
    ///     object holds more values than the document's budget has left.
    /// </exception>
    private IndirectObject ParseAt(long offset, int number)
    {
        if (offset < 0 || offset >= _data.Length)
        {
            throw new PdfFormatException($"The offset of object {number} is outside the file.", offset);
        }

        return new ObjectParser(new Lexer(_data, (int)offset), this, _values).ParseIndirectObject(number);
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
            // The object may live in a stream this one extends; the search runs after this handler has
            // finished, so the loads of the extended streams do not stack on top of an exception dispatch
        }

        return ObjectStreamReader.ReadObjectFromChain(reader, id.Number, streamId => GetObjectStream(streamId.Number));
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

        // Keep the reader only while the cached streams stay within both budgets: the decoded bytes, and the
        // parsed values, charged with the header entries (two values each) the reader holds
        reader = OpenObjectStream(id, stream);
        var headerValues = 2L * reader.Count;
        if (reader.DecodedLength <= _maxObjectStreamCacheBytes - CachedObjectStreamBytes &&
            _values.TryCharge(headerValues))
        {
            _objectStreams[number] = reader;
            CachedObjectStreamBytes += reader.DecodedLength;
            _keptByNested += headerValues;
        }

        return reader;
    }

    /// <summary>
    ///     Decodes an object stream once, remembering a failure so the stream is not decoded again for every
    ///     object in it.
    /// </summary>
    /// <param name="id">The identifier of the object stream.</param>
    /// <param name="stream">The object stream, decrypted.</param>
    /// <returns>The reader over the decoded stream.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the object is not a valid object stream or declares more objects than the value budget has
    ///     room for.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the object stream uses an unknown filter.</exception>
    private ObjectStreamReader OpenObjectStream(PdfObjectId id, PdfStream stream)
    {
        PdfFormatException unexpected;
        try
        {
            return new ObjectStreamReader(id, stream, this, budget: _values);
        }
        catch (PdfException exception) when (RememberFailure(_failedObjectStreams, id.Number, exception))
        {
            // Never entered: the filter records the failure and returns false (see RememberFailure)
            throw;
        }
        catch (Exception exception) when (IsUnexpectedFailure(exception))
        {
            unexpected = new PdfFormatException($"Object stream {id} cannot be read.", exception);
        }

        // Report an unexpected failure only now that its handler has finished
        _failedObjectStreams[id.Number] = unexpected;
        throw unexpected;
    }

    /// <summary>
    ///     Opens an object stream found by a repair scan.
    /// </summary>
    /// <remarks>
    ///     The rebuilt table keeps an entry for each header entry of the stream, so the header entries (two values
    ///     each) are charged to the value budget for the rest of the repair; the budget starts afresh once the
    ///     table is complete.
    /// </remarks>
    /// <param name="id">The identifier of the object stream.</param>
    /// <returns>The reader, or <see langword="null"/> when the object is not a stream.</returns>
    /// <exception cref="PdfException">
    ///     Thrown when the stream cannot be read, or its header entries exceed the value budget; repair then skips
    ///     it.
    /// </exception>
    private ObjectStreamReader? OpenObjectStreamForRepair(PdfObjectId id)
    {
        if (GetObject(id) is not PdfStream stream)
        {
            return null;
        }

        var reader = new ObjectStreamReader(id, stream, this, budget: _values);
        _values.Charge(2L * reader.Count, null);
        return reader;
    }
}
