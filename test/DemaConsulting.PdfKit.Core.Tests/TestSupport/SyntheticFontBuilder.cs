using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds small, well-formed synthetic TrueType and OpenType fonts, and the tables they consist of, for the font
///     tests.
/// </summary>
/// <remarks>
///     <para>
///         Ported and restricted from the CanvasNet test support class of the same name (DEMA Consulting, MIT
///         license): the sfnt container, the <c>head</c>, <c>hhea</c>, <c>maxp</c>, <c>hmtx</c>, <c>loca</c>,
///         <c>glyf</c>, <c>cmap</c>, <c>kern</c>, <c>name</c>, <c>OS/2</c>, and <c>post</c> tables, a minimal
///         <c>CFF </c> table, and collections. The <c>OS/2</c> builder is extended to version 4 with the embedding
///         permissions and typographic metrics, and <see cref="Font"/> and <see cref="CffFont"/> build complete
///         fonts with known glyphs, so every edge case can be produced without a third-party font.
///     </para>
///     <para>
///         The table directory is written with zero checksums and binary search fields, because PdfKit's reader
///         does not validate them; tests that need a malformed variant patch the bytes this builder returns. The
///         class is not thread-safe; each test uses its own instance.
///     </para>
/// </remarks>
internal sealed class SyntheticFontBuilder
{
    /// <summary>The glyph ID of <c>.notdef</c> in <see cref="Font"/>.</summary>
    public const int NotdefGlyph = 0;

    /// <summary>The glyph ID of <c>A</c> (U+0041) in <see cref="Font"/>.</summary>
    public const int AGlyph = 1;

    /// <summary>The glyph ID of <c>B</c> (U+0042) in <see cref="Font"/>.</summary>
    public const int BGlyph = 2;

    /// <summary>The glyph ID of <c>V</c> (U+0056) in <see cref="Font"/>.</summary>
    public const int VGlyph = 3;

    /// <summary>The glyph ID of <c>Ä</c> (U+00C4), a composite of A and the dieresis, in <see cref="Font"/>.</summary>
    public const int ADieresisGlyph = 4;

    /// <summary>The glyph ID of the dieresis accent, which no character maps to, in <see cref="Font"/>.</summary>
    public const int DieresisGlyph = 5;

    /// <summary>The glyph ID of U+1F600 (beyond the Basic Multilingual Plane) in <see cref="Font"/>.</summary>
    public const int SmileGlyph = 6;

    /// <summary>The glyph ID of <c>Z</c> (U+005A) in <see cref="Font"/>.</summary>
    public const int ZGlyph = 7;

    /// <summary>
    ///     The glyph ID of the space (U+0020), an empty glyph that the no-break space (U+00A0) shares, in
    ///     <see cref="Font"/>.
    /// </summary>
    public const int SpaceGlyph = 8;

    /// <summary>The kerning of the pair A V in <see cref="Font"/>, in font units.</summary>
    public const int KernAV = -80;

    /// <summary>The kerning of the pair V A in <see cref="Font"/>, in font units.</summary>
    public const int KernVA = -70;

    /// <summary>The tables added so far, in the order they are written.</summary>
    private readonly List<(string Tag, byte[] Data)> _tables = [];

    /// <summary>The sfnt version written to the offset table.</summary>
    private uint _sfntVersion = 0x00010000;

    /// <summary>
    ///     Gets the advance widths of the glyphs of <see cref="Font"/> by glyph ID, in font units.
    /// </summary>
    public static IReadOnlyList<int> FontAdvances { get; } = [500, 600, 620, 580, 600, 300, 900, 550, 250];

    /// <summary>
    ///     Gets the character mappings of <see cref="Font"/>.
    /// </summary>
    public static IReadOnlyList<(int CodePoint, int GlyphId)> FontMappings { get; } =
    [
        (0x20, SpaceGlyph), (0x41, AGlyph), (0x42, BGlyph), (0x56, VGlyph), (0x5A, ZGlyph), (0xA0, SpaceGlyph),
        (0xC4, ADieresisGlyph), (0x1F600, SmileGlyph),
    ];

    /// <summary>
    ///     Overrides the sfnt version written to the offset table (0x00010000 by default).
    /// </summary>
    /// <param name="version">The version, for example 0x4F54544F (<c>OTTO</c>).</param>
    /// <returns>This builder.</returns>
    public SyntheticFontBuilder WithSfntVersion(uint version)
    {
        _sfntVersion = version;
        return this;
    }

    /// <summary>
    ///     Adds a table, replacing an earlier table with the same tag.
    /// </summary>
    /// <param name="tag">The four-character tag.</param>
    /// <param name="data">The table bytes.</param>
    /// <returns>This builder.</returns>
    public SyntheticFontBuilder AddTable(string tag, byte[] data)
    {
        _tables.RemoveAll(table => table.Tag == tag);
        _tables.Add((tag, data));
        return this;
    }

    /// <summary>
    ///     Removes a table if present.
    /// </summary>
    /// <param name="tag">The four-character tag.</param>
    /// <returns>This builder.</returns>
    public SyntheticFontBuilder RemoveTable(string tag)
    {
        _tables.RemoveAll(table => table.Tag == tag);
        return this;
    }

    /// <summary>
    ///     Assembles the offset table, the table directory, and the tables into a font.
    /// </summary>
    /// <returns>The font bytes; tables follow the directory in the order they were added, each padded to 4 bytes.</returns>
    public byte[] Build()
    {
        // Write the offset table and reserve the directory
        var buffer = new List<byte>();
        WriteUInt32(buffer, _sfntVersion);
        WriteUInt16(buffer, _tables.Count);
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, 0);
        var directoryStart = buffer.Count;
        buffer.AddRange(new byte[_tables.Count * 16]);

        // Append each table and fill in its record
        for (var index = 0; index < _tables.Count; index++)
        {
            var (tag, data) = _tables[index];
            var offset = buffer.Count;
            buffer.AddRange(data);
            while (buffer.Count % 4 != 0)
            {
                buffer.Add(0);
            }

            var record = directoryStart + index * 16;
            for (var character = 0; character < 4; character++)
            {
                buffer[record + character] = (byte)tag[character];
            }

            WriteUInt32At(buffer, record + 8, (uint)offset);
            WriteUInt32At(buffer, record + 12, (uint)data.Length);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a complete TrueType font with the glyphs described by the constants of this class.
    /// </summary>
    /// <param name="fsType">The <c>OS/2.fsType</c> embedding permissions.</param>
    /// <param name="longLoca">Whether to write a long <c>loca</c> table.</param>
    /// <param name="includeKern">Whether to add the <c>kern</c> table with the pairs A V and V A.</param>
    /// <param name="postScriptName">The PostScript name (name ID 6).</param>
    /// <returns>The builder holding every table, so a test can change one before building.</returns>
    public static SyntheticFontBuilder Font(
        int fsType = 0, bool longLoca = false, bool includeKern = true, string postScriptName = "Synthetic-Regular")
    {
        // Draw simple outlines for the visible glyphs; the dieresis is a component of Ä, the space is empty
        var glyphs = new List<byte[]>
        {
            SimpleGlyph([(50, 0, true), (450, 0, true), (450, 700, true), (50, 700, true)]),
            SimpleGlyph([(0, 0, true), (300, 700, true), (600, 0, true)]),
            SimpleGlyph([(50, 0, true), (550, 0, true), (550, 700, true), (50, 700, true)]),
            SimpleGlyph([(0, 700, true), (290, 0, true), (580, 700, true)]),
            CompositeGlyph([new CompositeComponent(AGlyph, 0, 0), new CompositeComponent(DieresisGlyph, 150, 750)]),
            SimpleGlyph([(0, 0, true), (100, 0, true), (100, 100, true)], [(200, 0, true), (300, 0, true), (300, 100, true)]),
            SimpleGlyph([(0, -100, true), (900, -100, true), (900, 800, true), (0, 800, true)]),
            SimpleGlyph([(0, 0, true), (550, 0, true), (0, 700, true), (550, 700, true)]),
            Array.Empty<byte>(),
        };

        // Map the characters through a format 4 BMP subtable and a format 12 full-repertoire subtable
        var builder = new SyntheticFontBuilder()
            .AddTable("head", Head(1000, longLoca ? 1 : 0, xMin: 0, yMin: -100, xMax: 900, yMax: 850))
            .AddTable("hhea", Hhea(800, -200, 0, glyphs.Count))
            .AddTable("maxp", Maxp(glyphs.Count))
            .AddTable("OS/2", Os2(fsType: fsType))
            .AddTable("hmtx", Hmtx(FontAdvances))
            .AddTable("cmap", Cmap(
                (3, 1, Format4Subtable([.. FontMappings.Where(mapping => mapping.CodePoint <= 0xFFFF)])),
                (3, 10, Format12Subtable([.. FontMappings.Select(mapping => ((uint)mapping.CodePoint, (uint)mapping.CodePoint, (uint)mapping.GlyphId))]))))
            .AddTable("cvt ", [0, 10, 0, 20])
            .AddTable("fpgm", [0xB0, 0x00])
            .AddTable("prep", [0xB0, 0x01])
            .AddTable("loca", Loca(glyphs.Select(glyph => glyph.Length).ToList(), longLoca))
            .AddTable("glyf", [.. glyphs.SelectMany(glyph => glyph)])
            .AddTable("name", Name([
                new NameRecord(3, 1, 0x409, 4, "Synthetic Regular"),
                new NameRecord(3, 1, 0x409, 6, postScriptName),
            ]))
            .AddTable("post", Post(0, underlinePosition: -100, underlineThickness: 50));
        if (includeKern)
        {
            builder.AddTable("kern", KernFormat0([(AGlyph, VGlyph, KernAV), (VGlyph, AGlyph, KernVA)]));
        }

        return builder;
    }

    /// <summary>
    ///     Builds a complete OpenType font with CFF outlines and three glyphs (<c>.notdef</c>, A, and B).
    /// </summary>
    /// <param name="includeRos">Whether the CFF Top DICT has the <c>ROS</c> operator of a CID-keyed font.</param>
    /// <returns>The builder holding every table.</returns>
    public static SyntheticFontBuilder CffFont(bool includeRos = false) =>
        new SyntheticFontBuilder()
            .WithSfntVersion(0x4F54544F)
            .AddTable("head", Head(1000, 0))
            .AddTable("hhea", Hhea(800, -200, 0, 3))
            .AddTable("maxp", Maxp(3, 0x00005000))
            .AddTable("OS/2", Os2())
            .AddTable("hmtx", Hmtx([500, 600, 620]))
            .AddTable("cmap", CmapFormat4(3, 1, [(0x41, 1), (0x42, 2)]))
            .AddTable("name", Name([new NameRecord(3, 1, 0x409, 6, "SyntheticCff-Regular")]))
            .AddTable("post", Post(0))
            .AddTable("CFF ", Cff(3, includeRos));

    /// <summary>
    ///     Builds a minimal TrueType font from glyph data: each glyph gets an advance of 500 and the character
    ///     <c>A</c> maps to glyph 1 when it exists.
    /// </summary>
    /// <param name="glyphs">The data of each glyph by glyph ID; empty arrays are empty glyphs.</param>
    /// <param name="longLoca">Whether to write a long <c>loca</c> table (required when the data exceeds 128 KB).</param>
    /// <returns>The builder holding the required tables.</returns>
    public static SyntheticFontBuilder GlyphFont(IReadOnlyList<byte[]> glyphs, bool longLoca = false) =>
        new SyntheticFontBuilder()
            .AddTable("head", Head(1000, longLoca ? 1 : 0))
            .AddTable("hhea", Hhea(800, -200, 0, glyphs.Count))
            .AddTable("maxp", Maxp(glyphs.Count))
            .AddTable("hmtx", Hmtx([.. Enumerable.Repeat(500, glyphs.Count)]))
            .AddTable("cmap", CmapFormat4(3, 1, glyphs.Count > 1 ? [(0x41, 1)] : []))
            .AddTable("loca", Loca(glyphs.Select(glyph => glyph.Length).ToList(), longLoca))
            .AddTable("glyf", [.. glyphs.SelectMany(glyph => glyph)]);

    /// <summary>
    ///     Builds a simple glyph that is only a header (no contours) followed by zero bytes, for tests that need glyph
    ///     data of a given size; a glyph without contours has no payload, so PdfKit accepts and copies it as is.
    /// </summary>
    /// <param name="length">The total glyph length; at least 10 and even.</param>
    /// <param name="yMax">The top of the bounding box.</param>
    /// <returns>The glyph bytes.</returns>
    public static byte[] FillerGlyph(int length, int yMax = 700)
    {
        var glyph = new byte[length];
        PatchUInt16(glyph, 8, yMax);
        return glyph;
    }

    /// <summary>
    ///     Appends a big-endian unsigned 16-bit value.
    /// </summary>
    /// <param name="buffer">The buffer.</param>
    /// <param name="value">The value; only its low 16 bits are written.</param>
    public static void WriteUInt16(List<byte> buffer, int value)
    {
        buffer.Add((byte)((value >> 8) & 0xFF));
        buffer.Add((byte)(value & 0xFF));
    }

    /// <summary>
    ///     Appends a big-endian signed 16-bit value.
    /// </summary>
    /// <param name="buffer">The buffer.</param>
    /// <param name="value">The value, −32768 to 32767.</param>
    public static void WriteInt16(List<byte> buffer, int value) => WriteUInt16(buffer, value & 0xFFFF);

    /// <summary>
    ///     Appends a big-endian unsigned 32-bit value.
    /// </summary>
    /// <param name="buffer">The buffer.</param>
    /// <param name="value">The value.</param>
    public static void WriteUInt32(List<byte> buffer, uint value)
    {
        buffer.Add((byte)((value >> 24) & 0xFF));
        buffer.Add((byte)((value >> 16) & 0xFF));
        buffer.Add((byte)((value >> 8) & 0xFF));
        buffer.Add((byte)(value & 0xFF));
    }

    /// <summary>
    ///     Overwrites a big-endian 16-bit value in a byte array, for building malformed variants.
    /// </summary>
    /// <param name="data">The array.</param>
    /// <param name="offset">The position.</param>
    /// <param name="value">The value; only its low 16 bits are written.</param>
    public static void PatchUInt16(byte[] data, int offset, int value)
    {
        data[offset] = (byte)((value >> 8) & 0xFF);
        data[offset + 1] = (byte)(value & 0xFF);
    }

    /// <summary>
    ///     Overwrites a big-endian 32-bit value in a byte array, for building malformed variants.
    /// </summary>
    /// <param name="data">The array.</param>
    /// <param name="offset">The position.</param>
    /// <param name="value">The value.</param>
    public static void PatchUInt32(byte[] data, int offset, uint value)
    {
        data[offset] = (byte)((value >> 24) & 0xFF);
        data[offset + 1] = (byte)((value >> 16) & 0xFF);
        data[offset + 2] = (byte)((value >> 8) & 0xFF);
        data[offset + 3] = (byte)(value & 0xFF);
    }

    /// <summary>
    ///     Builds a 54-byte <c>head</c> table.
    /// </summary>
    /// <param name="unitsPerEm">The units per em.</param>
    /// <param name="indexToLocFormat">0 for a short <c>loca</c> table, 1 for a long one.</param>
    /// <param name="macStyle">The style flags.</param>
    /// <param name="xMin">The left edge of the font bounding box.</param>
    /// <param name="yMin">The bottom edge of the font bounding box.</param>
    /// <param name="xMax">The right edge of the font bounding box.</param>
    /// <param name="yMax">The top edge of the font bounding box.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] Head(
        int unitsPerEm, int indexToLocFormat, int macStyle = 0, int xMin = 0, int yMin = 0, int xMax = 0, int yMax = 0)
    {
        var buffer = new List<byte>();
        WriteUInt32(buffer, 0x00010000);
        WriteUInt32(buffer, 0x00010000);
        WriteUInt32(buffer, 0);
        WriteUInt32(buffer, 0x5F0F3CF5);
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, unitsPerEm);
        buffer.AddRange(new byte[16]);
        WriteInt16(buffer, xMin);
        WriteInt16(buffer, yMin);
        WriteInt16(buffer, xMax);
        WriteInt16(buffer, yMax);
        WriteUInt16(buffer, macStyle);
        WriteUInt16(buffer, 8);
        WriteInt16(buffer, 2);
        WriteInt16(buffer, indexToLocFormat);
        WriteInt16(buffer, 0);
        return [.. buffer];
    }

    /// <summary>
    ///     Builds a <c>maxp</c> table: 32 bytes for version 1.0, 6 bytes for version 0.5 (CFF fonts).
    /// </summary>
    /// <param name="numGlyphs">The glyph count.</param>
    /// <param name="version">The table version.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] Maxp(int numGlyphs, uint version = 0x00010000)
    {
        var buffer = new List<byte>();
        WriteUInt32(buffer, version);
        WriteUInt16(buffer, numGlyphs);
        if (version == 0x00010000)
        {
            buffer.AddRange(new byte[26]);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a 36-byte <c>hhea</c> table.
    /// </summary>
    /// <param name="ascender">The ascender.</param>
    /// <param name="descender">The descender.</param>
    /// <param name="lineGap">The line gap.</param>
    /// <param name="numberOfHMetrics">The number of full horizontal metrics.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] Hhea(int ascender, int descender, int lineGap, int numberOfHMetrics)
    {
        var buffer = new List<byte>();
        WriteUInt32(buffer, 0x00010000);
        WriteInt16(buffer, ascender);
        WriteInt16(buffer, descender);
        WriteInt16(buffer, lineGap);
        buffer.AddRange(new byte[24]);
        WriteUInt16(buffer, numberOfHMetrics);
        return [.. buffer];
    }

    /// <summary>
    ///     Builds an <c>hmtx</c> table with one full metric per advance, each with a left side bearing of 10 times
    ///     its glyph ID, optionally followed by bearing-only entries.
    /// </summary>
    /// <param name="advanceWidths">The advance widths of the full metrics.</param>
    /// <param name="tailBearingCount">The number of bearing-only entries that follow.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] Hmtx(IReadOnlyList<int> advanceWidths, int tailBearingCount = 0)
    {
        var buffer = new List<byte>();
        for (var glyph = 0; glyph < advanceWidths.Count; glyph++)
        {
            WriteUInt16(buffer, advanceWidths[glyph]);
            WriteInt16(buffer, 10 * glyph);
        }

        for (var index = 0; index < tailBearingCount; index++)
        {
            WriteInt16(buffer, 10 * (advanceWidths.Count + index));
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a <c>loca</c> table from the byte length of each glyph.
    /// </summary>
    /// <param name="glyphLengths">The length of each glyph; must be even for the short format.</param>
    /// <param name="longFormat">Whether to write 32-bit offsets.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] Loca(IReadOnlyList<int> glyphLengths, bool longFormat)
    {
        var buffer = new List<byte>();
        var offset = 0;
        for (var index = 0; index <= glyphLengths.Count; index++)
        {
            if (longFormat)
            {
                WriteUInt32(buffer, (uint)offset);
            }
            else
            {
                WriteUInt16(buffer, offset / 2);
            }

            offset += index < glyphLengths.Count ? glyphLengths[index] : 0;
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a simple glyph from contours of points, with its bounding box computed from the points.
    /// </summary>
    /// <param name="contours">The contours, each a list of points.</param>
    /// <returns>The glyph bytes, padded to an even length.</returns>
    public static byte[] SimpleGlyph(params (int X, int Y, bool OnCurve)[][] contours)
    {
        // Header: contour count and the bounding box of all points
        var points = contours.SelectMany(contour => contour).ToArray();
        var buffer = new List<byte>();
        WriteInt16(buffer, contours.Length);
        WriteInt16(buffer, points.Min(point => point.X));
        WriteInt16(buffer, points.Min(point => point.Y));
        WriteInt16(buffer, points.Max(point => point.X));
        WriteInt16(buffer, points.Max(point => point.Y));

        // Contour ends, no instructions, one flag per point, then full 16-bit coordinate deltas
        var end = -1;
        foreach (var contour in contours)
        {
            end += contour.Length;
            WriteUInt16(buffer, end);
        }

        WriteUInt16(buffer, 0);
        buffer.AddRange(points.Select(point => (byte)(point.OnCurve ? 0x01 : 0x00)));
        var previous = 0;
        foreach (var point in points)
        {
            WriteInt16(buffer, point.X - previous);
            previous = point.X;
        }

        previous = 0;
        foreach (var point in points)
        {
            WriteInt16(buffer, point.Y - previous);
            previous = point.Y;
        }

        if (buffer.Count % 2 != 0)
        {
            buffer.Add(0);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a composite glyph from components, with word arguments and the more-components flag set on every
    ///     component but the last.
    /// </summary>
    /// <param name="components">The components in order.</param>
    /// <returns>The glyph bytes, padded to an even length.</returns>
    public static byte[] CompositeGlyph(IReadOnlyList<CompositeComponent> components)
    {
        var buffer = new List<byte>();
        WriteInt16(buffer, -1);
        buffer.AddRange(new byte[8]);
        for (var index = 0; index < components.Count; index++)
        {
            // Flags: word arguments (0x0001), x and y values (0x0002), more components (0x0020), and the scale kind
            var component = components[index];
            var flags = 0x0003 | (index < components.Count - 1 ? 0x0020 : 0) | component.ScaleFlags;
            WriteUInt16(buffer, flags);
            WriteUInt16(buffer, component.GlyphId);
            WriteInt16(buffer, component.Dx);
            WriteInt16(buffer, component.Dy);
            var scaleWords = component.ScaleFlags switch
            {
                0x0008 => 1,
                0x0040 => 2,
                0x0080 => 4,
                _ => 0,
            };
            for (var word = 0; word < scaleWords; word++)
            {
                WriteUInt16(buffer, 0x4000);
            }
        }

        if (buffer.Count % 2 != 0)
        {
            buffer.Add(0);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a format 4 subtable with one segment per mapping and the terminator segment.
    /// </summary>
    /// <param name="mappings">The code points (at most U+FFFE) and their glyph IDs.</param>
    /// <returns>The subtable bytes.</returns>
    public static byte[] Format4Subtable(IReadOnlyList<(int CodePoint, int GlyphId)> mappings)
    {
        var ordered = mappings.OrderBy(mapping => mapping.CodePoint).ToList();
        var segmentCount = ordered.Count + 1;
        var buffer = new List<byte>();
        WriteUInt16(buffer, 4);
        WriteUInt16(buffer, 16 + segmentCount * 8);
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, segmentCount * 2);
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, 0);
        ordered.ForEach(mapping => WriteUInt16(buffer, mapping.CodePoint));
        WriteUInt16(buffer, 0xFFFF);
        WriteUInt16(buffer, 0);
        ordered.ForEach(mapping => WriteUInt16(buffer, mapping.CodePoint));
        WriteUInt16(buffer, 0xFFFF);
        ordered.ForEach(mapping => WriteInt16(buffer, (mapping.GlyphId - mapping.CodePoint) & 0xFFFF));
        WriteInt16(buffer, 1);
        for (var index = 0; index < segmentCount; index++)
        {
            WriteUInt16(buffer, 0);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a format 12 subtable from groups of consecutive code points.
    /// </summary>
    /// <param name="groups">The groups: first and last code point and the glyph ID of the first.</param>
    /// <returns>The subtable bytes.</returns>
    public static byte[] Format12Subtable(IReadOnlyList<(uint Start, uint End, uint StartGlyphId)> groups)
    {
        var buffer = new List<byte>();
        WriteUInt16(buffer, 12);
        WriteUInt16(buffer, 0);
        WriteUInt32(buffer, (uint)(16 + groups.Count * 12));
        WriteUInt32(buffer, 0);
        WriteUInt32(buffer, (uint)groups.Count);
        foreach (var (start, end, startGlyphId) in groups)
        {
            WriteUInt32(buffer, start);
            WriteUInt32(buffer, end);
            WriteUInt32(buffer, startGlyphId);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a <c>cmap</c> table from subtables, each with its platform and encoding IDs.
    /// </summary>
    /// <param name="subtables">The encoding records in order, with their subtable bytes.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] Cmap(params (int PlatformId, int EncodingId, byte[] Subtable)[] subtables)
    {
        var buffer = new List<byte>();
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, subtables.Length);
        var offset = 4 + subtables.Length * 8;
        foreach (var (platformId, encodingId, subtable) in subtables)
        {
            WriteUInt16(buffer, platformId);
            WriteUInt16(buffer, encodingId);
            WriteUInt32(buffer, (uint)offset);
            offset += subtable.Length;
        }

        foreach (var (_, _, subtable) in subtables)
        {
            buffer.AddRange(subtable);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a <c>cmap</c> table with a single format 4 subtable.
    /// </summary>
    /// <param name="platformId">The platform ID.</param>
    /// <param name="encodingId">The encoding ID.</param>
    /// <param name="mappings">The code points and their glyph IDs.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] CmapFormat4(int platformId, int encodingId, IReadOnlyList<(int CodePoint, int GlyphId)> mappings) =>
        Cmap((platformId, encodingId, Format4Subtable(mappings)));

    /// <summary>
    ///     Builds a <c>cmap</c> table with a single format 12 subtable.
    /// </summary>
    /// <param name="platformId">The platform ID.</param>
    /// <param name="encodingId">The encoding ID.</param>
    /// <param name="groups">The groups of the subtable.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] CmapFormat12(int platformId, int encodingId, IReadOnlyList<(uint Start, uint End, uint StartGlyphId)> groups) =>
        Cmap((platformId, encodingId, Format12Subtable(groups)));

    /// <summary>
    ///     Builds a <c>kern</c> table with one horizontal format 0 subtable.
    /// </summary>
    /// <param name="pairs">The pairs in the order written.</param>
    /// <param name="coverage">The coverage field: format 0 horizontal (0x0001) by default.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] KernFormat0(IReadOnlyList<(int Left, int Right, int Value)> pairs, int coverage = 0x0001)
    {
        var buffer = new List<byte>();
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, 1);
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, 14 + pairs.Count * 6);
        WriteUInt16(buffer, coverage);
        WriteUInt16(buffer, pairs.Count);
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, 0);
        foreach (var (left, right, value) in pairs)
        {
            WriteUInt16(buffer, left);
            WriteUInt16(buffer, right);
            WriteInt16(buffer, value);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a <c>GPOS</c> table with one script (with a default language system), one feature, and the given
    ///     lookups, which the feature lists in order.
    /// </summary>
    /// <param name="lookups">The lookups: the lookup type and the bytes of each of its subtables.</param>
    /// <param name="scriptTag">The script tag, <c>DFLT</c> by default.</param>
    /// <param name="featureTag">The feature tag, <c>kern</c> by default.</param>
    /// <param name="extension">
    ///     Whether to wrap the subtables of the pair adjustment lookups in Extension subtables (lookup type 9).
    /// </param>
    /// <returns>The table bytes.</returns>
    public static byte[] Gpos(
        IReadOnlyList<(int Type, IReadOnlyList<byte[]> Subtables)> lookups,
        string scriptTag = "DFLT",
        string featureTag = "kern",
        bool extension = false)
    {
        // Script list (one script, default language system, all features), feature list (one feature, all lookups)
        var script = new List<byte>();
        WriteUInt16(script, 1);
        AddTag(script, scriptTag);
        WriteUInt16(script, 8);
        WriteUInt16(script, 4);
        WriteUInt16(script, 0);
        WriteUInt16(script, 0);
        WriteUInt16(script, 0xFFFF);
        WriteUInt16(script, 1);
        WriteUInt16(script, 0);

        var feature = new List<byte>();
        WriteUInt16(feature, 1);
        AddTag(feature, featureTag);
        WriteUInt16(feature, 8);
        WriteUInt16(feature, 0);
        WriteUInt16(feature, lookups.Count);
        for (var index = 0; index < lookups.Count; index++)
        {
            WriteUInt16(feature, index);
        }

        // Lookup list: the lookups follow the offsets
        var lookupBytes = lookups.Select(lookup => GposLookup(lookup.Type, lookup.Subtables, extension)).ToList();
        var lookupList = new List<byte>();
        WriteUInt16(lookupList, lookups.Count);
        var position = 2 + lookups.Count * 2;
        foreach (var bytes in lookupBytes)
        {
            WriteUInt16(lookupList, position);
            position += bytes.Length;
        }

        foreach (var bytes in lookupBytes)
        {
            lookupList.AddRange(bytes);
        }

        var buffer = new List<byte>();
        WriteUInt16(buffer, 1);
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, 10);
        WriteUInt16(buffer, 10 + script.Count);
        WriteUInt16(buffer, 10 + script.Count + feature.Count);
        buffer.AddRange(script);
        buffer.AddRange(feature);
        buffer.AddRange(lookupList);
        return [.. buffer];
    }

    /// <summary>
    ///     Builds a <c>GPOS</c> table whose <c>kern</c> feature has one pair adjustment lookup.
    /// </summary>
    /// <param name="subtables">The PairPos subtables of the lookup.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] GposKern(params byte[][] subtables) => Gpos([(2, subtables)]);

    /// <summary>
    ///     Builds a PairPos format 1 subtable (glyph pairs) with an <c>XAdvance</c> value for the first glyph.
    /// </summary>
    /// <param name="sets">The pair sets by first glyph, sorted by first glyph, each sorted by second glyph.</param>
    /// <param name="valueFormat1">
    ///     The value format of the first glyph: <c>XAdvance</c> (4) by default; an <c>XPlacement</c> bit (1) writes the
    ///     value 77 before it, which the reader must skip.
    /// </param>
    /// <param name="valueFormat2">The value format of the second glyph; its values are written as zeros.</param>
    /// <param name="rangeCoverage">Whether to write the coverage as format 2 ranges instead of a glyph array.</param>
    /// <returns>The subtable bytes.</returns>
    public static byte[] PairPosFormat1(
        IReadOnlyList<(int First, (int Second, int Value)[] Pairs)> sets,
        int valueFormat1 = 4,
        int valueFormat2 = 0,
        bool rangeCoverage = false)
    {
        var coverage = Coverage([.. sets.Select(set => set.First)], rangeCoverage);
        var setBytes = sets.Select(set => PairSet(set.Pairs, valueFormat1, valueFormat2)).ToList();

        var buffer = new List<byte>();
        WriteUInt16(buffer, 1);
        var position = 10 + sets.Count * 2;
        WriteUInt16(buffer, position);
        WriteUInt16(buffer, valueFormat1);
        WriteUInt16(buffer, valueFormat2);
        WriteUInt16(buffer, sets.Count);
        position += coverage.Length;
        foreach (var bytes in setBytes)
        {
            WriteUInt16(buffer, position);
            position += bytes.Length;
        }

        buffer.AddRange(coverage);
        foreach (var bytes in setBytes)
        {
            buffer.AddRange(bytes);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a PairPos format 2 subtable (class pairs) with an <c>XAdvance</c> value for the first glyph.
    /// </summary>
    /// <param name="coverage">The covered first glyphs, sorted.</param>
    /// <param name="classes1">The glyphs and their classes of the first ClassDef, sorted by glyph.</param>
    /// <param name="classes2">The glyphs and their classes of the second ClassDef, sorted by glyph.</param>
    /// <param name="matrix">The values by first class (rows) and second class (columns).</param>
    /// <param name="classDefFormat1">Whether to write both ClassDefs as format 1 arrays instead of ranges.</param>
    /// <returns>The subtable bytes.</returns>
    public static byte[] PairPosFormat2(
        IReadOnlyList<int> coverage,
        IReadOnlyList<(int Glyph, int Class)> classes1,
        IReadOnlyList<(int Glyph, int Class)> classes2,
        int[][] matrix,
        bool classDefFormat1 = false)
    {
        var coverageBytes = Coverage(coverage, false);
        var classDef1 = ClassDef(classes1, classDefFormat1);
        var classDef2 = ClassDef(classes2, classDefFormat1);

        // Header, the class matrix (at its fixed position after the header), then the three tables
        var matrixSize = matrix.Length * matrix[0].Length * 2;
        var buffer = new List<byte>();
        WriteUInt16(buffer, 2);
        WriteUInt16(buffer, 16 + matrixSize);
        WriteUInt16(buffer, 4);
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, 16 + matrixSize + coverageBytes.Length);
        WriteUInt16(buffer, 16 + matrixSize + coverageBytes.Length + classDef1.Length);
        WriteUInt16(buffer, matrix.Length);
        WriteUInt16(buffer, matrix[0].Length);
        foreach (var row in matrix)
        {
            foreach (var value in row)
            {
                WriteInt16(buffer, value);
            }
        }

        buffer.AddRange(coverageBytes);
        buffer.AddRange(classDef1);
        buffer.AddRange(classDef2);
        return [.. buffer];
    }

    /// <summary>
    ///     Builds a Coverage table.
    /// </summary>
    /// <param name="glyphs">The covered glyphs, sorted.</param>
    /// <param name="ranges">Whether to write format 2 ranges of consecutive glyphs instead of a glyph array.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] Coverage(IReadOnlyList<int> glyphs, bool ranges)
    {
        var buffer = new List<byte>();
        if (!ranges)
        {
            WriteUInt16(buffer, 1);
            WriteUInt16(buffer, glyphs.Count);
            foreach (var glyph in glyphs)
            {
                WriteUInt16(buffer, glyph);
            }

            return [.. buffer];
        }

        // Group consecutive glyphs into (start, end, coverage index of start) records
        var records = new List<(int Start, int End, int Index)>();
        for (var index = 0; index < glyphs.Count; index++)
        {
            if (records.Count > 0 && records[^1].End + 1 == glyphs[index])
            {
                records[^1] = (records[^1].Start, glyphs[index], records[^1].Index);
            }
            else
            {
                records.Add((glyphs[index], glyphs[index], index));
            }
        }

        WriteUInt16(buffer, 2);
        WriteUInt16(buffer, records.Count);
        foreach (var (start, end, index) in records)
        {
            WriteUInt16(buffer, start);
            WriteUInt16(buffer, end);
            WriteUInt16(buffer, index);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a ClassDef table.
    /// </summary>
    /// <param name="classes">The glyphs and their classes, sorted by glyph.</param>
    /// <param name="format1">Whether to write a format 1 array (class 0 for gaps) instead of one range per glyph.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] ClassDef(IReadOnlyList<(int Glyph, int Class)> classes, bool format1)
    {
        var buffer = new List<byte>();
        if (format1)
        {
            var first = classes[0].Glyph;
            var last = classes[^1].Glyph;
            WriteUInt16(buffer, 1);
            WriteUInt16(buffer, first);
            WriteUInt16(buffer, last - first + 1);
            for (var glyph = first; glyph <= last; glyph++)
            {
                WriteUInt16(buffer, classes.Where(entry => entry.Glyph == glyph).Select(entry => entry.Class).FirstOrDefault());
            }

            return [.. buffer];
        }

        WriteUInt16(buffer, 2);
        WriteUInt16(buffer, classes.Count);
        foreach (var (glyph, glyphClass) in classes)
        {
            WriteUInt16(buffer, glyph);
            WriteUInt16(buffer, glyph);
            WriteUInt16(buffer, glyphClass);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds one pair set of a PairPos format 1 subtable.
    /// </summary>
    /// <param name="pairs">The second glyphs and the <c>XAdvance</c> of the first glyph, sorted by second glyph.</param>
    /// <param name="valueFormat1">The value format of the first glyph.</param>
    /// <param name="valueFormat2">The value format of the second glyph.</param>
    /// <returns>The pair set bytes.</returns>
    private static byte[] PairSet((int Second, int Value)[] pairs, int valueFormat1, int valueFormat2)
    {
        var buffer = new List<byte>();
        WriteUInt16(buffer, pairs.Length);
        foreach (var (second, value) in pairs)
        {
            WriteUInt16(buffer, second);
            if ((valueFormat1 & 1) != 0)
            {
                WriteInt16(buffer, 77);
            }

            WriteInt16(buffer, value);
            for (var bit = 0; bit < 8; bit++)
            {
                if ((valueFormat2 & (1 << bit)) != 0)
                {
                    WriteInt16(buffer, 0);
                }
            }
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds one lookup table of a <c>GPOS</c> table.
    /// </summary>
    /// <param name="type">The lookup type.</param>
    /// <param name="subtables">The subtable bytes.</param>
    /// <param name="extension">Whether to wrap the subtables of a type 2 lookup in Extension subtables.</param>
    /// <returns>The lookup bytes.</returns>
    private static byte[] GposLookup(int type, IReadOnlyList<byte[]> subtables, bool extension)
    {
        var wrap = extension && type == 2;
        var buffer = new List<byte>();
        WriteUInt16(buffer, wrap ? 9 : type);
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, subtables.Count);
        var position = 6 + subtables.Count * 2;
        foreach (var subtable in subtables)
        {
            WriteUInt16(buffer, position);
            position += subtable.Length + (wrap ? 8 : 0);
        }

        foreach (var subtable in subtables)
        {
            if (wrap)
            {
                // Extension subtable: format 1, the wrapped type, and the offset of the subtable that follows
                WriteUInt16(buffer, 1);
                WriteUInt16(buffer, type);
                WriteUInt32(buffer, 8);
            }

            buffer.AddRange(subtable);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Appends a four-character tag.
    /// </summary>
    /// <param name="buffer">The buffer to append to.</param>
    /// <param name="tag">The tag.</param>
    private static void AddTag(List<byte> buffer, string tag) => buffer.AddRange(Encoding.ASCII.GetBytes(tag));

    /// <summary>
    ///     Builds a format 0 <c>name</c> table; Macintosh records are ASCII, all others UTF-16BE.
    /// </summary>
    /// <param name="records">The records in order.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] Name(IReadOnlyList<NameRecord> records)
    {
        var strings = new List<byte>();
        var buffer = new List<byte>();
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, records.Count);
        WriteUInt16(buffer, 6 + records.Count * 12);
        foreach (var record in records)
        {
            var encoded = record.PlatformId == 1
                ? Encoding.Latin1.GetBytes(record.Value)
                : Encoding.BigEndianUnicode.GetBytes(record.Value);
            WriteUInt16(buffer, record.PlatformId);
            WriteUInt16(buffer, record.EncodingId);
            WriteUInt16(buffer, record.LanguageId);
            WriteUInt16(buffer, record.NameId);
            WriteUInt16(buffer, encoded.Length);
            WriteUInt16(buffer, strings.Count);
            strings.AddRange(encoded);
        }

        buffer.AddRange(strings);
        return [.. buffer];
    }

    /// <summary>
    ///     Builds an <c>OS/2</c> table of the length its version defines: 78 bytes for version 0, 86 for version 1,
    ///     and 96 for version 2 and later.
    /// </summary>
    /// <param name="usWeightClass">The weight class.</param>
    /// <param name="fsSelection">The selection flags.</param>
    /// <param name="fsType">The embedding permissions.</param>
    /// <param name="version">The table version.</param>
    /// <param name="typoAscender">The typographic ascender.</param>
    /// <param name="typoDescender">The typographic descender.</param>
    /// <param name="typoLineGap">The typographic line gap.</param>
    /// <param name="xHeight">The x-height (version 2 and later).</param>
    /// <param name="capHeight">The cap height (version 2 and later).</param>
    /// <param name="familyClass">The IBM font class.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] Os2(
        int usWeightClass = 400,
        int fsSelection = 0x0040,
        int fsType = 0,
        int version = 4,
        int typoAscender = 750,
        int typoDescender = -250,
        int typoLineGap = 100,
        int xHeight = 500,
        int capHeight = 700,
        int familyClass = 0)
    {
        var buffer = new List<byte>();
        WriteUInt16(buffer, version);
        WriteInt16(buffer, 500);
        WriteUInt16(buffer, usWeightClass);
        WriteUInt16(buffer, 5);
        WriteUInt16(buffer, fsType);
        buffer.AddRange(new byte[20]);
        WriteInt16(buffer, familyClass);
        buffer.AddRange(new byte[10 + 16]);
        buffer.AddRange("TEST"u8.ToArray());
        WriteUInt16(buffer, fsSelection);
        WriteUInt16(buffer, 0x20);
        WriteUInt16(buffer, 0xFFFF);
        WriteInt16(buffer, typoAscender);
        WriteInt16(buffer, typoDescender);
        WriteInt16(buffer, typoLineGap);
        WriteUInt16(buffer, 900);
        WriteUInt16(buffer, 300);
        if (version >= 1)
        {
            WriteUInt32(buffer, 1);
            WriteUInt32(buffer, 0);
        }

        if (version >= 2)
        {
            WriteInt16(buffer, xHeight);
            WriteInt16(buffer, capHeight);
            WriteUInt16(buffer, 0);
            WriteUInt16(buffer, 0x20);
            WriteUInt16(buffer, 2);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a 32-byte version 3.0 <c>post</c> table.
    /// </summary>
    /// <param name="isFixedPitch">Non-zero for a monospaced font.</param>
    /// <param name="italicAngle">The italic angle in degrees.</param>
    /// <param name="underlinePosition">The underline position.</param>
    /// <param name="underlineThickness">The underline thickness.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] Post(int isFixedPitch, double italicAngle = 0, int underlinePosition = 0, int underlineThickness = 0)
    {
        var buffer = new List<byte>();
        WriteUInt32(buffer, 0x00030000);
        WriteUInt32(buffer, unchecked((uint)(int)Math.Round(italicAngle * 65536.0)));
        WriteInt16(buffer, underlinePosition);
        WriteInt16(buffer, underlineThickness);
        WriteUInt32(buffer, unchecked((uint)isFixedPitch));
        buffer.AddRange(new byte[16]);
        return [.. buffer];
    }

    /// <summary>
    ///     Builds a version 1.0 <c>post</c> table: the 32-byte header, whose glyph names are the 258 standard Macintosh
    ///     names by glyph ID.
    /// </summary>
    /// <returns>The table bytes.</returns>
    public static byte[] PostFormat1()
    {
        var table = Post(0);
        PatchUInt32(table, 0, 0x00010000);
        return table;
    }

    /// <summary>
    ///     Builds a version 2.0 <c>post</c> table: the header, the glyph count, a glyph name index per glyph, and the
    ///     Pascal strings of the names the indices from 258 on select.
    /// </summary>
    /// <param name="nameIndices">The glyph name index of each glyph; below 258 a standard Macintosh name.</param>
    /// <param name="storedNames">The names stored in the table, selected by the indices 258, 259, and so on.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] PostFormat2(IReadOnlyList<int> nameIndices, params string[] storedNames)
    {
        var header = Post(0);
        PatchUInt32(header, 0, 0x00020000);
        var buffer = new List<byte>(header);
        WriteUInt16(buffer, nameIndices.Count);
        foreach (var index in nameIndices)
        {
            WriteUInt16(buffer, index);
        }

        foreach (var name in storedNames)
        {
            buffer.Add((byte)name.Length);
            buffer.AddRange(Encoding.Latin1.GetBytes(name));
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a minimal CFF table: header, Name INDEX, a Top DICT with <c>CharStrings</c> (and optionally
    ///     <c>ROS</c>), an empty String INDEX and global subroutine INDEX, and a one-byte glyph program (the end operator) per glyph.
    /// </summary>
    /// <param name="glyphCount">The number of glyph programs.</param>
    /// <param name="includeRos">Whether the Top DICT starts with the <c>ROS</c> operator of a CID-keyed font.</param>
    /// <param name="majorVersion">The major version in the header: 1 for CFF, 2 for CFF2 data.</param>
    /// <returns>The table bytes.</returns>
    public static byte[] Cff(int glyphCount, bool includeRos = false, int majorVersion = 1)
    {
        // The Top DICT uses 5-byte integers, so its length does not depend on the CharStrings offset
        static byte[] TopDict(int charStringsOffset, bool ros)
        {
            var dict = new List<byte>();
            if (ros)
            {
                dict.AddRange([29, 0, 0, 0, 0, 29, 0, 0, 0, 0, 29, 0, 0, 0, 0, 12, 30]);
            }

            dict.Add(29);
            WriteUInt32(dict, (uint)charStringsOffset);
            dict.Add(17);
            return [.. dict];
        }

        byte[] header = [(byte)majorVersion, 0, 4, 4];
        var nameIndex = CffIndex([Encoding.ASCII.GetBytes("Synthetic")]);
        var emptyIndex = CffIndex([]);
        var charStrings = CffIndex([.. Enumerable.Repeat(new byte[] { 14 }, glyphCount)]);
        var topDictLength = CffIndex([TopDict(0, includeRos)]).Length;
        var charStringsOffset = header.Length + nameIndex.Length + topDictLength + 2 * emptyIndex.Length;
        return [.. header, .. nameIndex, .. CffIndex([TopDict(charStringsOffset, includeRos)]), .. emptyIndex, .. emptyIndex, .. charStrings];
    }

    /// <summary>
    ///     Builds a CFF INDEX with 1-byte or 2-byte offsets.
    /// </summary>
    /// <param name="entries">The entries.</param>
    /// <returns>The INDEX bytes; only the count for an empty INDEX.</returns>
    public static byte[] CffIndex(IReadOnlyList<byte[]> entries)
    {
        var buffer = new List<byte>();
        WriteUInt16(buffer, entries.Count);
        if (entries.Count == 0)
        {
            return [.. buffer];
        }

        var offsetSize = entries.Sum(entry => entry.Length) + 1 <= 0xFF ? 1 : 2;
        buffer.Add((byte)offsetSize);
        var offset = 1;
        for (var index = 0; index <= entries.Count; index++)
        {
            if (offsetSize == 1)
            {
                buffer.Add((byte)offset);
            }
            else
            {
                WriteUInt16(buffer, offset);
            }

            offset += index < entries.Count ? entries[index].Length : 0;
        }

        entries.ToList().ForEach(buffer.AddRange);
        return [.. buffer];
    }

    /// <summary>
    ///     Builds a bare CFF font program for the decoding tests: header, Name INDEX, a Top DICT with the requested
    ///     entries, a String INDEX, an empty global subroutine INDEX, the charset and encoding data, and one
    ///     single-byte glyph program per glyph.
    /// </summary>
    /// <remarks>
    ///     The Top DICT writes every offset as a five-byte integer, so its length does not depend on the offsets; the
    ///     charset, encoding, and CharStrings follow the global subroutine INDEX in that order.
    /// </remarks>
    /// <param name="glyphCount">The number of glyph programs, including <c>.notdef</c>.</param>
    /// <param name="charset">The custom charset bytes (format byte first), or null for none.</param>
    /// <param name="charsetId">The predefined charset ID to write when <paramref name="charset"/> is null; null for no charset entry.</param>
    /// <param name="encoding">The custom encoding bytes (format byte first), or null for none.</param>
    /// <param name="encodingId">The predefined encoding ID to write when <paramref name="encoding"/> is null; null for no entry.</param>
    /// <param name="strings">The String INDEX entries (SIDs 391 upward), or null for none.</param>
    /// <param name="cidKeyed">Whether the Top DICT starts with the <c>ROS</c> operator of a CID-keyed font.</param>
    /// <param name="fontMatrix">The <c>FontMatrix</c> operand bytes (without the operator), or null for no entry.</param>
    /// <param name="fontName">The font name in the Name INDEX.</param>
    /// <returns>The program bytes.</returns>
    public static byte[] CffProgram(
        int glyphCount,
        byte[]? charset = null,
        int? charsetId = null,
        byte[]? encoding = null,
        int? encodingId = null,
        IReadOnlyList<string>? strings = null,
        bool cidKeyed = false,
        byte[]? fontMatrix = null,
        string fontName = "Synthetic")
    {
        // The Top DICT for given offsets; every offset is a five-byte integer
        byte[] TopDict(int charsetValue, int encodingValue, int charStringsOffset)
        {
            var dict = new List<byte>();
            if (cidKeyed)
            {
                dict.AddRange([29, 0, 0, 0, 0, 29, 0, 0, 0, 0, 29, 0, 0, 0, 0, 12, 30]);
            }

            if (fontMatrix is not null)
            {
                dict.AddRange(fontMatrix);
                dict.AddRange([12, 7]);
            }

            if (charset is not null || charsetId is not null)
            {
                dict.Add(29);
                WriteUInt32(dict, (uint)charsetValue);
                dict.Add(15);
            }

            if (encoding is not null || encodingId is not null)
            {
                dict.Add(29);
                WriteUInt32(dict, (uint)encodingValue);
                dict.Add(16);
            }

            dict.Add(29);
            WriteUInt32(dict, (uint)charStringsOffset);
            dict.Add(17);
            return [.. dict];
        }

        // Lay out the fixed parts, then place the charset, encoding, and CharStrings after them
        byte[] header = [1, 0, 4, 4];
        var nameIndex = CffIndex([Encoding.ASCII.GetBytes(fontName)]);
        var stringIndex = CffIndex([.. (strings ?? []).Select(Encoding.ASCII.GetBytes)]);
        var emptyIndex = CffIndex([]);
        var topDictLength = CffIndex([TopDict(0, 0, 0)]).Length;
        var charsetOffset = header.Length + nameIndex.Length + topDictLength + stringIndex.Length + emptyIndex.Length;
        var encodingOffset = charsetOffset + (charset?.Length ?? 0);
        var charStringsOffset = encodingOffset + (encoding?.Length ?? 0);
        var topDict = TopDict(
            charset is not null ? charsetOffset : charsetId ?? 0,
            encoding is not null ? encodingOffset : encodingId ?? 0,
            charStringsOffset);
        var charStrings = CffIndex([.. Enumerable.Repeat(new byte[] { 14 }, glyphCount)]);
        return
        [
            .. header, .. nameIndex, .. CffIndex([topDict]), .. stringIndex, .. emptyIndex,
            .. charset ?? [], .. encoding ?? [], .. charStrings,
        ];
    }

    /// <summary>
    ///     Builds a format 0 CFF charset: one SID (or CID) per glyph from GID 1.
    /// </summary>
    /// <param name="values">The SIDs or CIDs.</param>
    /// <returns>The charset bytes.</returns>
    public static byte[] CffCharsetFormat0(params int[] values)
    {
        var buffer = new List<byte> { 0 };
        values.ToList().ForEach(value => WriteUInt16(buffer, value));
        return [.. buffer];
    }

    /// <summary>
    ///     Builds a format 1 (one-byte counts) or format 2 (two-byte counts) CFF charset of ranges.
    /// </summary>
    /// <param name="format">1 or 2.</param>
    /// <param name="ranges">Each range's first SID (or CID) and the number of further glyphs.</param>
    /// <returns>The charset bytes.</returns>
    public static byte[] CffCharsetRanges(int format, params (int First, int Left)[] ranges)
    {
        var buffer = new List<byte> { (byte)format };
        foreach (var (first, left) in ranges)
        {
            WriteUInt16(buffer, first);
            if (format == 1)
            {
                buffer.Add((byte)left);
            }
            else
            {
                WriteUInt16(buffer, left);
            }
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a format 0 CFF encoding: one code per glyph from GID 1, with optional supplements.
    /// </summary>
    /// <param name="codes">The codes of GIDs 1 upward.</param>
    /// <param name="supplements">Further codes and the SIDs of the glyphs they select, or null for none.</param>
    /// <returns>The encoding bytes.</returns>
    public static byte[] CffEncodingFormat0(int[] codes, (int Code, int Sid)[]? supplements = null)
    {
        var buffer = new List<byte> { (byte)(supplements is null ? 0 : 0x80), (byte)codes.Length };
        buffer.AddRange(codes.Select(code => (byte)code));
        AddCffSupplements(buffer, supplements);
        return [.. buffer];
    }

    /// <summary>
    ///     Builds a format 1 CFF encoding: ranges of consecutive codes for consecutive glyphs from GID 1.
    /// </summary>
    /// <param name="ranges">Each range's first code and the number of further codes.</param>
    /// <param name="supplements">Further codes and the SIDs of the glyphs they select, or null for none.</param>
    /// <returns>The encoding bytes.</returns>
    public static byte[] CffEncodingFormat1((int First, int Left)[] ranges, (int Code, int Sid)[]? supplements = null)
    {
        var buffer = new List<byte> { (byte)(supplements is null ? 1 : 0x81), (byte)ranges.Length };
        foreach (var (first, left) in ranges)
        {
            buffer.Add((byte)first);
            buffer.Add((byte)left);
        }

        AddCffSupplements(buffer, supplements);
        return [.. buffer];
    }

    /// <summary>
    ///     Encodes numbers as CFF DICT real-number operands.
    /// </summary>
    /// <param name="values">The numbers as text: digits, <c>.</c>, <c>E</c>, <c>E-</c>, and a leading <c>-</c>.</param>
    /// <returns>The operand bytes, one real number per value.</returns>
    public static byte[] CffReals(params string[] values)
    {
        var buffer = new List<byte>();
        foreach (var value in values)
        {
            // Map the text to nibbles, end with 0xF, and pad to whole bytes
            var nibbles = new List<int>();
            foreach (var character in value.Replace("E-", "~", StringComparison.Ordinal))
            {
                nibbles.Add(character switch
                {
                    '.' => 0xA,
                    'E' => 0xB,
                    '~' => 0xC,
                    '-' => 0xE,
                    _ => character - '0',
                });
            }

            nibbles.Add(0xF);
            if (nibbles.Count % 2 != 0)
            {
                nibbles.Add(0xF);
            }

            buffer.Add(30);
            for (var index = 0; index < nibbles.Count; index += 2)
            {
                buffer.Add((byte)((nibbles[index] << 4) | nibbles[index + 1]));
            }
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Builds a format 0 <c>cmap</c> subtable: one glyph ID byte per single-byte code.
    /// </summary>
    /// <param name="mappings">The codes (0 to 255) and their glyph IDs (0 to 255).</param>
    /// <returns>The subtable bytes.</returns>
    public static byte[] Format0Subtable(IReadOnlyList<(int Code, int GlyphId)> mappings)
    {
        var buffer = new List<byte>();
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, 262);
        WriteUInt16(buffer, 0);
        var glyphIds = new byte[256];
        mappings.ToList().ForEach(mapping => glyphIds[mapping.Code] = (byte)mapping.GlyphId);
        buffer.AddRange(glyphIds);
        return [.. buffer];
    }

    /// <summary>
    ///     Builds a format 6 <c>cmap</c> subtable: a dense run of glyph IDs from a first code.
    /// </summary>
    /// <param name="firstCode">The first code.</param>
    /// <param name="glyphIds">The glyph IDs of the consecutive codes.</param>
    /// <returns>The subtable bytes.</returns>
    public static byte[] Format6Subtable(int firstCode, params int[] glyphIds)
    {
        var buffer = new List<byte>();
        WriteUInt16(buffer, 6);
        WriteUInt16(buffer, 10 + 2 * glyphIds.Length);
        WriteUInt16(buffer, 0);
        WriteUInt16(buffer, firstCode);
        WriteUInt16(buffer, glyphIds.Length);
        glyphIds.ToList().ForEach(glyphId => WriteUInt16(buffer, glyphId));
        return [.. buffer];
    }

    /// <summary>
    ///     Appends the supplements of a CFF encoding.
    /// </summary>
    /// <param name="buffer">The encoding bytes so far.</param>
    /// <param name="supplements">The supplements, or null for none.</param>
    private static void AddCffSupplements(List<byte> buffer, (int Code, int Sid)[]? supplements)
    {
        if (supplements is null)
        {
            return;
        }

        buffer.Add((byte)supplements.Length);
        foreach (var (code, sid) in supplements)
        {
            buffer.Add((byte)code);
            WriteUInt16(buffer, sid);
        }
    }

    /// <summary>
    ///     Assembles standalone fonts into a <c>ttcf</c> version 1 collection, rebasing each face's table offsets
    ///     to the start of the collection.
    /// </summary>
    /// <param name="faces">The standalone fonts in face order.</param>
    /// <returns>The collection bytes.</returns>
    public static byte[] Ttc(IReadOnlyList<byte[]> faces)
    {
        // The header holds the tag, version 1.0, the face count, and one offset per face
        var starts = new int[faces.Count];
        var cursor = 12 + 4 * faces.Count;
        for (var index = 0; index < faces.Count; index++)
        {
            starts[index] = cursor;
            cursor += faces[index].Length;
        }

        var buffer = new List<byte>();
        WriteUInt32(buffer, 0x74746366);
        WriteUInt16(buffer, 1);
        WriteUInt16(buffer, 0);
        WriteUInt32(buffer, (uint)faces.Count);
        starts.ToList().ForEach(start => WriteUInt32(buffer, (uint)start));

        // Rebase each table record's offset by the position of its face
        for (var index = 0; index < faces.Count; index++)
        {
            var face = (byte[])faces[index].Clone();
            var tableCount = (face[4] << 8) | face[5];
            for (var table = 0; table < tableCount; table++)
            {
                var record = 12 + table * 16 + 8;
                var offset = ((uint)face[record] << 24) | ((uint)face[record + 1] << 16) | ((uint)face[record + 2] << 8) | face[record + 3];
                PatchUInt32(face, record, offset + (uint)starts[index]);
            }

            buffer.AddRange(face);
        }

        return [.. buffer];
    }

    /// <summary>
    ///     Overwrites a big-endian 32-bit value in a list buffer.
    /// </summary>
    /// <param name="buffer">The buffer.</param>
    /// <param name="index">The position.</param>
    /// <param name="value">The value.</param>
    private static void WriteUInt32At(List<byte> buffer, int index, uint value)
    {
        buffer[index] = (byte)((value >> 24) & 0xFF);
        buffer[index + 1] = (byte)((value >> 16) & 0xFF);
        buffer[index + 2] = (byte)((value >> 8) & 0xFF);
        buffer[index + 3] = (byte)(value & 0xFF);
    }

    /// <summary>
    ///     Describes one component of a synthetic composite glyph.
    /// </summary>
    /// <param name="GlyphId">The component glyph ID.</param>
    /// <param name="Dx">The x offset.</param>
    /// <param name="Dy">The y offset.</param>
    /// <param name="ScaleFlags">0, or one of the scale flags 0x0008, 0x0040, and 0x0080 with identity scale values.</param>
    public readonly record struct CompositeComponent(int GlyphId, int Dx, int Dy, int ScaleFlags = 0);

    /// <summary>
    ///     Describes one record of a synthetic <c>name</c> table.
    /// </summary>
    /// <param name="PlatformId">The platform ID.</param>
    /// <param name="EncodingId">The encoding ID.</param>
    /// <param name="LanguageId">The language ID.</param>
    /// <param name="NameId">The name ID.</param>
    /// <param name="Value">The string.</param>
    public readonly record struct NameRecord(int PlatformId, int EncodingId, int LanguageId, int NameId, string Value);
}
