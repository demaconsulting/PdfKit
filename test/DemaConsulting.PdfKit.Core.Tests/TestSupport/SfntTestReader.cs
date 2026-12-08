using System.Buffers.Binary;
using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     An independent reader of standalone sfnt font programs, used to verify the font programs PdfKit writes.
/// </summary>
/// <remarks>
///     The reader shares no code with the library, so a test that checks a subset with it does not verify the
///     subsetter with the code under test. It reads the offset table and table directory, verifies each table
///     checksum and the whole-file checksum that <c>head.checkSumAdjustment</c> balances, and reads the glyph count,
///     the <c>loca</c> offsets, and the horizontal metrics. It assumes a standalone font (not a collection) and
///     throws on anything it cannot read, which fails the test. Instances are immutable.
/// </remarks>
internal sealed class SfntTestReader
{
    /// <summary>
    ///     The font program bytes.
    /// </summary>
    private readonly byte[] _data;

    /// <summary>
    ///     Initializes a new reader over a font program.
    /// </summary>
    /// <param name="data">The font program.</param>
    private SfntTestReader(byte[] data)
    {
        _data = data;
        SfntVersion = BinaryPrimitives.ReadUInt32BigEndian(data);
        var count = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4));
        SearchRange = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(6));
        EntrySelector = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(8));
        RangeShift = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(10));
        var tags = new List<string>();
        var tables = new Dictionary<string, (uint Checksum, int Offset, int Length)>(StringComparer.Ordinal);
        for (var index = 0; index < count; index++)
        {
            var record = data.AsSpan(12 + index * 16, 16);
            var tag = Encoding.ASCII.GetString(record[..4]);
            tags.Add(tag);
            tables.Add(tag, (
                BinaryPrimitives.ReadUInt32BigEndian(record[4..]),
                (int)BinaryPrimitives.ReadUInt32BigEndian(record[8..]),
                (int)BinaryPrimitives.ReadUInt32BigEndian(record[12..])));
        }

        DirectoryTags = tags;
        Tables = tables;
    }

    /// <summary>
    ///     Gets the sfnt version of the offset table.
    /// </summary>
    public uint SfntVersion { get; }

    /// <summary>
    ///     Gets the <c>searchRange</c> field of the offset table.
    /// </summary>
    public int SearchRange { get; }

    /// <summary>
    ///     Gets the <c>entrySelector</c> field of the offset table.
    /// </summary>
    public int EntrySelector { get; }

    /// <summary>
    ///     Gets the <c>rangeShift</c> field of the offset table.
    /// </summary>
    public int RangeShift { get; }

    /// <summary>
    ///     Gets the table tags in directory order.
    /// </summary>
    public IReadOnlyList<string> DirectoryTags { get; }

    /// <summary>
    ///     Gets the table records by tag.
    /// </summary>
    public IReadOnlyDictionary<string, (uint Checksum, int Offset, int Length)> Tables { get; }

    /// <summary>
    ///     Gets the glyph count from the <c>maxp</c> table.
    /// </summary>
    public int GlyphCount => BinaryPrimitives.ReadUInt16BigEndian(GetTable("maxp").AsSpan(4));

    /// <summary>
    ///     Gets the <c>indexToLocFormat</c> field of the <c>head</c> table.
    /// </summary>
    public int IndexToLocFormat => BinaryPrimitives.ReadInt16BigEndian(GetTable("head").AsSpan(50));

    /// <summary>
    ///     Gets the <c>numberOfHMetrics</c> field of the <c>hhea</c> table.
    /// </summary>
    public int NumberOfHMetrics => BinaryPrimitives.ReadUInt16BigEndian(GetTable("hhea").AsSpan(34));

    /// <summary>
    ///     Parses a font program.
    /// </summary>
    /// <param name="data">The standalone font program.</param>
    /// <returns>The reader.</returns>
    public static SfntTestReader Parse(byte[] data) => new(data);

    /// <summary>
    ///     Gets a copy of a table's bytes.
    /// </summary>
    /// <param name="tag">The table tag, which must be present.</param>
    /// <returns>The table bytes, without padding.</returns>
    public byte[] GetTable(string tag)
    {
        var (_, offset, length) = Tables[tag];
        return _data.AsSpan(offset, length).ToArray();
    }

    /// <summary>
    ///     Checks that every table record holds the checksum of its table, computed with
    ///     <c>head.checkSumAdjustment</c> as zero.
    /// </summary>
    /// <returns><see langword="true"/> when every checksum matches.</returns>
    public bool TableChecksumsValid()
    {
        foreach (var (tag, (checksum, offset, length)) in Tables)
        {
            var padded = new byte[(length + 3) & ~3];
            _data.AsSpan(offset, length).CopyTo(padded);
            if (tag == "head")
            {
                padded.AsSpan(8, 4).Clear();
            }

            if (Sum(padded) != checksum)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Checks that the whole file sums to 0xB1B0AFBA, as <c>head.checkSumAdjustment</c> requires.
    /// </summary>
    /// <returns><see langword="true"/> when the file checksum is balanced.</returns>
    public bool FileChecksumValid()
    {
        var padded = new byte[(_data.Length + 3) & ~3];
        _data.CopyTo(padded, 0);
        return Sum(padded) == 0xB1B0AFBA;
    }

    /// <summary>
    ///     Checks that every table starts on a 4-byte boundary and lies inside the file.
    /// </summary>
    /// <returns><see langword="true"/> when every table is aligned and in range.</returns>
    public bool TablesAlignedAndInRange() =>
        Tables.Values.All(table => table.Offset % 4 == 0 && (long)table.Offset + table.Length <= _data.Length);

    /// <summary>
    ///     Gets the length of each glyph from the <c>loca</c> table.
    /// </summary>
    /// <returns>The length of each glyph in the <c>glyf</c> table, by glyph ID.</returns>
    public int[] GetGlyphLengths()
    {
        var loca = GetTable("loca");
        var isLong = IndexToLocFormat == 1;
        var lengths = new int[GlyphCount];
        for (var glyph = 0; glyph < lengths.Length; glyph++)
        {
            lengths[glyph] = isLong
                ? (int)(BinaryPrimitives.ReadUInt32BigEndian(loca.AsSpan(4 * glyph + 4)) - BinaryPrimitives.ReadUInt32BigEndian(loca.AsSpan(4 * glyph)))
                : 2 * (BinaryPrimitives.ReadUInt16BigEndian(loca.AsSpan(2 * glyph + 2)) - BinaryPrimitives.ReadUInt16BigEndian(loca.AsSpan(2 * glyph)));
        }

        return lengths;
    }

    /// <summary>
    ///     Gets the data of one glyph from the <c>glyf</c> table.
    /// </summary>
    /// <param name="glyphId">The glyph ID.</param>
    /// <returns>The glyph bytes; empty for an empty glyph.</returns>
    public byte[] GetGlyph(int glyphId)
    {
        var loca = GetTable("loca");
        var start = IndexToLocFormat == 1
            ? (int)BinaryPrimitives.ReadUInt32BigEndian(loca.AsSpan(4 * glyphId))
            : 2 * BinaryPrimitives.ReadUInt16BigEndian(loca.AsSpan(2 * glyphId));
        return GetTable("glyf").AsSpan(start, GetGlyphLengths()[glyphId]).ToArray();
    }

    /// <summary>
    ///     Gets the advance width of a glyph from the <c>hmtx</c> table.
    /// </summary>
    /// <param name="glyphId">The glyph ID.</param>
    /// <returns>The advance width in font units.</returns>
    public int GetAdvanceWidth(int glyphId)
    {
        var index = Math.Min(glyphId, NumberOfHMetrics - 1);
        return BinaryPrimitives.ReadUInt16BigEndian(GetTable("hmtx").AsSpan(4 * index));
    }

    /// <summary>
    ///     Sums data as big-endian 32-bit words.
    /// </summary>
    /// <param name="padded">Data whose length is a multiple of 4.</param>
    /// <returns>The sum modulo 2³².</returns>
    private static uint Sum(byte[] padded)
    {
        uint sum = 0;
        for (var index = 0; index < padded.Length; index += 4)
        {
            sum = unchecked(sum + BinaryPrimitives.ReadUInt32BigEndian(padded.AsSpan(index)));
        }

        return sum;
    }
}
