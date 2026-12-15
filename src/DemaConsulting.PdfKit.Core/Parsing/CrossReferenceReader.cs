using DemaConsulting.PdfKit.Filters;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Parsing;

/// <summary>
///     Reads a file's cross-reference data: classic tables, cross-reference streams, hybrid files, and the
///     chain of incremental updates.
/// </summary>
/// <remarks>
///     <para>
///         Reading starts at the offset after the last <c>startxref</c> keyword and follows the <c>/Prev</c>
///         chain back to the oldest section (ISO 32000-2 §7.5.4 to §7.5.8). The newest entry for an object number
///         wins. Within a hybrid-reference section, the entries of the <c>/XRefStm</c> stream fill in object
///         numbers the classic table omits or marks free. A <c>/Prev</c> offset that was already visited ends the
///         chain, so a cycle cannot loop.
///     </para>
///     <para>
///         Tolerated defects: junk before <c>%PDF-</c> that shifts every offset (detected when <c>startxref</c>
///         only lands on a section once shifted by the header offset), a first subsection that starts at 1 while
///         its first entry is the free-list head, a subsection with fewer entries than declared before
///         <c>trailer</c>, entry lines with any end-of-line form, an in-use entry with offset 0 (read as free),
///         cross-reference stream entries of undefined type (read as free), and a missing or indirect
///         <c>/Length</c> on a cross-reference stream (the data is delimited by <c>endstream</c>). Any other
///         defect throws <see cref="PdfFormatException"/>, after which the caller rebuilds the table with
///         <see cref="CrossReferenceRepair"/>.
///     </para>
///     <para>
///         Cross-reference streams are never decrypted (ISO 32000-2 §7.6.2), so no security handler is involved
///         here. All members are stateless and thread-safe; the data is only read.
///     </para>
/// </remarks>
internal static class CrossReferenceReader
{
    /// <summary>
    ///     The largest number of entries one section may define.
    /// </summary>
    /// <remarks>
    ///     A cross-reference stream can declare billions of tiny entries in a few compressed bytes; the limit
    ///     (the 8,388,607 indirect objects of the PDF 1.7 implementation limits, rounded up) keeps a hostile
    ///     section from exhausting memory.
    /// </remarks>
    public const int MaxEntriesPerSection = 8_388_608;

    /// <summary>
    ///     The number of bytes at the start of the file searched for the <c>%PDF-</c> header.
    /// </summary>
    public const int HeaderSearchLength = 1024;

    /// <summary>
    ///     The <c>startxref</c> keyword.
    /// </summary>
    private static readonly byte[] StartXrefKeyword = "startxref"u8.ToArray();

    /// <summary>
    ///     The end-of-file marker.
    /// </summary>
    private static readonly byte[] EndOfFileMarker = "%%EOF"u8.ToArray();

    /// <summary>
    ///     The file header marker.
    /// </summary>
    private static readonly byte[] HeaderMarker = "%PDF-"u8.ToArray();

    /// <summary>
    ///     Finds the <c>%PDF-</c> header.
    /// </summary>
    /// <remarks>
    ///     The header normally starts the file, but some producers and transports put junk before it; readers
    ///     look for it in the first <see cref="HeaderSearchLength"/> bytes.
    /// </remarks>
    /// <param name="data">The file data.</param>
    /// <returns>The offset of the header, or -1 when it is not found.</returns>
    public static int FindHeaderOffset(ReadOnlySpan<byte> data)
    {
        var limit = Math.Min(data.Length, HeaderSearchLength + HeaderMarker.Length);
        return data[..limit].IndexOf(HeaderMarker);
    }

    /// <summary>
    ///     Reads the offset that follows the last <c>startxref</c> keyword.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <returns>The offset as written in the file (not corrected for junk before the header).</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when there is no <c>startxref</c> keyword or it is not followed by a non-negative integer.
    /// </exception>
    public static long FindStartXref(ReadOnlyMemory<byte> data)
    {
        var index = Lexer.LastIndexOfKeyword(data.Span, StartXrefKeyword);
        if (index < 0)
        {
            throw new PdfFormatException("The file has no 'startxref' keyword.") { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        var token = new Lexer(data, index + StartXrefKeyword.Length).NextToken();
        if (token.Kind != TokenKind.Integer || token.IntegerValue < 0)
        {
            throw new PdfFormatException("The 'startxref' keyword is not followed by a byte offset.", index) { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        return token.IntegerValue;
    }

    /// <summary>
    ///     Reads the cross-reference data of a file.
    /// </summary>
    /// <param name="data">The complete file data.</param>
    /// <param name="maxEntriesPerSection">
    ///     The largest number of entries one section may define; the default is <see cref="MaxEntriesPerSection"/>.
    /// </param>
    /// <returns>The merged entries, the newest trailer, and the sections oldest first.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when <c>startxref</c> is missing, an offset is outside the file, or a section, its trailer, or a
    ///     cross-reference stream is malformed or defines more than <paramref name="maxEntriesPerSection"/> entries.
    ///     The caller should then repair the table by scanning.
    /// </exception>
    public static CrossReferenceTable Read(ReadOnlyMemory<byte> data, int maxEntriesPerSection = MaxEntriesPerSection)
    {
        // Locate the newest section, correcting all offsets by the header position when junk precedes it
        var startXref = FindStartXref(data);
        var headerOffset = FindHeaderOffset(data.Span);
        long offsetBase = 0;
        if (!LooksLikeSection(data, startXref) && headerOffset > 0 && LooksLikeSection(data, startXref + headerOffset))
        {
            offsetBase = headerOffset;
        }

        // Follow the /Prev chain from the newest section; a revisited offset ends the chain
        var newestFirst = new List<CrossReferenceSection>();
        var merged = new Dictionary<int, CrossReferenceEntry>();
        var visited = new HashSet<long>();
        long? offset = startXref + offsetBase;
        while (offset is { } current && visited.Add(current))
        {
            var section = ReadSection(data, current, offsetBase, maxEntriesPerSection);
            newestFirst.Add(section);

            // An entry from a newer section always wins over the same object number in an older one
            foreach (var (number, entry) in section.Entries)
            {
                merged.TryAdd(number, entry);
            }

            offset = section.PreviousOffset;
        }

        var sections = Enumerable.Reverse(newestFirst).ToList();
        return new CrossReferenceTable(merged, newestFirst[0].Trailer, sections, [], offsetBase);
    }

    /// <summary>
    ///     Determines whether an offset holds the start of a cross-reference section.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <param name="offset">The candidate offset.</param>
    /// <returns><see langword="true"/> when the offset holds <c>xref</c> or an <c>n g obj</c> header.</returns>
    private static bool LooksLikeSection(ReadOnlyMemory<byte> data, long offset)
    {
        if (offset < 0 || offset >= data.Length)
        {
            return false;
        }

        try
        {
            var lexer = new Lexer(data, (int)offset);
            var first = lexer.NextToken();
            return first.IsKeyword("xref") ||
                   (first.Kind == TokenKind.Integer &&
                    lexer.NextToken().Kind == TokenKind.Integer &&
                    lexer.NextToken().IsKeyword("obj"));
        }
        catch (PdfFormatException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Reads the section at an offset: a classic table or a cross-reference stream.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <param name="offset">The physical offset of the section.</param>
    /// <param name="offsetBase">The correction added to every offset written in the file.</param>
    /// <param name="maxEntries">The largest number of entries the section may define.</param>
    /// <returns>The section.</returns>
    /// <exception cref="PdfFormatException">Thrown when the offset is outside the file or the section is malformed.</exception>
    private static CrossReferenceSection ReadSection(ReadOnlyMemory<byte> data, long offset, long offsetBase, int maxEntries)
    {
        if (offset < 0 || offset >= data.Length)
        {
            throw new PdfFormatException($"The cross-reference offset {offset} is outside the file.") { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        var lexer = new Lexer(data, (int)offset);
        return lexer.PeekToken().IsKeyword("xref")
            ? ReadClassicSection(data, lexer, offset, offsetBase, maxEntries)
            : ReadStreamSection(data, offset, offsetBase, maxEntries);
    }

    /// <summary>
    ///     Reads a classic cross-reference table, its trailer, and its hybrid stream if any.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <param name="lexer">A lexer positioned at the <c>xref</c> keyword.</param>
    /// <param name="offset">The physical offset of the section.</param>
    /// <param name="offsetBase">The correction added to every offset written in the file.</param>
    /// <param name="maxEntries">The largest number of entries the section may define.</param>
    /// <returns>The section.</returns>
    /// <exception cref="PdfFormatException">Thrown when the table, trailer, or hybrid stream is malformed.</exception>
    private static CrossReferenceSection ReadClassicSection(
        ReadOnlyMemory<byte> data,
        Lexer lexer,
        long offset,
        long offsetBase,
        int maxEntries)
    {
        // Read the subsections up to the trailer keyword, then the trailer dictionary
        lexer.NextToken();
        var entries = new Dictionary<int, CrossReferenceEntry>();
        ReadClassicSubsections(lexer, offsetBase, entries, maxEntries);
        if (new ObjectParser(lexer).ParseObject() is not PdfDictionary trailer)
        {
            throw new PdfFormatException("The trailer is not a dictionary.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        var end = lexer.Position;

        // Merge the hybrid stream: it supplies the objects the classic table omits or marks free
        var hybridOffset = GetOffset(trailer, PdfNames.XRefStm, offsetBase);
        if (hybridOffset is { } hybrid)
        {
            if (hybrid < 0 || hybrid >= data.Length)
            {
                throw new PdfFormatException($"The /XRefStm offset {hybrid} is outside the file.") { Code = PdfErrorCodes.FormatXrefInvalid };
            }

            var hybridSection = ReadStreamSection(data, hybrid, offsetBase, maxEntries);
            foreach (var (number, entry) in hybridSection.Entries)
            {
                if (!entries.TryGetValue(number, out var existing) || existing.Type == CrossReferenceEntryType.Free)
                {
                    entries[number] = entry;
                }
            }
        }

        return new CrossReferenceSection(
            offset,
            isStream: false,
            hybridOffset,
            GetOffset(trailer, PdfNames.Prev, offsetBase),
            FindRevisionEnd(data, end, offset - offsetBase),
            trailer,
            entries);
    }

    /// <summary>
    ///     Reads the subsections of a classic table up to and including the <c>trailer</c> keyword.
    /// </summary>
    /// <param name="lexer">A lexer positioned after the <c>xref</c> keyword.</param>
    /// <param name="offsetBase">The correction added to every offset written in the file.</param>
    /// <param name="entries">The entries to add to; the first entry for an object number wins.</param>
    /// <param name="maxEntries">The largest number of entries the section may define.</param>
    /// <exception cref="PdfFormatException">Thrown when a subsection header or entry is malformed.</exception>
    private static void ReadClassicSubsections(
        Lexer lexer,
        long offsetBase,
        Dictionary<int, CrossReferenceEntry> entries,
        int maxEntries)
    {
        var isFirst = true;
        long rows = 0;
        while (true)
        {
            // Each subsection starts with its first object number and entry count
            var start = lexer.NextToken();
            if (start.IsKeyword("trailer"))
            {
                return;
            }

            var count = lexer.NextToken();
            if (start.Kind != TokenKind.Integer || start.IntegerValue is < 0 or > int.MaxValue ||
                count.Kind != TokenKind.Integer || count.IntegerValue < 0)
            {
                throw new PdfFormatException("Malformed cross-reference subsection header.", start.Offset) { Code = PdfErrorCodes.FormatXrefInvalid };
            }

            // Count the rows read, not the unique object numbers, so duplicate rows cannot evade the limit
            rows += ReadClassicEntries(lexer, start.IntegerValue, count.IntegerValue, isFirst, offsetBase, entries, maxEntries - rows);
            isFirst = false;
        }
    }

    /// <summary>
    ///     Reads the entries of one classic subsection.
    /// </summary>
    /// <param name="lexer">A lexer positioned after the subsection header.</param>
    /// <param name="start">The first object number declared by the header.</param>
    /// <param name="count">The entry count declared by the header.</param>
    /// <param name="isFirstSubsection">Whether this is the first subsection of the table.</param>
    /// <param name="offsetBase">The correction added to every offset written in the file.</param>
    /// <param name="entries">The entries to add to.</param>
    /// <param name="remainingRows">The number of rows the section may still define.</param>
    /// <returns>The number of rows read.</returns>
    /// <exception cref="PdfFormatException">Thrown when an entry is malformed or the section is too large.</exception>
    private static long ReadClassicEntries(
        Lexer lexer,
        long start,
        long count,
        bool isFirstSubsection,
        long offsetBase,
        Dictionary<int, CrossReferenceEntry> entries,
        long remainingRows)
    {
        long i = 0;
        for (; i < count; i++)
        {
            // Tolerate a subsection that ends early: stop at the trailer keyword and leave it to the caller
            var offsetToken = lexer.NextToken();
            if (offsetToken.IsKeyword("trailer"))
            {
                lexer.Position = offsetToken.Offset;
                return i;
            }

            // Each entry is a ten-digit offset, a five-digit generation, and n or f
            var generationToken = lexer.NextToken();
            var typeToken = lexer.NextToken();
            var inUse = typeToken.IsKeyword("n");
            ValidateClassicEntry(offsetToken, generationToken, typeToken, inUse);

            // A common writer bug numbers the first subsection from 1 although it starts with the free-list head
            if (i == 0 && isFirstSubsection && start == 1 && !inUse && IsFreeListHead(offsetToken, generationToken))
            {
                start = 0;
            }

            var number = start + i;
            if (number > int.MaxValue || i >= remainingRows)
            {
                throw new PdfFormatException("The cross-reference section has too many entries.", offsetToken.Offset) { Code = PdfErrorCodes.FormatXrefInvalid };
            }

            // An in-use entry at offset 0 cannot hold an object, so it is read as free
            var generation = (int)generationToken.IntegerValue;
            var entry = inUse && offsetToken.IntegerValue > 0
                ? CrossReferenceEntry.InUse(offsetToken.IntegerValue + offsetBase, generation)
                : CrossReferenceEntry.Free(generation);
            entries.TryAdd((int)number, entry);
        }

        return i;
    }

    /// <summary>
    ///     Checks that the three tokens of a classic entry are an offset, a generation, and <c>n</c> or <c>f</c>.
    /// </summary>
    /// <param name="offsetToken">The offset token.</param>
    /// <param name="generationToken">The generation token.</param>
    /// <param name="typeToken">The type token.</param>
    /// <param name="inUse">Whether the type token is <c>n</c>.</param>
    /// <exception cref="PdfFormatException">Thrown when the entry is malformed.</exception>
    private static void ValidateClassicEntry(Token offsetToken, Token generationToken, Token typeToken, bool inUse)
    {
        if (offsetToken.Kind != TokenKind.Integer || offsetToken.IntegerValue < 0 ||
            generationToken.Kind != TokenKind.Integer ||
            generationToken.IntegerValue is < 0 or > PdfObjectId.MaxGeneration ||
            !(inUse || typeToken.IsKeyword("f")))
        {
            throw new PdfFormatException("Malformed cross-reference entry.", offsetToken.Offset) { Code = PdfErrorCodes.FormatXrefInvalid };
        }
    }

    /// <summary>
    ///     Determines whether an entry has the offset and generation of the free-list head (<c>0000000000 65535</c>).
    /// </summary>
    /// <param name="offsetToken">The offset token.</param>
    /// <param name="generationToken">The generation token.</param>
    /// <returns><see langword="true"/> when the offset is 0 and the generation is the maximum.</returns>
    private static bool IsFreeListHead(Token offsetToken, Token generationToken) =>
        offsetToken.IntegerValue == 0 && generationToken.IntegerValue == PdfObjectId.MaxGeneration;

    /// <summary>
    ///     Reads a cross-reference stream section.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <param name="offset">The physical offset of the stream's object header.</param>
    /// <param name="offsetBase">The correction added to every offset written in the file.</param>
    /// <param name="maxEntries">The largest number of entries the section may define.</param>
    /// <returns>The section.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the offset does not hold a stream object, the stream has another <c>/Type</c>, or its
    ///     entries cannot be decoded.
    /// </exception>
    private static CrossReferenceSection ReadStreamSection(ReadOnlyMemory<byte> data, long offset, long offsetBase, int maxEntries)
    {
        // Parse the stream object without a resolver: an indirect /Length is replaced by the endstream search
        var parsed = new ObjectParser(new Lexer(data, (int)offset)).ParseIndirectObject();
        if (parsed.Value is not PdfStream stream)
        {
            throw new PdfFormatException("Expected a cross-reference table or stream.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        var dictionary = stream.Dictionary;
        if (dictionary.Get(PdfNames.Type) is PdfName type && type != PdfNames.XRef)
        {
            throw new PdfFormatException($"Expected a cross-reference stream, found {type}.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        return new CrossReferenceSection(
            offset,
            isStream: true,
            hybridStreamOffset: null,
            GetOffset(dictionary, PdfNames.Prev, offsetBase),
            FindRevisionEnd(data, parsed.EndOffset, offset - offsetBase),
            dictionary,
            DecodeStreamEntries(stream, offset, offsetBase, maxEntries));
    }

    /// <summary>
    ///     Decodes the binary entry table of a cross-reference stream.
    /// </summary>
    /// <param name="stream">The cross-reference stream.</param>
    /// <param name="offset">The offset of the stream, for error reports.</param>
    /// <param name="offsetBase">The correction added to every offset written in the file.</param>
    /// <param name="maxEntries">The largest number of entries the section may declare.</param>
    /// <returns>The entries keyed by object number.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when <c>/W</c>, <c>/Index</c>, or <c>/Size</c> is invalid, the data cannot be decoded or is
    ///     shorter than the entries declared, or a field value is out of range.
    /// </exception>
    private static Dictionary<int, CrossReferenceEntry> DecodeStreamEntries(
        PdfStream stream,
        long offset,
        long offsetBase,
        int maxEntries)
    {
        // Read the field widths and the subsection ranges, and check the declared size against the data
        var dictionary = stream.Dictionary;
        var widths = ReadWidths(dictionary, offset);
        var ranges = ReadRanges(dictionary, offset);
        var decoded = DecodeStreamData(stream, offset);
        if (!decoded.IsComplete)
        {
            throw new PdfFormatException("The cross-reference stream uses an image filter.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        var data = decoded.Data.Span;
        var entryWidth = widths[0] + widths[1] + widths[2];
        var total = ranges.Sum(range => range.Count);
        if (total > maxEntries)
        {
            throw new PdfFormatException("The cross-reference stream declares too many entries.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        if (total * entryWidth > data.Length)
        {
            throw new PdfFormatException("The cross-reference stream data is shorter than its entries.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        // Decode each entry: a type field (1 when absent) and two type-specific fields
        var entries = new Dictionary<int, CrossReferenceEntry>();
        var position = 0;
        foreach (var (start, count) in ranges)
        {
            for (long i = 0; i < count; i++)
            {
                var type = widths[0] == 0 ? 1 : ReadField(data, position, widths[0]);
                var field2 = ReadField(data, position + widths[0], widths[1]);
                var field3 = ReadField(data, position + widths[0] + widths[1], widths[2]);
                position += entryWidth;
                entries.TryAdd((int)(start + i), CreateStreamEntry(type, field2, field3, offset, offsetBase));
            }
        }

        return entries;
    }

    /// <summary>
    ///     Decodes the data of a cross-reference stream.
    /// </summary>
    /// <param name="stream">The cross-reference stream.</param>
    /// <param name="offset">The offset of the stream, for error reports.</param>
    /// <returns>The decode result.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data is malformed, a filter entry is a reference, or a filter is unknown (the table is
    ///     then unreadable, so the caller must repair it rather than report an unsupported feature).
    /// </exception>
    private static PdfStreamDecodeResult DecodeStreamData(PdfStream stream, long offset)
    {
        try
        {
            return FilterPipeline.Decode(stream.Dictionary, stream.EncodedData, UnresolvableReferences.Instance);
        }
        catch (PdfUnsupportedFeatureException ex)
        {
            throw new PdfFormatException("The cross-reference stream uses an unknown filter.", offset, ex) { Code = PdfErrorCodes.FormatXrefInvalid };
        }
    }

    /// <summary>
    ///     Creates the entry for one decoded cross-reference stream row.
    /// </summary>
    /// <param name="type">The entry type field.</param>
    /// <param name="field2">The second field: the offset or the object stream number.</param>
    /// <param name="field3">The third field: the generation or the index within the object stream.</param>
    /// <param name="offset">The offset of the stream, for error reports.</param>
    /// <param name="offsetBase">The correction added to every offset written in the file.</param>
    /// <returns>The entry; an undefined type is a free entry, as the standard requires.</returns>
    /// <exception cref="PdfFormatException">Thrown when a field is out of range for its type.</exception>
    private static CrossReferenceEntry CreateStreamEntry(
        ulong type,
        ulong field2,
        ulong field3,
        long offset,
        long offsetBase)
    {
        switch (type)
        {
            case 0:
                return CrossReferenceEntry.Free(field3 <= PdfObjectId.MaxGeneration ? (int)field3 : 0);

            case 1:
                if (field2 > (ulong)(long.MaxValue - offsetBase) || field3 > PdfObjectId.MaxGeneration)
                {
                    throw new PdfFormatException("A cross-reference stream entry is out of range.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
                }

                return field2 == 0
                    ? CrossReferenceEntry.Free((int)field3)
                    : CrossReferenceEntry.InUse((long)field2 + offsetBase, (int)field3);

            case 2:
                if (field2 > int.MaxValue || field3 > int.MaxValue)
                {
                    throw new PdfFormatException("A cross-reference stream entry is out of range.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
                }

                return CrossReferenceEntry.Compressed((int)field2, (int)field3);

            default:
                return CrossReferenceEntry.Free();
        }
    }

    /// <summary>
    ///     Reads and checks the <c>/W</c> field widths of a cross-reference stream.
    /// </summary>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <param name="offset">The offset of the stream, for error reports.</param>
    /// <returns>The three widths in bytes.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when <c>/W</c> is not an array of three integers from 0 to 8 with a positive sum.
    /// </exception>
    private static int[] ReadWidths(PdfDictionary dictionary, long offset)
    {
        if (dictionary.Get(PdfNames.W) is not PdfArray { Count: 3 } array ||
            !array.All(item => item is PdfInteger { Value: >= 0 and <= 8 }))
        {
            throw new PdfFormatException("The cross-reference stream /W entry is invalid.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        var widths = array.Select(item => (int)((PdfInteger)item).Value).ToArray();
        if (widths.Sum() == 0)
        {
            throw new PdfFormatException("The cross-reference stream /W entry is invalid.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        return widths;
    }

    /// <summary>
    ///     Reads the subsection ranges of a cross-reference stream from <c>/Index</c>, or from <c>/Size</c>.
    /// </summary>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <param name="offset">The offset of the stream, for error reports.</param>
    /// <returns>The ranges of first object number and count.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when <c>/Index</c> is not an array of non-negative integer pairs within the object number
    ///     range, or when it is absent and <c>/Size</c> is not a non-negative integer.
    /// </exception>
    private static List<(long Start, long Count)> ReadRanges(PdfDictionary dictionary, long offset)
    {
        // Without /Index, a single range covers object numbers 0 to /Size - 1
        var index = dictionary.Get(PdfNames.Index);
        if (index is null)
        {
            return dictionary.Get(PdfNames.Size) is PdfInteger { Value: >= 0 and <= int.MaxValue } size
                ? [(0, size.Value)]
                : throw new PdfFormatException("The cross-reference stream /Size entry is invalid.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        // /Index holds pairs of first object number and count, each range within the object number limits
        if (index is not PdfArray array || array.Count % 2 != 0 || !array.All(item => item is PdfInteger { Value: >= 0 }))
        {
            throw new PdfFormatException("The cross-reference stream /Index entry is invalid.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
        }

        var ranges = new List<(long Start, long Count)>();
        for (var i = 0; i < array.Count; i += 2)
        {
            var start = ((PdfInteger)array[i]).Value;
            var count = ((PdfInteger)array[i + 1]).Value;
            // The last object number, start + count - 1, must not exceed int.MaxValue; compare without adding
            // so that a huge start or count cannot wrap around and pass the check (both are non-negative, and
            // int.MaxValue - start + 1 cannot overflow once start is within range)
            if (start > int.MaxValue || count > int.MaxValue - start + 1)
            {
                throw new PdfFormatException("The cross-reference stream /Index entry is invalid.", offset) { Code = PdfErrorCodes.FormatXrefInvalid };
            }

            ranges.Add((start, count));
        }

        return ranges;
    }

    /// <summary>
    ///     Reads a big-endian field of a cross-reference stream row.
    /// </summary>
    /// <param name="data">The decoded data.</param>
    /// <param name="position">The offset of the field.</param>
    /// <param name="width">The field width in bytes, 0 to 8; a zero-width field reads as 0.</param>
    /// <returns>The field value.</returns>
    private static ulong ReadField(ReadOnlySpan<byte> data, int position, int width)
    {
        ulong value = 0;
        for (var i = 0; i < width; i++)
        {
            value = (value << 8) | data[position + i];
        }

        return value;
    }

    /// <summary>
    ///     Gets an offset entry (<c>/Prev</c> or <c>/XRefStm</c>) of a trailer, corrected by the offset base.
    /// </summary>
    /// <param name="trailer">The trailer dictionary.</param>
    /// <param name="key">The entry name.</param>
    /// <param name="offsetBase">The correction added to every offset written in the file.</param>
    /// <returns>The physical offset, or <see langword="null"/> when the entry is absent.</returns>
    /// <exception cref="PdfFormatException">Thrown when the entry is present but not a non-negative integer.</exception>
    private static long? GetOffset(PdfDictionary trailer, PdfName key, long offsetBase) => trailer.Get(key) switch
    {
        null => null,
        PdfInteger { Value: >= 0 } integer => integer.Value + offsetBase,
        _ => throw new PdfFormatException($"The trailer {key} entry is not a byte offset.") { Code = PdfErrorCodes.FormatXrefInvalid },
    };

    /// <summary>
    ///     Finds the end of a revision: just past the <c>%%EOF</c> that follows the <c>startxref</c> naming its
    ///     section.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <param name="position">The offset just past the section (its trailer or stream object).</param>
    /// <param name="writtenOffset">The section offset as written in the file, which <c>startxref</c> must repeat.</param>
    /// <returns>The offset after <c>%%EOF</c> and one end-of-line marker, or -1 when no matching marker follows.</returns>
    private static long FindRevisionEnd(ReadOnlyMemory<byte> data, int position, long writtenOffset)
    {
        // Find the next startxref and check that it names this section
        var span = data.Span;
        var keyword = Lexer.IndexOfKeyword(span, StartXrefKeyword, position);
        if (keyword < 0)
        {
            return -1;
        }

        var lexer = new Lexer(data, keyword + StartXrefKeyword.Length);
        try
        {
            var value = lexer.NextToken();
            if (value.Kind != TokenKind.Integer || value.IntegerValue != writtenOffset)
            {
                return -1;
            }
        }
        catch (PdfFormatException)
        {
            return -1;
        }

        // The %%EOF marker must follow after whitespace; the revision ends after its end-of-line marker
        var end = lexer.Position;
        while (end < span.Length && Lexer.IsWhitespace(span[end]))
        {
            end++;
        }

        if (!span[end..].StartsWith(EndOfFileMarker))
        {
            return -1;
        }

        end += EndOfFileMarker.Length;
        if (end < span.Length && span[end] == (byte)'\r')
        {
            end++;
        }

        if (end < span.Length && span[end] == (byte)'\n')
        {
            end++;
        }

        return end;
    }

    /// <summary>
    ///     A resolver that refuses every reference, for decoding cross-reference streams.
    /// </summary>
    /// <remarks>
    ///     A cross-reference stream is read before any object can be located, so its filter entries must be
    ///     direct; a reference among them is malformed input rather than a programming error. Stateless and
    ///     thread-safe.
    /// </remarks>
    private sealed class UnresolvableReferences : IPdfObjectResolver
    {
        /// <summary>
        ///     The shared instance.
        /// </summary>
        public static readonly UnresolvableReferences Instance = new();

        /// <summary>
        ///     Refuses to supply an object.
        /// </summary>
        /// <param name="id">The requested identity.</param>
        /// <returns>Never returns.</returns>
        /// <exception cref="PdfFormatException">Always thrown.</exception>
        public PdfObject GetObject(PdfObjectId id) =>
            throw new PdfFormatException($"The cross-reference stream refers to object {id}, which cannot be read yet.") { Code = PdfErrorCodes.FormatXrefInvalid };

        /// <summary>
        ///     Returns a direct value unchanged and refuses a reference.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The value, or <see cref="PdfNull.Instance"/> for <see langword="null"/>.</returns>
        /// <exception cref="PdfFormatException">Thrown when the value is a reference.</exception>
        public PdfObject Resolve(PdfObject? value) => value switch
        {
            null => PdfNull.Instance,
            PdfReference reference => GetObject(reference.Id),
            _ => value,
        };
    }
}
