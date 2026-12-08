namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Maps Unicode code points to glyph IDs through a font face's <c>cmap</c> table.
/// </summary>
/// <remarks>
///     <para>
///         Only the Unicode subtables are used: format 4 (segment mapping, Basic Multilingual Plane) and format 12
///         (segmented coverage, all of Unicode). The subtable is chosen by priority, first usable wins: (3, 10)
///         format 12, (0, 4) or (0, 6) format 12, (3, 1) format 4, (0, 3) format 4, any other (0, x) format 4, and
///         last the Windows Symbol encoding (3, 0) format 4. For a symbol subtable, a code point from U+0020 to
///         U+00FF without a direct mapping is looked up again as U+F000 plus the code, where symbol fonts place
///         their glyphs.
///     </para>
///     <para>
///         The table is read leniently because PdfKit only needs some usable subtable: each candidate is bounded by
///         both the <c>cmap</c> table and its own declared length and checked for the ordering its format
///         requires, and a malformed candidate is skipped in favor of the next one. When no candidate is usable,
///         every code point is unmapped. Format 12 subtables with more than 65,536 groups are skipped so that a
///         hostile count cannot exhaust memory. All offset arithmetic is done in 64 bits.
///     </para>
///     <para>
///         The lookup returns glyph ID 0 (<c>.notdef</c>) for unmapped code points and for mappings to glyph IDs the
///         face does not have. Ported and restricted from the CanvasNet <c>CmapTable</c> (DEMA Consulting, MIT
///         license). The class is immutable and thread-safe.
///     </para>
/// </remarks>
internal sealed class CmapTable
{
    /// <summary>
    ///     The maximum number of groups a format 12 subtable may state before it is rejected as malformed.
    /// </summary>
    /// <remarks>
    ///     Each group covers a whole range of code points, so even fonts covering all of Unicode need a few thousand
    ///     groups; the cap keeps the parallel group arrays to a few hundred kilobytes whatever the font states.
    /// </remarks>
    public const int MaxFormat12Groups = 65536;

    /// <summary>
    ///     The highest Unicode code point.
    /// </summary>
    private const int MaxCodePoint = 0x10FFFF;

    /// <summary>
    ///     The lookup of the selected subtable, or <see langword="null"/> when no subtable is usable.
    /// </summary>
    private readonly Func<int, int>? _lookup;

    /// <summary>
    ///     The glyph count of the face; mappings to glyph IDs at or above it are treated as unmapped.
    /// </summary>
    private readonly int _glyphCount;

    /// <summary>
    ///     Initializes a new table.
    /// </summary>
    /// <param name="lookup">The lookup of the selected subtable, or <see langword="null"/> for none.</param>
    /// <param name="glyphCount">The glyph count of the face.</param>
    private CmapTable(Func<int, int>? lookup, int glyphCount)
    {
        _lookup = lookup;
        _glyphCount = glyphCount;
    }

    /// <summary>
    ///     Gets a value indicating whether a usable Unicode subtable was found.
    /// </summary>
    public bool HasMappings => _lookup is not null;

    /// <summary>
    ///     Reads the <c>cmap</c> table of a face and selects its best usable Unicode subtable.
    /// </summary>
    /// <param name="face">The face; its <c>cmap</c> table is known to exist. Must not be null.</param>
    /// <returns>The table; it maps nothing when no subtable is usable.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="face"/> is null.</exception>
    public static CmapTable Read(SfntFace face)
    {
        ArgumentNullException.ThrowIfNull(face);
        if (!face.TryGetTable("cmap", out var table) || table.Length < 4)
        {
            return new CmapTable(null, face.GlyphCount);
        }

        // The encoding records must fit before any subtable is considered
        var data = face.Data;
        var recordCount = SfntReader.ReadUInt16(data, table.Offset + 2);
        if (4L + recordCount * 8L > table.Length)
        {
            return new CmapTable(null, face.GlyphCount);
        }

        // Try the candidates in priority order and keep the first one that parses
        var tableEnd = table.Offset + table.Length;
        foreach (var candidate in CollectCandidates(data, table, recordCount).OrderBy(candidate => candidate.Priority))
        {
            var subtableEnd = ComputeSubtableEnd(data, candidate.Offset, candidate.Format, tableEnd);
            if (subtableEnd is null)
            {
                continue;
            }

            var lookup = candidate.Format == 12
                ? TryParseFormat12(data, candidate.Offset, subtableEnd.Value)
                : TryParseFormat4(data, candidate.Offset, subtableEnd.Value);
            if (lookup is not null)
            {
                return new CmapTable(candidate.IsSymbol ? WrapSymbolLookup(lookup) : lookup, face.GlyphCount);
            }
        }

        return new CmapTable(null, face.GlyphCount);
    }

    /// <summary>
    ///     Looks up the glyph ID of a Unicode code point.
    /// </summary>
    /// <param name="codePoint">The code point; any value is accepted.</param>
    /// <returns>
    ///     The glyph ID, or 0 (<c>.notdef</c>) when the code point is unmapped, outside U+0000 to U+10FFFF, or mapped
    ///     to a glyph ID the face does not have.
    /// </returns>
    public int GetGlyphId(int codePoint)
    {
        if (_lookup is null || codePoint is < 0 or > MaxCodePoint)
        {
            return 0;
        }

        var glyphId = _lookup(codePoint);
        return glyphId < _glyphCount ? glyphId : 0;
    }

    /// <summary>
    ///     Reads the encoding records and returns the supported candidate subtables.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="table">The position of the <c>cmap</c> table.</param>
    /// <param name="recordCount">The number of encoding records, known to fit in the table.</param>
    /// <returns>The candidates with their priority, absolute offset, format, and symbol flag.</returns>
    private static List<(int Priority, int Offset, int Format, bool IsSymbol)> CollectCandidates(
        byte[] data, SfntTable table, int recordCount)
    {
        var candidates = new List<(int Priority, int Offset, int Format, bool IsSymbol)>();
        for (var index = 0; index < recordCount; index++)
        {
            // Skip records whose subtable format field is not inside the table
            var record = table.Offset + 4 + index * 8;
            var platformId = SfntReader.ReadUInt16(data, record);
            var encodingId = SfntReader.ReadUInt16(data, record + 2);
            var subtableOffset = SfntReader.ReadUInt32(data, record + 4);
            if (subtableOffset + 2L > table.Length)
            {
                continue;
            }

            var offset = table.Offset + (int)subtableOffset;
            var format = SfntReader.ReadUInt16(data, offset);
            var priority = ClassifyPriority(platformId, encodingId, format);
            if (priority >= 0)
            {
                candidates.Add((priority, offset, format, platformId == 3 && encodingId == 0));
            }
        }

        return candidates;
    }

    /// <summary>
    ///     Classifies the selection priority of a subtable.
    /// </summary>
    /// <param name="platformId">The platform ID of the encoding record.</param>
    /// <param name="encodingId">The encoding ID of the encoding record.</param>
    /// <param name="format">The subtable format.</param>
    /// <returns>The priority (lower is preferred), or −1 when the subtable is not a supported Unicode subtable.</returns>
    private static int ClassifyPriority(int platformId, int encodingId, int format) =>
        (platformId, encodingId, format) switch
        {
            (3, 10, 12) => 0,
            (0, 4 or 6, 12) => 1,
            (3, 1, 4) => 2,
            (0, 3, 4) => 3,
            (0, _, 4) => 4,
            (3, 0, 4) => 5,
            _ => -1,
        };

    /// <summary>
    ///     Computes the end of a subtable from its declared length, bounded by the <c>cmap</c> table.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="offset">The absolute position of the subtable.</param>
    /// <param name="format">The subtable format, 4 or 12.</param>
    /// <param name="tableEnd">The absolute end of the <c>cmap</c> table.</param>
    /// <returns>
    ///     The absolute end of the subtable, or <see langword="null"/> when its length field or declared length does
    ///     not fit in the table.
    /// </returns>
    private static int? ComputeSubtableEnd(byte[] data, int offset, int format, int tableEnd)
    {
        // Format 12 has a 32-bit length at +4; format 4 a 16-bit length at +2
        var lengthFieldEnd = offset + (format == 12 ? 8L : 4L);
        if (lengthFieldEnd > tableEnd)
        {
            return null;
        }

        long declaredLength = format == 12 ? SfntReader.ReadUInt32(data, offset + 4) : SfntReader.ReadUInt16(data, offset + 2);
        var end = offset + declaredLength;
        return end > tableEnd ? null : (int)end;
    }

    /// <summary>
    ///     Wraps the lookup of a symbol subtable so that a plain 8-bit code also finds the glyph at U+F000 plus the code.
    /// </summary>
    /// <param name="inner">The lookup of the symbol subtable.</param>
    /// <returns>The wrapped lookup.</returns>
    private static Func<int, int> WrapSymbolLookup(Func<int, int> inner) =>
        codePoint =>
        {
            var direct = inner(codePoint);
            return direct != 0 || codePoint is < 0x20 or > 0xFF ? direct : inner(0xF000 | codePoint);
        };

    /// <summary>
    ///     Parses a format 4 subtable and validates its segments.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="offset">The absolute position of the subtable.</param>
    /// <param name="end">The absolute end of the subtable.</param>
    /// <returns>The lookup, or <see langword="null"/> when the subtable is truncated or its segments are invalid.</returns>
    private static Func<int, int>? TryParseFormat4(byte[] data, int offset, int end)
    {
        // The header holds segCountX2, which must be even and non-zero
        if (offset + 14L > end)
        {
            return null;
        }

        var segCountX2 = SfntReader.ReadUInt16(data, offset + 6);
        if (segCountX2 == 0 || segCountX2 % 2 != 0)
        {
            return null;
        }

        // The four parallel arrays (with a pad word after endCode) must fit in the subtable
        var segCount = segCountX2 / 2;
        var endCodes = offset + 14L;
        var startCodes = endCodes + segCountX2 + 2;
        var idDeltas = startCodes + segCountX2;
        var idRangeOffsets = idDeltas + segCountX2;
        var glyphIdArray = idRangeOffsets + segCountX2;
        if (glyphIdArray > end)
        {
            return null;
        }

        var segments = new Format4Segment[segCount];
        for (var index = 0; index < segCount; index++)
        {
            segments[index] = new Format4Segment(
                SfntReader.ReadUInt16(data, (int)startCodes + 2 * index),
                SfntReader.ReadUInt16(data, (int)endCodes + 2 * index),
                SfntReader.ReadInt16(data, (int)idDeltas + 2 * index),
                SfntReader.ReadUInt16(data, (int)idRangeOffsets + 2 * index),
                (int)idRangeOffsets + 2 * index);
        }

        // Segments must be ordered, non-overlapping, and end with the 0xFFFF terminator
        for (var index = 0; index < segCount; index++)
        {
            var segment = segments[index];
            if (segment.Start > segment.End ||
                (index > 0 && segments[index - 1].End >= segment.Start))
            {
                return null;
            }
        }

        if (segments[^1].End != 0xFFFF || segments[^1].Start != 0xFFFF)
        {
            return null;
        }

        var arrayStart = (int)glyphIdArray;
        return codePoint => LookupFormat4(data, segments, codePoint, arrayStart, end);
    }

    /// <summary>
    ///     Looks up a code point in validated format 4 segments.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="segments">The validated segments in ascending order.</param>
    /// <param name="codePoint">The code point.</param>
    /// <param name="glyphIdArray">The absolute position of the glyph ID array.</param>
    /// <param name="end">The absolute end of the subtable.</param>
    /// <returns>The glyph ID, or 0 when unmapped or when an indirect entry lies outside the glyph ID array.</returns>
    private static int LookupFormat4(byte[] data, Format4Segment[] segments, int codePoint, int glyphIdArray, int end)
    {
        if (codePoint > 0xFFFF)
        {
            return 0;
        }

        // Find the first segment whose end is at or after the code point
        foreach (var segment in segments)
        {
            if (codePoint > segment.End)
            {
                continue;
            }

            if (codePoint < segment.Start)
            {
                return 0;
            }

            // A zero range offset maps by delta; otherwise the glyph ID array is indexed relative to the record
            if (segment.IdRangeOffset == 0)
            {
                return (codePoint + segment.IdDelta) & 0xFFFF;
            }

            var address = (long)segment.IdRangeOffsetPosition + segment.IdRangeOffset + 2L * (codePoint - segment.Start);
            if (address < glyphIdArray || address + 2 > end)
            {
                return 0;
            }

            var glyphId = SfntReader.ReadUInt16(data, (int)address);
            return glyphId == 0 ? 0 : (glyphId + segment.IdDelta) & 0xFFFF;
        }

        return 0;
    }

    /// <summary>
    ///     Parses a format 12 subtable and validates its groups.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="offset">The absolute position of the subtable.</param>
    /// <param name="end">The absolute end of the subtable.</param>
    /// <returns>
    ///     The lookup, or <see langword="null"/> when the subtable is truncated, states too many groups, or its groups
    ///     are unordered, overlapping, or beyond U+10FFFF.
    /// </returns>
    private static Func<int, int>? TryParseFormat12(byte[] data, int offset, int end)
    {
        // Reject a hostile group count before allocating anything
        if (offset + 16L > end)
        {
            return null;
        }

        var groupCount = SfntReader.ReadUInt32(data, offset + 12);
        if (groupCount > MaxFormat12Groups || offset + 16L + groupCount * 12L > end)
        {
            return null;
        }

        // Read the groups, which must be ordered and non-overlapping for the binary search
        var groups = new Format12Group[groupCount];
        for (var index = 0; index < groups.Length; index++)
        {
            var position = offset + 16 + index * 12;
            var group = new Format12Group(
                SfntReader.ReadUInt32(data, position),
                SfntReader.ReadUInt32(data, position + 4),
                SfntReader.ReadUInt32(data, position + 8));
            if (group.Start > group.End || group.End > MaxCodePoint ||
                (index > 0 && groups[index - 1].End >= group.Start))
            {
                return null;
            }

            groups[index] = group;
        }

        return codePoint => LookupFormat12(groups, codePoint);
    }

    /// <summary>
    ///     Looks up a code point in validated format 12 groups by binary search.
    /// </summary>
    /// <param name="groups">The validated groups in ascending order.</param>
    /// <param name="codePoint">The non-negative code point.</param>
    /// <returns>The glyph ID, or 0 when unmapped or when the glyph ID would not fit in an integer.</returns>
    private static int LookupFormat12(Format12Group[] groups, int codePoint)
    {
        var code = (uint)codePoint;
        var low = 0;
        var high = groups.Length - 1;
        while (low <= high)
        {
            var middle = low + (high - low) / 2;
            var group = groups[middle];
            if (code < group.Start)
            {
                high = middle - 1;
            }
            else if (code > group.End)
            {
                low = middle + 1;
            }
            else
            {
                // Compute in 64 bits so that a huge start glyph ID cannot wrap to a small, plausible one
                var glyphId = (long)group.StartGlyphId + (code - group.Start);
                return glyphId > int.MaxValue ? 0 : (int)glyphId;
            }
        }

        return 0;
    }

    /// <summary>
    ///     One validated segment of a format 4 subtable.
    /// </summary>
    /// <param name="Start">The first code of the segment.</param>
    /// <param name="End">The last code of the segment.</param>
    /// <param name="IdDelta">The delta added to the code or to the indirect glyph ID.</param>
    /// <param name="IdRangeOffset">The byte offset from the range offset record to the glyph IDs, or 0 for delta mapping.</param>
    /// <param name="IdRangeOffsetPosition">The absolute position of the segment's range offset record.</param>
    private readonly record struct Format4Segment(int Start, int End, int IdDelta, int IdRangeOffset, int IdRangeOffsetPosition);

    /// <summary>
    ///     One validated group of a format 12 subtable.
    /// </summary>
    /// <param name="Start">The first code point of the group.</param>
    /// <param name="End">The last code point of the group.</param>
    /// <param name="StartGlyphId">The glyph ID of the first code point.</param>
    private readonly record struct Format12Group(uint Start, uint End, uint StartGlyphId);
}
