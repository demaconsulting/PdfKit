using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Parsing;

/// <summary>
///     Rebuilds the cross-reference data of a damaged file by scanning it for objects and trailers.
/// </summary>
/// <remarks>
///     <para>
///         Repair is the fallback when <see cref="CrossReferenceReader"/> fails: the <c>startxref</c> offset is
///         missing or wrong, a table is damaged, or (for a single object) an entry does not point at the expected
///         header. <see cref="Scan(ReadOnlyMemory{byte})"/> walks the file once from start to end, parsing every <c>n g obj</c> header
///         it finds and skipping over each parsed object, so markers inside strings and stream data are not
///         mistaken for objects. Between objects the scan reads the file as tokens: comments, names, and
///         balanced strings are skipped whole, and a header must begin at a token of its own and is read
///         forward (a comment may separate its parts), so decoy text such as <c>/3 0 obj</c> or
///         <c>% 3 0 obj</c> is never taken for an object. A later definition of an object number replaces an
///         earlier one, as an incremental update would, and is recorded as a repair note. A generation number that
///         is out of range (above 65535, or too large for a number, up to
///         <see cref="ObjectParser.MaxLenientGenerationDigits"/> digits) does not hide the object: it is read as
///         generation 0, which is what a reference to the object names, and each such object is recorded
///         (<see cref="CrossReferenceTable.ClampedGenerations"/>).
///         <c>trailer</c> dictionaries and cross-reference stream dictionaries are collected and merged into
///         one trailer.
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
    ///     The maximum number of bytes a string between objects may span to be skipped as one token: 4,096.
    /// </summary>
    /// <remarks>
    ///     A string whose closing delimiter is not found within this window is treated as a plain byte, so stray
    ///     binary noise cannot swallow the objects after it.
    /// </remarks>
    private const int MaxGapStringBytes = 4096;

    /// <summary>
    ///     The number of bytes of failed string look-ahead a scan may spend regardless of the file size: 1 MiB.
    /// </summary>
    private const long MinLookaheadBudget = 1024 * 1024;

    /// <summary>
    ///     The number of bytes of failed string look-ahead a scan may spend for each byte of the file: 2.
    /// </summary>
    private const int LookaheadBudgetPerByte = 2;

    /// <summary>
    ///     The maximum number of replaced-object repair notes kept before the rest are summarized: 100.
    /// </summary>
    private const int MaxRepairNotes = 100;

    /// <summary>
    ///     The maximum number of digits of an object number: 10.
    /// </summary>
    private const int MaxNumberDigits = 10;

    /// <summary>
    ///     Scans a file for objects and trailers and builds a cross-reference table from them.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The trailer is chosen in this order: the newest trailer whose <c>/Root</c> names a scanned catalog;
    ///         otherwise, when object streams exist, the newest trailer whose <c>/Root</c> names an object not
    ///         found directly (it may be compressed); otherwise a trailer pointing at the last catalog found;
    ///         otherwise the newest trailer with any <c>/Root</c>. The trailer that supplied <c>/Root</c> is the
    ///         anchor trailer (the newest trailer when no trailer names the root). <c>/Encrypt</c> is taken from
    ///         the anchor trailer only, never from an older one, because a plain file must not be decrypted with
    ///         the settings of an earlier revision. <c>/ID</c> comes from the anchor trailer only (an <c>/ID</c>
    ///         describes the revision whose trailer carries it, and a foreign one would derive a wrong key for an
    ///         encrypted anchor). <c>/Info</c> comes from the anchor, else from the newest trailer that has it.
    ///         <c>/Size</c> is one more than the largest object number.
    ///     </para>
    ///     <para>
    ///         Between objects the scan skips comments, names, and strings (see <see cref="MaxGapStringBytes"/>),
    ///         and a header is accepted only at the start of a token, so decoy header text is ignored.
    ///     </para>
    /// </remarks>
    /// <param name="data">The complete file data.</param>
    /// <returns>
    ///     A repaired table with the direct objects, the merged trailer, no sections, and the object streams found.
    /// </returns>
    /// <exception cref="PdfFormatException">Thrown when the file contains no object at all.</exception>
    public static CrossReferenceTable Scan(ReadOnlyMemory<byte> data) => Scan(data, out _);

    /// <summary>
    ///     Scans a file for objects and trailers as <see cref="Scan(ReadOnlyMemory{byte})"/> does, and reports the
    ///     bytes read by string look-ahead scans that did not find a string.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         An opening parenthesis whose partner is not found within <see cref="MaxGapStringBytes"/> bytes is
    ///         read as a plain byte, but finding that out costs a look-ahead of up to that many bytes, and a run of
    ///         such parentheses (<c>((((…</c> or <c>(a(a(a…</c>) would multiply the cost by the length of the run.
    ///         The bytes of look-ahead scans that fail are therefore charged to a budget of
    ///         <see cref="MinLookaheadBudget"/> plus <see cref="LookaheadBudgetPerByte"/> bytes per byte of the
    ///         file; once it is spent, a parenthesis is a plain byte at once. A string that closes costs nothing
    ///         against the budget, because its bytes are skipped. The scan work is thus bounded by a constant
    ///         multiple of the file size.
    ///     </para>
    /// </remarks>
    /// <param name="data">The complete file data.</param>
    /// <param name="failedLookaheadBytes">Receives the bytes read by look-ahead scans that did not find a string.</param>
    /// <returns>The repaired table.</returns>
    /// <exception cref="PdfFormatException">Thrown when the file contains no object at all.</exception>
    internal static CrossReferenceTable Scan(ReadOnlyMemory<byte> data, out long failedLookaheadBytes)
    {
        var state = new ScanState
        {
            LookaheadBudget = MinLookaheadBudget + ((long)data.Length * LookaheadBudgetPerByte),
        };
        var position = 0;
        while (position < data.Length)
        {
            position = ScanGap(data, position, state);
        }

        failedLookaheadBytes = state.FailedLookaheadBytes;
        if (state.Entries.Count == 0)
        {
            throw new PdfFormatException("The file contains no objects.") { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        var trailer = BuildTrailer(state, out var encryptConflict);
        var catalogIds = state.Catalogs.Select(number => new PdfObjectId(number, state.Entries[number].Generation)).ToList();
        var pageRootIds = state.PageRoots.Select(number => new PdfObjectId(number, state.Entries[number].Generation)).ToList();
        var declaredRoot = Enumerable.Reverse(state.Trailers).Select(item => item.Get(PdfNames.Root)).FirstOrDefault(value => value is not null);
        return new CrossReferenceTable(
            state.Entries,
            trailer,
            [],
            state.ObjectStreams,
            catalogIds: catalogIds,
            repair: new CrossReferenceTable.RepairDetails(
                state.GetNotes(),
                state.GetReplacements(),
                state.UnrecordedReplacements,
                encryptConflict,
                state.GetClampedGenerations(),
                state.UnrecordedClamps,
                pageRootIds,
                declaredRoot));
    }

    /// <summary>
    ///     Adds the objects inside the object streams found by <see cref="Scan(ReadOnlyMemory{byte})"/>.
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
    /// <param name="table">The table produced by <see cref="Scan(ReadOnlyMemory{byte})"/>; must not be null.</param>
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
            entries,
            trailer,
            [],
            table.ObjectStreamIds,
            catalogIds: table.CatalogIds,
            repair: new CrossReferenceTable.RepairDetails(
                table.RepairNotes,
                table.RepairReplacements,
                table.UnrecordedReplacements,
                table.HasConflictingEncrypt,
                table.ClampedGenerations,
                table.UnrecordedClampedGenerations,
                table.PageRootIds,
                table.DeclaredRoot));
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
    /// <param name="table">The table produced by <see cref="Scan(ReadOnlyMemory{byte})"/>.</param>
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
        var currentRoot = trailer.Get(PdfNames.Root) as PdfReference;
        if (IsVerifiedDirectCatalog(currentRoot, table, entries))
        {
            return trailer;
        }

        var catalogs = FindCompressedCatalogs(opened, openObjectStream, entries);
        if (catalogs.Count > 0 && (currentRoot is null || !catalogs.Contains(currentRoot.Id)))
        {
            trailer = CopyTrailer(trailer);
            trailer[PdfNames.Root] = new PdfReference(catalogs[^1].Number, 0);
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
    ///     Reads one token (or a run of whitespace) of the file between objects and acts on it.
    /// </summary>
    /// <remarks>
    ///     Whitespace, comments, names, and strings are skipped whole; a run of regular bytes that is the word
    ///     <c>trailer</c> starts a trailer, and a run of one to ten digits is a candidate object number.
    /// </remarks>
    /// <param name="data">The file data.</param>
    /// <param name="position">The position of the next unread byte; must be inside the data.</param>
    /// <param name="state">The scan state to record objects and trailers in.</param>
    /// <returns>The position to continue scanning from, always beyond <paramref name="position"/>.</returns>
    private static int ScanGap(ReadOnlyMemory<byte> data, int position, ScanState state)
    {
        var span = data.Span;
        var value = span[position];
        if (Lexer.IsWhitespace(value))
        {
            while (position < span.Length && Lexer.IsWhitespace(span[position]))
            {
                position++;
            }

            return position;
        }

        switch (value)
        {
            case (byte)'%':
                return SkipComment(span, position);
            case (byte)'/':
                return SkipRegular(span, position + 1);
            case (byte)'(':
                return SkipLiteralString(span, position, state);
            case (byte)'<':
                return position + 1 < span.Length && span[position + 1] == (byte)'<'
                    ? position + 2
                    : SkipHexString(span, position);
            default:
                break;
        }

        if (Lexer.IsDelimiter(value))
        {
            return position + 1;
        }

        // A run of regular bytes: the trailer keyword, a candidate object number, or anything else
        var end = SkipRegular(span, position);
        var run = span[position..end];
        if (run.SequenceEqual(TrailerKeyword))
        {
            return ScanTrailer(data, position, state);
        }

        return run.Length <= MaxNumberDigits && SkipDigits(span, position, end) == end
            ? ScanHeader(data, position, end, state)
            : end;
    }

    /// <summary>
    ///     Skips a comment, up to but not including its end-of-line marker.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="position">The position of the <c>%</c>.</param>
    /// <returns>The position of the CR or LF, or the end of the data.</returns>
    private static int SkipComment(ReadOnlySpan<byte> span, int position)
    {
        var end = span[position..].IndexOfAny((byte)'\r', (byte)'\n');
        return end < 0 ? span.Length : position + end;
    }

    /// <summary>
    ///     Moves forward over regular bytes.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="position">The position to start at.</param>
    /// <returns>The offset of the first byte that is not regular, or the end of the data.</returns>
    private static int SkipRegular(ReadOnlySpan<byte> span, int position)
    {
        while (position < span.Length && Lexer.IsRegular(span[position]))
        {
            position++;
        }

        return position;
    }

    /// <summary>
    ///     Moves forward over ASCII digits.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="position">The position to start at.</param>
    /// <param name="limit">The offset to stop at.</param>
    /// <returns>The offset of the first non-digit, or <paramref name="limit"/>.</returns>
    private static int SkipDigits(ReadOnlySpan<byte> span, int position, int limit)
    {
        while (position < limit && span[position] is >= (byte)'0' and <= (byte)'9')
        {
            position++;
        }

        return position;
    }

    /// <summary>
    ///     Moves forward over whitespace and comments.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="position">The position to start at.</param>
    /// <returns>The offset of the first byte that is neither whitespace nor part of a comment.</returns>
    private static int SkipSeparators(ReadOnlySpan<byte> span, int position)
    {
        while (position < span.Length)
        {
            if (Lexer.IsWhitespace(span[position]))
            {
                position++;
            }
            else if (span[position] == (byte)'%')
            {
                position = SkipComment(span, position);
            }
            else
            {
                break;
            }
        }

        return position;
    }

    /// <summary>
    ///     Skips a balanced literal string that closes within <see cref="MaxGapStringBytes"/> bytes.
    /// </summary>
    /// <remarks>
    ///     A literal string may contain unescaped line breaks, nested balanced parentheses, and backslash escapes,
    ///     so a multi-line string between objects is skipped whole and cannot expose a decoy header. The search is
    ///     bounded, and a string holding a control byte other than tab, line feed, form feed, or carriage return is
    ///     not text: stray noise (an opening parenthesis whose partner is missing, lies beyond the bound, or is
    ///     separated from it by binary bytes) is treated as a plain byte, so the objects after it stay visible.
    ///     The bytes read by a look-ahead that fails are charged to the scan's budget (see
    ///     <see cref="Scan(ReadOnlyMemory{byte}, out long)"/>), so that a long run of unclosed parentheses costs time
    ///     linear in the file size.
    /// </remarks>
    /// <param name="span">The data.</param>
    /// <param name="start">The position of the opening parenthesis.</param>
    /// <param name="state">The scan state holding the look-ahead budget.</param>
    /// <returns>The position after the closing parenthesis, or after the opening one when the string does not close.</returns>
    private static int SkipLiteralString(ReadOnlySpan<byte> span, int start, ScanState state)
    {
        if (state.LookaheadBudget <= 0)
        {
            return start + 1;
        }

        var limit = (int)Math.Min(span.Length, (long)start + MaxGapStringBytes);
        var depth = 0;
        var i = start;
        while (i < limit)
        {
            var value = span[i++];
            if (value == (byte)'\\')
            {
                i++;
            }
            else if (value == (byte)'(')
            {
                depth++;
            }
            else if (value == (byte)')' && --depth == 0)
            {
                return i;
            }
            else if (value < 0x20 && !Lexer.IsWhitespace(value))
            {
                break;
            }
        }

        state.ChargeLookahead(i - start);
        return start + 1;
    }

    /// <summary>
    ///     Skips a hexadecimal string that closes within <see cref="MaxGapStringBytes"/> bytes.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="start">The position of the <c>&lt;</c>.</param>
    /// <returns>
    ///     The position after the closing <c>&gt;</c>, or after the <c>&lt;</c> when it does not start a hexadecimal
    ///     string.
    /// </returns>
    private static int SkipHexString(ReadOnlySpan<byte> span, int start)
    {
        var limit = (int)Math.Min(span.Length, (long)start + MaxGapStringBytes);
        for (var i = start + 1; i < limit; i++)
        {
            var value = span[i];
            if (value == (byte)'>')
            {
                return i + 1;
            }

            if (!(Lexer.IsWhitespace(value) || Uri.IsHexDigit((char)value)))
            {
                break;
            }
        }

        return start + 1;
    }

    /// <summary>
    ///     Reads an <c>n g obj</c> header forward from a candidate object number and, when it is one, parses the object.
    /// </summary>
    /// <remarks>
    ///     A comment may separate the parts of the header, as the lexer allows. A candidate that is not a header is
    ///     skipped over its number only, so the following tokens are still examined.
    /// </remarks>
    /// <param name="data">The file data.</param>
    /// <param name="numberStart">The offset of the candidate object number.</param>
    /// <param name="numberEnd">The offset just after the number's digits.</param>
    /// <param name="state">The scan state to record the object in.</param>
    /// <returns>The position to continue scanning from.</returns>
    private static int ScanHeader(ReadOnlyMemory<byte> data, int numberStart, int numberEnd, ScanState state)
    {
        var span = data.Span;
        var generationStart = SkipSeparators(span, numberEnd);
        if (generationStart == numberEnd)
        {
            return numberEnd;
        }

        var generationEnd = SkipDigits(span, generationStart, span.Length);
        if (generationEnd - generationStart is < 1 or > ObjectParser.MaxLenientGenerationDigits ||
            (generationEnd < span.Length && Lexer.IsRegular(span[generationEnd])))
        {
            return numberEnd;
        }

        var keyword = SkipSeparators(span, generationEnd);
        var keywordEnd = keyword + ObjKeyword.Length;
        if (keyword == generationEnd ||
            keywordEnd > span.Length ||
            !span[keyword..keywordEnd].SequenceEqual(ObjKeyword) ||
            (keywordEnd < span.Length && Lexer.IsRegular(span[keywordEnd])))
        {
            return numberEnd;
        }

        return ScanObject(data, numberStart, keywordEnd, state);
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
    ///     Parses the object whose header has just been recognized and records it.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <param name="headerStart">The offset of the object number.</param>
    /// <param name="resume">The offset just after the <c>obj</c> keyword.</param>
    /// <param name="state">The scan state to record the object in.</param>
    /// <returns>The position to continue scanning from: after the object, or after the keyword when it is not one.</returns>
    private static int ScanObject(ReadOnlyMemory<byte> data, int headerStart, int resume, ScanState state)
    {
        IndirectObject parsed;
        try
        {
            parsed = new ObjectParser(new Lexer(data, headerStart)).ParseIndirectObject(lenientGeneration: true);
        }
        catch (PdfFormatException)
        {
            // Not a parseable object; keep scanning after the keyword
            return resume;
        }

        // Record the newest location of the object number and classify the object
        if (state.Entries.TryGetValue(parsed.Id.Number, out var replaced))
        {
            state.NoteReplacement(parsed.Id, replaced.Offset, headerStart);
        }

        if (parsed.WrittenGeneration is { } written)
        {
            state.NoteClampedGeneration(parsed.Id, headerStart, written);
        }

        state.Entries[parsed.Id.Number] = CrossReferenceEntry.InUse(headerStart, parsed.Id.Generation);
        state.Catalogs.Remove(parsed.Id.Number);
        state.PageRoots.Remove(parsed.Id.Number);
        state.ObjectStreams.RemoveAll(id => id.Number == parsed.Id.Number);
        var dictionary = parsed.Value switch
        {
            PdfStream stream => stream.Dictionary,
            PdfDictionary plain => plain,
            _ => null,
        };
        var type = dictionary?.Get(PdfNames.Type) as PdfName;
        if (parsed.Value is PdfStream && type == PdfNames.ObjStm)
        {
            state.ObjectStreams.Add(parsed.Id);
        }
        else if (parsed.Value is PdfStream && type == PdfNames.XRef)
        {
            state.Trailers.Add(dictionary!);
        }
        else if (parsed.Value is PdfDictionary && type == PdfNames.Catalog)
        {
            state.Catalogs.Add(parsed.Id.Number);
        }
        else if (parsed.Value is PdfDictionary && type == PdfNames.Pages && !dictionary!.ContainsKey(PdfNames.Parent))
        {
            state.PageRoots.Add(parsed.Id.Number);
        }

        return Math.Max(parsed.EndOffset, resume);
    }

    /// <summary>
    ///     Builds the repaired trailer from the scanned trailers and catalogs.
    /// </summary>
    /// <remarks>
    ///     The root is chosen, and the anchor trailer determined, as documented on <see cref="Scan(ReadOnlyMemory{byte})"/>;
    ///     the anchor decides where <c>/Encrypt</c>, <c>/ID</c>, and <c>/Info</c> come from.
    /// </remarks>
    /// <param name="state">The scan state.</param>
    /// <param name="encryptConflict">
    ///     Receives <see langword="true"/> when another trailer naming the same root disagrees with the anchor on
    ///     <c>/Encrypt</c>.
    /// </param>
    /// <returns>A new trailer dictionary.</returns>
    private static PdfDictionary BuildTrailer(ScanState state, out bool encryptConflict)
    {
        // Choose the root as documented on Scan, remembering the trailer that supplied it
        var newestFirst = Enumerable.Reverse(state.Trailers).ToList();
        var (root, anchor) = ChooseRoot(state, newestFirst);
        anchor ??= newestFirst.FirstOrDefault();
        encryptConflict = HasEncryptConflict(newestFirst, anchor, root);

        var result = new PdfDictionary();
        if (root is not null)
        {
            result[PdfNames.Root] = root;
        }

        // Encrypt and ID only from the anchor trailer: an older revision's encryption must never be applied to a
        // plain file, and an ID describes the revision whose trailer carries it
        var encrypt = anchor?.Get(PdfNames.Encrypt);
        var id = anchor?.Get(PdfNames.ID);

        var info = anchor?.Get(PdfNames.Info) ?? NewestValue(newestFirst, PdfNames.Info);
        foreach (var (key, value) in new[] { (PdfNames.Info, info), (PdfNames.ID, id), (PdfNames.Encrypt, encrypt) })
        {
            if (value is not null)
            {
                result[key] = value;
            }
        }

        result[PdfNames.Size] = new PdfInteger(state.Entries.Keys.Max() + 1L);
        return result;
    }

    /// <summary>
    ///     Chooses the root of the repaired trailer and the trailer that supplied it.
    /// </summary>
    /// <param name="state">The scan state.</param>
    /// <param name="newestFirst">The trailers, newest first.</param>
    /// <returns>The root and its trailer; the trailer is <see langword="null"/> when no trailer named the root.</returns>
    private static (PdfObject? Root, PdfDictionary? Anchor) ChooseRoot(ScanState state, List<PdfDictionary> newestFirst)
    {
        // The newest trailer naming a scanned catalog of the generation given
        foreach (var trailer in newestFirst)
        {
            if (trailer.Get(PdfNames.Root) is PdfReference reference &&
                state.Catalogs.Contains(reference.Id.Number) &&
                state.Entries[reference.Id.Number].Generation == reference.Id.Generation)
            {
                return (reference, trailer);
            }
        }

        // With object streams, the newest trailer naming an object that is not a direct object (it may be compressed)
        if (state.ObjectStreams.Count > 0)
        {
            foreach (var trailer in newestFirst)
            {
                if (trailer.Get(PdfNames.Root) is PdfReference reference && !state.Entries.ContainsKey(reference.Id.Number))
                {
                    return (reference, trailer);
                }
            }
        }

        // The last catalog found, which no trailer names
        if (state.Catalogs.Count > 0)
        {
            var number = state.Catalogs[^1];
            return (new PdfReference(number, state.Entries[number].Generation), null);
        }

        // Otherwise the newest trailer with any root
        foreach (var trailer in newestFirst)
        {
            if (trailer.Get(PdfNames.Root) is { } any)
            {
                return (any, trailer);
            }
        }

        return (null, null);
    }

    /// <summary>
    ///     Determines whether another trailer that names the same root disagrees with the anchor trailer on
    ///     <c>/Encrypt</c>: it has one and the anchor has none, the reverse, or both name different objects.
    /// </summary>
    /// <param name="newestFirst">The trailers, newest first.</param>
    /// <param name="anchor">The anchor trailer, or <see langword="null"/> when there is no trailer.</param>
    /// <param name="root">The chosen root.</param>
    /// <returns><see langword="true"/> when the trailers disagree.</returns>
    private static bool HasEncryptConflict(List<PdfDictionary> newestFirst, PdfDictionary? anchor, PdfObject? root)
    {
        if (anchor is null || root is not PdfReference rootReference)
        {
            return false;
        }

        var encrypt = anchor.Get(PdfNames.Encrypt);
        return newestFirst.Any(trailer =>
            !ReferenceEquals(trailer, anchor) &&
            trailer.Get(PdfNames.Root) is PdfReference other &&
            other.Id == rootReference.Id &&
            !SameEncrypt(encrypt, trailer.Get(PdfNames.Encrypt)));
    }

    /// <summary>
    ///     Determines whether two <c>/Encrypt</c> values (each possibly absent) amount to the same setting.
    /// </summary>
    /// <param name="left">The first value, or <see langword="null"/>.</param>
    /// <param name="right">The second value, or <see langword="null"/>.</param>
    /// <returns>
    ///     <see langword="true"/> when both are absent, or both are present and, if both are references, name the
    ///     same object.
    /// </returns>
    internal static bool SameEncrypt(PdfObject? left, PdfObject? right) =>
        left is null || right is null
            ? left is null && right is null
            : left is not PdfReference a || right is not PdfReference b || a.Id == b.Id;

    /// <summary>
    ///     Gets the value of a key from the newest trailer that has it.
    /// </summary>
    /// <param name="newestFirst">The trailers, newest first.</param>
    /// <param name="key">The key.</param>
    /// <returns>The value, or <see langword="null"/>.</returns>
    private static PdfObject? NewestValue(List<PdfDictionary> newestFirst, PdfName key) =>
        newestFirst.Select(trailer => trailer.Get(key)).FirstOrDefault(value => value is not null);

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
                dictionary.Get(PdfNames.Type) is PdfName type && type == PdfNames.Catalog;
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
    ///     Owned by a single <see cref="Scan(ReadOnlyMemory{byte})"/> call; not shared between threads.
    /// </remarks>
    private sealed class ScanState
    {
        /// <summary>
        ///     The notes recorded so far, at most <see cref="MaxRepairNotes"/>.
        /// </summary>
        private readonly List<string> _notes = [];

        /// <summary>
        ///     The structured replacements recorded so far, at most <see cref="MaxRepairNotes"/>, in the same order
        ///     as the replacement notes.
        /// </summary>
        private readonly List<RepairReplacement> _records = [];

        /// <summary>
        ///     The number of replacements seen, including those beyond the note cap.
        /// </summary>
        private int _replacements;

        /// <summary>
        ///     The objects whose generation number was read as 0 recorded so far, at most <see cref="MaxRepairNotes"/>.
        /// </summary>
        private readonly List<CrossReferenceTable.ClampedGeneration> _clampRecords = [];

        /// <summary>
        ///     The number of clamped generation numbers seen, including those beyond the cap.
        /// </summary>
        private int _clamps;

        /// <summary>
        ///     Gets or sets the bytes of failed string look-ahead that may still be spent.
        /// </summary>
        public long LookaheadBudget { get; set; }

        /// <summary>
        ///     Gets the bytes read so far by string look-ahead scans that did not find a string.
        /// </summary>
        public long FailedLookaheadBytes { get; private set; }

        /// <summary>
        ///     Charges the bytes read by a failed string look-ahead to the budget.
        /// </summary>
        /// <param name="bytes">The number of bytes read.</param>
        public void ChargeLookahead(long bytes)
        {
            LookaheadBudget -= bytes;
            FailedLookaheadBytes += bytes;
        }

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
        ///     Gets the object numbers whose newest definition is a page tree node without a <c>/Parent</c> (the top of
        ///     a page tree), in file order.
        /// </summary>
        public List<int> PageRoots { get; } = [];

        /// <summary>
        ///     Gets the object streams found, in file order.
        /// </summary>
        public List<PdfObjectId> ObjectStreams { get; } = [];

        /// <summary>
        ///     Records that a later definition replaced an earlier one of the same object number.
        /// </summary>
        /// <param name="id">The identity of the replacing definition.</param>
        /// <param name="earlier">The offset of the replaced definition.</param>
        /// <param name="later">The offset of the replacing definition.</param>
        public void NoteReplacement(PdfObjectId id, long earlier, long later)
        {
            _replacements++;
            if (_notes.Count < MaxRepairNotes)
            {
                _notes.Add($"Object {id.Number} at offset {earlier} was defined again at offset {later}; the later definition replaces it.");
                _records.Add(new RepairReplacement(id, earlier, later));
            }
        }

        /// <summary>
        ///     Records that an object's out-of-range generation number was read as 0.
        /// </summary>
        /// <param name="id">The identity of the object, with generation 0.</param>
        /// <param name="offset">The offset of the object header.</param>
        /// <param name="written">The generation number as written.</param>
        public void NoteClampedGeneration(PdfObjectId id, long offset, string written)
        {
            _clamps++;
            if (_clampRecords.Count < MaxRepairNotes)
            {
                _clampRecords.Add(new CrossReferenceTable.ClampedGeneration(id, offset, written));
            }
        }

        /// <summary>
        ///     Gets the clamped generations recorded, in file order, without those beyond the cap.
        /// </summary>
        /// <returns>The recorded clamps.</returns>
        public List<CrossReferenceTable.ClampedGeneration> GetClampedGenerations() => [.. _clampRecords];

        /// <summary>
        ///     Gets the number of clamps seen beyond those recorded.
        /// </summary>
        public int UnrecordedClamps => _clamps - _clampRecords.Count;

        /// <summary>
        ///     Gets the structured replacements recorded, in file order, without those beyond the cap.
        /// </summary>
        /// <returns>The recorded replacements.</returns>
        public List<RepairReplacement> GetReplacements() => [.. _records];

        /// <summary>
        ///     Gets the number of replacements seen beyond those recorded.
        /// </summary>
        public int UnrecordedReplacements => _replacements - _records.Count;

        /// <summary>
        ///     Gets the repair notes: the recorded replacements, then a summary of those beyond the cap.
        /// </summary>
        /// <returns>The notes in file order.</returns>
        public List<string> GetNotes()
        {
            var notes = new List<string>(_notes);
            if (_replacements > _notes.Count)
            {
                notes.Add($"{_replacements - _notes.Count} more objects were defined again; the later definitions replace the earlier ones.");
            }

            return notes;
        }
    }
}
