using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Parsing;

/// <summary>
///     Rebuilds the cross-reference data of a damaged file by scanning it for objects and trailers.
/// </summary>
/// <remarks>
///     <para>
///         Repair is the fallback when <see cref="CrossReferenceReader"/> fails: the <c>startxref</c> offset is
///         missing or wrong, a table is damaged, or (for a single object) an entry does not point at the expected
///         header. <see cref="Scan"/> walks the file once from start to end, parsing every <c>n g obj</c> header
///         it finds and skipping over each parsed object, so markers inside strings and stream data are not
///         mistaken for objects. A later definition of an object number replaces an earlier one, as an
///         incremental update would. <c>trailer</c> dictionaries and cross-reference stream dictionaries are
///         collected and merged into one trailer.
///     </para>
///     <para>
///         Objects inside object streams cannot be found by scanning bytes. <see cref="AddObjectStreams"/> adds
///         them in a second step through a callback, because opening an object stream may require decryption,
///         which only the object store can do once the trailer is known; this keeps the decryption seam out of
///         the parsing layer.
///     </para>
///     <para>
///         The scan is linear in the file size apart from the parsing of each object, and never throws for
///         damaged content: whatever cannot be parsed is skipped. All members are stateless and thread-safe; the
///         data is only read.
///     </para>
/// </remarks>
internal static class CrossReferenceRepair
{
    /// <summary>
    ///     The <c>obj</c> keyword that ends an object header.
    /// </summary>
    private static readonly byte[] ObjKeyword = "obj"u8.ToArray();

    /// <summary>
    ///     The <c>trailer</c> keyword.
    /// </summary>
    private static readonly byte[] TrailerKeyword = "trailer"u8.ToArray();

    /// <summary>
    ///     The trailer entries carried into the repaired trailer besides <c>/Root</c>.
    /// </summary>
    private static readonly PdfName[] CarriedTrailerKeys = [PdfName.Info, PdfName.ID, PdfName.Encrypt];

    /// <summary>
    ///     Scans a file for objects and trailers and builds a cross-reference table from them.
    /// </summary>
    /// <remarks>
    ///     The trailer is chosen in this order: the newest trailer whose <c>/Root</c> names a scanned catalog;
    ///     otherwise, when object streams exist, the newest trailer whose <c>/Root</c> names an object not found
    ///     directly (it may be compressed); otherwise a trailer pointing at the last catalog found; otherwise the
    ///     newest trailer with any <c>/Root</c>. <c>/Info</c>, <c>/ID</c>, and <c>/Encrypt</c> come from the
    ///     newest trailer that has them, and <c>/Size</c> is one more than the largest object number.
    /// </remarks>
    /// <param name="data">The complete file data.</param>
    /// <returns>
    ///     A repaired table with the direct objects, the merged trailer, no sections, and the object streams found.
    /// </returns>
    /// <exception cref="PdfFormatException">Thrown when the file contains no object at all.</exception>
    public static CrossReferenceTable Scan(ReadOnlyMemory<byte> data)
    {
        var state = new ScanState();
        var span = data.Span;
        var nextObj = -1;
        var nextTrailer = -1;
        var position = 0;
        while (position < span.Length)
        {
            // Find the next obj and trailer keywords, searching again only once the scan has passed them
            if (nextObj != int.MaxValue && nextObj < position)
            {
                nextObj = FindOrEnd(span, ObjKeyword, position);
            }

            if (nextTrailer != int.MaxValue && nextTrailer < position)
            {
                nextTrailer = FindOrEnd(span, TrailerKeyword, position);
            }

            if (nextObj == int.MaxValue && nextTrailer == int.MaxValue)
            {
                break;
            }

            // Handle whichever comes first, continuing after it
            position = nextTrailer < nextObj
                ? ScanTrailer(data, nextTrailer, state)
                : ScanObject(data, nextObj, state);
        }

        if (state.Entries.Count == 0)
        {
            throw new PdfFormatException("The file contains no objects.");
        }

        var trailer = BuildTrailer(state);
        var catalogIds = state.Catalogs.Select(number => new PdfObjectId(number, state.Entries[number].Generation)).ToList();
        return new CrossReferenceTable(
            state.Entries, trailer, [], isRepaired: true, state.ObjectStreams, catalogIds: catalogIds);
    }

    /// <summary>
    ///     Adds the objects inside the object streams found by <see cref="Scan"/>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Each object stream is opened through <paramref name="openObjectStream"/>, which the object store
    ///         implements by loading the stream through <paramref name="table"/> (decrypting it if necessary) and
    ///         constructing an <see cref="ObjectStreamReader"/>. A stream that cannot be opened is skipped. Each
    ///         decoded stream is released before the next is opened; when a catalog must be searched for, the streams
    ///         are opened again one at a time, so repair never holds more than one decoded object stream.
    ///     </para>
    ///     <para>
    ///         The file position decides between versions, as for direct objects: a direct object that appears
    ///         after the object stream wins, otherwise the compressed object replaces it, and a later object
    ///         stream replaces an earlier one. When the trailer's <c>/Root</c> is missing or is not a verified
    ///         catalog of the generation named (a scanned catalog, or a compressed object that is a catalog), the
    ///         last catalog found in the object streams becomes the root.
    ///     </para>
    /// </remarks>
    /// <param name="table">The table produced by <see cref="Scan"/>; must not be null.</param>
    /// <param name="openObjectStream">Opens the object stream with a given identity, or returns <see langword="null"/>.</param>
    /// <returns>A new repaired table that also locates the compressed objects.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static CrossReferenceTable AddObjectStreams(
        CrossReferenceTable table,
        Func<PdfObjectId, ObjectStreamReader?> openObjectStream)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(openObjectStream);

        // Register the compressed objects of every stream that can be opened, in file order; each decoded stream is
        // released before the next is opened, so only one is held at a time
        var entries = new Dictionary<int, CrossReferenceEntry>(table.Entries);
        var opened = new List<PdfObjectId>();
        foreach (var id in table.ObjectStreamIds)
        {
            var reader = TryOpen(openObjectStream, id);
            if (reader is null || !table.Entries.TryGetValue(id.Number, out var streamEntry))
            {
                continue;
            }

            opened.Add(id);
            RegisterCompressedObjects(reader, id, streamEntry, entries);
        }

        // Find a catalog among the compressed objects when the trailer's root is not a verified catalog: the
        // root must be a catalog of the generation named, not merely an object with the right number
        var trailer = ResolveRoot(table, entries, opened, openObjectStream);

        return new CrossReferenceTable(
            entries, trailer, [], isRepaired: true, table.ObjectStreamIds, catalogIds: table.CatalogIds);
    }

    /// <summary>
    ///     Registers the compressed objects of one object stream, except those a later direct object replaces.
    /// </summary>
    /// <param name="reader">The opened object stream.</param>
    /// <param name="id">The identity of the object stream.</param>
    /// <param name="streamEntry">The entry of the object stream, whose file position decides between versions.</param>
    /// <param name="entries">The entries to update; a later stream replaces an earlier one.</param>
    private static void RegisterCompressedObjects(
        ObjectStreamReader reader,
        PdfObjectId id,
        CrossReferenceEntry streamEntry,
        Dictionary<int, CrossReferenceEntry> entries)
    {
        for (var index = 0; index < reader.Count; index++)
        {
            var number = reader.GetObjectNumber(index);
            var keepDirect = number == id.Number ||
                (entries.TryGetValue(number, out var existing) &&
                 existing.Type == CrossReferenceEntryType.InUse &&
                 existing.Offset > streamEntry.Offset);
            if (!keepDirect)
            {
                entries[number] = CrossReferenceEntry.Compressed(id.Number, index);
            }
        }
    }

    /// <summary>
    ///     Chooses the trailer for the repaired table, replacing the root with the last compressed catalog when the
    ///     current root is not a verified catalog.
    /// </summary>
    /// <param name="table">The table produced by <see cref="Scan"/>.</param>
    /// <param name="entries">The entries including the compressed objects.</param>
    /// <param name="opened">The identities of the object streams that could be opened, in file order.</param>
    /// <param name="openObjectStream">Opens the object stream with a given identity, or returns <see langword="null"/>.</param>
    /// <returns>The original trailer, or a copy with the replaced root.</returns>
    private static PdfDictionary ResolveRoot(
        CrossReferenceTable table,
        Dictionary<int, CrossReferenceEntry> entries,
        List<PdfObjectId> opened,
        Func<PdfObjectId, ObjectStreamReader?> openObjectStream)
    {
        var trailer = table.Trailer;
        var currentRoot = trailer.Get(PdfName.Root) as PdfReference;
        if (IsVerifiedDirectCatalog(currentRoot, table, entries))
        {
            return trailer;
        }

        var catalogs = FindCompressedCatalogs(opened, openObjectStream, entries);
        if (catalogs.Count > 0 && (currentRoot is null || !catalogs.Contains(currentRoot.Id)))
        {
            trailer = CopyTrailer(trailer);
            trailer[PdfName.Root] = new PdfReference(catalogs[^1].Number, 0);
        }

        return trailer;
    }

    /// <summary>
    ///     Determines whether a root reference names a direct catalog found by the scan, with the right generation.
    /// </summary>
    /// <param name="root">The trailer's root reference, or <see langword="null"/>.</param>
    /// <param name="table">The scanned table.</param>
    /// <param name="entries">The entries including the compressed objects added so far.</param>
    /// <returns><see langword="true"/> when the root is a scanned catalog that no compressed version replaced.</returns>
    private static bool IsVerifiedDirectCatalog(
        PdfReference? root,
        CrossReferenceTable table,
        Dictionary<int, CrossReferenceEntry> entries) =>
        root is not null &&
        table.CatalogIds.Contains(root.Id) &&
        entries.TryGetValue(root.Id.Number, out var entry) &&
        entry.Type == CrossReferenceEntryType.InUse &&
        entry.Generation == root.Id.Generation;

    /// <summary>
    ///     Finds a keyword as a standalone token, returning <see cref="int.MaxValue"/> when there is none.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="keyword">The keyword.</param>
    /// <param name="position">The position to search from.</param>
    /// <returns>The offset of the keyword, or <see cref="int.MaxValue"/>.</returns>
    private static int FindOrEnd(ReadOnlySpan<byte> span, ReadOnlySpan<byte> keyword, int position)
    {
        var index = Lexer.IndexOfKeyword(span, keyword, position);
        return index < 0 ? int.MaxValue : index;
    }

    /// <summary>
    ///     Parses the dictionary after a <c>trailer</c> keyword and records it.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <param name="keyword">The offset of the <c>trailer</c> keyword.</param>
    /// <param name="state">The scan state to record the trailer in.</param>
    /// <returns>The position to continue scanning from.</returns>
    private static int ScanTrailer(ReadOnlyMemory<byte> data, int keyword, ScanState state)
    {
        var lexer = new Lexer(data, keyword + TrailerKeyword.Length);
        try
        {
            if (new ObjectParser(lexer).ParseObject() is PdfDictionary trailer)
            {
                state.Trailers.Add(trailer);
                return lexer.Position;
            }
        }
        catch (PdfFormatException)
        {
            // A damaged trailer is skipped like any other damage
        }

        return keyword + TrailerKeyword.Length;
    }

    /// <summary>
    ///     Parses the object whose header ends with an <c>obj</c> keyword and records it.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <param name="keyword">The offset of the <c>obj</c> keyword.</param>
    /// <param name="state">The scan state to record the object in.</param>
    /// <returns>The position to continue scanning from: after the object, or after the keyword when it is not one.</returns>
    private static int ScanObject(ReadOnlyMemory<byte> data, int keyword, ScanState state)
    {
        var resume = keyword + ObjKeyword.Length;
        var headerStart = FindHeaderStart(data.Span, keyword);
        if (headerStart < 0)
        {
            return resume;
        }

        IndirectObject parsed;
        try
        {
            parsed = new ObjectParser(new Lexer(data, headerStart)).ParseIndirectObject();
        }
        catch (PdfFormatException)
        {
            // Not a parseable object; keep scanning after the keyword
            return resume;
        }

        // Record the newest location of the object number and classify the object
        state.Entries[parsed.Id.Number] = CrossReferenceEntry.InUse(headerStart, parsed.Id.Generation);
        state.Catalogs.Remove(parsed.Id.Number);
        state.ObjectStreams.RemoveAll(id => id.Number == parsed.Id.Number);
        var dictionary = parsed.Value switch
        {
            PdfStream stream => stream.Dictionary,
            PdfDictionary plain => plain,
            _ => null,
        };
        var type = dictionary?.Get(PdfName.Type) as PdfName;
        if (parsed.Value is PdfStream && type == PdfName.ObjStm)
        {
            state.ObjectStreams.Add(parsed.Id);
        }
        else if (parsed.Value is PdfStream && type == PdfName.XRef)
        {
            state.Trailers.Add(dictionary!);
        }
        else if (parsed.Value is PdfDictionary && type == PdfName.Catalog)
        {
            state.Catalogs.Add(parsed.Id.Number);
        }

        return Math.Max(parsed.EndOffset, resume);
    }

    /// <summary>
    ///     Finds the start of the <c>n g</c> numbers in front of an <c>obj</c> keyword.
    /// </summary>
    /// <remarks>
    ///     Walks backward over optional whitespace, one to five generation digits, at least one whitespace
    ///     byte, and one to ten object-number digits, which must begin at a token boundary.
    /// </remarks>
    /// <param name="span">The data.</param>
    /// <param name="keyword">The offset of the <c>obj</c> keyword.</param>
    /// <returns>The offset of the object number, or -1 when the keyword is not preceded by a header.</returns>
    private static int FindHeaderStart(ReadOnlySpan<byte> span, int keyword)
    {
        var i = SkipBackward(span, keyword - 1, Lexer.IsWhitespace);
        var generationEnd = i;
        i = SkipBackward(span, i, IsDigit);
        if (generationEnd - i is < 1 or > 5)
        {
            return -1;
        }

        var separatorEnd = i;
        i = SkipBackward(span, i, Lexer.IsWhitespace);
        if (separatorEnd == i)
        {
            return -1;
        }

        var numberEnd = i;
        i = SkipBackward(span, i, IsDigit);
        if (numberEnd - i is < 1 or > 10 || (i >= 0 && Lexer.IsRegular(span[i])))
        {
            return -1;
        }

        return i + 1;
    }

    /// <summary>
    ///     Moves backward over bytes of one class.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="index">The offset to start at (moving toward the start of the data).</param>
    /// <param name="predicate">The byte class to skip.</param>
    /// <returns>The offset of the first byte, going backward, outside the class; -1 at the start of the data.</returns>
    private static int SkipBackward(ReadOnlySpan<byte> span, int index, Func<byte, bool> predicate)
    {
        while (index >= 0 && predicate(span[index]))
        {
            index--;
        }

        return index;
    }

    /// <summary>
    ///     Determines whether a byte is an ASCII decimal digit.
    /// </summary>
    /// <param name="value">The byte.</param>
    /// <returns><see langword="true"/> for <c>0</c> to <c>9</c>.</returns>
    private static bool IsDigit(byte value) => value is >= (byte)'0' and <= (byte)'9';

    /// <summary>
    ///     Builds the repaired trailer from the scanned trailers and catalogs.
    /// </summary>
    /// <param name="state">The scan state.</param>
    /// <returns>A new trailer dictionary.</returns>
    private static PdfDictionary BuildTrailer(ScanState state)
    {
        // Choose the root as documented on Scan
        var newestFirst = Enumerable.Reverse(state.Trailers).ToList();
        PdfObject? root = newestFirst
            .Select(trailer => trailer.Get(PdfName.Root))
            .OfType<PdfReference>()
            .FirstOrDefault(reference => state.Catalogs.Contains(reference.Id.Number) &&
                                         state.Entries[reference.Id.Number].Generation == reference.Id.Generation);
        if (root is null && state.ObjectStreams.Count > 0)
        {
            root = newestFirst
                .Select(trailer => trailer.Get(PdfName.Root))
                .OfType<PdfReference>()
                .FirstOrDefault(reference => !state.Entries.ContainsKey(reference.Id.Number));
        }

        if (root is null && state.Catalogs.Count > 0)
        {
            var number = state.Catalogs[^1];
            root = new PdfReference(number, state.Entries[number].Generation);
        }

        root ??= newestFirst.Select(trailer => trailer.Get(PdfName.Root)).FirstOrDefault(value => value is not null);

        // Carry the other trailer entries from the newest trailer that has them
        var result = new PdfDictionary();
        if (root is not null)
        {
            result[PdfName.Root] = root;
        }

        foreach (var key in CarriedTrailerKeys)
        {
            var value = newestFirst.Select(trailer => trailer.Get(key)).FirstOrDefault(item => item is not null);
            if (value is not null)
            {
                result[key] = value;
            }
        }

        result[PdfName.Size] = new PdfInteger(state.Entries.Keys.Max() + 1L);
        return result;
    }

    /// <summary>
    ///     Opens an object stream through the callback, treating any PDF error as "cannot be opened".
    /// </summary>
    /// <param name="openObjectStream">The callback.</param>
    /// <param name="id">The object stream identity.</param>
    /// <returns>The reader, or <see langword="null"/>.</returns>
    private static ObjectStreamReader? TryOpen(Func<PdfObjectId, ObjectStreamReader?> openObjectStream, PdfObjectId id)
    {
        try
        {
            return openObjectStream(id);
        }
        catch (PdfException)
        {
            // A damaged or undecodable object stream is skipped; its objects stay unavailable
            return null;
        }
    }

    /// <summary>
    ///     Finds the catalogs among the objects of the object streams that could be opened, in file order.
    /// </summary>
    /// <remarks>
    ///     The streams are opened again one at a time, so a file with many large object streams never holds more
    ///     than one decoded stream; this search is only needed when the trailer has no verified catalog root. A
    ///     compressed object counts only when it is still the object's newest version.
    /// </remarks>
    /// <param name="ids">The identities of the object streams that could be opened, in file order.</param>
    /// <param name="openObjectStream">Opens the object stream with a given identity, or returns <see langword="null"/>.</param>
    /// <param name="entries">The entries, which say which compressed objects are the newest versions.</param>
    /// <returns>The identities of the catalogs found (generation 0), in file order.</returns>
    private static List<PdfObjectId> FindCompressedCatalogs(
        List<PdfObjectId> ids,
        Func<PdfObjectId, ObjectStreamReader?> openObjectStream,
        Dictionary<int, CrossReferenceEntry> entries)
    {
        var catalogs = new List<PdfObjectId>();
        foreach (var id in ids)
        {
            if (TryOpen(openObjectStream, id) is not { } reader)
            {
                continue;
            }

            for (var index = 0; index < reader.Count; index++)
            {
                var number = reader.GetObjectNumber(index);
                if (!entries.TryGetValue(number, out var entry) || entry != CrossReferenceEntry.Compressed(id.Number, index))
                {
                    continue;
                }

                if (IsCatalogObject(reader, index))
                {
                    catalogs.Add(new PdfObjectId(number, 0));
                }
            }
        }

        return catalogs;
    }

    /// <summary>
    ///     Determines whether a compressed object is a catalog dictionary, treating a damaged object as not a catalog.
    /// </summary>
    /// <param name="reader">The opened object stream.</param>
    /// <param name="index">The index of the object within the stream.</param>
    /// <returns><see langword="true"/> when the object is a dictionary whose <c>/Type</c> is <c>/Catalog</c>.</returns>
    private static bool IsCatalogObject(ObjectStreamReader reader, int index)
    {
        try
        {
            return reader.ReadObject(index) is PdfDictionary dictionary &&
                dictionary.Get(PdfName.Type) is PdfName type && type == PdfName.Catalog;
        }
        catch (PdfFormatException)
        {
            // A damaged compressed object cannot be the catalog
            return false;
        }
    }

    /// <summary>
    ///     Creates a shallow copy of a trailer so that the original table stays unchanged.
    /// </summary>
    /// <param name="trailer">The trailer.</param>
    /// <returns>A new dictionary with the same entries.</returns>
    private static PdfDictionary CopyTrailer(PdfDictionary trailer)
    {
        var copy = new PdfDictionary();
        foreach (var (key, value) in trailer)
        {
            copy[key] = value;
        }

        return copy;
    }

    /// <summary>
    ///     The facts collected while scanning a file.
    /// </summary>
    /// <remarks>
    ///     Owned by a single <see cref="Scan"/> call; not shared between threads.
    /// </remarks>
    private sealed class ScanState
    {
        /// <summary>
        ///     Gets the newest location of each object number.
        /// </summary>
        public Dictionary<int, CrossReferenceEntry> Entries { get; } = [];

        /// <summary>
        ///     Gets the trailer and cross-reference stream dictionaries in file order.
        /// </summary>
        public List<PdfDictionary> Trailers { get; } = [];

        /// <summary>
        ///     Gets the object numbers whose newest definition is a catalog dictionary, in file order.
        /// </summary>
        public List<int> Catalogs { get; } = [];

        /// <summary>
        ///     Gets the object streams found, in file order.
        /// </summary>
        public List<PdfObjectId> ObjectStreams { get; } = [];
    }
}
