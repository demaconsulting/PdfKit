namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     The horizontal kerning pairs of a font face's <c>kern</c> table.
/// </summary>
/// <remarks>
///     <para>
///         Only the classic (Microsoft, version 0) <c>kern</c> table is read, and in it only the first subtable that
///         is format 0, horizontal, not cross-stream, and not minimum values: the subtable every kerned TrueType font
///         that has a <c>kern</c> table carries. Apple's version 1 table and the other subtable formats are not read,
///         because applying them needs a shaping engine, which is outside PdfKit's scope; such fonts are simply not
///         kerned by this table. The <c>GPOS</c> table is read by <see cref="SfntGposKerning"/>, which takes
///         precedence over this table (see <see cref="SfntFace.GetKerning"/>).
///     </para>
///     <para>
///         Kerning only changes spacing, so the table is read leniently: a damaged header yields no kerning instead
///         of an error, and the number of pairs is bounded by the bytes the subtable really holds (its declared length,
///         or for the last subtable the end of the table, since some fonts state a length that overflowed 16 bits), so
///         a wrong count can neither read past the table, nor read the bytes of a following subtable as pairs, nor
///         allocate more memory than the table size justifies. Pairs that the font
///         does not sort are sorted here; of duplicate pairs the first wins. The class is immutable and thread-safe.
///     </para>
/// </remarks>
internal sealed class SfntKernTable
{
    /// <summary>
    ///     The size in bytes of the <c>kern</c> table header (version and table count).
    /// </summary>
    private const int TableHeaderSize = 4;

    /// <summary>
    ///     The size in bytes of a subtable header (version, length, and coverage).
    /// </summary>
    private const int SubtableHeaderSize = 6;

    /// <summary>
    ///     The size in bytes of the format 0 header (pair count and three binary search fields).
    /// </summary>
    private const int Format0HeaderSize = 8;

    /// <summary>
    ///     The size in bytes of one format 0 kerning pair (left glyph, right glyph, and value).
    /// </summary>
    private const int PairSize = 6;

    /// <summary>
    ///     The coverage bit that marks a subtable as horizontal kerning.
    /// </summary>
    private const int HorizontalFlag = 0x0001;

    /// <summary>
    ///     The coverage bits that mark minimum values (bit 1) or cross-stream kerning (bit 2), which are not
    ///     ordinary pair adjustments.
    /// </summary>
    private const int UnsupportedFlags = 0x0006;

    /// <summary>
    ///     The pair keys (<c>left &lt;&lt; 16 | right</c>), sorted ascending for binary search.
    /// </summary>
    private readonly uint[] _keys;

    /// <summary>
    ///     The adjustment of each pair in font units, parallel to <see cref="_keys"/>.
    /// </summary>
    private readonly short[] _values;

    /// <summary>
    ///     Initializes a new table from sorted, distinct pair keys and their values.
    /// </summary>
    /// <param name="keys">The sorted, distinct pair keys.</param>
    /// <param name="values">The adjustment of each pair.</param>
    private SfntKernTable(uint[] keys, short[] values)
    {
        _keys = keys;
        _values = values;
    }

    /// <summary>
    ///     Gets the table without kerning pairs, used for faces without a usable <c>kern</c> table.
    /// </summary>
    public static SfntKernTable Empty { get; } = new([], []);

    /// <summary>
    ///     Gets the number of distinct kerning pairs.
    /// </summary>
    public int PairCount => _keys.Length;

    /// <summary>
    ///     Reads the kerning pairs of a <c>kern</c> table.
    /// </summary>
    /// <param name="table">The bytes of the <c>kern</c> table; may be empty when the face has none.</param>
    /// <returns>The pairs of the first usable subtable, or <see cref="Empty"/> when there is none.</returns>
    public static SfntKernTable Read(ReadOnlySpan<byte> table)
    {
        // Only the version 0 table is read; Apple's version 1 table starts with a 32-bit version 0x00010000
        if (table.Length < TableHeaderSize || SfntReader.ReadUInt16(table, 0) != 0)
        {
            return Empty;
        }

        // Walk the subtables until the first horizontal format 0 subtable of ordinary pair adjustments
        var subtableCount = SfntReader.ReadUInt16(table, 2);
        var position = TableHeaderSize;
        for (var index = 0; index < subtableCount && position + SubtableHeaderSize <= table.Length; index++)
        {
            var length = SfntReader.ReadUInt16(table, position + 2);
            var coverage = SfntReader.ReadUInt16(table, position + 4);
            var format = coverage >> 8;
            if (format == 0 && (coverage & HorizontalFlag) != 0 && (coverage & UnsupportedFlags) == 0)
            {
                // The declared length bounds the pairs, so the bytes of a following subtable are never read as pairs.
                // The last subtable alone may run to the table end: some fonts state a length that overflowed
                // 16 bits, and no subtable can follow to be confused with
                var isLast = index == subtableCount - 1;
                if (!isLast && length < SubtableHeaderSize)
                {
                    return Empty;
                }

                var end = isLast ? table.Length : Math.Min(table.Length, position + length);
                return ReadFormat0(table[(position + SubtableHeaderSize)..end]);
            }

            // A length shorter than the header cannot advance to the next subtable, so stop looking
            if (length < SubtableHeaderSize)
            {
                break;
            }

            position += length;
        }

        return Empty;
    }

    /// <summary>
    ///     Gets the kerning adjustment of a glyph pair.
    /// </summary>
    /// <param name="left">The glyph ID of the first glyph.</param>
    /// <param name="right">The glyph ID of the glyph that follows it.</param>
    /// <returns>
    ///     The adjustment in font units (negative moves the right glyph closer), or 0 when the pair is not kerned or
    ///     either ID is outside 0 to 65535.
    /// </returns>
    public int GetKerning(int left, int right)
    {
        // Glyph IDs are 16-bit; any other value cannot be in the table
        if (left is < 0 or > ushort.MaxValue || right is < 0 or > ushort.MaxValue)
        {
            return 0;
        }

        var index = Array.BinarySearch(_keys, ((uint)left << 16) | (uint)right);
        return index >= 0 ? _values[index] : 0;
    }

    /// <summary>
    ///     Reads the pairs of a format 0 subtable.
    /// </summary>
    /// <param name="body">
    ///     The subtable bytes after its header, up to the end of the subtable as its length states, or up to the end of
    ///     the <c>kern</c> table for the last subtable.
    /// </param>
    /// <returns>The pairs, or <see cref="Empty"/> when the format 0 header does not fit.</returns>
    private static SfntKernTable ReadFormat0(ReadOnlySpan<byte> body)
    {
        if (body.Length < Format0HeaderSize)
        {
            return Empty;
        }

        // Bound the stated pair count by the bytes present, which a following subtable's bytes are not part of
        var stated = SfntReader.ReadUInt16(body, 0);
        var count = Math.Min(stated, (body.Length - Format0HeaderSize) / PairSize);
        var pairs = new List<(uint Key, short Value)>(count);
        for (var index = 0; index < count; index++)
        {
            var position = Format0HeaderSize + index * PairSize;
            var key = ((uint)SfntReader.ReadUInt16(body, position) << 16) | SfntReader.ReadUInt16(body, position + 2);
            pairs.Add((key, SfntReader.ReadInt16(body, position + 4)));
        }

        // Sort stably by key and keep the first of duplicate pairs so the lookup is deterministic
        var ordered = pairs.Select((pair, order) => (pair.Key, pair.Value, Order: order))
            .OrderBy(pair => pair.Key)
            .ThenBy(pair => pair.Order)
            .ToList();
        var keys = new List<uint>(ordered.Count);
        var values = new List<short>(ordered.Count);
        foreach (var (key, value, _) in ordered)
        {
            if (keys.Count == 0 || keys[^1] != key)
            {
                keys.Add(key);
                values.Add(value);
            }
        }

        return new SfntKernTable([.. keys], [.. values]);
    }
}
