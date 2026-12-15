using System.Globalization;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit.Writing;

/// <summary>
///     Writes cross-reference sections: classic tables with their trailer, cross-reference streams, and the
///     closing <c>startxref</c> and <c>%%EOF</c> lines (ISO 32000-2 §7.5.4, §7.5.5, §7.5.8).
/// </summary>
/// <remarks>
///     <para>
///         The writer receives the entries already in the form to be written: object numbers and the offsets as
///         they must appear in the file (a caller updating a file whose offsets are counted from a later header
///         subtracts that base first). Entries need not be sorted or contiguous; the writer sorts them and groups
///         each run of consecutive object numbers into one subsection, so a sparse update stays small.
///     </para>
///     <para>
///         A classic entry is exactly 20 bytes: a ten-digit offset, a space, a five-digit generation, a space,
///         <c>n</c> or <c>f</c>, and CR LF. A cross-reference stream uses the smallest field widths that hold the
///         largest values. The class is stateless and thread-safe; the outputs passed in are not.
///     </para>
/// </remarks>
internal static class CrossReferenceWriter
{
    /// <summary>
    ///     The generation number of the head of the free list, object 0 (ISO 32000-2 §7.5.4).
    /// </summary>
    private const int FreeListHeadGeneration = PdfObjectId.MaxGeneration;

    /// <summary>
    ///     The largest offset a classic ten-digit entry can hold.
    /// </summary>
    private const long MaxClassicOffset = 9_999_999_999;

    /// <summary>
    ///     Writes a classic cross-reference table followed by its trailer.
    /// </summary>
    /// <param name="serializer">The serializer whose output receives the table, and which writes the trailer.</param>
    /// <param name="entries">The entries to write, by object number; must not contain object 0.</param>
    /// <param name="trailer">The trailer dictionary.</param>
    /// <param name="includeFreeListHead">
    ///     Whether to write the free-list head (object 0, generation 65535), as the first section of a file must.
    /// </param>
    /// <returns>The offset of the <c>xref</c> keyword in the output.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when an entry is for object 0 or a negative number, an object number appears twice, an entry is
    ///     compressed (classic tables cannot express it), an offset does not fit in ten digits, or an offset,
    ///     generation, object stream number, or index is outside its valid range.
    /// </exception>
    /// <exception cref="InvalidOperationException">Thrown when the trailer cannot be written.</exception>
    public static long WriteTable(
        ObjectSerializer serializer,
        IReadOnlyList<(int Number, CrossReferenceEntry Entry)> entries,
        PdfDictionary trailer,
        bool includeFreeListHead)
    {
        ArgumentNullException.ThrowIfNull(serializer);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(trailer);

        // Sort and validate, adding the free-list head when asked
        var sorted = SortAndValidate(entries);
        if (includeFreeListHead)
        {
            sorted.Insert(0, (0, CrossReferenceEntry.Free(FreeListHeadGeneration)));
        }

        // The table: the keyword, then one subsection per run of consecutive numbers
        var output = serializer.Output;
        var offset = output.Position;
        output.WriteAscii("xref\n");
        foreach (var run in SplitIntoRuns(sorted))
        {
            output.WriteAscii(string.Create(CultureInfo.InvariantCulture, $"{run[0].Number} {run.Count}\n"));
            foreach (var (_, entry) in run)
            {
                output.WriteAscii(FormatClassicEntry(entry));
            }
        }

        // The trailer dictionary follows its keyword
        output.WriteAscii("trailer\n");
        serializer.WriteValue(trailer);
        output.WriteAscii("\n");
        return offset;
    }

    /// <summary>
    ///     Writes a cross-reference stream: an indirect stream object that holds the entries, including its own,
    ///     and carries the trailer entries in its dictionary.
    /// </summary>
    /// <param name="serializer">The serializer that writes the stream object.</param>
    /// <param name="streamNumber">The object number of the cross-reference stream; must not appear in <paramref name="entries"/>.</param>
    /// <param name="entries">The other entries to write, by object number; must not contain object 0.</param>
    /// <param name="trailer">
    ///     The trailer entries (for example <c>/Root</c>, <c>/Info</c>, <c>/ID</c>, <c>/Prev</c>, <c>/Size</c>);
    ///     copied into the stream dictionary, which also gets <c>/Type /XRef</c>, <c>/W</c>, and <c>/Index</c>.
    ///     The dictionary passed in is not changed.
    /// </param>
    /// <param name="offsetBase">
    ///     The amount subtracted from the stream's physical offset for its own entry, matching the convention of
    ///     the other offsets (0 unless updating a file with bytes before its header).
    /// </param>
    /// <param name="compress">Whether to Flate-compress the entry data.</param>
    /// <param name="includeFreeListHead">Whether to include the free-list head (object 0) as an entry.</param>
    /// <returns>The offset of the stream's object header in the output.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when an entry is for object 0, a negative number, or <paramref name="streamNumber"/>, an object
    ///     number appears twice, or an offset, generation, object stream number, or index is outside its valid range.
    /// </exception>
    /// <exception cref="InvalidOperationException">Thrown when the trailer entries cannot be written.</exception>
    public static long WriteStream(
        ObjectSerializer serializer,
        int streamNumber,
        IReadOnlyList<(int Number, CrossReferenceEntry Entry)> entries,
        PdfDictionary trailer,
        long offsetBase,
        bool compress,
        bool includeFreeListHead)
    {
        ArgumentNullException.ThrowIfNull(serializer);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(trailer);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(streamNumber);

        // The stream describes itself: its own entry is at the offset where it is about to be written
        var offset = serializer.Output.Position;
        var all = new List<(int Number, CrossReferenceEntry Entry)>(entries)
        {
            (streamNumber, CrossReferenceEntry.InUse(offset - offsetBase, 0)),
        };
        var sorted = SortAndValidate(all);
        if (includeFreeListHead)
        {
            sorted.Insert(0, (0, CrossReferenceEntry.Free(FreeListHeadGeneration)));
        }

        // Choose the narrowest widths for the second and third fields
        var widths = new[] { 1, ByteWidth(sorted.Max(item => Field2(item.Entry))), ByteWidth(sorted.Max(item => Field3(item.Entry))) };
        var rowLength = widths.Sum();
        var data = new byte[sorted.Count * rowLength];
        var position = 0;
        foreach (var (_, entry) in sorted)
        {
            WriteField(data.AsSpan(position, widths[0]), Field1(entry));
            WriteField(data.AsSpan(position + widths[0], widths[1]), Field2(entry));
            WriteField(data.AsSpan(position + widths[0] + widths[1], widths[2]), Field3(entry));
            position += rowLength;
        }

        // The dictionary: the trailer entries plus the cross-reference stream entries
        var dictionary = new PdfDictionary
        {
            { PdfNames.Type, PdfNames.XRef },
        };
        foreach (var (key, value) in trailer)
        {
            dictionary[key] = value;
        }

        var index = new PdfArray();
        foreach (var run in SplitIntoRuns(sorted))
        {
            index.Add(new PdfInteger(run[0].Number));
            index.Add(new PdfInteger(run.Count));
        }

        dictionary[PdfNames.Index] = index;
        dictionary[PdfNames.W] = new PdfArray(widths.Select(width => (PdfObject)new PdfInteger(width)));

        // Encode as asked; the serializer derives /Length
        var stream = PdfStream.Create(data, compress ? [PdfNames.FlateDecode] : null, dictionary);
        serializer.WriteIndirectObject(new PdfObjectId(streamNumber, 0), stream);
        return offset;
    }

    /// <summary>
    ///     Writes the end of a revision: <c>startxref</c>, the offset of the cross-reference section, and
    ///     <c>%%EOF</c>.
    /// </summary>
    /// <param name="output">The output.</param>
    /// <param name="crossReferenceOffset">The offset of the section as it must appear in the file; not negative.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="output"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the offset is negative.</exception>
    public static void WriteEnd(PdfOutput output, long crossReferenceOffset)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNegative(crossReferenceOffset);
        output.WriteAscii(string.Create(CultureInfo.InvariantCulture, $"startxref\n{crossReferenceOffset}\n%%EOF\n"));
    }

    /// <summary>
    ///     Sorts entries by object number and checks that the numbers are positive and distinct.
    /// </summary>
    /// <param name="entries">The entries.</param>
    /// <returns>A new sorted list.</returns>
    /// <exception cref="ArgumentException">Thrown when a number is not positive or appears twice.</exception>
    private static List<(int Number, CrossReferenceEntry Entry)> SortAndValidate(
        IEnumerable<(int Number, CrossReferenceEntry Entry)> entries)
    {
        var sorted = entries.OrderBy(item => item.Number).ToList();
        for (var i = 0; i < sorted.Count; i++)
        {
            if (sorted[i].Number <= 0)
            {
                throw new ArgumentException("Cross-reference entries must have positive object numbers.", nameof(entries));
            }

            if (i > 0 && sorted[i].Number == sorted[i - 1].Number)
            {
                throw new ArgumentException(
                    $"Object number {sorted[i].Number} has more than one cross-reference entry.",
                    nameof(entries));
            }

            ValidateEntryFields(sorted[i].Number, sorted[i].Entry);
        }

        return sorted;
    }

    /// <summary>
    ///     Checks that the fields of an entry have values a cross-reference section can express.
    /// </summary>
    /// <param name="number">The object number, for the message.</param>
    /// <param name="entry">The entry.</param>
    /// <exception cref="ArgumentException">
    ///     Thrown when an offset or generation of a free or in-use entry is outside its range, or an object stream
    ///     number or index of a compressed entry is negative.
    /// </exception>
    private static void ValidateEntryFields(int number, CrossReferenceEntry entry)
    {
        if (entry.Type == CrossReferenceEntryType.Compressed)
        {
            if (entry.StreamNumber <= 0 || entry.StreamIndex < 0)
            {
                throw new ArgumentException(
                    $"The compressed entry of object {number} names object stream {entry.StreamNumber} index {entry.StreamIndex}, which is not valid.");
            }

            return;
        }

        if (entry.Generation is < 0 or > PdfObjectId.MaxGeneration)
        {
            throw new ArgumentException(
                $"The generation {entry.Generation} of object {number} is outside 0 to {PdfObjectId.MaxGeneration}.");
        }

        if (entry.Offset < 0)
        {
            throw new ArgumentException($"The offset {entry.Offset} of object {number} is negative.");
        }
    }

    /// <summary>
    ///     Splits sorted entries into runs of consecutive object numbers, one per subsection.
    /// </summary>
    /// <param name="sorted">The entries sorted by object number, without duplicates.</param>
    /// <returns>The runs, in order.</returns>
    private static List<List<(int Number, CrossReferenceEntry Entry)>> SplitIntoRuns(
        List<(int Number, CrossReferenceEntry Entry)> sorted)
    {
        var runs = new List<List<(int Number, CrossReferenceEntry Entry)>>();
        foreach (var item in sorted)
        {
            if (runs.Count == 0 || runs[^1][^1].Number + 1 != item.Number)
            {
                runs.Add([]);
            }

            runs[^1].Add(item);
        }

        return runs;
    }

    /// <summary>
    ///     Formats one 20-byte classic entry.
    /// </summary>
    /// <param name="entry">The entry; free or in use.</param>
    /// <returns>The entry text, ending with CR LF.</returns>
    /// <exception cref="ArgumentException">Thrown when the entry is compressed or its offset does not fit.</exception>
    private static string FormatClassicEntry(CrossReferenceEntry entry)
    {
        switch (entry.Type)
        {
            case CrossReferenceEntryType.InUse when entry.Offset is >= 0 and <= MaxClassicOffset:
                return string.Create(CultureInfo.InvariantCulture, $"{entry.Offset:D10} {entry.Generation:D5} n\r\n");
            case CrossReferenceEntryType.Free when entry.Offset <= MaxClassicOffset:
                return string.Create(CultureInfo.InvariantCulture, $"{entry.Offset:D10} {entry.Generation:D5} f\r\n");
            case CrossReferenceEntryType.InUse:
            case CrossReferenceEntryType.Free:
                throw new ArgumentException($"The offset {entry.Offset} does not fit in a classic cross-reference entry.");
            default:
                throw new ArgumentException("A classic cross-reference table cannot hold compressed objects.");
        }
    }

    /// <summary>
    ///     Gets the first field of a cross-reference stream entry: the entry type.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>0 for free, 1 for in use, 2 for compressed.</returns>
    private static long Field1(CrossReferenceEntry entry) => entry.Type switch
    {
        CrossReferenceEntryType.Free => 0,
        CrossReferenceEntryType.InUse => 1,
        _ => 2,
    };

    /// <summary>
    ///     Gets the second field of a cross-reference stream entry.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The offset of an in-use entry, the object stream number of a compressed entry, 0 for a free one.</returns>
    private static long Field2(CrossReferenceEntry entry) => entry.Type switch
    {
        CrossReferenceEntryType.InUse => entry.Offset,
        CrossReferenceEntryType.Compressed => entry.StreamNumber,
        _ => 0,
    };

    /// <summary>
    ///     Gets the third field of a cross-reference stream entry.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The index of a compressed entry, otherwise the generation number.</returns>
    private static long Field3(CrossReferenceEntry entry) =>
        entry.Type == CrossReferenceEntryType.Compressed ? entry.StreamIndex : entry.Generation;

    /// <summary>
    ///     Gets the number of bytes needed to hold a value, at least one.
    /// </summary>
    /// <param name="value">The largest value of a field; not negative.</param>
    /// <returns>The field width in bytes, 1 to 8.</returns>
    private static int ByteWidth(long value)
    {
        var width = 1;
        while (width < sizeof(long) && value >> (8 * width) != 0)
        {
            width++;
        }

        return width;
    }

    /// <summary>
    ///     Writes a value big-endian into a field.
    /// </summary>
    /// <param name="field">The field bytes.</param>
    /// <param name="value">The value; fits in the field.</param>
    private static void WriteField(Span<byte> field, long value)
    {
        for (var i = field.Length - 1; i >= 0; i--)
        {
            field[i] = (byte)value;
            value >>= 8;
        }
    }
}
