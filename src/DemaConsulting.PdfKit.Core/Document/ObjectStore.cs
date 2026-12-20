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
///         The store is the document's engine. <see cref="PdfDocument.Open(ReadOnlyMemory{byte}, string?, PdfOpenOptions?)"/> reads the cross-reference data with
///         <see cref="CrossReferenceReader"/>, or rebuilds it with <see cref="CrossReferenceRepair"/> when it is
///         missing or damaged or does not lead to a catalog dictionary; it then authenticates the password with
///         <see cref="StandardSecurityHandler"/> when the trailer names an encryption dictionary.
///     </para>
///     <para>
///         <see cref="GetObject"/> loads an object on first use and caches it by object number, so the same
///         instance is returned every time and changes made to it persist. Just before an object is cached, after
///         decryption, the modification flags of its direct containers are cleared (see
///         <see cref="ChangeTracker.MarkUnmodified"/>), so that a later save can tell edits from loading. An object stored in the file body is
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
///         Decoded object streams are kept in a least-recently-used cache of at most
///         <see cref="MaxObjectStreamCacheBytes"/> decoded bytes: a newly opened stream is kept as the most recently
///         used one, and the least recently used streams are evicted until it fits, so objects read in sequence
///         from one stream decode it once. A stream larger than the whole cache budget is used for one load and
///         released. A stream evicted from the cache is decoded again when it is needed later, so the total
///         decoded size of all object stream decodes over the life of the document is limited to
///         <see cref="MaxDecodedObjectStreamBytes"/>; beyond it no further object stream is decoded and the loads
///         that need one fail with <see cref="PdfFormatException"/>, which bounds the time a hostile file that
///         alternates between large streams can cost. An object stream that cannot be opened is remembered as
///         well. All parsing is charged to one <see cref="ObjectParser.ValueBudget"/> of
///         <see cref="MaxParsedValues"/> values per document: the values of every cached object and the header
///         entries of every cached object stream stay charged (an evicted stream's header entries are returned),
///         the values of a failed load are returned, and parsing beyond the budget fails with
///         <see cref="PdfFormatException"/>. The limits are <see cref="Limits"/>, whose <see cref="Limits.Default"/> is
///         what the host gets unless it chooses others with <see cref="PdfOpenOptions"/>. The store is not
///         thread-safe.
///     </para>
/// </remarks>
internal sealed partial class ObjectStore : IPdfObjectResolver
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
    ///     The default limit on the total decoded size of all object stream decodes over the life of one document:
    ///     4 GiB, eight times <see cref="MaxObjectStreamCacheBytes"/>.
    /// </summary>
    /// <remarks>
    ///     An object stream evicted from the cache is decoded again when an object in it is needed later, so a
    ///     hostile file whose objects alternate between object streams too large to be cached together could
    ///     otherwise make every load decode hundreds of megabytes, without end. Well-formed documents decode each
    ///     object stream once, and their object streams total far less than 4 GiB. The limit covers the store
    ///     rebuilt by repair as well, and is counted when each decode completes, so the decoding done for one
    ///     document stays below the limit plus one stream.
    /// </remarks>
    public const long MaxDecodedObjectStreamBytes = 8 * MaxObjectStreamCacheBytes;

    /// <summary>
    ///     The default limit on the values parsed for one document: <see cref="ObjectParser.MaxParsedValues"/>
    ///     (16 Mi units of about 50 bytes, roughly 0.8 to 0.9 GiB of parsed objects).
    /// </summary>
    public const long MaxParsedValues = ObjectParser.MaxParsedValues;

    /// <summary>
    ///     The default limit on the decoded size of one object stream: 512 MiB, the same as the decoded size limit
    ///     of one stream.
    /// </summary>
    public const long MaxObjectStreamBytes = PdfStream.MaxDecodedBytes;

    /// <summary>
    ///     The default limit on the entries of one cross-reference section:
    ///     <see cref="CrossReferenceReader.MaxEntriesPerSection"/> (8,388,608).
    /// </summary>
    public const int MaxCrossReferenceEntries = CrossReferenceReader.MaxEntriesPerSection;

    /// <summary>
    ///     The most generation-number clamps the store records itself: 100, the cap of the repair scan's notes.
    /// </summary>
    private const int MaxRecordedClamps = 100;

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
    ///     The opened object streams kept in the cache, by object number, each as its node in
    ///     <see cref="_objectStreamRecency"/>.
    /// </summary>
    private readonly Dictionary<int, LinkedListNode<ObjectStreamReader>> _objectStreams = [];

    /// <summary>
    ///     The cached object streams from the least to the most recently used, which decides the order of eviction.
    /// </summary>
    private readonly LinkedList<ObjectStreamReader> _objectStreamRecency = new();

    /// <summary>
    ///     The value budget units charged for the header entries of the cached object streams (two per entry),
    ///     which stay charged while the streams are cached and are returned when they are evicted.
    /// </summary>
    private long _cachedHeaderValues;

    /// <summary>
    ///     The decoded object stream bytes allowed and used for the document, shared with the store rebuilt by
    ///     repair.
    /// </summary>
    private readonly DecodeAllowance _decodes;

    /// <summary>
    ///     The object streams that could not be opened, by object number, with the error each one reported.
    /// </summary>
    private readonly Dictionary<int, PdfException> _failedObjectStreams = [];

    /// <summary>
    ///     The largest total decoded size of the object streams kept in the cache.
    /// </summary>
    private readonly long _maxObjectStreamCacheBytes;

    /// <summary>
    ///     The largest decoded size of one object stream.
    /// </summary>
    private readonly long _maxObjectStreamBytes;

    /// <summary>
    ///     The largest number of values parsed for the document.
    /// </summary>
    private readonly long _maxParsedValues;

    /// <summary>
    ///     The value budget shared by every parser of the store; replaced when the caches are cleared.
    /// </summary>
    private ObjectParser.ValueBudget _values;

    /// <summary>
    ///     The values kept by the loads completed inside the current load, which a failure of the current load
    ///     must not return to the budget because their objects stay cached.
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
    ///     Why the encryption dictionary of the trailer could not be read, or <see langword="null"/> when it was read or
    ///     there is none. Set only by the constructor; while it is set, strings are returned as stored and streams are
    ///     refused (see <see cref="LoadDirect"/>).
    /// </summary>
    private readonly string? _encryptionProblem;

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
    ///     A value indicating whether the scan made while the store was opened showed trailers for the same root
    ///     that disagree on <c>/Encrypt</c>, although the table of the file stays in use.
    /// </summary>
    private bool _scanShowsConflict;

    /// <summary>
    ///     The objects whose out-of-range generation number was read as 0 when they were loaded through a table that was
    ///     read from the file or by the per-object fallback (a rebuilt table has the scan's own list).
    /// </summary>
    private readonly List<CrossReferenceTable.ClampedGeneration> _clamped = [];

    /// <summary>
    ///     The offsets of the clamps noted so far, so that loading an object again does not note it again.
    /// </summary>
    private readonly HashSet<long> _clampedOffsets = [];

    /// <summary>
    ///     The number of clamps beyond the <see cref="MaxRecordedClamps"/> recorded.
    /// </summary>
    private int _unrecordedClamps;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ObjectStore"/> class and sets up decryption.
    /// </summary>
    /// <param name="data">The complete file data.</param>
    /// <param name="table">The cross-reference table read or rebuilt from the data.</param>
    /// <param name="password">The password; null for the empty password.</param>
    /// <param name="limits">The resource limits of the document.</param>
    /// <param name="decodes">
    ///     The decoded object stream bytes allowed and used for the document, shared by every store set up for it.
    /// </param>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a refusal or a limit stops the encryption dictionary from being read; a dictionary that cannot be
    ///     read is not an error here (see <see cref="EncryptionProblem"/>).
    /// </exception>
    /// <exception cref="PdfPasswordException">Thrown when the password is wrong.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the encryption is not supported.</exception>
    private ObjectStore(
        ReadOnlyMemory<byte> data,
        CrossReferenceTable table,
        string? password,
        Limits limits,
        DecodeAllowance decodes)
    {
        _data = data;
        _table = table;
        _maxObjectStreamCacheBytes = limits.CacheBytes;
        _maxObjectStreamBytes = limits.StreamBytes;
        _decodes = decodes;
        _maxParsedValues = limits.ParsedValueLimit;
        _values = new ObjectParser.ValueBudget(limits.ParsedValueLimit);

        // Create the security handler; the objects it loads meanwhile are read without decryption, so only
        // the encryption dictionary (stored in the clear) may stay cached afterwards. A dictionary that cannot be
        // read does not stop the document from opening: the structure that is stored unencrypted stays readable, and
        // the problem is remembered so that nothing is passed off as decrypted (see LoadDirect)
        try
        {
            _handler = StandardSecurityHandler.FromTrailer(table.Trailer, password, this);
            if (_handler is not null)
            {
                ClearCache();
            }
        }
        catch (PdfFormatException exception) when (IsUnreadableEncryption(exception))
        {
            _handler = null;
            _encryptionProblem = exception.Message;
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
    public PdfDictionary Catalog { get; private set; } = [];

    /// <summary>
    ///     Gets the cross-reference sections, oldest first; empty when the table was rebuilt by repair.
    /// </summary>
    public IReadOnlyList<CrossReferenceSection> Sections => _table.Sections;

    /// <summary>
    ///     Gets the complete original file data, which an incremental update writes first and unchanged.
    /// </summary>
    public ReadOnlyMemory<byte> Data => _data;

    /// <summary>
    ///     Gets the number of bytes the file's recorded offsets are counted after (see
    ///     <see cref="CrossReferenceTable.OffsetBase"/>); 0 for a normal file and a repaired table.
    /// </summary>
    public long OffsetBase => _table.OffsetBase;

    /// <summary>
    ///     Gets the highest object number in the cross-reference table, free entries included; 0 when the table
    ///     is empty.
    /// </summary>
    public int HighestObjectNumber => _table.Entries.Count == 0 ? 0 : _table.Entries.Keys.Max();

    /// <summary>
    ///     Gets a value indicating whether the cross-reference table has an object that is stored compressed in an
    ///     object stream.
    /// </summary>
    public bool HasCompressedObjects => _table.Entries.Values.Any(entry => entry.Type == CrossReferenceEntryType.Compressed);

    /// <summary>
    ///     Gets the objects loaded so far, each with the identity it was loaded for.
    /// </summary>
    /// <remarks>
    ///     Every object is reported as it is cached: the instance the caller received and may have edited. The
    ///     store cleared the modification flags of each object's direct containers when it loaded the object, so a
    ///     flag that is set now records an edit made after loading. Each call builds a new list.
    /// </remarks>
    public IReadOnlyList<KeyValuePair<PdfObjectId, PdfObject>> LoadedObjects =>
        _cache.Select(item => KeyValuePair.Create(new PdfObjectId(item.Key, item.Value.Generation), item.Value.Value))
            .ToList()
            .AsReadOnly();

    /// <summary>
    ///     Gets a value indicating whether the document is encrypted: it has a security handler, or its trailer names an
    ///     encryption dictionary that could not be read (<see cref="EncryptionProblem"/>).
    /// </summary>
    public bool IsEncrypted => _handler is not null || _encryptionProblem is not null;

    /// <summary>
    ///     Gets the encryption details and the credential that opened the document; <see langword="null"/> when the
    ///     document is not encrypted, and when its encryption dictionary could not be read.
    /// </summary>
    public PdfEncryptionInfo? Encryption => _handler?.Info;

    /// <summary>
    ///     Gets why the trailer's encryption dictionary could not be read, or <see langword="null"/> when it was read or
    ///     the trailer names none.
    /// </summary>
    /// <remarks>
    ///     While this is set the store has no handler: the strings of every object are returned as stored (they may be
    ///     ciphertext), and a stream other than a cross-reference stream is refused with the code
    ///     <see cref="PdfErrorCodes.EncryptionUnreadable"/>, so that nothing is returned as decrypted that was not.
    /// </remarks>
    public string? EncryptionProblem => _encryptionProblem;

    /// <summary>
    ///     Gets a value indicating whether the trailer names an encryption dictionary that could not be read.
    /// </summary>
    public bool IsEncryptionUnreadable => _encryptionProblem is not null;

    /// <summary>
    ///     Gets a value indicating whether the cross-reference table was rebuilt by repair, or an object has been
    ///     found by the per-object fallback.
    /// </summary>
    public bool IsRepaired => _table.IsRepaired || _usedFallback;

    /// <summary>
    ///     Gets a value indicating whether trailers for one root disagree on <c>/Encrypt</c>: the repair scan found
    ///     it, or the scan made before the encryption was chosen showed it; the trailer that decided is reported by
    ///     <see cref="IsEncrypted"/>.
    /// </summary>
    internal bool HasConflictingEncrypt => _table.HasConflictingEncrypt || _scanShowsConflict;

    /// <summary>
    ///     Gets the notes the repair scan made about tolerated damage, such as an object defined more than once
    ///     (the later definition replaces the earlier one); empty when the table was read from the file.
    /// </summary>
    /// <remarks>
    ///     <see cref="RepairReplacements"/> and <see cref="UnrecordedReplacements"/> give the same facts in
    ///     structured form; <see cref="PdfDocument.Issues"/> reports them.
    /// </remarks>
    internal IReadOnlyList<string> RepairNotes => _table.RepairNotes;

    /// <summary>
    ///     Gets the structured form of the replacement repair notes: one entry per recorded object that a later
    ///     definition replaced, in file order; empty when the table was read from the file.
    /// </summary>
    internal IReadOnlyList<RepairReplacement> RepairReplacements => _table.RepairReplacements;

    /// <summary>
    ///     Gets the number of replacements beyond those in <see cref="RepairReplacements"/> (the recording is
    ///     capped); 0 when none were dropped.
    /// </summary>
    internal int UnrecordedReplacements => _table.UnrecordedReplacements;

    /// <summary>
    ///     Gets the objects whose out-of-range generation number was read as 0: those the repair scan found when the
    ///     table was rebuilt, otherwise those loaded so far; the list grows as objects are loaded.
    /// </summary>
    internal IReadOnlyList<CrossReferenceTable.ClampedGeneration> ClampedGenerations =>
        _table.IsRepaired ? _table.ClampedGenerations : _clamped;

    /// <summary>
    ///     Gets the number of clamped generation numbers beyond those in <see cref="ClampedGenerations"/> (the recording
    ///     is capped); 0 when none were dropped.
    /// </summary>
    internal int UnrecordedClampedGenerations =>
        _table.IsRepaired ? _table.UnrecordedClampedGenerations : _unrecordedClamps;

    /// <summary>
    ///     Gets a number that changes whenever a clamp is noted, so that a cached list of issues can tell that an
    ///     object loaded since has added one.
    /// </summary>
    internal int ClampedGenerationStamp => ClampedGenerations.Count + UnrecordedClampedGenerations;

    /// <summary>
    ///     Gets the total decoded size of the object streams kept in the cache.
    /// </summary>
    public long CachedObjectStreamBytes { get; private set; }

    /// <summary>
    ///     Gets the total decoded size of every object stream decode for the document so far, counted against
    ///     <see cref="MaxDecodedObjectStreamBytes"/>; it includes the decodes made while the table was repaired
    ///     and is never reset.
    /// </summary>
    public long DecodedObjectStreamBytes => _decodes.Used;

    /// <summary>
    ///     Gets the number of parsed values charged to the document's budget: those of the cached objects and the
    ///     header entries of the cached object streams.
    /// </summary>
    public long ParsedValues => _values.Used;

    /// <summary>
    ///     Gets the units of the value budget charged for objects: those of the cached objects and of the loads in
    ///     progress, without the header entries of the cached object streams, which eviction can return at any
    ///     time.
    /// </summary>
    private long ObjectValues => _values.Used - _cachedHeaderValues;

    /// <summary>
    ///     Opens the objects of a file, with the default object stream cache budget, decode limit, and
    ///     parsed-value limit.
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
        Open(data, password, Limits.Default);

    /// <summary>
    ///     Opens the objects of a file with chosen object stream cache, decode, and parsed-value limits and the
    ///     default limits otherwise.
    /// </summary>
    /// <remarks>
    ///     The limits are those of the library in normal use; tests pass smaller ones to exercise them with small
    ///     files.
    /// </remarks>
    /// <param name="data">The complete file data.</param>
    /// <param name="password">The password; null for the empty password.</param>
    /// <param name="maxObjectStreamCacheBytes">
    ///     The largest total decoded size of the object streams kept in the cache; not negative.
    /// </param>
    /// <param name="maxDecodedObjectStreamBytes">
    ///     The total decoded size of object stream decodes after which no further object stream is decoded for
    ///     the document; not negative.
    /// </param>
    /// <param name="maxParsedValues">The largest number of values parsed for the document; not negative.</param>
    /// <returns>The store, with its catalog found.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxObjectStreamCacheBytes"/>, <paramref name="maxDecodedObjectStreamBytes"/>,
    ///     or <paramref name="maxParsedValues"/> is negative.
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
        long maxDecodedObjectStreamBytes,
        long maxParsedValues) =>
        Open(
            data,
            password,
            Limits.Default with
            {
                CacheBytes = maxObjectStreamCacheBytes,
                TotalDecodeBytes = maxDecodedObjectStreamBytes,
                ParsedValueLimit = maxParsedValues,
            });

    /// <summary>
    ///     Opens the objects of a file with chosen resource limits.
    /// </summary>
    /// <remarks>
    ///     The cross-reference data is read first. When reading fails, or the data does not lead to a catalog
    ///     dictionary, the table is rebuilt by scanning the file, and the store is set up again from the rebuilt
    ///     table; both stores share one decode allowance, so the decode limit covers all the decoding done for
    ///     the document. Password and unsupported-encryption errors are reported at once, because repair cannot
    ///     help. A cross-reference section that defines more than <see cref="Limits.SectionEntries"/>
    ///     entries is unreadable and is repaired like any other damaged table.
    /// </remarks>
    /// <param name="data">The complete file data.</param>
    /// <param name="password">The password; null for the empty password.</param>
    /// <param name="limits">The resource limits; none may be negative, and the entry limit must be positive.</param>
    /// <returns>The store, with its catalog found.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a limit is negative.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when neither the cross-reference data nor a scan of the file leads to a catalog dictionary, or
    ///     the encryption dictionary is malformed.
    /// </exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static ObjectStore Open(ReadOnlyMemory<byte> data, string? password, Limits limits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limits.CacheBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(limits.TotalDecodeBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(limits.ParsedValueLimit);
        ArgumentOutOfRangeException.ThrowIfNegative(limits.StreamBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(limits.SectionEntries);
        var decodes = new DecodeAllowance(limits.TotalDecodeBytes);

        // Use the file's own cross-reference data when it reads and leads to a catalog
        var table = TryReadTable(data, limits.SectionEntries);
        ObjectStore? tableStore = null;
        if (table is not null)
        {
            try
            {
                // An encrypted table is checked before anything is decrypted: when its offsets are wrong, a scan
                // may show that a trailer for the same root decides the encryption differently
                var (scan, overrules) = JudgeEncryptedTable(data, table);
                if (overrules)
                {
                    var plain = TryOpenScanned(data, scan!, password, limits, decodes);
                    if (plain is not null)
                    {
                        return plain;
                    }
                }

                var store = new ObjectStore(data, table, password, limits, decodes);
                store.NoteScan(scan, overrules);
                if (store.TryFindCatalog())
                {
                    // A root that is a dictionary without a page tree, or an encryption dictionary that cannot be
                    // read, is kept as the fallback, and a rebuilt table gets the chance to do better (for example a
                    // catalog the trailer does not name, or an encryption dictionary the table did not lead to)
                    if (store.RootHasPages && !store.IsEncryptionUnreadable)
                    {
                        return store;
                    }

                    tableStore = store;
                }
            }
            catch (PdfFormatException)
            {
                // Damaged objects reached through the cross-reference data are retried with a rebuilt table,
                // after this handler has finished
            }
        }

        // Rebuild the table by scanning the file; while the table of the file leads to a catalog, a failure to
        // rebuild it only means that nothing better was found
        try
        {
            var repaired = new ObjectStore(data, CrossReferenceRepair.Scan(data), password, limits, decodes);
            if (repaired.TryFindCatalog())
            {
                // The rebuilt table replaces the file's own only when it is better: its root leads to a page tree
                // where the file's own does not, or its encryption dictionary could be read where the file's own
                // could not
                return tableStore is null || repaired.IsBetterThan(tableStore) ? repaired : tableStore;
            }
        }
        catch (Exception exception) when (tableStore is not null && (exception is PdfException || IsUnexpectedFailure(exception)))
        {
            return tableStore;
        }

        return tableStore ?? throw new PdfFormatException("The document has no catalog dictionary.");
    }

    /// <summary>
    ///     Determines whether this store, opened over a rebuilt table, should replace another store that was opened over
    ///     the table of the file.
    /// </summary>
    /// <param name="other">The store over the file's own table, which has a catalog.</param>
    /// <returns>
    ///     <see langword="true"/> when this store's root leads to a page tree and the other's does not, or when both do
    ///     and only this store could read the encryption dictionary.
    /// </returns>
    private bool IsBetterThan(ObjectStore other) =>
        RootHasPages && (!other.RootHasPages || (other.IsEncryptionUnreadable && !IsEncryptionUnreadable));

    /// <summary>
    ///     Determines whether a failure to read the encryption dictionary means that the dictionary is unreadable, which
    ///     lets the document open without decryption, rather than a refusal or a limit, which does not.
    /// </summary>
    /// <param name="exception">The failure of <see cref="StandardSecurityHandler.FromTrailer"/>.</param>
    /// <returns><see langword="true"/> for a malformed dictionary or a failure to load it.</returns>
    private static bool IsUnreadableEncryption(PdfFormatException exception) =>
        !IsCausedByRefusal(exception) && !exception.Code.StartsWith("limit.", StringComparison.Ordinal);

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
    ///     cannot be read, parsing it would exceed the document's parsed-value budget, its object stream is not
    ///     cached and the document has reached <see cref="MaxDecodedObjectStreamBytes"/> of object stream decodes,
    ///     or an earlier attempt to load it failed this way; and, as a refusal that is not remembered, when it is
    ///     needed while it is itself being loaded, loading it would nest more than <see cref="MaxLoadDepth"/>
    ///     loads, or the stack space left on the calling thread runs low.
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

        // Load the object, keeping the parsed values of this load apart from those of the enclosing load; the
        // header entries of cached object streams are left out, because eviction can return them at any time
        _loading.Add(id.Number);
        var usedBefore = ObjectValues;
        var keptBefore = _keptByNested;
        _keptByNested = 0;
        var loaded = false;
        PdfFormatException unexpected;
        try
        {
            var value = entry.Type == CrossReferenceEntryType.InUse ? LoadDirect(id, entry) : LoadCompressed(id, entry);

            // Loading and decrypting are not edits: clear the modification flags before the object is shared
            ChangeTracker.MarkUnmodified(value);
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
    /// <param name="maxEntriesPerSection">The largest number of entries one section may define.</param>
    /// <returns>The table, or <see langword="null"/> when the data is missing or malformed.</returns>
    private static CrossReferenceTable? TryReadTable(ReadOnlyMemory<byte> data, int maxEntriesPerSection)
    {
        try
        {
            return CrossReferenceReader.Read(data, maxEntriesPerSection);
        }
        catch (Exception exception) when (exception is PdfException || IsUnexpectedFailure(exception))
        {
            // Any failure to read the cross-reference data is handled by rebuilding the table
            return null;
        }
    }

    /// <summary>
    ///     Decides, before any object is decrypted, whether the scan of the file overrules the encryption of a
    ///     cross-reference table whose trailer names <c>/Encrypt</c>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A table that reads but gives wrong offsets is repaired object by object, and the trailer of that
    ///         table, with its <c>/Encrypt</c>, would stay in force although the trailer that decides for the same
    ///         root, as the repair scan sees it, may name another encryption dictionary or none, which would
    ///         decrypt plain data into garbage. The decision is therefore made up front, so the security handler
    ///         is fixed before any object is decrypted and never changes afterwards: the table's offsets are
    ///         checked (see <see cref="HasWrongOffset"/>), and only when one is wrong is the file scanned. A file
    ///         whose table is sound costs one check of each header, and an unencrypted table costs nothing.
    ///     </para>
    ///     <para>
    ///         The scan is only considered when its root is the table's root; it overrules the table when the
    ///         <c>/Encrypt</c> setting of its trailer differs from the table's (see
    ///         <see cref="CrossReferenceRepair.SameEncrypt"/>), not only when it has none.
    ///     </para>
    /// </remarks>
    /// <param name="data">The complete file data.</param>
    /// <param name="table">The table read from the file.</param>
    /// <returns>
    ///     The scan, or <see langword="null"/> when none was made or its root differs; and whether its encryption
    ///     setting overrules the table's.
    /// </returns>
    private static (CrossReferenceTable? Scan, bool Overrules) JudgeEncryptedTable(
        ReadOnlyMemory<byte> data,
        CrossReferenceTable table)
    {
        if (!table.Trailer.ContainsKey(PdfNames.Encrypt) || !HasWrongOffset(data, table))
        {
            return (null, false);
        }

        CrossReferenceTable scan;
        try
        {
            scan = CrossReferenceRepair.Scan(data);
        }
        catch (PdfFormatException)
        {
            // A file without any object has nothing to overrule the table
            return (null, false);
        }

        return scan.Trailer.Get(PdfNames.Root) is PdfReference scanRoot &&
               table.Trailer.Get(PdfNames.Root) is PdfReference root &&
               scanRoot.Id == root.Id
            ? (scan, !CrossReferenceRepair.SameEncrypt(table.Trailer.Get(PdfNames.Encrypt), scan.Trailer.Get(PdfNames.Encrypt)))
            : (null, false);
    }

    /// <summary>
    ///     Determines whether any in-use entry of a table points at something other than the header of its object.
    /// </summary>
    /// <param name="data">The complete file data.</param>
    /// <param name="table">The table.</param>
    /// <returns><see langword="true"/> when an offset is outside the file or does not hold <c>n g obj</c> for the entry's number.</returns>
    private static bool HasWrongOffset(ReadOnlyMemory<byte> data, CrossReferenceTable table) =>
        table.Entries.Any(item =>
            item.Value.Type == CrossReferenceEntryType.InUse && !IsHeaderAt(data, item.Value.Offset, item.Key));

    /// <summary>
    ///     Determines whether the header of an object stands at an offset.
    /// </summary>
    /// <param name="data">The complete file data.</param>
    /// <param name="offset">The offset.</param>
    /// <param name="number">The object number.</param>
    /// <returns><see langword="true"/> when the offset holds <c>number g obj</c>.</returns>
    private static bool IsHeaderAt(ReadOnlyMemory<byte> data, long offset, int number)
    {
        if (offset < 0 || offset >= data.Length)
        {
            return false;
        }

        try
        {
            var lexer = new Lexer(data, (int)offset);
            var first = lexer.NextToken();
            var generation = lexer.NextToken();
            return first.Kind == TokenKind.Integer &&
                   first.IntegerValue == number &&
                   generation.Kind == TokenKind.Integer &&
                   lexer.NextToken().IsKeyword("obj");
        }
        catch (Exception exception) when (exception is PdfException || IsUnexpectedFailure(exception))
        {
            // Bytes that cannot be read as tokens are not a header
            return false;
        }
    }

    /// <summary>
    ///     Sets up a store from the scan that overruled the table's encryption, if it leads to a catalog.
    /// </summary>
    /// <param name="data">The complete file data.</param>
    /// <param name="scan">The scanned table.</param>
    /// <param name="password">The password; null for the empty password.</param>
    /// <param name="limits">The resource limits of the document.</param>
    /// <param name="decodes">The decode allowance of the document.</param>
    /// <returns>The store, or <see langword="null"/> when the scan's table does not lead to a catalog.</returns>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    private static ObjectStore? TryOpenScanned(
        ReadOnlyMemory<byte> data,
        CrossReferenceTable scan,
        string? password,
        Limits limits,
        DecodeAllowance decodes)
    {
        try
        {
            var store = new ObjectStore(data, scan, password, limits, decodes);
            if (store.IsEncryptionUnreadable || !store.TryFindCatalog())
            {
                // An encryption dictionary the scan cannot read does not overrule the file's own table
                return null;
            }

            // The trailers for the root disagree on /Encrypt, which is what made the scan overrule the table
            store._scanShowsConflict = true;
            return store;
        }
        catch (PdfFormatException)
        {
            // The scan's table does not work either: the file's own table is used as it is
            return null;
        }
    }

    /// <summary>
    ///     Keeps the scan made before the encryption was chosen, for the per-object fallback and the issues.
    /// </summary>
    /// <param name="scan">The scan, or <see langword="null"/> when none was made.</param>
    /// <param name="overrules">Whether the scan's encryption setting differs from the table's.</param>
    private void NoteScan(CrossReferenceTable? scan, bool overrules)
    {
        if (scan is null)
        {
            return;
        }

        _scan = scan;
        _scanned = true;
        _scanShowsConflict = overrules || scan.HasConflictingEncrypt;
    }

    /// <summary>
    ///     Finds the catalog named by the trailer's <c>/Root</c> entry.
    /// </summary>
    /// <returns><see langword="true"/> when <c>/Root</c> leads to a dictionary, now in <see cref="Catalog"/>.</returns>
    /// <exception cref="PdfFormatException">Thrown when loading the catalog fails.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the catalog cannot be decoded or decrypted.</exception>
    private bool TryFindCatalog()
    {
        // A rebuilt table may lead to a root that is no usable catalog, and then looks for a better one
        if (_table.IsRepaired)
        {
            return TryFindRepairedCatalog();
        }

        if (Resolve(Trailer.Get(PdfNames.Root)) is not PdfDictionary catalog)
        {
            return false;
        }

        Catalog = catalog;
        return true;
    }

    /// <summary>
    ///     Gets a value indicating whether the catalog's <c>/Pages</c> entry leads to a dictionary, so that the
    ///     catalog names a page tree.
    /// </summary>
    /// <remarks>
    ///     A damaged <c>/Pages</c> object is the same as a missing one here: the question is whether a page tree can be
    ///     started, never whether the document can be opened.
    /// </remarks>
    public bool RootHasPages => HasUsablePages(Catalog);

    /// <summary>
    ///     Determines whether the <c>/Pages</c> entry of a catalog leads to a dictionary.
    /// </summary>
    /// <param name="catalog">The catalog dictionary.</param>
    /// <returns><see langword="true"/> when <c>/Pages</c> resolves to a dictionary; <see langword="false"/> otherwise, also when it cannot be loaded.</returns>
    private bool HasUsablePages(PdfDictionary catalog)
    {
        try
        {
            return Resolve(catalog.Get(PdfNames.Pages)) is PdfDictionary;
        }
        catch (Exception exception) when (exception is PdfException || IsUnexpectedFailure(exception))
        {
            return false;
        }
    }

    /// <summary>
    ///     Empties the object caches, keeping only the encryption dictionary, which is stored in the clear.
    /// </summary>
    /// <remarks>
    ///     The remembered failures are forgotten too, because loading may behave differently once decryption is
    ///     set up or the table is complete, and the value budget starts afresh. The values of the encryption
    ///     dictionary, which stays cached, are not charged again: it is a single small dictionary. The decode
    ///     allowance is not reset: it covers the whole life of the document.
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
        _objectStreamRecency.Clear();
        _failedObjectStreams.Clear();
        CachedObjectStreamBytes = 0;
        _cachedHeaderValues = 0;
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
    ///     A load that succeeded keeps every value charged for objects since it started. A load that failed
    ///     returns its own values to the budget but keeps those of the nested loads that were cached meanwhile,
    ///     because those stay in memory. Either way, the values kept are added to what the enclosing load keeps.
    ///     The header entries of cached object streams are accounted apart (see <see cref="ObjectValues"/>): they
    ///     stay charged while their stream is cached, whatever happens to the load that opened it, and are
    ///     returned when the stream is evicted.
    /// </remarks>
    /// <param name="usedBefore">The units charged for objects (<see cref="ObjectValues"/>) when the load started.</param>
    /// <param name="keptBefore">The values kept by the enclosing load's nested loads before this load started.</param>
    /// <param name="loaded">Whether the load succeeded.</param>
    private void SettleValues(long usedBefore, long keptBefore, bool loaded)
    {
        var charged = ObjectValues - usedBefore;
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
    ///     A <see cref="PdfUnsupportedFeatureException"/> when the first attempt reported one, a
    ///     <see cref="PdfPasswordException"/> when it reported one (an object that needs the password of a document opened
    ///     without it); otherwise a <see cref="PdfFormatException"/>.
    /// </returns>
    private static PdfException Repeat(string message, PdfException failure) =>
        failure switch
        {
            PdfUnsupportedFeatureException unsupported =>
                new PdfUnsupportedFeatureException(message, failure) { Code = failure.Code, Feature = unsupported.Feature },
            PdfPasswordException password =>
                new PdfPasswordException(message, failure)
                {
                    Code = failure.Code,
                    Filter = password.Filter,
                    SubFilter = password.SubFilter,
                    Version = password.Version,
                    Revision = password.Revision,
                },
            _ => new PdfFormatException(message, failure) { Code = failure.Code },
        };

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

        return _handler?.DecryptObject(id, parsed.Value) ?? RefuseStreamWithoutDecryption(id, parsed.Value);
    }

    /// <summary>
    ///     Refuses a stream when the encryption dictionary could not be read, and returns anything else as it is.
    /// </summary>
    /// <remarks>
    ///     Without a handler nothing is decrypted. A string is returned as stored (the document-level issue says that it
    ///     may be ciphertext), but the data of a stream would be passed on as if it were what the file's producer
    ///     wrote, so a stream is refused, except a cross-reference stream, which is never encrypted. A document that is
    ///     not encrypted has no problem and every value is returned as it is.
    /// </remarks>
    /// <param name="id">The object identifier.</param>
    /// <param name="value">The parsed object.</param>
    /// <returns><paramref name="value"/>, when it needs no decryption.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown, with the code <see cref="PdfErrorCodes.EncryptionUnreadable"/>, when the object is a stream and the
    ///     encryption dictionary could not be read.
    /// </exception>
    private PdfObject RefuseStreamWithoutDecryption(PdfObjectId id, PdfObject value)
    {
        if (_encryptionProblem is null ||
            value is not PdfStream stream ||
            stream.Dictionary.Get(PdfNames.Type) is PdfName { Value: "XRef" })
        {
            return value;
        }

        throw new PdfFormatException(
            $"The stream data of object {id} cannot be decrypted, because the encryption dictionary cannot be read ({_encryptionProblem}).")
        {
            Code = PdfErrorCodes.EncryptionUnreadable,
        };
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
            throw new PdfFormatException($"The offset of object {number} is outside the file.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        return ParseObjectAt(offset, number);
    }

    /// <summary>
    ///     Parses the indirect object at an offset, reading an out-of-range generation number as 0 and noting it.
    /// </summary>
    /// <param name="offset">The byte offset of the object header; inside the data.</param>
    /// <param name="number">The expected object number.</param>
    /// <returns>The parsed object, not yet decrypted.</returns>
    /// <exception cref="PdfFormatException">Thrown when the offset does not hold a valid object with that number.</exception>
    private IndirectObject ParseObjectAt(long offset, int number)
    {
        var parsed = new ObjectParser(new Lexer(_data, (int)offset), this, _values).ParseIndirectObject(number, lenientGeneration: true);

        // A rebuilt table already holds what its scan found; any other table learns of the clamp now
        if (parsed.WrittenGeneration is { } written && !_table.IsRepaired)
        {
            NoteClampedGeneration(new CrossReferenceTable.ClampedGeneration(parsed.Id, offset, written));
        }

        return parsed;
    }

    /// <summary>
    ///     Notes an object whose out-of-range generation number was read as 0, once for each offset.
    /// </summary>
    /// <param name="clamp">The clamp.</param>
    private void NoteClampedGeneration(CrossReferenceTable.ClampedGeneration clamp)
    {
        if (!_clampedOffsets.Add(clamp.Offset))
        {
            return;
        }

        if (_clamped.Count < MaxRecordedClamps)
        {
            _clamped.Add(clamp);
        }
        else
        {
            _unrecordedClamps++;
        }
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
    ///     Opens an object stream, or returns it from the cache, marking it as the most recently used.
    /// </summary>
    /// <remarks>
    ///     A stream opened here is kept in the cache when it fits (see <see cref="KeepObjectStream"/>), so the
    ///     objects of one stream read in sequence decode it once. A stream evicted earlier is decoded again, which
    ///     the document's decode allowance bounds.
    /// </remarks>
    /// <param name="number">The object number of the object stream.</param>
    /// <returns>The reader over the decoded stream.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the object is not a valid object stream, an earlier attempt to open it failed this way, or
    ///     the document has reached its limit on object stream decodes.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the object stream uses an unknown filter.</exception>
    private ObjectStreamReader GetObjectStream(int number)
    {
        // Return a cached stream, moving it to the most recently used end
        if (_objectStreams.TryGetValue(number, out var node))
        {
            _objectStreamRecency.Remove(node);
            _objectStreamRecency.AddLast(node);
            return node.Value;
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
            // Remember the failure so every later request repeats the first cause
            var notStream = new PdfFormatException($"Object stream {id} is missing or is not a stream.") { Code = PdfErrorCodes.FormatObjectStreamInvalid };
            _failedObjectStreams[number] = notStream;
            throw notStream;
        }

        // Decode it and keep it in the cache when it fits
        // Decode it and keep it in the cache when it fits
        var reader = OpenObjectStream(id, stream);
        KeepObjectStream(reader);
        return reader;
    }

    /// <summary>
    ///     Keeps a newly opened object stream in the cache as the most recently used one, evicting the least
    ///     recently used streams until it fits.
    /// </summary>
    /// <remarks>
    ///     The stream must fit within both budgets: its decoded bytes within the cache budget, and its header
    ///     entries (two values each, held with the reader) within the value budget. A stream larger than the whole
    ///     cache budget, a stream whose header entries do not fit even with every other stream evicted, and a
    ///     stream that a nested load has already cached are used for the current load only and then released.
    /// </remarks>
    /// <param name="reader">The newly opened object stream.</param>
    private void KeepObjectStream(ObjectStreamReader reader)
    {
        if (reader.DecodedLength > _maxObjectStreamCacheBytes || _objectStreams.ContainsKey(reader.Id.Number))
        {
            return;
        }

        // Make room for the decoded bytes
        while (CachedObjectStreamBytes > _maxObjectStreamCacheBytes - reader.DecodedLength &&
               _objectStreamRecency.Count > 0)
        {
            EvictLeastRecentlyUsedObjectStream();
        }

        // Make room for the header entries in the value budget
        var headerValues = 2L * reader.Count;
        while (!_values.TryCharge(headerValues))
        {
            if (_objectStreamRecency.Count == 0)
            {
                return;
            }

            EvictLeastRecentlyUsedObjectStream();
        }

        _objectStreams[reader.Id.Number] = _objectStreamRecency.AddLast(reader);
        CachedObjectStreamBytes += reader.DecodedLength;
        _cachedHeaderValues += headerValues;
    }

    /// <summary>
    ///     Evicts the least recently used object stream from the cache, returning its decoded bytes to the cache
    ///     budget and its header entries to the value budget.
    /// </summary>
    /// <remarks>
    ///     The objects already loaded from the stream stay cached; only the decoded data and its header go. A load
    ///     in progress that still holds the reader can finish with it.
    /// </remarks>
    private void EvictLeastRecentlyUsedObjectStream()
    {
        var reader = _objectStreamRecency.First!.Value;
        _objectStreamRecency.RemoveFirst();
        _objectStreams.Remove(reader.Id.Number);
        CachedObjectStreamBytes -= reader.DecodedLength;

        var headerValues = 2L * reader.Count;
        _cachedHeaderValues -= headerValues;
        _values.Refund(headerValues);
    }

    /// <summary>
    ///     Decodes an object stream once, remembering a failure so the stream is not decoded again for every
    ///     object in it, and counts the decode against the document's decode allowance.
    /// </summary>
    /// <param name="id">The identifier of the object stream.</param>
    /// <param name="stream">The object stream, decrypted.</param>
    /// <returns>The reader over the decoded stream.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the document has reached its limit on object stream decodes, or the object is not a valid
    ///     object stream or declares more objects than the value budget has room for.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the object stream uses an unknown filter.</exception>
    private ObjectStreamReader OpenObjectStream(PdfObjectId id, PdfStream stream)
    {
        _decodes.EnsureAvailable(id);
        PdfFormatException unexpected;
        try
        {
            var reader = new ObjectStreamReader(id, stream, this, _maxObjectStreamBytes, _values);
            _decodes.Used += reader.DecodedLength;
            return reader;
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
    ///     table is complete. The decode counts against the document's decode allowance, which is not reset.
    /// </remarks>
    /// <param name="id">The identifier of the object stream.</param>
    /// <returns>The reader, or <see langword="null"/> when the object is not a stream.</returns>
    /// <exception cref="PdfException">
    ///     Thrown when the stream cannot be read, its header entries exceed the value budget, or the document has
    ///     reached its limit on object stream decodes; repair then skips it.
    /// </exception>
    private ObjectStreamReader? OpenObjectStreamForRepair(PdfObjectId id)
    {
        if (GetObject(id) is not PdfStream stream)
        {
            return null;
        }

        _decodes.EnsureAvailable(id);
        var reader = new ObjectStreamReader(id, stream, this, _maxObjectStreamBytes, _values);
        _decodes.Used += reader.DecodedLength;
        _values.Charge(2L * reader.Count, null);
        return reader;
    }

    /// <summary>
    ///     The resource limits of one document, which the host may raise or lower (see
    ///     <see cref="PdfOpenOptions"/>); <see cref="Default"/> holds the values of the library in normal use.
    /// </summary>
    public readonly record struct Limits
    {
        /// <summary>
        ///     Gets the limits of the library in normal use.
        /// </summary>
        public static Limits Default { get; } = new()
        {
            CacheBytes = ObjectStore.MaxObjectStreamCacheBytes,
            TotalDecodeBytes = ObjectStore.MaxDecodedObjectStreamBytes,
            ParsedValueLimit = ObjectStore.MaxParsedValues,
            StreamBytes = ObjectStore.MaxObjectStreamBytes,
            SectionEntries = ObjectStore.MaxCrossReferenceEntries,
        };

        /// <summary>
        ///     Gets the largest total decoded size of the object streams kept in the cache.
        /// </summary>
        public long CacheBytes { get; init; }

        /// <summary>
        ///     Gets the total decoded size of object stream decodes after which no further object stream is decoded.
        /// </summary>
        public long TotalDecodeBytes { get; init; }

        /// <summary>
        ///     Gets the largest number of values parsed for the document.
        /// </summary>
        public long ParsedValueLimit { get; init; }

        /// <summary>
        ///     Gets the largest decoded size of one object stream.
        /// </summary>
        public long StreamBytes { get; init; }

        /// <summary>
        ///     Gets the largest number of entries one cross-reference section may define.
        /// </summary>
        public int SectionEntries { get; init; }
    }

    /// <summary>
    ///     The decoded object stream bytes allowed and used for one document.
    /// </summary>
    /// <remarks>
    ///     One instance is shared by the store first set up from the file's cross-reference data and the store
    ///     rebuilt by repair when that fails, so the limit covers all the decoding done to open and read one
    ///     document. Decodes are counted when they complete, and a decode starts only while the total is below
    ///     the limit, so the total stays below the limit plus one stream. Not thread-safe, like the store.
    /// </remarks>
    private sealed class DecodeAllowance
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="DecodeAllowance"/> class with nothing used.
        /// </summary>
        /// <param name="limit">The total decoded size after which no further object stream is decoded.</param>
        public DecodeAllowance(long limit)
        {
            Limit = limit;
        }

        /// <summary>
        ///     Gets the total decoded size after which no further object stream is decoded.
        /// </summary>
        public long Limit { get; }

        /// <summary>
        ///     Gets or sets the total decoded size of the object stream decodes completed so far.
        /// </summary>
        public long Used { get; set; }

        /// <summary>
        ///     Checks that another object stream may be decoded.
        /// </summary>
        /// <param name="id">The identifier of the object stream about to be decoded, for the error report.</param>
        /// <exception cref="PdfFormatException">
        ///     Thrown when the decodes completed so far have reached the limit; the document then cannot load
        ///     objects from object streams that are not cached, because it exceeds the library's resource limit.
        /// </exception>
        public void EnsureAvailable(PdfObjectId id)
        {
            if (Used >= Limit)
            {
                throw new PdfFormatException(
                    $"Object stream {id} is not decoded: the document has reached the library's resource limit of " +
                    $"{Limit} bytes of object stream decoding.")
                {
                    Code = PdfErrorCodes.LimitDecodedSize,
                };
            }
        }
    }
}
