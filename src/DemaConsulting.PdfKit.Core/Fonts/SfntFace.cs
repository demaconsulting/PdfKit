namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     The position of one table of a font face in the font data.
/// </summary>
/// <remarks>
///     The values come from the table directory of the face and are validated by <see cref="SfntReader"/>: the range
///     lies inside the font data and does not overlap any other table of the same face.
/// </remarks>
/// <param name="Offset">The zero-based byte offset of the table in the font data (the whole file).</param>
/// <param name="Length">The length of the table in bytes, as stated in the table directory.</param>
internal readonly record struct SfntTable(int Offset, int Length);

/// <summary>
///     The table directory of a font face read leniently, as embedded font programs need: the tables that lie in the
///     data and the glyph count when the <c>maxp</c> table states one.
/// </summary>
/// <remarks>
///     Produced by <see cref="SfntReader.TryReadTableDirectory"/>. Unlike a validated <see cref="SfntFace"/>, no table
///     is required and tables are not checked for overlap; every listed table lies inside <see cref="Data"/>.
///     Immutable and thread-safe; the data array is referenced, not copied.
/// </remarks>
/// <param name="Data">The font data the table positions refer to.</param>
/// <param name="Tables">The tables by tag; the first record of a repeated tag wins.</param>
/// <param name="GlyphCount">The <c>maxp</c> glyph count, or null when the table is missing or too short.</param>
internal sealed record SfntTableDirectory(byte[] Data, IReadOnlyDictionary<string, SfntTable> Tables, int? GlyphCount);

/// <summary>
///     The values of the optional <c>OS/2</c> table of a font face that PdfKit uses.
/// </summary>
/// <remarks>
///     Values the table version or length does not hold are <see langword="null"/>. All lengths are in font units.
/// </remarks>
/// <param name="Version">The table version.</param>
/// <param name="EmbeddingPermissions">The raw <c>fsType</c> value: the font's embedding license flags.</param>
/// <param name="WeightClass">The <c>usWeightClass</c> value, for example 400 for regular and 700 for bold.</param>
/// <param name="Selection">The raw <c>fsSelection</c> flags (bit 0 italic, bit 7 use typographic metrics).</param>
/// <param name="FamilyClass">The <c>sFamilyClass</c> value; its high byte is the IBM font class.</param>
/// <param name="TypoAscender">The <c>sTypoAscender</c> value, or <see langword="null"/> when the table is too short.</param>
/// <param name="TypoDescender">The <c>sTypoDescender</c> value, or <see langword="null"/> when the table is too short.</param>
/// <param name="TypoLineGap">The <c>sTypoLineGap</c> value, or <see langword="null"/> when the table is too short.</param>
/// <param name="XHeight">The <c>sxHeight</c> value of version 2 and later, otherwise <see langword="null"/>.</param>
/// <param name="CapHeight">The <c>sCapHeight</c> value of version 2 and later, otherwise <see langword="null"/>.</param>
internal sealed record SfntOs2(
    int Version,
    int EmbeddingPermissions,
    int WeightClass,
    int Selection,
    int FamilyClass,
    int? TypoAscender,
    int? TypoDescender,
    int? TypoLineGap,
    int? XHeight,
    int? CapHeight);

/// <summary>
///     One validated face of a TrueType or OpenType font: its table map and the values PdfKit needs to embed it.
/// </summary>
/// <remarks>
///     <para>
///         A face is produced only by <see cref="SfntReader.ReadFace"/>, which validates the table directory and the
///         required tables before any value is stored, so every member describes consistent data: the advance widths
///         cover every glyph, the units per em lie between 16 and 16384, and the outline tables named by
///         <see cref="IsCff"/> are present.
///     </para>
///     <para>
///         The face refers to the font data it was read from without copying it; the data must not change while the
///         face is in use. All values keep the font's own units (<see cref="UnitsPerEm"/> per em); scaling to PDF
///         glyph space is the caller's choice. The class is immutable and thread-safe.
///     </para>
/// </remarks>
internal sealed class SfntFace
{
    /// <summary>
    ///     The advance width of each glyph in font units, indexed by glyph ID.
    /// </summary>
    private readonly int[] _advanceWidths;

    /// <summary>
    ///     The <c>GPOS</c> kerning, parsed on first use; the lazy initialization is thread-safe and runs once.
    /// </summary>
    private readonly Lazy<SfntGposKerning> _gposKerning;

    /// <summary>
    ///     Initializes a new face from values that <see cref="SfntReader"/> has validated.
    /// </summary>
    /// <param name="data">The whole font data the table offsets refer to.</param>
    /// <param name="tables">The tables of the face by tag.</param>
    /// <param name="advanceWidths">The advance width of each glyph; its length is the glyph count.</param>
    internal SfntFace(byte[] data, IReadOnlyDictionary<string, SfntTable> tables, int[] advanceWidths)
    {
        Data = data;
        Tables = tables;
        _advanceWidths = advanceWidths;
        _gposKerning = new Lazy<SfntGposKerning>(
            () => tables.TryGetValue("GPOS", out var gpos)
                ? SfntGposKerning.Read(data.AsMemory(gpos.Offset, gpos.Length))
                : SfntGposKerning.Empty,
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>
    ///     Gets the whole font data (for a collection, the whole collection) that the table offsets refer to.
    /// </summary>
    public byte[] Data { get; }

    /// <summary>
    ///     Gets the tables of the face by their four-character tag, for example <c>head</c> or <c>cvt </c>.
    /// </summary>
    public IReadOnlyDictionary<string, SfntTable> Tables { get; }

    /// <summary>
    ///     Gets a value indicating whether the face has CFF outlines (a <c>CFF </c> table) instead of TrueType
    ///     outlines (the <c>glyf</c> and <c>loca</c> tables).
    /// </summary>
    public required bool IsCff { get; init; }

    /// <summary>
    ///     Gets the number of glyphs of the face (<c>maxp.numGlyphs</c>); always at least 1.
    /// </summary>
    public int GlyphCount => _advanceWidths.Length;

    /// <summary>
    ///     Gets the number of font units per em (<c>head.unitsPerEm</c>), between 16 and 16384.
    /// </summary>
    public required int UnitsPerEm { get; init; }

    /// <summary>
    ///     Gets the left edge of the bounding box of all glyphs (<c>head.xMin</c>) in font units.
    /// </summary>
    public required int XMin { get; init; }

    /// <summary>
    ///     Gets the bottom edge of the bounding box of all glyphs (<c>head.yMin</c>) in font units.
    /// </summary>
    public required int YMin { get; init; }

    /// <summary>
    ///     Gets the right edge of the bounding box of all glyphs (<c>head.xMax</c>) in font units.
    /// </summary>
    public required int XMax { get; init; }

    /// <summary>
    ///     Gets the top edge of the bounding box of all glyphs (<c>head.yMax</c>) in font units.
    /// </summary>
    public required int YMax { get; init; }

    /// <summary>
    ///     Gets the <c>head.macStyle</c> flags (bit 0 bold, bit 1 italic).
    /// </summary>
    public required int MacStyle { get; init; }

    /// <summary>
    ///     Gets the <c>head.indexToLocFormat</c> value: 0 for a short <c>loca</c> table and 1 for a long one. Only
    ///     meaningful for TrueType outlines.
    /// </summary>
    public required int IndexToLocFormat { get; init; }

    /// <summary>
    ///     Gets the typographic ascender of the <c>hhea</c> table in font units.
    /// </summary>
    public required int Ascender { get; init; }

    /// <summary>
    ///     Gets the typographic descender of the <c>hhea</c> table in font units (usually negative).
    /// </summary>
    public required int Descender { get; init; }

    /// <summary>
    ///     Gets the line gap of the <c>hhea</c> table in font units.
    /// </summary>
    public required int LineGap { get; init; }

    /// <summary>
    ///     Gets the number of full horizontal metrics in the <c>hmtx</c> table (<c>hhea.numberOfHMetrics</c>),
    ///     between 1 and <see cref="GlyphCount"/>.
    /// </summary>
    public required int NumberOfHMetrics { get; init; }

    /// <summary>
    ///     Gets the values of the <c>OS/2</c> table, or <see langword="null"/> when the face has none.
    /// </summary>
    public required SfntOs2? Os2 { get; init; }

    /// <summary>
    ///     Gets the italic angle of the <c>post</c> table in degrees counterclockwise from vertical; 0 when the face
    ///     has no <c>post</c> table.
    /// </summary>
    public required double ItalicAngle { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the <c>post</c> table marks the face as monospaced.
    /// </summary>
    public required bool IsFixedPitch { get; init; }

    /// <summary>
    ///     Gets the underline position of the <c>post</c> table in font units; 0 when the face has no <c>post</c>
    ///     table.
    /// </summary>
    public required int UnderlinePosition { get; init; }

    /// <summary>
    ///     Gets the underline thickness of the <c>post</c> table in font units; 0 when the face has no <c>post</c>
    ///     table.
    /// </summary>
    public required int UnderlineThickness { get; init; }

    /// <summary>
    ///     Gets the PostScript name of the face, reduced to characters that are safe in a PDF name.
    /// </summary>
    /// <remarks>
    ///     The name comes from name ID 6, else from name ID 4, else it is <c>EmbeddedFont</c>; see
    ///     <see cref="SfntReader.SanitizeName"/>. It is never empty and holds at most 120 characters.
    /// </remarks>
    public required string PostScriptName { get; init; }

    /// <summary>
    ///     Gets the kerning pairs of the <c>kern</c> table; empty when the face has no usable kerning.
    /// </summary>
    public required SfntKernTable Kerning { get; init; }

    /// <summary>
    ///     Gets the pair kerning of the <c>kern</c> feature of the <c>GPOS</c> table; the table is parsed on first
    ///     use, once, and <see cref="SfntGposKerning.Empty"/> is returned when the face has no usable GPOS kerning.
    /// </summary>
    public SfntGposKerning GposKerning => _gposKerning.Value;

    /// <summary>
    ///     Gets the kerning adjustment of a glyph pair as the face defines it: the <c>GPOS</c> <c>kern</c> feature when
    ///     the face has a usable one, otherwise the <c>kern</c> table; the two are never combined.
    /// </summary>
    /// <param name="left">The glyph ID of the first glyph.</param>
    /// <param name="right">The glyph ID of the glyph that follows it.</param>
    /// <returns>The adjustment in font units (negative moves the right glyph closer), or 0 when not kerned.</returns>
    public int GetKerning(int left, int right)
    {
        var gpos = GposKerning;
        return gpos.HasKerning ? gpos.GetKerning(left, right) : Kerning.GetKerning(left, right);
    }

    /// <summary>
    ///     Gets the advance width of a glyph in font units.
    /// </summary>
    /// <param name="glyphId">The glyph ID, from 0 to <see cref="GlyphCount"/> − 1.</param>
    /// <returns>The advance width from the <c>hmtx</c> table.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="glyphId"/> is out of range.</exception>
    public int GetAdvanceWidth(int glyphId)
    {
        // Reject IDs outside the font, which have no metrics
        ArgumentOutOfRangeException.ThrowIfNegative(glyphId);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(glyphId, _advanceWidths.Length);
        return _advanceWidths[glyphId];
    }

    /// <summary>
    ///     Gets the position of a table of the face.
    /// </summary>
    /// <param name="tag">The four-character table tag.</param>
    /// <param name="table">The table position when the face has the table.</param>
    /// <returns><see langword="true"/> when the face has the table.</returns>
    public bool TryGetTable(string tag, out SfntTable table) => Tables.TryGetValue(tag, out table);

    /// <summary>
    ///     Gets the bytes of a table of the face without copying them.
    /// </summary>
    /// <param name="tag">The four-character table tag.</param>
    /// <returns>The table bytes, or an empty span when the face has no such table.</returns>
    public ReadOnlySpan<byte> GetTableSpan(string tag) =>
        Tables.TryGetValue(tag, out var table) ? Data.AsSpan(table.Offset, table.Length) : [];
}
