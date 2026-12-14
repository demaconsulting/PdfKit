using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Reads the faces of TrueType and OpenType font files (the sfnt container format) and validates their structure.
/// </summary>
/// <remarks>
///     <para>
///         The reader accepts single fonts with TrueType outlines (version <c>0x00010000</c> or Apple's <c>true</c>)
///         or CFF outlines (<c>OTTO</c>), and TrueType and OpenType collections (<c>ttcf</c> versions 1 and 2). It
///         reads the table directory of one face and the tables PdfKit needs to embed the face: <c>head</c>,
///         <c>hhea</c>, <c>maxp</c>, <c>hmtx</c>, the optional <c>OS/2</c>, <c>post</c>, <c>name</c>, and
///         <c>kern</c> tables, and a probe of the <c>CFF </c> table. Glyph outlines are never interpreted; the
///         <c>cmap</c> table is read by <see cref="CmapTable"/> and the <c>glyf</c> table by <see cref="GlyfTable"/>.
///     </para>
///     <para>
///         Font files come from users and must be treated as hostile. Every read is bounds-checked against the table
///         it belongs to, every table against the font data, and all offset arithmetic is done in 64 bits, so
///         malformed data is reported as <see cref="PdfFormatException"/> (with the byte offset of the defect) and
///         never causes an out-of-range access. Fonts that are well formed but need a capability PdfKit lacks (CFF2
///         or CID-keyed CFF outlines, bitmap-only fonts, compressed web fonts) are reported as
///         <see cref="PdfUnsupportedFeatureException"/>. The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class SfntReader
{
    /// <summary>
    ///     The sfnt version of a font with TrueType outlines.
    /// </summary>
    public const uint TrueTypeVersion = 0x00010000;

    /// <summary>
    ///     The sfnt version <c>true</c> that Apple uses for fonts with TrueType outlines.
    /// </summary>
    public const uint AppleTrueTypeVersion = 0x74727565;

    /// <summary>
    ///     The sfnt version <c>OTTO</c> of an OpenType font with CFF outlines.
    /// </summary>
    public const uint CffVersion = 0x4F54544F;

    /// <summary>
    ///     The tag <c>ttcf</c> that starts a TrueType or OpenType collection.
    /// </summary>
    public const uint CollectionTag = 0x74746366;

    /// <summary>
    ///     The smallest units-per-em value the OpenType specification allows.
    /// </summary>
    public const int MinUnitsPerEm = 16;

    /// <summary>
    ///     The largest units-per-em value the OpenType specification allows.
    /// </summary>
    public const int MaxUnitsPerEm = 16384;

    /// <summary>
    ///     The maximum length of a sanitized PostScript name; longer names are truncated.
    /// </summary>
    public const int MaxNameLength = 120;

    /// <summary>
    ///     The name used when a face has no usable PostScript or full name.
    /// </summary>
    public const string FallbackName = "EmbeddedFont";

    /// <summary>
    ///     The signature <c>wOFF</c> of a WOFF web font, which is compressed and not an sfnt.
    /// </summary>
    private const uint WoffSignature = 0x774F4646;

    /// <summary>
    ///     The signature <c>wOF2</c> of a WOFF2 web font, which is compressed and not an sfnt.
    /// </summary>
    private const uint Woff2Signature = 0x774F4632;

    /// <summary>
    ///     The sfnt version <c>typ1</c> of Apple's sfnt-wrapped PostScript Type 1 fonts.
    /// </summary>
    private const uint Type1Version = 0x74797031;

    /// <summary>
    ///     The value of <c>head.magicNumber</c> in every valid font.
    /// </summary>
    private const uint HeadMagicNumber = 0x5F0F3CF5;

    /// <summary>
    ///     The size in bytes of the offset table that starts every face.
    /// </summary>
    private const int OffsetTableSize = 12;

    /// <summary>
    ///     The size in bytes of one table directory record.
    /// </summary>
    private const int TableRecordSize = 16;

    /// <summary>
    ///     The size in bytes of a collection header before its face offsets.
    /// </summary>
    private const int CollectionHeaderSize = 12;

    /// <summary>
    ///     The minimum length of the <c>head</c> table (version 1.0).
    /// </summary>
    private const int HeadLength = 54;

    /// <summary>
    ///     The minimum length of the <c>hhea</c> table (version 1.0).
    /// </summary>
    private const int HheaLength = 36;

    /// <summary>
    ///     The minimum length of the <c>maxp</c> table (version 0.5, which CFF fonts use).
    /// </summary>
    private const int MaxpLength = 6;

    /// <summary>
    ///     The minimum length of the <c>OS/2</c> table (Apple's version 0, ending after <c>usLastCharIndex</c>).
    /// </summary>
    private const int Os2MinimumLength = 68;

    /// <summary>
    ///     The <c>OS/2</c> length that includes the typographic metrics <c>sTypoAscender</c> to
    ///     <c>sTypoLineGap</c>.
    /// </summary>
    private const int Os2TypoMetricsLength = 74;

    /// <summary>
    ///     The <c>OS/2</c> length that includes <c>sxHeight</c> and <c>sCapHeight</c> (version 2 and later).
    /// </summary>
    private const int Os2HeightsLength = 90;

    /// <summary>
    ///     The length of the <c>post</c> table header, which every version has.
    /// </summary>
    private const int PostLength = 32;

    /// <summary>
    ///     The name ID of the PostScript name in the <c>name</c> table.
    /// </summary>
    private const int PostScriptNameId = 6;

    /// <summary>
    ///     The name ID of the full font name in the <c>name</c> table.
    /// </summary>
    private const int FullNameId = 4;

    /// <summary>
    ///     The characters that a sanitized name never contains, because they delimit PDF or PostScript tokens.
    /// </summary>
    private const string NameDelimiters = "[](){}<>/%";

    /// <summary>
    ///     The two-byte CFF DICT operator code of <c>ROS</c> (12 30), which only CID-keyed CFF fonts have.
    /// </summary>
    private const int RosOperator = 30;

    /// <summary>
    ///     The tables every face must have, in the order their absence is reported.
    /// </summary>
    private static readonly string[] RequiredTables = ["head", "hhea", "maxp", "hmtx", "cmap"];

    /// <summary>
    ///     Gets the number of faces in font data.
    /// </summary>
    /// <param name="data">The font file contents.</param>
    /// <returns>1 for a single font, or the number of faces of a collection.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data is not a TrueType or OpenType font or collection, or its collection header is
    ///     truncated or states no faces.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the data is a WOFF or WOFF2 web font or an sfnt-wrapped PostScript Type 1 font.
    /// </exception>
    public static int GetFaceCount(ReadOnlySpan<byte> data)
    {
        // A single font has exactly one face; only a collection header states more
        var signature = ReadSignature(data);
        if (signature != CollectionTag)
        {
            CheckFaceSignature(signature, 0);
            return 1;
        }

        return ReadCollectionFaceCount(data);
    }

    /// <summary>
    ///     Reads and validates one face of font data.
    /// </summary>
    /// <param name="data">
    ///     The font file contents. The face refers to this array without copying it, so it must not change while the
    ///     face is in use. Must not be null.
    /// </param>
    /// <param name="faceIndex">The zero-based face index: 0 for a single font, below the face count for a collection.</param>
    /// <returns>The validated face.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="faceIndex"/> is negative or not below the face count.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data is truncated or its structure is invalid: an unknown signature, a table outside the
    ///     data, overlapping or duplicate tables, a missing required table, an invalid <c>head</c>, <c>hhea</c>,
    ///     <c>maxp</c>, <c>hmtx</c>, <c>OS/2</c>, or <c>post</c> table, or a malformed <c>CFF </c> header. The
    ///     <see cref="PdfFormatException.Offset"/> is the byte position of the defect.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the face has CFF2 outlines, CID-keyed CFF outlines, or no TrueType or CFF outlines at all, or
    ///     the data is a web font or an sfnt-wrapped Type 1 font.
    /// </exception>
    public static SfntFace ReadFace(byte[] data, int faceIndex)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentOutOfRangeException.ThrowIfNegative(faceIndex);

        // Find the offset table of the requested face, which is at the start of a single font
        var faceOffset = FindFace(data, faceIndex);

        // Read and validate the table directory, then the tables every later step relies on
        var tables = ReadDirectory(data, faceOffset);
        var isCff = ReadOutlineKind(tables, faceOffset);
        var head = GetTable(data, tables, "head", HeadLength);
        var hhea = GetTable(data, tables, "hhea", HheaLength);
        var maxp = GetTable(data, tables, "maxp", MaxpLength);
        ValidateHead(data, tables["head"], isCff);
        var glyphCount = ReadGlyphCount(maxp, tables["maxp"]);
        var numberOfHMetrics = ReadUInt16(hhea, 34);
        if (numberOfHMetrics == 0 || numberOfHMetrics > glyphCount)
        {
            throw Malformed("hhea.numberOfHMetrics is 0 or exceeds the glyph count", tables["hhea"].Offset + 34L);
        }

        var advanceWidths = ReadAdvanceWidths(data, tables["hmtx"], numberOfHMetrics, glyphCount);

        // Probe the CFF program: CID-keyed fonts map CIDs to glyphs through their charset, which Identity
        // encoding would bypass, so they are refused here rather than embedded wrongly
        if (isCff)
        {
            ProbeCff(data, tables["CFF "]);
        }

        // Read the optional descriptive tables
        var os2 = ReadOs2(data, tables);
        var post = ReadPost(data, tables);
        return new SfntFace(data, tables, advanceWidths)
        {
            IsCff = isCff,
            UnitsPerEm = ReadUInt16(head, 18),
            XMin = ReadInt16(head, 36),
            YMin = ReadInt16(head, 38),
            XMax = ReadInt16(head, 40),
            YMax = ReadInt16(head, 42),
            MacStyle = ReadUInt16(head, 44),
            IndexToLocFormat = ReadInt16(head, 50),
            Ascender = ReadInt16(hhea, 4),
            Descender = ReadInt16(hhea, 6),
            LineGap = ReadInt16(hhea, 8),
            NumberOfHMetrics = numberOfHMetrics,
            Os2 = os2,
            ItalicAngle = post.ItalicAngle,
            IsFixedPitch = post.IsFixedPitch,
            UnderlinePosition = post.UnderlinePosition,
            UnderlineThickness = post.UnderlineThickness,
            PostScriptName = ReadPostScriptName(data, tables),
            Kerning = tables.TryGetValue("kern", out var kern)
                ? SfntKernTable.Read(data.AsSpan(kern.Offset, kern.Length))
                : SfntKernTable.Empty,
        };
    }

    /// <summary>
    ///     Reads the table directory of a font program embedded in a document, leniently.
    /// </summary>
    /// <remarks>
    ///     Subset fonts embedded in documents often lack tables <see cref="ReadFace"/> requires (<c>name</c>,
    ///     <c>OS/2</c>, <c>post</c>, even <c>cmap</c>), and decoding them needs only the tables that are present. So no
    ///     table is required, tables are not checked for overlap, a table extending past the data is cut at its end, a
    ///     table starting beyond the end of the data is dropped, the first record of a repeated tag wins, and a
    ///     directory truncated by the data keeps the records that fit. TrueType (<c>0x00010000</c> or <c>true</c>) and
    ///     CFF (<c>OTTO</c>) faces are read, and the first face of a collection. Never throws for malformed data.
    /// </remarks>
    /// <param name="data">The font program bytes; must not be null. Referenced by the result, not copied.</param>
    /// <returns>The directory, or null when the data is not a TrueType or OpenType font or collection.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    public static SfntTableDirectory? TryReadTableDirectory(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Length < OffsetTableSize)
        {
            return null;
        }

        // A collection's first face offset leads to the offset table to read
        if (!TryLocateFace(data, out var faceOffset, out var signature))
        {
            return null;
        }

        if (signature is not (TrueTypeVersion or AppleTrueTypeVersion or CffVersion))
        {
            return null;
        }

        // Keep every record that fits in the data and points into it
        var tables = new Dictionary<string, SfntTable>(StringComparer.Ordinal);
        var tableCount = ReadUInt16(data, (int)faceOffset + 4);
        for (var index = 0; index < tableCount; index++)
        {
            var record = faceOffset + OffsetTableSize + (long)index * TableRecordSize;
            if (record + TableRecordSize > data.Length)
            {
                break;
            }

            var offset = (long)ReadUInt32(data, (int)record + 8);
            var length = (long)ReadUInt32(data, (int)record + 12);
            if (offset <= data.Length)
            {
                var tag = Encoding.Latin1.GetString(data, (int)record, 4);
                tables.TryAdd(tag, new SfntTable((int)offset, (int)Math.Min(length, data.Length - offset)));
            }
        }

        // The glyph count bounds the glyph IDs a character map may give
        int? glyphCount = tables.TryGetValue("maxp", out var maxp) && maxp.Length >= MaxpLength
            ? ReadUInt16(data, maxp.Offset + 4)
            : null;
        return new SfntTableDirectory(data, tables, glyphCount);
    }

    /// <summary>
    ///     Finds the offset table of the face to read: the start of the data, or the first face of a collection.
    /// </summary>
    /// <param name="data">The font program bytes, at least <see cref="OffsetTableSize"/> long.</param>
    /// <param name="faceOffset">Receives the position of the offset table.</param>
    /// <param name="signature">Receives the signature at that position.</param>
    /// <returns><see langword="false"/> when a collection has no first face inside the data.</returns>
    private static bool TryLocateFace(byte[] data, out long faceOffset, out uint signature)
    {
        faceOffset = 0;
        signature = ReadUInt32(data, 0);
        if (signature != CollectionTag)
        {
            return true;
        }

        if (data.Length < CollectionHeaderSize + 4 || ReadUInt32(data, 8) == 0)
        {
            return false;
        }

        faceOffset = ReadUInt32(data, CollectionHeaderSize);
        if (faceOffset + OffsetTableSize > data.Length)
        {
            return false;
        }

        signature = ReadUInt32(data, (int)faceOffset);
        return true;
    }

    /// <summary>
    ///     Reduces a font name to the characters that are safe in a PDF name and a PostScript font name.
    /// </summary>
    /// <remarks>
    ///     PDF writes the font name as a name object (<c>/BaseFont</c>), and readers match it against PostScript
    ///     names, so only printable ASCII is kept, without spaces and without the delimiters <c>[](){}&lt;&gt;/%</c>.
    ///     The result is truncated to <see cref="MaxNameLength"/> characters.
    /// </remarks>
    /// <param name="name">The name to reduce; may be null.</param>
    /// <returns>The reduced name; empty when no character remains.</returns>
    public static string SanitizeName(string? name)
    {
        var builder = new StringBuilder();
        foreach (var character in name ?? string.Empty)
        {
            if (builder.Length == MaxNameLength)
            {
                break;
            }

            if (character is > ' ' and < '\u007F' && !NameDelimiters.Contains(character))
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Reads a big-endian unsigned 16-bit value.
    /// </summary>
    /// <param name="data">The bytes to read from.</param>
    /// <param name="offset">The position of the value; the caller ensures it is in range.</param>
    /// <returns>The value.</returns>
    public static ushort ReadUInt16(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadUInt16BigEndian(data[offset..]);

    /// <summary>
    ///     Reads a big-endian signed 16-bit value.
    /// </summary>
    /// <param name="data">The bytes to read from.</param>
    /// <param name="offset">The position of the value; the caller ensures it is in range.</param>
    /// <returns>The value.</returns>
    public static short ReadInt16(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadInt16BigEndian(data[offset..]);

    /// <summary>
    ///     Reads a big-endian unsigned 32-bit value.
    /// </summary>
    /// <param name="data">The bytes to read from.</param>
    /// <param name="offset">The position of the value; the caller ensures it is in range.</param>
    /// <returns>The value.</returns>
    public static uint ReadUInt32(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);

    /// <summary>
    ///     Creates the exception that reports malformed font data.
    /// </summary>
    /// <param name="detail">What is wrong, without a final period.</param>
    /// <param name="offset">The byte offset of the defect in the font data.</param>
    /// <returns>The exception to throw.</returns>
    public static PdfFormatException Malformed(string detail, long offset) =>
        new($"The font data is malformed: {detail}.", Math.Max(0, offset)) { Code = PdfErrorCodes.FontProgramInvalid };

    /// <summary>
    ///     Reads the first four bytes of the data, which identify the file format.
    /// </summary>
    /// <param name="data">The font file contents.</param>
    /// <returns>The signature.</returns>
    /// <exception cref="PdfFormatException">Thrown when the data is shorter than an offset table.</exception>
    private static uint ReadSignature(ReadOnlySpan<byte> data)
    {
        if (data.Length < OffsetTableSize)
        {
            throw Malformed("the data is too short to be a font", 0);
        }

        return ReadUInt32(data, 0);
    }

    /// <summary>
    ///     Checks that a face starts with the sfnt version of a supported font.
    /// </summary>
    /// <param name="signature">The first four bytes of the face.</param>
    /// <param name="offset">The position of the face, for the error offset.</param>
    /// <exception cref="PdfFormatException">Thrown when the signature is not a font signature at all.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the signature is that of a web font or an sfnt-wrapped Type 1 font.
    /// </exception>
    private static void CheckFaceSignature(uint signature, long offset)
    {
        switch (signature)
        {
            case TrueTypeVersion or AppleTrueTypeVersion or CffVersion:
                return;
            case WoffSignature or Woff2Signature:
                throw new PdfUnsupportedFeatureException(
                    "WOFF and WOFF2 web fonts are not supported; decompress the font to TrueType or OpenType first.")
                {
                    Code = PdfErrorCodes.FontUnsupported,
                    Feature = "WOFF",
                };
            case Type1Version:
                throw new PdfUnsupportedFeatureException("Sfnt-wrapped PostScript Type 1 fonts are not supported.")
                {
                    Code = PdfErrorCodes.FontUnsupported,
                    Feature = "Type1-sfnt",
                };
            default:
                throw Malformed("the data is not a TrueType or OpenType font", offset);
        }
    }

    /// <summary>
    ///     Reads the number of faces from a collection header.
    /// </summary>
    /// <param name="data">The collection data, which starts with <c>ttcf</c>.</param>
    /// <returns>The number of faces, at least 1.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the version is not 1 or 2, no faces are stated, or the face offsets do not fit.
    /// </exception>
    private static int ReadCollectionFaceCount(ReadOnlySpan<byte> data)
    {
        // Versions 1 and 2 share the header up to the face offsets; version 2 only appends signature fields
        var majorVersion = ReadUInt16(data, 4);
        if (majorVersion is not (1 or 2))
        {
            throw Malformed("the collection version is not 1 or 2", 4);
        }

        var faceCount = ReadUInt32(data, 8);
        if (faceCount == 0 || CollectionHeaderSize + 4L * faceCount > data.Length)
        {
            throw Malformed("the collection states no faces or more faces than its data holds", 8);
        }

        return (int)faceCount;
    }

    /// <summary>
    ///     Finds the offset table of a face.
    /// </summary>
    /// <param name="data">The font file contents.</param>
    /// <param name="faceIndex">The non-negative face index.</param>
    /// <returns>The byte offset of the face's offset table.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the face index is not below the face count.</exception>
    /// <exception cref="PdfFormatException">Thrown when the header or the face offset is invalid.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown for web fonts and Type 1 fonts.</exception>
    private static int FindFace(byte[] data, int faceIndex)
    {
        // A single font is its own only face
        var signature = ReadSignature(data);
        if (signature != CollectionTag)
        {
            CheckFaceSignature(signature, 0);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(faceIndex, 0);
            return 0;
        }

        // A collection lists the offset of each face after its header
        var faceCount = ReadCollectionFaceCount(data);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(faceIndex, faceCount);
        var entry = CollectionHeaderSize + 4 * faceIndex;
        var faceOffset = ReadUInt32(data, entry);
        if (faceOffset + (long)OffsetTableSize > data.Length)
        {
            throw Malformed("a collection face offset points outside the data", entry);
        }

        CheckFaceSignature(ReadUInt32(data, (int)faceOffset), faceOffset);
        return (int)faceOffset;
    }

    /// <summary>
    ///     Reads and validates the table directory of a face.
    /// </summary>
    /// <param name="data">The font file contents.</param>
    /// <param name="faceOffset">The position of the face's offset table.</param>
    /// <returns>The tables by tag.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the directory is truncated or empty, a table lies outside the data, a tag repeats, or two
    ///     tables overlap.
    /// </exception>
    private static Dictionary<string, SfntTable> ReadDirectory(byte[] data, int faceOffset)
    {
        // The directory must fit in the data before any record is read
        var tableCount = ReadUInt16(data, faceOffset + 4);
        if (tableCount == 0)
        {
            throw Malformed("the table directory is empty", faceOffset + 4L);
        }

        if (faceOffset + OffsetTableSize + (long)tableCount * TableRecordSize > data.Length)
        {
            throw Malformed("the table directory is truncated", faceOffset);
        }

        // Read every record, rejecting tables outside the data and repeated tags
        var tables = new Dictionary<string, SfntTable>(StringComparer.Ordinal);
        for (var index = 0; index < tableCount; index++)
        {
            var record = faceOffset + OffsetTableSize + index * TableRecordSize;
            var tag = Encoding.Latin1.GetString(data, record, 4);
            var offset = ReadUInt32(data, record + 8);
            var length = ReadUInt32(data, record + 12);
            if ((long)offset + length > data.Length)
            {
                throw Malformed($"the '{tag}' table lies outside the font data", record + 8L);
            }

            if (!tables.TryAdd(tag, new SfntTable((int)offset, (int)length)))
            {
                throw Malformed($"the '{tag}' table is listed twice", record);
            }
        }

        // Overlapping tables would let one table's bytes be read as another's
        SfntTable? previous = null;
        foreach (var table in tables.Values.Where(table => table.Length > 0).OrderBy(table => table.Offset))
        {
            if (previous is { } last && (long)last.Offset + last.Length > table.Offset)
            {
                throw Malformed("two tables overlap", table.Offset);
            }

            previous = table;
        }

        return tables;
    }

    /// <summary>
    ///     Checks the required tables and determines the outline format of a face.
    /// </summary>
    /// <param name="tables">The tables of the face.</param>
    /// <param name="faceOffset">The position of the face, for the error offset.</param>
    /// <returns><see langword="true"/> for CFF outlines; <see langword="false"/> for TrueType outlines.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a required table is missing, or only one of <c>glyf</c> and <c>loca</c> is present.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the face has CFF2 outlines or no TrueType or CFF outlines.
    /// </exception>
    private static bool ReadOutlineKind(Dictionary<string, SfntTable> tables, int faceOffset)
    {
        // Every face needs the header, metrics, glyph count, and character map tables
        var missing = Array.Find(RequiredTables, tag => !tables.ContainsKey(tag));
        if (missing is not null)
        {
            throw Malformed($"the required '{missing}' table is missing", faceOffset);
        }

        // TrueType outlines need both glyf and loca; one without the other is damage
        var hasGlyf = tables.ContainsKey("glyf");
        if (hasGlyf != tables.ContainsKey("loca"))
        {
            throw Malformed("the font has only one of the 'glyf' and 'loca' tables", faceOffset);
        }

        if (hasGlyf)
        {
            return false;
        }

        if (tables.ContainsKey("CFF "))
        {
            return true;
        }

        // Without glyf or CFF the face has outlines PdfKit cannot embed, or none at all
        if (tables.ContainsKey("CFF2"))
        {
            throw new PdfUnsupportedFeatureException("Fonts with CFF2 outlines are not supported.") { Code = PdfErrorCodes.FontUnsupported, Feature = "CFF2" };
        }

        throw new PdfUnsupportedFeatureException(
            "The font has no TrueType or CFF outlines (for example a bitmap-only font) and cannot be embedded.")
        {
            Code = PdfErrorCodes.FontUnsupported,
            Feature = "outlines",
        };
    }

    /// <summary>
    ///     Gets the bytes of a table that must have a minimum length.
    /// </summary>
    /// <param name="data">The font file contents.</param>
    /// <param name="tables">The tables of the face.</param>
    /// <param name="tag">The table tag; the table is known to be present.</param>
    /// <param name="minimumLength">The minimum length the reader needs.</param>
    /// <returns>The table bytes.</returns>
    /// <exception cref="PdfFormatException">Thrown when the table is shorter than the minimum length.</exception>
    private static ReadOnlySpan<byte> GetTable(
        byte[] data, Dictionary<string, SfntTable> tables, string tag, int minimumLength)
    {
        var table = tables[tag];
        if (table.Length < minimumLength)
        {
            throw Malformed($"the '{tag}' table is truncated", table.Offset);
        }

        return data.AsSpan(table.Offset, table.Length);
    }

    /// <summary>
    ///     Validates the <c>head</c> table.
    /// </summary>
    /// <param name="data">The font file contents.</param>
    /// <param name="table">The position of the <c>head</c> table, known to be at least 54 bytes long.</param>
    /// <param name="isCff">Whether the face has CFF outlines, which do not use <c>indexToLocFormat</c>.</param>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the magic number is wrong, the units per em are outside 16 to 16384, or the
    ///     <c>indexToLocFormat</c> of TrueType outlines is not 0 or 1.
    /// </exception>
    private static void ValidateHead(byte[] data, SfntTable table, bool isCff)
    {
        var head = data.AsSpan(table.Offset, table.Length);
        if (ReadUInt32(head, 12) != HeadMagicNumber)
        {
            throw Malformed("head.magicNumber is wrong", table.Offset + 12L);
        }

        var unitsPerEm = ReadUInt16(head, 18);
        if (unitsPerEm is < MinUnitsPerEm or > MaxUnitsPerEm)
        {
            throw Malformed("head.unitsPerEm is outside 16 to 16384", table.Offset + 18L);
        }

        if (!isCff && ReadInt16(head, 50) is not (0 or 1))
        {
            throw Malformed("head.indexToLocFormat is not 0 or 1", table.Offset + 50L);
        }
    }

    /// <summary>
    ///     Reads the glyph count from the <c>maxp</c> table.
    /// </summary>
    /// <param name="maxp">The <c>maxp</c> table bytes, at least 6 long.</param>
    /// <param name="table">The position of the table, for the error offset.</param>
    /// <returns>The glyph count, at least 1.</returns>
    /// <exception cref="PdfFormatException">Thrown when the glyph count is 0.</exception>
    private static int ReadGlyphCount(ReadOnlySpan<byte> maxp, SfntTable table)
    {
        var glyphCount = ReadUInt16(maxp, 4);
        if (glyphCount == 0)
        {
            throw Malformed("maxp.numGlyphs is 0", table.Offset + 4L);
        }

        return glyphCount;
    }

    /// <summary>
    ///     Reads the advance width of every glyph from the <c>hmtx</c> table.
    /// </summary>
    /// <remarks>
    ///     Glyphs from <paramref name="numberOfHMetrics"/> on share the advance of the last full metric, the
    ///     compression monospaced fonts use. Their left side bearings are not needed here, so a table that omits
    ///     them is accepted.
    /// </remarks>
    /// <param name="data">The font file contents.</param>
    /// <param name="table">The position of the <c>hmtx</c> table.</param>
    /// <param name="numberOfHMetrics">The number of full metrics, between 1 and the glyph count.</param>
    /// <param name="glyphCount">The glyph count.</param>
    /// <returns>The advance width of each glyph.</returns>
    /// <exception cref="PdfFormatException">Thrown when the table is shorter than its full metrics.</exception>
    private static int[] ReadAdvanceWidths(byte[] data, SfntTable table, int numberOfHMetrics, int glyphCount)
    {
        if (table.Length < 4L * numberOfHMetrics)
        {
            throw Malformed("the 'hmtx' table is shorter than its horizontal metrics", table.Offset);
        }

        var hmtx = data.AsSpan(table.Offset, table.Length);
        var advances = new int[glyphCount];
        for (var glyph = 0; glyph < glyphCount; glyph++)
        {
            advances[glyph] = glyph < numberOfHMetrics ? ReadUInt16(hmtx, 4 * glyph) : advances[numberOfHMetrics - 1];
        }

        return advances;
    }

    /// <summary>
    ///     Reads the values of the optional <c>OS/2</c> table.
    /// </summary>
    /// <param name="data">The font file contents.</param>
    /// <param name="tables">The tables of the face.</param>
    /// <returns>The values, or <see langword="null"/> when the face has no <c>OS/2</c> table.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the table is shorter than 68 bytes, because a truncated table could hide the embedding
    ///     permissions.
    /// </exception>
    private static SfntOs2? ReadOs2(byte[] data, Dictionary<string, SfntTable> tables)
    {
        if (!tables.ContainsKey("OS/2"))
        {
            return null;
        }

        // Read the fields every version has, then the ones the version and length hold
        var os2 = GetTable(data, tables, "OS/2", Os2MinimumLength);
        var version = ReadUInt16(os2, 0);
        var hasTypoMetrics = os2.Length >= Os2TypoMetricsLength;
        var hasHeights = version >= 2 && os2.Length >= Os2HeightsLength;
        return new SfntOs2(
            Version: version,
            EmbeddingPermissions: ReadUInt16(os2, 8),
            WeightClass: ReadUInt16(os2, 4),
            Selection: ReadUInt16(os2, 62),
            FamilyClass: ReadInt16(os2, 30),
            TypoAscender: hasTypoMetrics ? ReadInt16(os2, 68) : null,
            TypoDescender: hasTypoMetrics ? ReadInt16(os2, 70) : null,
            TypoLineGap: hasTypoMetrics ? ReadInt16(os2, 72) : null,
            XHeight: hasHeights ? ReadInt16(os2, 86) : null,
            CapHeight: hasHeights ? ReadInt16(os2, 88) : null);
    }

    /// <summary>
    ///     Reads the values of the optional <c>post</c> table.
    /// </summary>
    /// <param name="data">The font file contents.</param>
    /// <param name="tables">The tables of the face.</param>
    /// <returns>The italic angle, fixed pitch flag, and underline values; zeros when the face has no table.</returns>
    /// <exception cref="PdfFormatException">Thrown when the table is shorter than its 32-byte header.</exception>
    private static (double ItalicAngle, bool IsFixedPitch, int UnderlinePosition, int UnderlineThickness) ReadPost(
        byte[] data, Dictionary<string, SfntTable> tables)
    {
        if (!tables.ContainsKey("post"))
        {
            return (0, false, 0, 0);
        }

        // The italic angle is a 16.16 fixed-point number
        var post = GetTable(data, tables, "post", PostLength);
        return (
            (int)ReadUInt32(post, 4) / 65536.0,
            ReadUInt32(post, 12) != 0,
            ReadInt16(post, 8),
            ReadInt16(post, 10));
    }

    /// <summary>
    ///     Reads the PostScript name of a face for use in PDF.
    /// </summary>
    /// <remarks>
    ///     The name is descriptive only, so the <c>name</c> table is read leniently: records outside the table are
    ///     skipped and an unreadable table falls back to <see cref="FallbackName"/>.
    /// </remarks>
    /// <param name="data">The font file contents.</param>
    /// <param name="tables">The tables of the face.</param>
    /// <returns>The sanitized name ID 6, else name ID 4, else <see cref="FallbackName"/>.</returns>
    private static string ReadPostScriptName(byte[] data, Dictionary<string, SfntTable> tables)
    {
        if (!tables.TryGetValue("name", out var table))
        {
            return FallbackName;
        }

        var name = data.AsSpan(table.Offset, table.Length);
        var postScriptName = SanitizeName(FindName(name, PostScriptNameId));
        if (postScriptName.Length > 0)
        {
            return postScriptName;
        }

        var fullName = SanitizeName(FindName(name, FullNameId));
        return fullName.Length > 0 ? fullName : FallbackName;
    }

    /// <summary>
    ///     Finds the best record of a name ID in a <c>name</c> table and decodes it.
    /// </summary>
    /// <remarks>
    ///     Windows English (3, 1, 0x409) is preferred, then any Windows Unicode record, then Unicode platform
    ///     records, then Macintosh Roman; other encodings are skipped. Windows and Unicode strings are UTF-16BE;
    ///     Macintosh Roman bytes above 127 decode to the Unicode replacement character, which sanitizing removes.
    /// </remarks>
    /// <param name="name">The <c>name</c> table bytes.</param>
    /// <param name="nameId">The name ID to find.</param>
    /// <returns>The decoded string, or <see langword="null"/> when no readable record exists.</returns>
    private static string? FindName(ReadOnlySpan<byte> name, int nameId)
    {
        if (name.Length < 6)
        {
            return null;
        }

        // Rank every readable record of the name ID and keep the best one
        var count = ReadUInt16(name, 2);
        var storage = ReadUInt16(name, 4);
        string? best = null;
        var bestRank = int.MaxValue;
        for (var index = 0; index < count && 6 + (index + 1) * 12 <= name.Length; index++)
        {
            var record = 6 + index * 12;
            if (ReadUInt16(name, record + 6) != nameId)
            {
                continue;
            }

            var rank = RankNameRecord(ReadUInt16(name, record), ReadUInt16(name, record + 2), ReadUInt16(name, record + 4));
            var start = (long)storage + ReadUInt16(name, record + 10);
            var length = ReadUInt16(name, record + 8);
            if (rank >= bestRank || start + length > name.Length)
            {
                continue;
            }

            var bytes = name.Slice((int)start, length);
            best = rank < 3 ? Encoding.BigEndianUnicode.GetString(bytes) : DecodeMacRoman(bytes);
            bestRank = rank;
        }

        return best;
    }

    /// <summary>
    ///     Ranks a <c>name</c> record by its platform, encoding, and language.
    /// </summary>
    /// <param name="platformId">The platform ID.</param>
    /// <param name="encodingId">The encoding ID.</param>
    /// <param name="languageId">The language ID.</param>
    /// <returns>0 to 3 (lower is preferred, below 3 is UTF-16BE), or <see cref="int.MaxValue"/> when unreadable.</returns>
    private static int RankNameRecord(int platformId, int encodingId, int languageId) =>
        (platformId, encodingId) switch
        {
            (3, 1) when languageId == 0x409 => 0,
            (3, 0 or 1 or 10) => 1,
            (0, _) => 2,
            (1, 0) => 3,
            _ => int.MaxValue,
        };

    /// <summary>
    ///     Decodes a Macintosh Roman string as far as PostScript names need it.
    /// </summary>
    /// <param name="bytes">The string bytes.</param>
    /// <returns>The ASCII characters, with every byte above 127 replaced by the Unicode replacement character.</returns>
    private static string DecodeMacRoman(ReadOnlySpan<byte> bytes)
    {
        var builder = new StringBuilder(bytes.Length);
        foreach (var value in bytes)
        {
            builder.Append(value < 0x80 ? (char)value : (char)0xFFFD);
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Probes a <c>CFF </c> table for the outline kinds PdfKit cannot embed.
    /// </summary>
    /// <remarks>
    ///     Only the header, the Name INDEX, and the first Top DICT are read to find the <c>ROS</c> operator
    ///     that marks a CID-keyed font; the remaining INDEXes and the CharStrings INDEX are then validated structurally
    ///     (see <see cref="CffFontReader.ValidateStructure"/>). The glyph programs are never interpreted.
    /// </remarks>
    /// <param name="data">The font file contents.</param>
    /// <param name="table">The position of the <c>CFF </c> table.</param>
    /// <exception cref="PdfFormatException">Thrown when the header, an INDEX, or the Top DICT is malformed.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the table holds CFF2 data or a CID-keyed font.
    /// </exception>
    private static void ProbeCff(byte[] data, SfntTable table)
    {
        var cff = data.AsSpan(table.Offset, table.Length);
        if (cff.Length < 4)
        {
            throw Malformed("the 'CFF ' table is truncated", table.Offset);
        }

        // Major version 2 is CFF2 data, which a CIDFontType0 font program cannot carry
        if (cff[0] == 2)
        {
            throw new PdfUnsupportedFeatureException("Fonts with CFF2 outlines are not supported.") { Code = PdfErrorCodes.FontUnsupported, Feature = "CFF2" };
        }

        if (cff[0] != 1 || cff[2] < 4 || cff[2] > cff.Length)
        {
            throw Malformed("the CFF header is invalid", table.Offset);
        }

        // Skip the Name INDEX, then read the first entry of the Top DICT INDEX
        var nameIndexEnd = SkipCffIndex(cff, cff[2], table.Offset, out _, out _);
        SkipCffIndex(cff, nameIndexEnd, table.Offset, out var dictStart, out var dictEnd);
        if (dictStart < 0)
        {
            throw Malformed("the CFF Top DICT INDEX is empty", table.Offset + (long)nameIndexEnd);
        }

        if (HasCffOperator(cff[dictStart..dictEnd], RosOperator, table.Offset + (long)dictStart))
        {
            throw new PdfUnsupportedFeatureException(
                "CID-keyed CFF fonts are not supported; use a name-keyed CFF font or a font with TrueType outlines.")
            {
                Code = PdfErrorCodes.FontUnsupported,
                Feature = "CID-keyed CFF",
            };
        }

        // The glyph programs are never interpreted, but their INDEX structure must be sound before the face is embedded
        try
        {
            CffFontReader.ValidateStructure(cff);
        }
        catch (PdfFormatException exception)
        {
            throw Malformed($"the CFF data is invalid ({exception.Message.TrimEnd('.')})", table.Offset + (exception.Offset ?? 0));
        }
    }

    /// <summary>
    ///     Reads the structure of a CFF INDEX and reports the range of its first entry.
    /// </summary>
    /// <param name="cff">The <c>CFF </c> table bytes.</param>
    /// <param name="position">The position of the INDEX in the table.</param>
    /// <param name="tableOffset">The position of the table in the font data, for error offsets.</param>
    /// <param name="firstStart">The start of the first entry, or −1 when the INDEX is empty.</param>
    /// <param name="firstEnd">The end of the first entry, or −1 when the INDEX is empty.</param>
    /// <returns>The position just after the INDEX.</returns>
    /// <exception cref="PdfFormatException">Thrown when the INDEX does not fit or its offsets are invalid.</exception>
    private static int SkipCffIndex(ReadOnlySpan<byte> cff, int position, int tableOffset, out int firstStart, out int firstEnd)
    {
        firstStart = -1;
        firstEnd = -1;
        if (position + 2 > cff.Length)
        {
            throw Malformed("a CFF INDEX is truncated", tableOffset + (long)position);
        }

        // An empty INDEX is only its count
        var count = ReadUInt16(cff, position);
        if (count == 0)
        {
            return position + 2;
        }

        // The offsets are 1-based from the byte before the data and must not decrease
        var offsetSize = position + 2 < cff.Length ? cff[position + 2] : 0;
        var offsetsStart = position + 3L;
        var dataStart = offsetsStart + (count + 1L) * offsetSize - 1;
        if (offsetSize is < 1 or > 4 || dataStart >= cff.Length)
        {
            throw Malformed("a CFF INDEX is truncated or has an invalid offset size", tableOffset + (long)position);
        }

        long previous = 1;
        for (var index = 0; index <= count; index++)
        {
            var offset = ReadCffOffset(cff, (int)(offsetsStart + (long)index * offsetSize), offsetSize);
            if (offset < previous || dataStart + offset > cff.Length)
            {
                throw Malformed("a CFF INDEX has invalid offsets", tableOffset + (long)position);
            }

            if (index == 1)
            {
                firstStart = (int)(dataStart + previous);
                firstEnd = (int)(dataStart + offset);
            }

            previous = offset;
        }

        return (int)(dataStart + previous);
    }

    /// <summary>
    ///     Reads one big-endian offset of a CFF INDEX.
    /// </summary>
    /// <param name="cff">The <c>CFF </c> table bytes.</param>
    /// <param name="position">The position of the offset; the caller ensures it fits.</param>
    /// <param name="size">The offset size in bytes, 1 to 4.</param>
    /// <returns>The offset.</returns>
    private static long ReadCffOffset(ReadOnlySpan<byte> cff, int position, int size)
    {
        long value = 0;
        for (var index = 0; index < size; index++)
        {
            value = (value << 8) | cff[position + index];
        }

        return value;
    }

    /// <summary>
    ///     Scans a CFF DICT for a two-byte (escaped) operator.
    /// </summary>
    /// <param name="dict">The DICT bytes.</param>
    /// <param name="escapedOperator">The second byte of the operator, after the escape byte 12.</param>
    /// <param name="offset">The position of the DICT in the font data, for error offsets.</param>
    /// <returns><see langword="true"/> when the DICT has the operator.</returns>
    /// <exception cref="PdfFormatException">Thrown when the DICT holds a reserved byte or a truncated operand.</exception>
    private static bool HasCffOperator(ReadOnlySpan<byte> dict, int escapedOperator, long offset)
    {
        var position = 0;
        while (position < dict.Length)
        {
            // Operators are 0 to 21 (12 escapes a second byte); operands have the lengths CFF defines
            var value = dict[position];
            var length = value switch
            {
                12 => 2,
                <= 21 => 1,
                28 => 3,
                29 => 5,
                30 => RealOperandLength(dict, position),
                >= 32 and <= 246 => 1,
                >= 247 and <= 254 => 2,
                _ => throw Malformed(
                    string.Create(CultureInfo.InvariantCulture, $"the CFF Top DICT holds the reserved byte {value}"),
                    offset + position),
            };
            if (position + length > dict.Length)
            {
                throw Malformed("the CFF Top DICT ends inside an operand", offset + position);
            }

            if (value == 12 && dict[position + 1] == escapedOperator)
            {
                return true;
            }

            position += length;
        }

        return false;
    }

    /// <summary>
    ///     Measures a real-number operand of a CFF DICT, which ends with the nibble 0xF.
    /// </summary>
    /// <param name="dict">The DICT bytes.</param>
    /// <param name="position">The position of the operand's prefix byte 30.</param>
    /// <returns>The operand length including the prefix, or past the DICT end when no end nibble is found.</returns>
    private static int RealOperandLength(ReadOnlySpan<byte> dict, int position)
    {
        for (var index = position + 1; index < dict.Length; index++)
        {
            if ((dict[index] & 0x0F) == 0x0F || (dict[index] & 0xF0) == 0xF0)
            {
                return index - position + 1;
            }
        }

        return dict.Length - position + 1;
    }
}
