namespace DemaConsulting.PdfKit;

/// <summary>
///     Options for opening a document with <see cref="PdfDocument.Open(string, string?, PdfOpenOptions?)"/> and its siblings.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="ValidatePages"/> and <see cref="ShareMemoryStreamBuffer"/> only add work that the plain
///         <c>Open</c> methods leave to the caller (the default options): they never change which files open or how objects are read, so a
///         document opened with them is the same document, and a caller can still call
///         <see cref="PdfDocument.ValidatePages"/> later instead of setting <see cref="ValidatePages"/>.
///     </para>
///     <para>
///         <b>Resource limits.</b> <see cref="MaxParsedValues"/>, <see cref="MaxObjectStreamCacheBytes"/>,
///         <see cref="MaxDecodedObjectStreamBytes"/>, <see cref="MaxObjectStreamBytes"/>, and
///         <see cref="MaxCrossReferenceEntries"/> are the limits on what opening and reading one document may spend
///         on its object model, which keep a small hostile file from using unbounded memory or time. The defaults are
///         the limits of the library, so a document opened without options (or with options that do not set them)
///         behaves exactly as before. A host that accepts large, trusted documents can raise them, and a host that
///         reads untrusted documents can lower them, instead of rejecting files before opening them. Each limit is
///         validated when it is set: a value outside its documented range throws
///         <see cref="ArgumentOutOfRangeException"/> from the <c>init</c> accessor, and the documented maximums are
///         the largest values the library supports (a larger limit would not be safe to honor). A limit that is
///         exceeded is reported as a <see cref="PdfFormatException"/> with a resource-limit message, or, for a
///         cross-reference section that is too large, the damaged table is rebuilt by repair like any unreadable
///         table.
///     </para>
///     <para>
///         The limits apply to the document object model only: the content of a page is limited by the
///         <c>maxBytes</c> parameters and <see cref="PdfInterpreterOptions.MaxContentBytes"/> of the content APIs,
///         and the other readers (forms, optional content, structure, and so on) have their own fixed limits.
///     </para>
///     <para>
///         An immutable record; use <see langword="with"/> to change a copy. <see cref="Default"/> holds the library limits and no extra work.
///     </para>
/// </remarks>
/// <example>
///     Open a file and read every document-level problem at once:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("scan.pdf", password: null, new PdfOpenOptions { ValidatePages = true });
///     foreach (var issue in document.Issues)
///     {
///         Console.WriteLine($"{issue.Kind}: {issue.Message}");
///     }
///     </code>
///     Open a very large valid document by raising the limit on parsed values (each unit is about 50 bytes):
///     <code language="csharp">
///     using var large = PdfDocument.Open("catalog.pdf", password: null, new PdfOpenOptions { MaxParsedValues = 64L * 1024 * 1024 });
///     </code>
/// </example>
public sealed record PdfOpenOptions
{
    /// <summary>
    ///     Gets the default options: the library limits, no page validation, and a copy of every stream.
    /// </summary>
    public static PdfOpenOptions Default { get; } = new();

    /// <summary>
    ///     The largest value of <see cref="MaxParsedValues"/>: 1 Gi (1,073,741,824) units.
    /// </summary>
    private const long MaxParsedValuesLimit = 1L << 30;

    /// <summary>
    ///     The largest value of <see cref="MaxObjectStreamCacheBytes"/>: 16 GiB.
    /// </summary>
    private const long MaxObjectStreamCacheBytesLimit = 1L << 34;

    /// <summary>
    ///     The largest value of <see cref="MaxDecodedObjectStreamBytes"/>: 256 GiB.
    /// </summary>
    private const long MaxDecodedObjectStreamBytesLimit = 1L << 38;

    /// <summary>
    ///     The largest value of <see cref="MaxObjectStreamBytes"/>: 2,000,000,000 bytes, which fits in one array.
    /// </summary>
    private const long MaxObjectStreamBytesLimit = 2_000_000_000;

    /// <summary>
    ///     The largest value of <see cref="MaxCrossReferenceEntries"/>: 64 Mi (67,108,864) entries.
    /// </summary>
    private const int MaxCrossReferenceEntriesLimit = 1 << 26;

    /// <summary>
    ///     The limit on the values parsed for the document.
    /// </summary>
    private long _maxParsedValues = ObjectStore.MaxParsedValues;

    /// <summary>
    ///     The limit on the decoded size of the object streams kept in the cache.
    /// </summary>
    private long _maxObjectStreamCacheBytes = ObjectStore.MaxObjectStreamCacheBytes;

    /// <summary>
    ///     The limit on the total decoded size of all object stream decodes.
    /// </summary>
    private long _maxDecodedObjectStreamBytes = ObjectStore.MaxDecodedObjectStreamBytes;

    /// <summary>
    ///     The limit on the decoded size of one object stream.
    /// </summary>
    private long _maxObjectStreamBytes = ObjectStore.MaxObjectStreamBytes;

    /// <summary>
    ///     The limit on the entries of one cross-reference section.
    /// </summary>
    private int _maxCrossReferenceEntries = ObjectStore.MaxCrossReferenceEntries;

    /// <summary>
    ///     Gets a value indicating whether to build the page list and check the <c>/Contents</c> of every page right
    ///     after opening, as <see cref="PdfDocument.ValidatePages"/> does, so that <see cref="PdfDocument.Issues"/>
    ///     is complete as soon as the document is opened. The default is <see langword="false"/>.
    /// </summary>
    /// <remarks>
    ///     Validation visits every page object and its content entries (not the content data), so it costs time
    ///     proportional to the page count; it never throws for damage.
    /// </remarks>
    public bool ValidatePages { get; init; }

    /// <summary>
    ///     Gets a value indicating whether opening a <see cref="MemoryStream"/> reads its buffer in place instead of
    ///     copying it. The default is <see langword="false"/>.
    /// </summary>
    /// <remarks>
    ///     Only <c>Open</c> with a <see cref="Stream"/> uses this option; the other <c>Open</c> methods
    ///     already read their data without a further copy. With <see langword="true"/> the caller must not modify
    ///     the stream's buffer for as long as the document is in use (see
    ///     <see cref="PdfDocument.Open(Stream, string?, PdfOpenOptions?)"/>).
    /// </remarks>
    public bool ShareMemoryStreamBuffer { get; init; }

    /// <summary>
    ///     Gets the limit on the number of values the document's objects may hold in memory, in units of about 50
    ///     bytes each. The default is 16,777,216 (16 Mi, roughly 0.8 GiB of parsed objects); the valid range is 1 to
    ///     1,073,741,824 (1 Gi).
    /// </summary>
    /// <remarks>
    ///     Every value parsed is charged to one budget for the document: a number costs one unit, a name or string
    ///     more, and the values of every object that stays cached and the header entries of every cached object
    ///     stream stay charged (a failed load, and an evicted object stream's header, return theirs). Parsing beyond
    ///     the budget throws <see cref="PdfFormatException"/>. A document with millions of ordinary objects stays
    ///     well within the default (about 300,000 typical page or annotation dictionaries, or a million objects of
    ///     16 numbers each, fit); raise it for documents with many more, and lower it to bound the memory a hostile
    ///     file can make the library spend. The limit also bounds what a compressed object stream can expand to.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set outside 1 to 1,073,741,824.</exception>
    public long MaxParsedValues
    {
        get => _maxParsedValues;
        init => _maxParsedValues = CheckRange(value, 1, MaxParsedValuesLimit);
    }

    /// <summary>
    ///     Gets the limit on the total decoded size, in bytes, of the object streams that are kept decoded in memory
    ///     at one time. The default is 536,870,912 (512 MiB); the valid range is 0 to 17,179,869,184 (16 GiB).
    /// </summary>
    /// <remarks>
    ///     The decoded object streams are kept in a least-recently-used cache so that objects read in sequence from
    ///     one stream decode it once; the least recently used streams are evicted until a new one fits. A stream larger
    ///     than the whole cache is used for one load and released, so 0 keeps nothing and decodes a stream again for
    ///     every object read from it. A larger cache costs memory and saves decoding work for documents whose objects
    ///     are spread over many large object streams.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set outside 0 to 17,179,869,184.</exception>
    public long MaxObjectStreamCacheBytes
    {
        get => _maxObjectStreamCacheBytes;
        init => _maxObjectStreamCacheBytes = CheckRange(value, 0, MaxObjectStreamCacheBytesLimit);
    }

    /// <summary>
    ///     Gets the limit on the total decoded size, in bytes, of all the object stream decodes over the life of the
    ///     document. The default is 4,294,967,296 (4 GiB); the valid range is 0 to 274,877,906,944 (256 GiB).
    /// </summary>
    /// <remarks>
    ///     An object stream evicted from the cache is decoded again when an object in it is needed later, so a hostile
    ///     file whose objects alternate between large object streams could otherwise make every load decode hundreds
    ///     of megabytes without end. When the total decoded so far has reached the limit, no further object stream is
    ///     decoded and the loads that need one throw <see cref="PdfFormatException"/>. Well-formed documents decode
    ///     each object stream once, so their total is the size of their object streams; a document with more than 4 GiB
    ///     of decoded object streams needs a higher limit.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set outside 0 to 274,877,906,944.</exception>
    public long MaxDecodedObjectStreamBytes
    {
        get => _maxDecodedObjectStreamBytes;
        init => _maxDecodedObjectStreamBytes = CheckRange(value, 0, MaxDecodedObjectStreamBytesLimit);
    }

    /// <summary>
    ///     Gets the limit on the decoded size, in bytes, of a single object stream. The default is 536,870,912
    ///     (512 MiB); the valid range is 1 to 2,000,000,000.
    /// </summary>
    /// <remarks>
    ///     A stream that decodes to more is refused before its output is allocated, and the objects in it cannot be
    ///     loaded. The decoded data of a stream is held in one array, which is why the maximum is below 2 GiB.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set outside 1 to 2,000,000,000.</exception>
    public long MaxObjectStreamBytes
    {
        get => _maxObjectStreamBytes;
        init => _maxObjectStreamBytes = CheckRange(value, 1, MaxObjectStreamBytesLimit);
    }

    /// <summary>
    ///     Gets the limit on the number of entries one cross-reference section (a classic table or a cross-reference
    ///     stream) may define. The default is 8,388,608 (the 8,388,607 indirect objects of the PDF 1.7
    ///     implementation limits, rounded up); the valid range is 1 to 67,108,864 (64 Mi).
    /// </summary>
    /// <remarks>
    ///     A cross-reference stream can declare billions of tiny entries in a few compressed bytes. A section that
    ///     defines more entries than the limit cannot be read, so the document is repaired by scanning the file for
    ///     its objects (see <see cref="PdfDocument.IsRepaired"/>); a document with more objects than the default
    ///     needs a higher limit to be opened from its own cross-reference data.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set outside 1 to 67,108,864.</exception>
    public int MaxCrossReferenceEntries
    {
        get => _maxCrossReferenceEntries;
        init => _maxCrossReferenceEntries = (int)CheckRange(value, 1, MaxCrossReferenceEntriesLimit);
    }

    /// <summary>
    ///     Gets the resource limits of these options for the object store.
    /// </summary>
    /// <returns>The limits.</returns>
    internal ObjectStore.Limits GetLimits() => new()
    {
        ParsedValueLimit = _maxParsedValues,
        CacheBytes = _maxObjectStreamCacheBytes,
        TotalDecodeBytes = _maxDecodedObjectStreamBytes,
        StreamBytes = _maxObjectStreamBytes,
        SectionEntries = _maxCrossReferenceEntries,
    };

    /// <summary>
    ///     Checks that a limit is in its documented range.
    /// </summary>
    /// <param name="value">The value being set.</param>
    /// <param name="minimum">The smallest valid value.</param>
    /// <param name="maximum">The largest valid value.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is below the minimum or above the maximum.</exception>
    private static long CheckRange(long value, long minimum, long maximum) =>
        value >= minimum && value <= maximum
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(value),
                value,
                $"The limit must be from {minimum} to {maximum}.");
}
