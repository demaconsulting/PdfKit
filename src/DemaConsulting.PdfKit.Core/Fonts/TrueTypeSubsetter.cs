namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Builds the font programs that PdfKit embeds: TrueType subsets with stable glyph IDs, and standalone copies of
///     whole faces.
/// </summary>
/// <remarks>
///     <para>
///         <b>Subsets keep glyph IDs.</b> Content streams address an embedded font by glyph ID (Identity-H encoding
///         with an identity CID-to-GID map) and are written before the set of used glyphs is known, so a subset must
///         not renumber glyphs. <see cref="Subset"/> therefore keeps every used glyph, the components of composite
///         glyphs, and glyph 0 (<c>.notdef</c>) at their original IDs, leaves every other glyph empty (a zero-length
///         <c>loca</c> entry), and truncates the glyph count to the highest kept ID plus one. Composite glyph records
///         then stay valid without being rewritten.
///     </para>
///     <para>
///         <b>Tables of a subset.</b> A subset holds the tables ISO 32000-2 §9.9 requires of an embedded TrueType
///         program (<c>head</c>, <c>hhea</c>, <c>loca</c>, <c>maxp</c>, <c>glyf</c>, <c>hmtx</c>, and the hinting
///         tables <c>cvt </c>, <c>fpgm</c>, and <c>prep</c> when present), plus <c>OS/2</c> and <c>name</c> (when at
///         most 64 KB) for identification, and a version 3.0 <c>post</c> table without glyph names. The <c>cmap</c>
///         table is dropped, because a CIDFontType2 font with a CID-to-GID map does not use it. The <c>loca</c> table
///         is short when every offset fits and long otherwise.
///     </para>
///     <para>
///         <b>Whole faces.</b> <see cref="ExtractFace"/> copies every table of one face into a standalone program, for
///         fonts that are embedded whole (CFF outlines, or a license that forbids subsetting) and for faces of a
///         collection, whose table offsets are relative to the collection. A <c>DSIG</c> table is dropped because the
///         signature no longer matches the reassembled file.
///     </para>
///     <para>
///         The input was validated when it was read (see <see cref="SfntReader"/> and <see cref="GlyfTable"/>), so
///         building a program cannot fail on font data; only invalid arguments are rejected. The output depends only
///         on the face and the glyph set. The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class TrueTypeSubsetter
{
    /// <summary>
    ///     The largest <c>name</c> table copied into a subset; larger tables are dropped to keep subsets small.
    /// </summary>
    public const int MaxNameTableLength = 65536;

    /// <summary>
    ///     The largest glyph data offset a short <c>loca</c> table can hold (0xFFFF words).
    /// </summary>
    private const long MaxShortLocaOffset = 0x1FFFE;

    /// <summary>
    ///     The length of a version 3.0 <c>post</c> table.
    /// </summary>
    private const int PostLength = 32;

    /// <summary>
    ///     The optional tables copied unchanged into a subset when the face has them.
    /// </summary>
    private static readonly string[] CopiedTables = ["cvt ", "fpgm", "prep", "OS/2"];

    /// <summary>
    ///     Builds a TrueType subset holding the outlines of the used glyphs.
    /// </summary>
    /// <param name="face">A face with TrueType outlines. Must not be null.</param>
    /// <param name="glyf">The validated glyph table of <paramref name="face"/>. Must not be null.</param>
    /// <param name="usedGlyphIds">
    ///     The glyph IDs the document shows, each below the glyph count; duplicates are allowed and the order does
    ///     not matter. May be empty, in which case the subset holds only <c>.notdef</c>. Must not be null.
    /// </param>
    /// <returns>The subset font program.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the face has CFF outlines or <paramref name="glyf"/> does not belong to it.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a glyph ID is negative or not below the glyph count.</exception>
    public static byte[] Subset(SfntFace face, GlyfTable glyf, IReadOnlyCollection<int> usedGlyphIds)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentNullException.ThrowIfNull(glyf);
        ArgumentNullException.ThrowIfNull(usedGlyphIds);
        if (face.IsCff || !face.TryGetTable("glyf", out var glyfTable) || glyfTable != glyf.Glyf)
        {
            throw new ArgumentException("The glyph table does not belong to a face with TrueType outlines.", nameof(glyf));
        }

        // Keep .notdef, the used glyphs, and every glyph they are composed of
        var kept = CollectGlyphs(glyf, usedGlyphIds);
        var glyphCount = kept.Max + 1;

        // Copy the kept outlines at their original IDs and build the matching loca table
        var (glyphData, locaData, isLongLoca) = BuildGlyphData(face, glyf, kept, glyphCount);

        // Adjust the header tables to the new glyph count and loca format
        var tables = new List<(string Tag, byte[] Data)>
        {
            ("glyf", glyphData),
            ("loca", locaData),
            ("head", CopyWithUInt16(face, "head", 50, isLongLoca ? 1 : 0)),
            ("hhea", CopyWithUInt16(face, "hhea", 34, glyphCount)),
            ("maxp", CopyWithUInt16(face, "maxp", 4, glyphCount)),
            ("hmtx", BuildHorizontalMetrics(face, glyphCount)),
            ("post", BuildPost(face)),
        };

        // Copy the hinting and identification tables the face has
        foreach (var tag in CopiedTables.Where(tag => face.Tables.ContainsKey(tag)))
        {
            tables.Add((tag, face.GetTableSpan(tag).ToArray()));
        }

        var name = face.GetTableSpan("name");
        if (name.Length is > 0 and <= MaxNameTableLength)
        {
            tables.Add(("name", name.ToArray()));
        }

        return SfntWriter.Write(tables);
    }

    /// <summary>
    ///     Copies every table of a face into a standalone font program.
    /// </summary>
    /// <param name="face">The face, with TrueType or CFF outlines. Must not be null.</param>
    /// <returns>
    ///     The font program, with every table of the face except <c>DSIG</c> and the tables whose tag is not ASCII
    ///     (the reader accepts any four bytes as a tag, but a font program can only name its tables in ASCII).
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="face"/> is null.</exception>
    public static byte[] ExtractFace(SfntFace face)
    {
        ArgumentNullException.ThrowIfNull(face);

        // The directory and checksums are rebuilt, so a digital signature over the old file would be invalid; a tag
        // with a byte above 0x7F cannot be written back (found by fuzzing: it made saving a document throw)
        var tables = face.Tables.Keys
            .Where(tag => tag != "DSIG" && tag.All(character => character <= '\u007F'))
            .Select(tag => (tag, face.GetTableSpan(tag).ToArray()))
            .ToList();
        return SfntWriter.Write(tables);
    }

    /// <summary>
    ///     Collects the glyphs a subset keeps: <c>.notdef</c>, the used glyphs, and their components, transitively.
    /// </summary>
    /// <param name="glyf">The validated glyph table.</param>
    /// <param name="usedGlyphIds">The used glyph IDs.</param>
    /// <returns>The kept glyph IDs in ascending order.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a used glyph ID is out of range.</exception>
    private static SortedSet<int> CollectGlyphs(GlyfTable glyf, IReadOnlyCollection<int> usedGlyphIds)
    {
        // Validate every used ID before any work, so a bad ID changes nothing
        foreach (var glyph in usedGlyphIds)
        {
            if (glyph < 0 || glyph >= glyf.GlyphCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(usedGlyphIds), glyph, "A glyph ID is outside the glyphs of the font.");
            }
        }

        // Walk the composite references; the graph is acyclic and shallow (validated by GlyfTable)
        var kept = new SortedSet<int>(usedGlyphIds) { 0 };
        var pending = new Stack<int>(kept);
        while (pending.Count > 0)
        {
            var glyph = pending.Pop();
            foreach (var component in glyf.GetComponents(glyph).Where(component => !kept.Contains(component)))
            {
                kept.Add(component);
                pending.Push(component);
            }
        }

        return kept;
    }

    /// <summary>
    ///     Builds the <c>glyf</c> and <c>loca</c> tables of a subset.
    /// </summary>
    /// <param name="face">The face.</param>
    /// <param name="glyf">The validated glyph table.</param>
    /// <param name="kept">The glyph IDs whose outlines are copied.</param>
    /// <param name="glyphCount">The glyph count of the subset (the highest kept ID plus one).</param>
    /// <returns>The glyph data, the location table, and whether the location table uses long offsets.</returns>
    private static (byte[] GlyphData, byte[] LocaData, bool IsLongLoca) BuildGlyphData(
        SfntFace face, GlyfTable glyf, SortedSet<int> kept, int glyphCount)
    {
        // Copy each kept glyph, padded to 4 bytes; skipped glyphs take no space
        using var glyphData = new MemoryStream();
        var offsets = new long[glyphCount + 1];
        for (var glyph = 0; glyph < glyphCount; glyph++)
        {
            offsets[glyph] = glyphData.Length;
            if (!kept.Contains(glyph))
            {
                continue;
            }

            var (offset, length) = glyf.GetGlyphRange(glyph);
            glyphData.Write(face.Data, glyf.Glyf.Offset + offset, length);
            glyphData.Write(new byte[((length + 3) & ~3) - length]);
        }

        offsets[glyphCount] = glyphData.Length;

        // Short offsets store half the offset in 16 bits, which every 4-byte aligned offset up to 0x1FFFE allows
        var isLong = offsets[glyphCount] > MaxShortLocaOffset;
        var loca = new byte[(glyphCount + 1) * (isLong ? 4 : 2)];
        for (var index = 0; index <= glyphCount; index++)
        {
            if (isLong)
            {
                WriteUInt32(loca, 4 * index, (uint)offsets[index]);
            }
            else
            {
                WriteUInt16(loca, 2 * index, (int)(offsets[index] / 2));
            }
        }

        return (glyphData.ToArray(), loca, isLong);
    }

    /// <summary>
    ///     Builds an <c>hmtx</c> table with a full metric for every glyph of the subset.
    /// </summary>
    /// <remarks>
    ///     Writing a full metric per glyph keeps <c>hhea.numberOfHMetrics</c> equal to the glyph count, which is
    ///     always valid. A left side bearing missing from a source table that omits the trailing bearings is 0.
    /// </remarks>
    /// <param name="face">The face.</param>
    /// <param name="glyphCount">The glyph count of the subset.</param>
    /// <returns>The table bytes.</returns>
    private static byte[] BuildHorizontalMetrics(SfntFace face, int glyphCount)
    {
        var source = face.GetTableSpan("hmtx");
        var output = new byte[4 * glyphCount];
        for (var glyph = 0; glyph < glyphCount; glyph++)
        {
            // Full metrics hold the bearing after the advance; later glyphs keep only a bearing array
            var bearingPosition = glyph < face.NumberOfHMetrics
                ? 4 * glyph + 2
                : 4 * face.NumberOfHMetrics + 2 * (glyph - face.NumberOfHMetrics);
            var bearing = bearingPosition + 2 <= source.Length ? SfntReader.ReadInt16(source, bearingPosition) : 0;
            WriteUInt16(output, 4 * glyph, face.GetAdvanceWidth(glyph));
            WriteUInt16(output, 4 * glyph + 2, bearing & 0xFFFF);
        }

        return output;
    }

    /// <summary>
    ///     Builds a version 3.0 <c>post</c> table, which has no glyph names.
    /// </summary>
    /// <param name="face">The face.</param>
    /// <returns>The 32-byte table with the italic angle, underline values, and fixed pitch flag of the face.</returns>
    private static byte[] BuildPost(SfntFace face)
    {
        // Keep the header values (bytes 4 to 15); the memory usage hints stay zero
        var output = new byte[PostLength];
        WriteUInt32(output, 0, 0x00030000);
        var source = face.GetTableSpan("post");
        if (source.Length >= 16)
        {
            source[4..16].CopyTo(output.AsSpan(4));
        }

        return output;
    }

    /// <summary>
    ///     Copies a table of the face with one 16-bit field replaced.
    /// </summary>
    /// <param name="face">The face; the table is known to be present and long enough.</param>
    /// <param name="tag">The table tag.</param>
    /// <param name="offset">The position of the field in the table.</param>
    /// <param name="value">The new field value.</param>
    /// <returns>The copied table.</returns>
    private static byte[] CopyWithUInt16(SfntFace face, string tag, int offset, int value)
    {
        var copy = face.GetTableSpan(tag).ToArray();
        WriteUInt16(copy, offset, value);
        return copy;
    }

    /// <summary>
    ///     Writes a big-endian unsigned 16-bit value.
    /// </summary>
    /// <param name="output">The buffer.</param>
    /// <param name="offset">The position.</param>
    /// <param name="value">The value; only its low 16 bits are written.</param>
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
