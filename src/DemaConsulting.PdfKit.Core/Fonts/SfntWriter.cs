namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Assembles tables into a standalone sfnt font program with a valid table directory and checksums.
/// </summary>
/// <remarks>
///     <para>
///         The writer produces what the OpenType specification requires of a font file: the offset table with the
///         binary search fields, table records sorted by tag, each table starting on a 4-byte boundary and padded
///         with zeros, each record holding the table's checksum, and <c>head.checkSumAdjustment</c> set so that the
///         whole file sums to <c>0xB1B0AFBA</c>. The sfnt version is <c>OTTO</c> when a <c>CFF </c> table is
///         present and <c>0x00010000</c> otherwise.
///     </para>
///     <para>
///         The output depends only on the tables given, so the same tables always produce the same bytes. The input
///         arrays are never modified (the <c>head</c> table is copied before its checksum adjustment is written). The
///         class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class SfntWriter
{
    /// <summary>
    ///     The value the checksum of a whole font file must reach (OpenType <c>head</c> table).
    /// </summary>
    public const uint ChecksumMagic = 0xB1B0AFBA;

    /// <summary>
    ///     The position of <c>checkSumAdjustment</c> in the <c>head</c> table.
    /// </summary>
    public const int ChecksumAdjustmentOffset = 8;

    /// <summary>
    ///     The size in bytes of the offset table.
    /// </summary>
    private const int OffsetTableSize = 12;

    /// <summary>
    ///     The size in bytes of one table record.
    /// </summary>
    private const int TableRecordSize = 16;

    /// <summary>
    ///     Writes a font program from its tables.
    /// </summary>
    /// <param name="tables">
    ///     The tables with their four-character tags; tags must be distinct, and a <c>head</c> table must be at least
    ///     12 bytes long. Must not be null or empty.
    /// </param>
    /// <returns>The font program.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="tables"/> or a table's data is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when there are no tables, a tag is not four characters, a tag repeats, or the <c>head</c> table is
    ///     too short.
    /// </exception>
    public static byte[] Write(IReadOnlyList<(string Tag, byte[] Data)> tables)
    {
        ArgumentNullException.ThrowIfNull(tables);
        var sorted = SortAndValidate(tables);

        // Lay out the directory, then the tables in tag order on 4-byte boundaries
        var directorySize = OffsetTableSize + TableRecordSize * sorted.Count;
        var offsets = new int[sorted.Count];
        var size = directorySize;
        for (var index = 0; index < sorted.Count; index++)
        {
            offsets[index] = size;
            size += Pad(sorted[index].Data.Length);
        }

        // Write the offset table with the binary search fields
        var output = new byte[size];
        var power = HighestPowerOfTwo(sorted.Count);
        WriteUInt32(output, 0, sorted.Any(table => table.Tag == "CFF ") ? SfntReader.CffVersion : SfntReader.TrueTypeVersion);
        WriteUInt16(output, 4, sorted.Count);
        WriteUInt16(output, 6, power * TableRecordSize);
        WriteUInt16(output, 8, System.Numerics.BitOperations.Log2((uint)power));
        WriteUInt16(output, 10, (sorted.Count - power) * TableRecordSize);

        // Write each table and its record; head is copied with checkSumAdjustment zeroed for its checksum
        var headOffset = -1;
        for (var index = 0; index < sorted.Count; index++)
        {
            var (tag, data) = sorted[index];
            data.CopyTo(output, offsets[index]);
            if (tag == "head")
            {
                headOffset = offsets[index];
                WriteUInt32(output, headOffset + ChecksumAdjustmentOffset, 0);
            }

            var record = OffsetTableSize + index * TableRecordSize;
            for (var character = 0; character < 4; character++)
            {
                output[record + character] = (byte)tag[character];
            }

            WriteUInt32(output, record + 4, Checksum(output.AsSpan(offsets[index], Pad(data.Length))));
            WriteUInt32(output, record + 8, (uint)offsets[index]);
            WriteUInt32(output, record + 12, (uint)data.Length);
        }

        // Make the whole file sum to the magic value
        if (headOffset >= 0)
        {
            WriteUInt32(output, headOffset + ChecksumAdjustmentOffset, unchecked(ChecksumMagic - Checksum(output)));
        }

        return output;
    }

    /// <summary>
    ///     Computes the OpenType checksum of data: the sum of its big-endian 32-bit words, the last one zero-padded.
    /// </summary>
    /// <param name="data">The data to sum.</param>
    /// <returns>The checksum, modulo 2³².</returns>
    public static uint Checksum(ReadOnlySpan<byte> data)
    {
        uint sum = 0;
        var whole = data.Length & ~3;
        for (var index = 0; index < whole; index += 4)
        {
            sum = unchecked(sum + SfntReader.ReadUInt32(data, index));
        }

        // Pad the trailing bytes with zeros as if the data were a whole number of words
        if (whole < data.Length)
        {
            Span<byte> last = stackalloc byte[4];
            data[whole..].CopyTo(last);
            sum = unchecked(sum + SfntReader.ReadUInt32(last, 0));
        }

        return sum;
    }

    /// <summary>
    ///     Validates the tables and sorts them by tag.
    /// </summary>
    /// <param name="tables">The tables to write.</param>
    /// <returns>The tables sorted by the ordinal value of their tags.</returns>
    /// <exception cref="ArgumentNullException">Thrown when a table's data is null.</exception>
    /// <exception cref="ArgumentException">Thrown when a tag or the head table is invalid, or a tag repeats.</exception>
    private static List<(string Tag, byte[] Data)> SortAndValidate(IReadOnlyList<(string Tag, byte[] Data)> tables)
    {
        if (tables.Count == 0)
        {
            throw new ArgumentException("A font program needs at least one table.", nameof(tables));
        }

        var tags = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (tag, data) in tables)
        {
            if (data is null)
            {
                throw new ArgumentNullException(nameof(tables), "A table has no data.");
            }

            if (tag is null || tag.Length != 4 || tag.Any(character => character > '\u007F'))
            {
                throw new ArgumentException("Every table tag must be four ASCII characters.", nameof(tables));
            }

            if (!tags.Add(tag))
            {
                throw new ArgumentException($"The table '{tag}' is given twice.", nameof(tables));
            }

            if (tag == "head" && data.Length < ChecksumAdjustmentOffset + 4)
            {
                throw new ArgumentException("The 'head' table is too short.", nameof(tables));
            }
        }

        return [.. tables.OrderBy(table => table.Tag, StringComparer.Ordinal)];
    }

    /// <summary>
    ///     Rounds a length up to a multiple of 4.
    /// </summary>
    /// <param name="length">The length.</param>
    /// <returns>The padded length.</returns>
    private static int Pad(int length) => (length + 3) & ~3;

    /// <summary>
    ///     Finds the highest power of two that is at most a value.
    /// </summary>
    /// <param name="value">A positive value.</param>
    /// <returns>The power of two.</returns>
    private static int HighestPowerOfTwo(int value)
    {
        var power = 1;
        while (power * 2 <= value)
        {
            power *= 2;
        }

        return power;
    }

    /// <summary>
    ///     Writes a big-endian unsigned 16-bit value.
    /// </summary>
    /// <param name="output">The buffer.</param>
    /// <param name="offset">The position.</param>
    /// <param name="value">The value, 0 to 65535.</param>
    private static void WriteUInt16(byte[] output, int offset, int value)
    {
        output[offset] = (byte)(value >> 8);
        output[offset + 1] = (byte)value;
    }

    /// <summary>
    ///     Writes a big-endian unsigned 32-bit value.
    /// </summary>
    /// <param name="output">The buffer.</param>
    /// <param name="offset">The position.</param>
    /// <param name="value">The value.</param>
    private static void WriteUInt32(byte[] output, int offset, uint value)
    {
        output[offset] = (byte)(value >> 24);
        output[offset + 1] = (byte)(value >> 16);
        output[offset + 2] = (byte)(value >> 8);
        output[offset + 3] = (byte)value;
    }
}
