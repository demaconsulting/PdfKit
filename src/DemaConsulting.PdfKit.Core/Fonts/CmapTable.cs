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
///     <para>
///         Decoding the fonts of existing documents needs more than the Unicode lookup (ISO 32000-2 §9.6.5.4): a
///         simple TrueType font selects glyphs by its single-byte codes through the (3, 0) or (1, 0) subtable, and
///         by Unicode values through the (3, 1) subtable only. <see cref="ReadSubtable"/> therefore reads one exact
///         subtable by platform and encoding ID, in format 0, 4, 6, or 12, and looks up raw codes without the symbol
///         retry; <see cref="ReadUnicode"/> selects the best Unicode subtable leaving out (3, 0); both read from the
///         raw table position of a leniently read embedded program. <see cref="TryGetCode"/> maps a glyph back to the
///         lowest code that selects it, from a reverse map built on first use.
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
    ///     The lowest code of each glyph the selected subtable maps, built on first use.
    /// </summary>
    private readonly Lazy<Dictionary<int, int>> _reverse;

    /// <summary>
    ///     Initializes a new table.
    /// </summary>
    /// <param name="subtable">The selected subtable, or <see langword="null"/> for none.</param>
    /// <param name="symbolRetry">Whether an unmapped 8-bit code is looked up again at U+F000 plus the code.</param>
    /// <param name="glyphCount">The glyph count of the face.</param>
    private CmapTable(ParsedSubtable? subtable, bool symbolRetry, int glyphCount)
    {
        _lookup = symbolRetry && subtable is not null ? WrapSymbolLookup(subtable.Lookup) : subtable?.Lookup;
        _glyphCount = glyphCount;
        _reverse = new Lazy<Dictionary<int, int>>(() => BuildReverseMap(subtable, glyphCount));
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
        return face.TryGetTable("cmap", out var table)
            ? SelectUnicode(face.Data, table, face.GlyphCount, includeSymbol: true)
            : new CmapTable(null, false, face.GlyphCount);
    }

    /// <summary>
    ///     Reads a <c>cmap</c> table at a raw position and selects its best usable Unicode subtable, leaving out the
    ///     (3, 0) symbol subtable.
    /// </summary>
    /// <remarks>
    ///     Used for the fonts of existing documents, whose (3, 0) subtable maps single-byte codes rather than Unicode
    ///     values and is read with <see cref="ReadSubtable"/> instead.
    /// </remarks>
    /// <param name="data">The font data; must not be null.</param>
    /// <param name="table">The position of the <c>cmap</c> table, inside the data.</param>
    /// <param name="glyphCount">The glyph count; mappings to glyph IDs at or above it are unmapped.</param>
    /// <returns>The table; it maps nothing when no Unicode subtable is usable.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    public static CmapTable ReadUnicode(byte[] data, SfntTable table, int glyphCount)
    {
        ArgumentNullException.ThrowIfNull(data);
        return SelectUnicode(data, table, glyphCount, includeSymbol: false);
    }

    /// <summary>
    ///     Reads one exact subtable of a <c>cmap</c> table at a raw position, by platform and encoding ID.
    /// </summary>
    /// <remarks>
    ///     The first record with the IDs whose subtable is a usable format 0, 4, 6, or 12 subtable is used. Codes are
    ///     looked up as they are, without the symbol retry of <see cref="Read"/>.
    /// </remarks>
    /// <param name="data">The font data; must not be null.</param>
    /// <param name="table">The position of the <c>cmap</c> table, inside the data.</param>
    /// <param name="platformId">The platform ID, for example 3 (Windows) or 1 (Macintosh).</param>
    /// <param name="encodingId">The encoding ID, for example 0 (Symbol or Roman) or 1 (Unicode BMP).</param>
    /// <param name="glyphCount">The glyph count; mappings to glyph IDs at or above it are unmapped.</param>
    /// <returns>The table; it maps nothing when the table has no usable subtable with the IDs.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    public static CmapTable ReadSubtable(byte[] data, SfntTable table, int platformId, int encodingId, int glyphCount)
    {
        ArgumentNullException.ThrowIfNull(data);
        var subtable = ReadRecords(data, table)
            .Where(record => record.PlatformId == platformId && record.EncodingId == encodingId)
            .Select(record => TryParse(data, record, table.Offset + table.Length))
            .FirstOrDefault(parsed => parsed is not null);
        return new CmapTable(subtable, false, glyphCount);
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
    ///     Finds the lowest code (or code point) of the selected subtable that maps to a glyph.
    /// </summary>
    /// <remarks>
    ///     The reverse map is built from the subtable's mappings on the first call, at most once per table, and holds
    ///     one entry per mapped glyph.
    /// </remarks>
    /// <param name="glyphId">The glyph ID; glyph 0 (<c>.notdef</c>) never has a code.</param>
    /// <param name="code">The lowest code that maps to the glyph; 0 when none does.</param>
    /// <returns><see langword="true"/> when a code maps to the glyph.</returns>
    public bool TryGetCode(int glyphId, out int code)
    {
        code = 0;
        return glyphId > 0 && _reverse.Value.TryGetValue(glyphId, out code);
    }

    /// <summary>
    ///     Selects the best usable Unicode subtable of a <c>cmap</c> table.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="table">The position of the <c>cmap</c> table.</param>
    /// <param name="glyphCount">The glyph count.</param>
    /// <param name="includeSymbol">Whether the (3, 0) symbol subtable is a candidate, with the symbol retry.</param>
    /// <returns>The table; it maps nothing when no candidate is usable.</returns>
    private static CmapTable SelectUnicode(byte[] data, SfntTable table, int glyphCount, bool includeSymbol)
    {
        // Try the candidates in priority order and keep the first one that parses
        var candidates = ReadRecords(data, table)
            .Select(record => (Record: record, Priority: ClassifyPriority(record.PlatformId, record.EncodingId, record.Format)))
            .Where(candidate => candidate.Priority >= 0 && (includeSymbol || !candidate.Record.IsSymbol))
            .OrderBy(candidate => candidate.Priority);
        foreach (var (record, _) in candidates)
        {
            if (TryParse(data, record, table.Offset + table.Length) is { } subtable)
            {
                return new CmapTable(subtable, record.IsSymbol, glyphCount);
            }
        }

        return new CmapTable(null, false, glyphCount);
    }

    /// <summary>
    ///     Reads the encoding records whose subtable format field lies inside the table.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="table">The position of the <c>cmap</c> table.</param>
    /// <returns>The records in table order; none when the table is too short for its record count.</returns>
    private static List<EncodingRecord> ReadRecords(byte[] data, SfntTable table)
    {
        // The encoding records must fit before any subtable is considered
        var records = new List<EncodingRecord>();
        if (table.Length < 4 || (long)table.Offset + table.Length > data.Length)
        {
            return records;
        }

        var recordCount = SfntReader.ReadUInt16(data, table.Offset + 2);
        if (4L + recordCount * 8L > table.Length)
        {
            return records;
        }

        for (var index = 0; index < recordCount; index++)
        {
            // Skip records whose subtable format field is not inside the table
            var record = table.Offset + 4 + index * 8;
            var subtableOffset = SfntReader.ReadUInt32(data, record + 4);
            if (subtableOffset + 2L > table.Length)
            {
                continue;
            }

            var offset = table.Offset + (int)subtableOffset;
            records.Add(new EncodingRecord(
                SfntReader.ReadUInt16(data, record),
                SfntReader.ReadUInt16(data, record + 2),
                offset,
                SfntReader.ReadUInt16(data, offset)));
        }

        return records;
    }

    /// <summary>
    ///     Classifies the selection priority of a Unicode subtable.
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
    ///     Parses a subtable of a supported format within its declared length.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="record">The encoding record of the subtable.</param>
    /// <param name="tableEnd">The absolute end of the <c>cmap</c> table.</param>
    /// <returns>The subtable, or <see langword="null"/> when its format is not 0, 4, 6, or 12 or it is malformed.</returns>
    private static ParsedSubtable? TryParse(byte[] data, EncodingRecord record, int tableEnd)
    {
        if (record.Format is not (0 or 4 or 6 or 12) ||
            ComputeSubtableEnd(data, record.Offset, record.Format, tableEnd) is not { } end)
        {
            return null;
        }

        return record.Format switch
        {
            0 => TryParseFormat0(data, record.Offset, end),
            4 => TryParseFormat4(data, record.Offset, end),
            6 => TryParseFormat6(data, record.Offset, end),
            _ => TryParseFormat12(data, record.Offset, end),
        };
    }

    /// <summary>
    ///     Computes the end of a subtable from its declared length, bounded by the <c>cmap</c> table.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="offset">The absolute position of the subtable.</param>
    /// <param name="format">The subtable format: 0, 4, or 6 with a 16-bit length, or 12 with a 32-bit length.</param>
    /// <param name="tableEnd">The absolute end of the <c>cmap</c> table.</param>
    /// <returns>
    ///     The absolute end of the subtable, or <see langword="null"/> when its length field or declared length does
    ///     not fit in the table.
    /// </returns>
    private static int? ComputeSubtableEnd(byte[] data, int offset, int format, int tableEnd)
    {
        // Format 12 has a 32-bit length at +4; formats 0, 4, and 6 a 16-bit length at +2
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
    /// <returns>The subtable, or <see langword="null"/> when it is truncated or its segments are invalid.</returns>
    private static ParsedSubtable? TryParseFormat4(byte[] data, int offset, int end)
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
        return new ParsedSubtable(
            codePoint => LookupFormat4(data, segments, codePoint, arrayStart, end),
            () => EnumerateFormat4(data, segments, arrayStart, end));
    }

    /// <summary>
    ///     Enumerates the mappings of validated format 4 segments.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="segments">The validated segments in ascending order.</param>
    /// <param name="glyphIdArray">The absolute position of the glyph ID array.</param>
    /// <param name="end">The absolute end of the subtable.</param>
    /// <returns>Each code of each segment with its glyph ID, in ascending code order.</returns>
    private static IEnumerable<(int Code, int GlyphId)> EnumerateFormat4(
        byte[] data, Format4Segment[] segments, int glyphIdArray, int end)
    {
        foreach (var segment in segments)
        {
            for (var code = segment.Start; code <= segment.End; code++)
            {
                yield return (code, LookupSegment(data, segment, code, glyphIdArray, end));
            }
        }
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

            return codePoint < segment.Start ? 0 : LookupSegment(data, segment, codePoint, glyphIdArray, end);
        }

        return 0;
    }

    /// <summary>
    ///     Looks up a code point inside one validated format 4 segment.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="segment">The segment, which contains the code point.</param>
    /// <param name="codePoint">The code point.</param>
    /// <param name="glyphIdArray">The absolute position of the glyph ID array.</param>
    /// <param name="end">The absolute end of the subtable.</param>
    /// <returns>The glyph ID, or 0 when an indirect entry is 0 or lies outside the glyph ID array.</returns>
    private static int LookupSegment(byte[] data, Format4Segment segment, int codePoint, int glyphIdArray, int end)
    {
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

    /// <summary>
    ///     Parses a format 12 subtable and validates its groups.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="offset">The absolute position of the subtable.</param>
    /// <param name="end">The absolute end of the subtable.</param>
    /// <returns>
    ///     The subtable, or <see langword="null"/> when it is truncated, states too many groups, or its groups are
    ///     unordered, overlapping, or beyond U+10FFFF.
    /// </returns>
    private static ParsedSubtable? TryParseFormat12(byte[] data, int offset, int end)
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

        return new ParsedSubtable(codePoint => LookupFormat12(groups, codePoint), () => EnumerateFormat12(groups));
    }

    /// <summary>
    ///     Enumerates the mappings of validated format 12 groups.
    /// </summary>
    /// <param name="groups">The validated groups in ascending order, all within U+0000 to U+10FFFF.</param>
    /// <returns>Each code point of each group with its glyph ID, in ascending order.</returns>
    private static IEnumerable<(int Code, int GlyphId)> EnumerateFormat12(Format12Group[] groups)
    {
        foreach (var group in groups)
        {
            for (var code = group.Start; code <= group.End; code++)
            {
                var glyphId = (long)group.StartGlyphId + (code - group.Start);
                yield return ((int)code, glyphId > int.MaxValue ? 0 : (int)glyphId);
            }
        }
    }

    /// <summary>
    ///     Parses a format 0 subtable: one glyph ID byte for each of the 256 single-byte codes.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="offset">The absolute position of the subtable.</param>
    /// <param name="end">The absolute end of the subtable.</param>
    /// <returns>The subtable, or <see langword="null"/> when its 256 entries do not fit.</returns>
    private static ParsedSubtable? TryParseFormat0(byte[] data, int offset, int end)
    {
        // The header (format, length, language) is followed by the 256 glyph IDs
        var array = offset + 6;
        if (array + 256L > end)
        {
            return null;
        }

        return new ParsedSubtable(
            code => code is >= 0 and < 256 ? data[array + code] : 0,
            () => Enumerable.Range(0, 256).Select(code => (code, (int)data[array + code])));
    }

    /// <summary>
    ///     Parses a format 6 subtable: a dense run of two-byte glyph IDs from a first code.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="offset">The absolute position of the subtable.</param>
    /// <param name="end">The absolute end of the subtable.</param>
    /// <returns>The subtable, or <see langword="null"/> when its header or entries do not fit.</returns>
    private static ParsedSubtable? TryParseFormat6(byte[] data, int offset, int end)
    {
        // The header holds the first code and the entry count; the entries follow
        if (offset + 10L > end)
        {
            return null;
        }

        var firstCode = SfntReader.ReadUInt16(data, offset + 6);
        var entryCount = SfntReader.ReadUInt16(data, offset + 8);
        var array = offset + 10;
        if (array + 2L * entryCount > end)
        {
            return null;
        }

        return new ParsedSubtable(
            code => code >= firstCode && code < firstCode + entryCount
                ? SfntReader.ReadUInt16(data, array + 2 * (code - firstCode))
                : 0,
            () => Enumerable.Range(0, entryCount)
                .Select(index => (firstCode + index, (int)SfntReader.ReadUInt16(data, array + 2 * index))));
    }

    /// <summary>
    ///     Builds the reverse map of a subtable: the lowest code of each glyph it maps.
    /// </summary>
    /// <param name="subtable">The subtable, or <see langword="null"/> for none.</param>
    /// <param name="glyphCount">The glyph count; mappings to glyph 0 or beyond it are left out.</param>
    /// <returns>The glyph to code map; empty for no subtable.</returns>
    private static Dictionary<int, int> BuildReverseMap(ParsedSubtable? subtable, int glyphCount)
    {
        var reverse = new Dictionary<int, int>();
        if (subtable is null)
        {
            return reverse;
        }

        foreach (var (code, glyphId) in subtable.Mappings())
        {
            if (glyphId > 0 && glyphId < glyphCount)
            {
                reverse.TryAdd(glyphId, code);
            }
        }

        return reverse;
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
    ///     One encoding record of a <c>cmap</c> table with its subtable's position and format.
    /// </summary>
    /// <param name="PlatformId">The platform ID.</param>
    /// <param name="EncodingId">The platform-specific encoding ID.</param>
    /// <param name="Offset">The absolute position of the subtable.</param>
    /// <param name="Format">The subtable format.</param>
    private readonly record struct EncodingRecord(int PlatformId, int EncodingId, int Offset, int Format)
    {
        /// <summary>
        ///     Gets a value indicating whether the record is the Windows Symbol encoding (3, 0).
        /// </summary>
        public bool IsSymbol => PlatformId == 3 && EncodingId == 0;
    }

    /// <summary>
    ///     A parsed, validated subtable: its lookup and the enumeration of its mappings.
    /// </summary>
    /// <param name="Lookup">Returns the glyph ID of a code, or 0 when unmapped.</param>
    /// <param name="Mappings">Enumerates every code the subtable covers with its glyph ID, in ascending code order.</param>
    private sealed record ParsedSubtable(Func<int, int> Lookup, Func<IEnumerable<(int Code, int GlyphId)>> Mappings);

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
