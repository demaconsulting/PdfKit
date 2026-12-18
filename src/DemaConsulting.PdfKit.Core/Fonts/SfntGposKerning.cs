using System.Buffers.Binary;
using System.Numerics;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     The horizontal pair kerning of a font face's <c>GPOS</c> table: the pair adjustment lookups (type 2, directly or
///     through an Extension lookup, type 9) of the <c>kern</c> feature.
/// </summary>
/// <remarks>
///     <para>
///         PdfKit does not shape text, so only what a plain pair of neighboring glyphs needs is read: the
///         <c>kern</c> feature of the <c>DFLT</c> script's default language system, or when that has none, of the
///         <c>latn</c> script's default language system; its pair adjustment lookups, in lookup list order, with
///         PairPos subtable formats 1 (glyph pairs) and 2 (class pairs), their Coverage (formats 1 and 2) and ClassDef
///         (formats 1 and 2) tables; and from the value records only the <c>XAdvance</c> of the first glyph. Within a
///         lookup the first subtable that applies to the pair wins; the values of different lookups add up. The
///         format 2 ranges of a Coverage or ClassDef table must be sorted by start and must not overlap, as the binary
///         search that reads them requires; a subtable with such a table that is not is skipped as damaged.
///     </para>
///     <para>
///         What is ignored, so that fonts are never mispositioned by a half implementation: the second glyph's value
///         record, device and variation tables, placement and vertical adjustments, the lookup flags (ignored marks,
///         ligatures, or base glyphs, mark filtering sets, and right-to-left) because neighbors are always the
///         adjacent glyphs, other language systems and scripts, contextual and chaining lookups (types 7 and 8),
///         mark and cursive attachment (types 3 to 6), and all <c>GSUB</c> substitution. A font whose <c>kern</c>
///         feature uses only such lookups has no usable GPOS kerning (<see cref="HasKerning"/> is false), and so
///         falls back to its <c>kern</c> table.
///     </para>
///     <para>
///         Font tables are hostile input: every read is bounds-checked against the table and a failed read ends the
///         lookup as "not kerned" instead of throwing; offsets and counts that do not fit the table make the damaged
///         subtable, or when the script, feature, or lookup lists are damaged the whole table, unusable; and the
///         number of kern lookups, subtables, and class pairs is limited. The parse happens once, in
///         <see cref="Read"/>; the instance is immutable and thread-safe.
///     </para>
/// </remarks>
internal sealed class SfntGposKerning
{
    /// <summary>
    ///     The most lookups the <c>kern</c> feature may refer to; a table that states more is unusable.
    /// </summary>
    public const int MaxLookups = 64;

    /// <summary>
    ///     The most subtables of all kern lookups together; a table that states more is unusable.
    /// </summary>
    public const int MaxSubtables = 1024;

    /// <summary>
    ///     The most class pairs (<c>class1Count</c> times <c>class2Count</c>) a format 2 subtable may state; a
    ///     subtable that states more is skipped.
    /// </summary>
    public const int MaxClassPairs = 1 << 22;

    /// <summary>
    ///     The size in bytes of the <c>GPOS</c> header up to the lookup list offset.
    /// </summary>
    private const int HeaderSize = 10;

    /// <summary>
    ///     The script tag <c>DFLT</c>.
    /// </summary>
    private const long DefaultScriptTag = 0x44464C54;

    /// <summary>
    ///     The script tag <c>latn</c>.
    /// </summary>
    private const long LatinScriptTag = 0x6C61746E;

    /// <summary>
    ///     The feature tag <c>kern</c>.
    /// </summary>
    private const long KernFeatureTag = 0x6B65726E;

    /// <summary>
    ///     The lookup type of a pair adjustment (PairPos).
    /// </summary>
    private const int PairAdjustmentLookup = 2;

    /// <summary>
    ///     The lookup type of an Extension positioning lookup.
    /// </summary>
    private const int ExtensionLookup = 9;

    /// <summary>
    ///     The required feature index value that states there is no required feature.
    /// </summary>
    private const int NoRequiredFeature = 0xFFFF;

    /// <summary>
    ///     The value format bit of an <c>XAdvance</c> value.
    /// </summary>
    private const int XAdvanceFlag = 0x0004;

    /// <summary>
    ///     The value format bits of <c>XPlacement</c> and <c>YPlacement</c>, the values before <c>XAdvance</c>.
    /// </summary>
    private const int PlacementFlags = 0x0003;

    /// <summary>
    ///     The value format bits that state a value (the bits 0 to 7); the other bits are reserved.
    /// </summary>
    private const int ValueFlags = 0x00FF;

    /// <summary>
    ///     The script tags that are searched for the <c>kern</c> feature, in order.
    /// </summary>
    private static readonly long[] ScriptTags = [DefaultScriptTag, LatinScriptTag];

    /// <summary>
    ///     The bytes of the <c>GPOS</c> table.
    /// </summary>
    private readonly ReadOnlyMemory<byte> _table;

    /// <summary>
    ///     The usable PairPos subtables of each kern lookup, in lookup list order.
    /// </summary>
    private readonly PairPosSubtable[][] _lookups;

    /// <summary>
    ///     Initializes a new instance from the parsed lookups.
    /// </summary>
    /// <param name="table">The bytes of the <c>GPOS</c> table.</param>
    /// <param name="lookups">The usable subtables of each kern lookup.</param>
    private SfntGposKerning(ReadOnlyMemory<byte> table, PairPosSubtable[][] lookups)
    {
        _table = table;
        _lookups = lookups;
    }

    /// <summary>
    ///     Gets the instance without kerning, used for faces without a usable <c>GPOS</c> kern feature.
    /// </summary>
    public static SfntGposKerning Empty { get; } = new(ReadOnlyMemory<byte>.Empty, []);

    /// <summary>
    ///     Gets a value indicating whether the <c>GPOS</c> table has a <c>kern</c> feature with at least one usable
    ///     pair adjustment subtable. When it does, it is the face's kerning and the <c>kern</c> table is not used.
    /// </summary>
    public bool HasKerning => _lookups.Length > 0;

    /// <summary>
    ///     Gets the number of kern lookups that have at least one usable subtable.
    /// </summary>
    public int LookupCount => _lookups.Length;

    /// <summary>
    ///     Gets the total number of usable PairPos subtables of the kern lookups.
    /// </summary>
    public int SubtableCount
    {
        get
        {
            var count = 0;
            foreach (var lookup in _lookups)
            {
                count += lookup.Length;
            }

            return count;
        }
    }

    /// <summary>
    ///     Reads the kern feature of a <c>GPOS</c> table.
    /// </summary>
    /// <param name="table">The bytes of the <c>GPOS</c> table; may be empty when the face has none.</param>
    /// <returns>The kerning, or <see cref="Empty"/> when the table is missing, damaged, or has no usable kerning.</returns>
    public static SfntGposKerning Read(ReadOnlyMemory<byte> table)
    {
        var span = table.Span;
        if (span.Length < HeaderSize || ReadUInt16(span, 0) != 1)
        {
            return Empty;
        }

        var scriptList = ReadUInt16(span, 4);
        var featureList = ReadUInt16(span, 6);
        var lookupList = ReadUInt16(span, 8);
        if (scriptList <= 0 || featureList <= 0 || lookupList <= 0)
        {
            return Empty;
        }

        // Find the kern lookups of the first script that has any, then parse them
        var indices = new List<int>();
        if (!TryCollectKernLookups(span, scriptList, featureList, indices) || indices.Count == 0)
        {
            return Empty;
        }

        indices.Sort();
        return TryReadLookups(span, lookupList, indices, out var lookups) && lookups.Length > 0
            ? new SfntGposKerning(table, lookups)
            : Empty;
    }

    /// <summary>
    ///     Gets the kerning adjustment of a glyph pair.
    /// </summary>
    /// <param name="left">The glyph ID of the first glyph.</param>
    /// <param name="right">The glyph ID of the glyph that follows it.</param>
    /// <returns>
    ///     The adjustment in font units (negative moves the right glyph closer), or 0 when the pair is not kerned,
    ///     the face has no usable kerning, or either ID is outside 0 to 65535.
    /// </returns>
    public int GetKerning(int left, int right)
    {
        if (_lookups.Length == 0 || left is < 0 or > ushort.MaxValue || right is < 0 or > ushort.MaxValue)
        {
            return 0;
        }

        var span = _table.Span;
        var total = 0;
        foreach (var lookup in _lookups)
        {
            // The first subtable of a lookup that applies to the pair decides the lookup's contribution
            foreach (var subtable in lookup)
            {
                if (TryGetPairValue(span, subtable, left, right, out var value))
                {
                    total += value;
                    break;
                }
            }
        }

        return total;
    }

    /// <summary>
    ///     Reads an unsigned 16-bit big-endian value without throwing.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="position">The position of the value in the table.</param>
    /// <returns>The value, or -1 when it does not lie completely inside the table.</returns>
    private static int ReadUInt16(ReadOnlySpan<byte> table, int position) =>
        position < 0 || position > table.Length - 2 ? -1 : BinaryPrimitives.ReadUInt16BigEndian(table[position..]);

    /// <summary>
    ///     Reads an unsigned 32-bit big-endian value without throwing.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="position">The position of the value in the table.</param>
    /// <returns>The value, or -1 when it does not lie completely inside the table.</returns>
    private static long ReadUInt32(ReadOnlySpan<byte> table, int position) =>
        position < 0 || position > table.Length - 4 ? -1 : BinaryPrimitives.ReadUInt32BigEndian(table[position..]);

    /// <summary>
    ///     Collects the lookup indices of the <c>kern</c> features of the first searched script that has any.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="scriptList">The position of the script list.</param>
    /// <param name="featureList">The position of the feature list.</param>
    /// <param name="indices">Receives the lookup indices (unsorted, possibly with duplicates).</param>
    /// <returns><see langword="false"/> when the script or feature list is damaged or the limits are exceeded.</returns>
    private static bool TryCollectKernLookups(
        ReadOnlySpan<byte> table, int scriptList, int featureList, List<int> indices)
    {
        foreach (var tag in ScriptTags)
        {
            if (!TryFindDefaultLangSys(table, scriptList, tag, out var langSys))
            {
                return false;
            }

            if (langSys > 0)
            {
                if (!TryCollectLangSysLookups(table, langSys, featureList, indices))
                {
                    return false;
                }

                if (indices.Count > 0)
                {
                    return true;
                }
            }
        }

        return true;
    }

    /// <summary>
    ///     Finds the default language system of a script.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="scriptList">The position of the script list.</param>
    /// <param name="tag">The script tag.</param>
    /// <param name="langSys">Receives the position of the language system, or 0 when the script is missing or has none.</param>
    /// <returns><see langword="false"/> when the script list is damaged.</returns>
    private static bool TryFindDefaultLangSys(ReadOnlySpan<byte> table, int scriptList, long tag, out int langSys)
    {
        langSys = 0;
        var count = ReadUInt16(table, scriptList);
        if (count < 0)
        {
            return false;
        }

        for (var index = 0; index < count; index++)
        {
            var record = scriptList + 2 + index * 6;
            var recordTag = ReadUInt32(table, record);
            var offset = ReadUInt16(table, record + 4);
            if (recordTag < 0 || offset < 0)
            {
                return false;
            }

            if (recordTag == tag)
            {
                // The default language system offset is relative to the script table; 0 means there is none
                var defaultOffset = ReadUInt16(table, scriptList + offset);
                if (defaultOffset < 0)
                {
                    return false;
                }

                langSys = defaultOffset == 0 ? 0 : scriptList + offset + defaultOffset;
                return true;
            }
        }

        return true;
    }

    /// <summary>
    ///     Collects the lookup indices of the <c>kern</c> features of a language system.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="langSys">The position of the language system table.</param>
    /// <param name="featureList">The position of the feature list.</param>
    /// <param name="indices">Receives the lookup indices.</param>
    /// <returns><see langword="false"/> when a table is damaged or the lookup limit is exceeded.</returns>
    private static bool TryCollectLangSysLookups(
        ReadOnlySpan<byte> table, int langSys, int featureList, List<int> indices)
    {
        var required = ReadUInt16(table, langSys + 2);
        var count = ReadUInt16(table, langSys + 4);
        if (required < 0 || count < 0)
        {
            return false;
        }

        if (required != NoRequiredFeature && !TryCollectFeatureLookups(table, featureList, required, indices))
        {
            return false;
        }

        for (var index = 0; index < count; index++)
        {
            var feature = ReadUInt16(table, langSys + 6 + index * 2);
            if (feature < 0 || !TryCollectFeatureLookups(table, featureList, feature, indices))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Adds the lookup indices of a feature to the list when the feature is <c>kern</c>.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="featureList">The position of the feature list.</param>
    /// <param name="feature">The index of the feature in the feature list.</param>
    /// <param name="indices">Receives the lookup indices.</param>
    /// <returns><see langword="false"/> when a table is damaged or the lookup limit is exceeded.</returns>
    private static bool TryCollectFeatureLookups(
        ReadOnlySpan<byte> table, int featureList, int feature, List<int> indices)
    {
        var featureCount = ReadUInt16(table, featureList);
        if (featureCount < 0 || feature >= featureCount)
        {
            return false;
        }

        var record = featureList + 2 + feature * 6;
        var tag = ReadUInt32(table, record);
        var offset = ReadUInt16(table, record + 4);
        if (tag < 0 || offset < 0)
        {
            return false;
        }

        if (tag != KernFeatureTag)
        {
            return true;
        }

        // The feature table: parameters offset, lookup count, then the lookup indices
        var featureTable = featureList + offset;
        var lookupCount = ReadUInt16(table, featureTable + 2);
        if (lookupCount < 0 || indices.Count + lookupCount > MaxLookups)
        {
            return false;
        }

        for (var index = 0; index < lookupCount; index++)
        {
            var lookup = ReadUInt16(table, featureTable + 4 + index * 2);
            if (lookup < 0)
            {
                return false;
            }

            indices.Add(lookup);
        }

        return true;
    }

    /// <summary>
    ///     Reads the subtables of the kern lookups.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="lookupList">The position of the lookup list.</param>
    /// <param name="indices">The sorted lookup indices, possibly with duplicates.</param>
    /// <param name="lookups">Receives the usable subtables of each lookup that has any.</param>
    /// <returns><see langword="false"/> when the lookup list is damaged or the subtable limit is exceeded.</returns>
    private static bool TryReadLookups(
        ReadOnlySpan<byte> table, int lookupList, List<int> indices, out PairPosSubtable[][] lookups)
    {
        lookups = [];
        var lookupCount = ReadUInt16(table, lookupList);
        if (lookupCount < 0)
        {
            return false;
        }

        var result = new List<PairPosSubtable[]>();
        var subtableTotal = 0;
        var previous = -1;
        foreach (var index in indices)
        {
            // A feature may list a lookup twice; apply it once
            if (index == previous)
            {
                continue;
            }

            previous = index;
            var offset = index < lookupCount ? ReadUInt16(table, lookupList + 2 + index * 2) : -1;
            if (offset < 0 || !TryReadLookup(table, lookupList + offset, out var subtables))
            {
                return false;
            }

            subtableTotal += subtables.Length;
            if (subtableTotal > MaxSubtables)
            {
                return false;
            }

            if (subtables.Length > 0)
            {
                result.Add(subtables);
            }
        }

        lookups = [.. result];
        return true;
    }

    /// <summary>
    ///     Reads the usable PairPos subtables of one lookup, directly or through Extension subtables.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="lookup">The position of the lookup table.</param>
    /// <param name="subtables">Receives the usable subtables; empty for a lookup of another type.</param>
    /// <returns><see langword="false"/> when the lookup header is damaged or states too many subtables.</returns>
    private static bool TryReadLookup(ReadOnlySpan<byte> table, int lookup, out PairPosSubtable[] subtables)
    {
        subtables = [];
        var type = ReadUInt16(table, lookup);
        var count = ReadUInt16(table, lookup + 4);
        if (type < 0 || count < 0 || count > MaxSubtables)
        {
            return false;
        }

        // Lookups of other types (contextual, attachment) are not kerning
        if (type is not (PairAdjustmentLookup or ExtensionLookup))
        {
            return true;
        }

        var result = new List<PairPosSubtable>(count);
        for (var index = 0; index < count; index++)
        {
            var offset = ReadUInt16(table, lookup + 6 + index * 2);
            if (offset < 0)
            {
                return false;
            }

            var position = type == ExtensionLookup ? ResolveExtension(table, lookup + offset) : lookup + offset;
            var subtable = position < 0 ? null : PairPosSubtable.Parse(table, position);
            if (subtable is not null)
            {
                result.Add(subtable);
            }
        }

        subtables = [.. result];
        return true;
    }

    /// <summary>
    ///     Resolves an Extension positioning subtable to the PairPos subtable it refers to.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="extension">The position of the Extension subtable.</param>
    /// <returns>The position of the PairPos subtable, or -1 when the extension is damaged or of another type.</returns>
    private static int ResolveExtension(ReadOnlySpan<byte> table, int extension)
    {
        // Extension subtable: format 1, the wrapped lookup type, and a 32-bit offset from the extension subtable
        var wrappedType = ReadUInt16(table, extension + 2);
        var offset = ReadUInt32(table, extension + 4);
        if (ReadUInt16(table, extension) != 1 || wrappedType != PairAdjustmentLookup || offset < 0)
        {
            return -1;
        }

        var position = extension + offset;
        return position < table.Length ? (int)position : -1;
    }

    /// <summary>
    ///     Gets the adjustment of a pair from one PairPos subtable.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="subtable">The subtable.</param>
    /// <param name="left">The glyph ID of the first glyph.</param>
    /// <param name="right">The glyph ID of the second glyph.</param>
    /// <param name="value">Receives the <c>XAdvance</c> of the first glyph, or 0.</param>
    /// <returns><see langword="true"/> when the subtable applies to the pair, even with the value 0.</returns>
    private static bool TryGetPairValue(
        ReadOnlySpan<byte> table, PairPosSubtable subtable, int left, int right, out int value)
    {
        value = 0;
        var index = GetCoverageIndex(table, subtable.CoverageOffset, left);
        if (index < 0)
        {
            return false;
        }

        return subtable.Format == 1
            ? TryGetGlyphPairValue(table, subtable, index, right, out value)
            : TryGetClassPairValue(table, subtable, left, right, out value);
    }

    /// <summary>
    ///     Looks a pair up in a format 1 subtable, where the first glyph selects a pair set.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="subtable">The format 1 subtable.</param>
    /// <param name="index">The coverage index of the first glyph.</param>
    /// <param name="right">The glyph ID of the second glyph.</param>
    /// <param name="value">Receives the <c>XAdvance</c> of the first glyph.</param>
    /// <returns><see langword="true"/> when the pair set holds the pair.</returns>
    private static bool TryGetGlyphPairValue(
        ReadOnlySpan<byte> table, PairPosSubtable subtable, int index, int right, out int value)
    {
        value = 0;
        if (index >= subtable.Count)
        {
            return false;
        }

        var setOffset = ReadUInt16(table, subtable.Offset + 10 + index * 2);
        if (setOffset <= 0)
        {
            return false;
        }

        // The pair set: a count and records sorted by the second glyph; bound the count by the bytes present
        var set = subtable.Offset + setOffset;
        var size = subtable.RecordSize;
        var count = Math.Min(ReadUInt16(table, set), (table.Length - set - 2) / size);
        var record = FindExact(table, set + 2, count, size, right);
        if (record < 0)
        {
            return false;
        }

        value = ReadXAdvance(table, record + 2, subtable.ValueFormat1);
        return true;
    }

    /// <summary>
    ///     Looks a pair up in a format 2 subtable, where the classes of both glyphs select the value.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="subtable">The format 2 subtable.</param>
    /// <param name="left">The glyph ID of the first glyph.</param>
    /// <param name="right">The glyph ID of the second glyph.</param>
    /// <param name="value">Receives the <c>XAdvance</c> of the first glyph.</param>
    /// <returns><see langword="true"/> when both classes lie inside the class matrix.</returns>
    private static bool TryGetClassPairValue(
        ReadOnlySpan<byte> table, PairPosSubtable subtable, int left, int right, out int value)
    {
        value = 0;
        var class1 = GetClass(table, subtable.ClassDef1Offset, left);
        var class2 = GetClass(table, subtable.ClassDef2Offset, right);
        if (class1 < 0 || class1 >= subtable.Count || class2 < 0 || class2 >= subtable.Class2Count)
        {
            return false;
        }

        var record = subtable.Offset + 16 + (class1 * subtable.Class2Count + class2) * subtable.RecordSize;
        value = ReadXAdvance(table, record, subtable.ValueFormat1);
        return true;
    }

    /// <summary>
    ///     Reads the <c>XAdvance</c> of a value record.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="position">The position of the value record.</param>
    /// <param name="valueFormat">The value format of the record.</param>
    /// <returns>The signed value, or 0 when the format has no <c>XAdvance</c> or the record is cut off.</returns>
    private static int ReadXAdvance(ReadOnlySpan<byte> table, int position, int valueFormat)
    {
        if ((valueFormat & XAdvanceFlag) == 0)
        {
            return 0;
        }

        // The values come in flag order, so XAdvance follows the placement values the format states
        var raw = ReadUInt16(table, position + 2 * BitOperations.PopCount((uint)(valueFormat & PlacementFlags)));
        return raw < 0 ? 0 : (short)raw;
    }

    /// <summary>
    ///     Gets the coverage index of a glyph.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="coverage">The position of the Coverage table.</param>
    /// <param name="glyph">The glyph ID.</param>
    /// <returns>The index of the glyph in the coverage, or -1 when the glyph is not covered.</returns>
    private static int GetCoverageIndex(ReadOnlySpan<byte> table, int coverage, int glyph)
    {
        var format = ReadUInt16(table, coverage);
        var count = ReadUInt16(table, coverage + 2);
        if (count <= 0)
        {
            return -1;
        }

        if (format == 1)
        {
            // Sorted glyph array: the index is the position
            var found = FindExact(table, coverage + 4, Math.Min(count, (table.Length - coverage - 4) / 2), 2, glyph);
            return found < 0 ? -1 : (found - coverage - 4) / 2;
        }

        // Sorted ranges: start, end, and the coverage index of the start
        var range = FindRange(table, coverage + 4, count, glyph);
        var startIndex = range < 0 ? -1 : ReadUInt16(table, range + 4);
        return startIndex < 0 ? -1 : startIndex + glyph - ReadUInt16(table, range);
    }

    /// <summary>
    ///     Gets the class of a glyph.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="classDef">The position of the ClassDef table.</param>
    /// <param name="glyph">The glyph ID.</param>
    /// <returns>The class, 0 for glyphs the table does not list, or -1 when the table is cut off.</returns>
    private static int GetClass(ReadOnlySpan<byte> table, int classDef, int glyph)
    {
        var format = ReadUInt16(table, classDef);
        if (format == 1)
        {
            // Array of classes for the glyphs from a start glyph on
            var offset = glyph - ReadUInt16(table, classDef + 2);
            var count = ReadUInt16(table, classDef + 4);
            return offset < 0 || offset >= count ? 0 : ReadUInt16(table, classDef + 6 + offset * 2);
        }

        // Sorted ranges: start, end, and class
        var range = FindRange(table, classDef + 4, ReadUInt16(table, classDef + 2), glyph);
        return range < 0 ? 0 : ReadUInt16(table, range + 4);
    }

    /// <summary>
    ///     Finds the record whose leading 16-bit key equals a glyph in records sorted by that key.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="start">The position of the first record.</param>
    /// <param name="count">The number of records.</param>
    /// <param name="size">The size of a record in bytes.</param>
    /// <param name="glyph">The glyph ID to find.</param>
    /// <returns>The position of the record, or -1.</returns>
    private static int FindExact(ReadOnlySpan<byte> table, int start, int count, int size, int glyph)
    {
        var low = 0;
        var high = count - 1;
        while (low <= high)
        {
            var middle = (low + high) >>> 1;
            var position = start + middle * size;
            var key = ReadUInt16(table, position);
            if (key < 0)
            {
                return -1;
            }

            if (key == glyph)
            {
                return position;
            }

            if (key < glyph)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return -1;
    }

    /// <summary>
    ///     Finds the range record (start, end, value) that contains a glyph in records sorted by start.
    /// </summary>
    /// <param name="table">The table bytes.</param>
    /// <param name="start">The position of the first record.</param>
    /// <param name="count">The number of records; bounded here by the bytes present.</param>
    /// <param name="glyph">The glyph ID to find.</param>
    /// <returns>The position of the record, or -1.</returns>
    private static int FindRange(ReadOnlySpan<byte> table, int start, int count, int glyph)
    {
        var low = 0;
        var high = Math.Min(count, (table.Length - start) / 6) - 1;
        while (low <= high)
        {
            var middle = (low + high) >>> 1;
            var position = start + middle * 6;
            var first = ReadUInt16(table, position);
            var last = ReadUInt16(table, position + 2);
            if (first < 0 || last < 0)
            {
                return -1;
            }

            if (glyph < first)
            {
                high = middle - 1;
            }
            else if (glyph > last)
            {
                low = middle + 1;
            }
            else
            {
                return position;
            }
        }

        return -1;
    }

    /// <summary>
    ///     The validated header of a PairPos subtable (format 1 or 2); the pair data stays in the table bytes.
    /// </summary>
    private sealed class PairPosSubtable
    {
        /// <summary>
        ///     The size in bytes of the format 2 header, which the class matrix follows.
        /// </summary>
        private const int Format2HeaderSize = 16;

        /// <summary>
        ///     Gets the position of the subtable in the <c>GPOS</c> table.
        /// </summary>
        public required int Offset { get; init; }

        /// <summary>
        ///     Gets the subtable format, 1 (glyph pairs) or 2 (class pairs).
        /// </summary>
        public required int Format { get; init; }

        /// <summary>
        ///     Gets the position of the Coverage table of the first glyphs.
        /// </summary>
        public required int CoverageOffset { get; init; }

        /// <summary>
        ///     Gets the value format of the first glyph's value record.
        /// </summary>
        public required int ValueFormat1 { get; init; }

        /// <summary>
        ///     Gets the size in bytes of what follows the second glyph in a pair record (format 1: glyph ID and both
        ///     value records) or of a class pair record (format 2: both value records).
        /// </summary>
        public required int RecordSize { get; init; }

        /// <summary>
        ///     Gets the number of pair sets (format 1) or first-glyph classes (format 2).
        /// </summary>
        public required int Count { get; init; }

        /// <summary>
        ///     Gets the number of second-glyph classes (format 2).
        /// </summary>
        public int Class2Count { get; init; }

        /// <summary>
        ///     Gets the position of the ClassDef table of the first glyphs (format 2).
        /// </summary>
        public int ClassDef1Offset { get; init; }

        /// <summary>
        ///     Gets the position of the ClassDef table of the second glyphs (format 2).
        /// </summary>
        public int ClassDef2Offset { get; init; }

        /// <summary>
        ///     Validates and reads the header of a PairPos subtable.
        /// </summary>
        /// <param name="table">The <c>GPOS</c> table bytes.</param>
        /// <param name="offset">The position of the subtable.</param>
        /// <returns>The subtable, or <see langword="null"/> when it is damaged, unsupported, or exceeds a limit.</returns>
        public static PairPosSubtable? Parse(ReadOnlySpan<byte> table, int offset)
        {
            var format = ReadUInt16(table, offset);
            var coverage = ReadUInt16(table, offset + 2);
            var valueFormat1 = ReadUInt16(table, offset + 4);
            var valueFormat2 = ReadUInt16(table, offset + 6);
            if (format is not (1 or 2) || coverage <= 0 || valueFormat1 < 0 || valueFormat2 < 0
                || ((valueFormat1 | valueFormat2) & ~ValueFlags) != 0
                || !IsValidCoverage(table, offset + coverage))
            {
                return null;
            }

            // A pair record holds the value records of both glyphs; a format 1 record also the second glyph's ID
            var recordSize = 2 * BitOperations.PopCount((uint)valueFormat1)
                + 2 * BitOperations.PopCount((uint)valueFormat2);
            return format == 1
                ? ParseFormat1(table, offset, coverage, valueFormat1, recordSize + 2)
                : ParseFormat2(table, offset, coverage, valueFormat1, recordSize);
        }

        /// <summary>
        ///     Validates and reads the rest of a format 1 header.
        /// </summary>
        /// <param name="table">The <c>GPOS</c> table bytes.</param>
        /// <param name="offset">The position of the subtable.</param>
        /// <param name="coverage">The coverage offset relative to the subtable.</param>
        /// <param name="valueFormat1">The first value format.</param>
        /// <param name="recordSize">The size of a pair value record.</param>
        /// <returns>The subtable, or <see langword="null"/> when the pair set offsets do not fit the table.</returns>
        private static PairPosSubtable? ParseFormat1(
            ReadOnlySpan<byte> table, int offset, int coverage, int valueFormat1, int recordSize)
        {
            var count = ReadUInt16(table, offset + 8);
            if (count < 0 || offset + 10 + count * 2 > table.Length)
            {
                return null;
            }

            return new PairPosSubtable
            {
                Offset = offset,
                Format = 1,
                CoverageOffset = offset + coverage,
                ValueFormat1 = valueFormat1,
                RecordSize = recordSize,
                Count = count,
            };
        }

        /// <summary>
        ///     Validates and reads the rest of a format 2 header.
        /// </summary>
        /// <param name="table">The <c>GPOS</c> table bytes.</param>
        /// <param name="offset">The position of the subtable.</param>
        /// <param name="coverage">The coverage offset relative to the subtable.</param>
        /// <param name="valueFormat1">The first value format.</param>
        /// <param name="recordSize">The size of a class pair record.</param>
        /// <returns>
        ///     The subtable, or <see langword="null"/> when a ClassDef table is damaged or the class matrix exceeds
        ///     <see cref="MaxClassPairs"/> or the table.
        /// </returns>
        private static PairPosSubtable? ParseFormat2(
            ReadOnlySpan<byte> table, int offset, int coverage, int valueFormat1, int recordSize)
        {
            var classDef1 = ReadUInt16(table, offset + 8);
            var classDef2 = ReadUInt16(table, offset + 10);
            var class1Count = ReadUInt16(table, offset + 12);
            var class2Count = ReadUInt16(table, offset + 14);
            if (classDef1 <= 0 || classDef2 <= 0 || class1Count <= 0 || class2Count <= 0
                || (long)class1Count * class2Count > MaxClassPairs
                || offset + Format2HeaderSize + (long)class1Count * class2Count * recordSize > table.Length
                || !IsValidClassDef(table, offset + classDef1) || !IsValidClassDef(table, offset + classDef2))
            {
                return null;
            }

            return new PairPosSubtable
            {
                Offset = offset,
                Format = 2,
                CoverageOffset = offset + coverage,
                ValueFormat1 = valueFormat1,
                RecordSize = recordSize,
                Count = class1Count,
                Class2Count = class2Count,
                ClassDef1Offset = offset + classDef1,
                ClassDef2Offset = offset + classDef2,
            };
        }

        /// <summary>
        ///     Checks that a Coverage table has a known format and lies inside the table; the ranges of format 2 must
        ///     be sorted and must not overlap, as the binary search of a lookup requires.
        /// </summary>
        /// <param name="table">The <c>GPOS</c> table bytes.</param>
        /// <param name="coverage">The position of the Coverage table.</param>
        /// <returns><see langword="true"/> when the table is usable.</returns>
        private static bool IsValidCoverage(ReadOnlySpan<byte> table, int coverage)
        {
            var format = ReadUInt16(table, coverage);
            var count = ReadUInt16(table, coverage + 2);
            return count >= 0 && format switch
            {
                1 => coverage + 4 + count * 2 <= table.Length,
                2 => coverage + 4 + count * 6 <= table.Length && AreRangesOrdered(table, coverage + 4, count),
                _ => false,
            };
        }

        /// <summary>
        ///     Checks that a ClassDef table has a known format and lies inside the table; the ranges of format 2 must
        ///     be sorted and must not overlap, as the binary search of a lookup requires.
        /// </summary>
        /// <param name="table">The <c>GPOS</c> table bytes.</param>
        /// <param name="classDef">The position of the ClassDef table.</param>
        /// <returns><see langword="true"/> when the table is usable.</returns>
        private static bool IsValidClassDef(ReadOnlySpan<byte> table, int classDef)
        {
            // Format 1 states its glyph count after the start glyph, format 2 its range count right after the format
            var format = ReadUInt16(table, classDef);
            var count = ReadUInt16(table, classDef + (format == 1 ? 4 : 2));
            return count >= 0 && format switch
            {
                1 => classDef + 6 + count * 2 <= table.Length,
                2 => classDef + 4 + count * 6 <= table.Length && AreRangesOrdered(table, classDef + 4, count),
                _ => false,
            };
        }

        /// <summary>
        ///     Checks that range records (start, end, value) have each end at or after its start and each start after
        ///     the end of the record before, so that no two ranges overlap and the records are sorted by start.
        /// </summary>
        /// <param name="table">The <c>GPOS</c> table bytes.</param>
        /// <param name="start">The position of the first record; the records must lie inside the table.</param>
        /// <param name="count">The number of records.</param>
        /// <returns><see langword="true"/> when the records are sorted and disjoint.</returns>
        private static bool AreRangesOrdered(ReadOnlySpan<byte> table, int start, int count)
        {
            var previousEnd = -1;
            for (var index = 0; index < count; index++)
            {
                var first = ReadUInt16(table, start + (index * 6));
                var last = ReadUInt16(table, start + (index * 6) + 2);
                if (first <= previousEnd || last < first)
                {
                    return false;
                }

                previousEnd = last;
            }

            return true;
        }
    }
}
