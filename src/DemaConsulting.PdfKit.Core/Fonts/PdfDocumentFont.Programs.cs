using System.Text;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The embedded-program part of <see cref="PdfDocumentFont"/>: the built-in encodings, glyph names, CIDs, and
///     character maps that the embedded Type 1, CFF, TrueType, and OpenType programs define, and the glyph IDs and
///     Unicode text they give codes.
/// </summary>
public sealed partial class PdfDocumentFont
{
    /// <summary>
    ///     The glyph count assumed for an embedded TrueType or OpenType program without a readable <c>maxp</c> table.
    /// </summary>
    private const int MaxSfntGlyphCount = 65_536;

    /// <summary>
    ///     The high bytes a symbolic TrueType font's (3, 0) subtable may place its single-byte codes under (ISO 32000-2
    ///     §9.6.5.4), in the order they are tried; 0 last, for subtables that map the bytes themselves.
    /// </summary>
    private static readonly int[] SymbolCodeRanges = [0xF000, 0xF100, 0xF200, 0x0000];

    /// <summary>
    ///     The font matrix of CFF programs whose Top DICT states none.
    /// </summary>
    private static readonly PdfMatrix DefaultProgramFontMatrix = new(0.001, 0, 0, 0.001, 0, 0);

    /// <summary>
    ///     The lowest MacRomanEncoding code of each glyph name, for the (1, 0) subtable of nonsymbolic TrueType fonts.
    /// </summary>
    private static readonly Lazy<Dictionary<string, int>> MacRomanCodes = new(CreateMacRomanCodes);

    /// <summary>
    ///     The cleartext values of an embedded Type 1 program, or null when there is none or it was not read.
    /// </summary>
    private Type1FontInfo? _type1Program;

    /// <summary>
    ///     The embedded CFF program (bare, or the <c>CFF </c> table of an OpenType program), or null.
    /// </summary>
    private CffFontReader? _cffProgram;

    /// <summary>
    ///     The best Unicode subtable of an embedded TrueType or OpenType program's <c>cmap</c> table, or null when the
    ///     program has no <c>cmap</c> table.
    /// </summary>
    private CmapTable? _unicodeCmap;

    /// <summary>
    ///     The (3, 0) Windows Symbol subtable of the program's <c>cmap</c> table, or null when there is no table.
    /// </summary>
    private CmapTable? _symbolCmap;

    /// <summary>
    ///     The (1, 0) Macintosh Roman subtable of the program's <c>cmap</c> table, or null when there is no table.
    /// </summary>
    private CmapTable? _macRomanCmap;

    /// <summary>
    ///     The glyph names of the program's <c>post</c> table (version 1.0 or 2.0), or null when the program has none.
    /// </summary>
    private SfntPostNames? _postNames;

    /// <summary>
    ///     The advance width of each glyph of an embedded TrueType or OpenType program, from its <c>hmtx</c> table, in
    ///     font units; null when the program gives none. Glyphs beyond the end share the last advance.
    /// </summary>
    private ushort[]? _programAdvances;

    /// <summary>
    ///     The font units per em of the program's advances (<c>head.unitsPerEm</c>).
    /// </summary>
    private int _programUnitsPerEm;

    /// <summary>
    ///     The probe of the TrueType outlines of an embedded TrueType or OpenType program, or null.
    /// </summary>
    private GlyphOutlineProbe? _glyphOutlines;

    /// <summary>
    ///     Gets the font matrix the embedded Type 1 or CFF program states (glyph space to text space for its
    ///     outlines), or null when the font embeds no such program or the program states no usable matrix.
    /// </summary>
    /// <remarks>
    ///     Widths are always in thousandths of text space units for these fonts (<see cref="FontMatrix"/>); this is the
    ///     matrix a renderer applies to the program's own outlines, usually [0.001 0 0 0.001 0 0]. A CFF program that
    ///     states no matrix reports the format's default [0.001 0 0 0.001 0 0].
    /// </remarks>
    public PdfMatrix? ProgramFontMatrix { get; private set; }

    /// <summary>
    ///     Gets the format the embedded font program's data actually has, recognized from its first bytes, or null when
    ///     the font embeds no program or the data starts like none of the formats.
    /// </summary>
    /// <remarks>
    ///     <see cref="PdfFontProgram.Kind"/> is what the font descriptor declares; producers mislabel programs (an
    ///     OpenType font with CFF outlines declared <c>/Type1C</c> or <c>/CIDFontType0C</c>, or a TrueType or bare CFF
    ///     program declared <c>/OpenType</c>). The font reads the program as what the data is and, when it differs from
    ///     the declaration, adds a warning that says so. A bare CFF program is reported as
    ///     <see cref="PdfFontProgramKind.Type1C"/>, or <see cref="PdfFontProgramKind.CidFontType0C"/> when it is
    ///     CID-keyed. Available after the font is loaded; the property does not decode the program again.
    /// </remarks>
    public PdfFontProgramKind? DetectedProgramKind { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether an embedded TrueType or OpenType program's <c>cmap</c> table was read.
    /// </summary>
    private bool HasProgramCmap => _unicodeCmap is not null;

    /// <summary>
    ///     Reads the parts of the embedded font program that map codes to glyphs and widths, once per stream cache.
    /// </summary>
    /// <remarks>
    ///     Type 1 programs give their cleartext font matrix and built-in encoding; CFF programs (bare or inside
    ///     OpenType) their charset, built-in encoding, and font matrix; TrueType and OpenType programs the (3, 1),
    ///     (3, 0), and (1, 0) subtables of their character map and their horizontal advances. Outlines are never
    ///     read. The program is decoded within <see cref="MaxProgramBytes"/>. Defects become warnings.
    /// </remarks>
    /// <exception cref="PdfException">Thrown when the program stream cannot be decoded within its limit or the budget.</exception>
    private void LoadProgram()
    {
        if (Program is not { } program)
        {
            return;
        }

        var info = _streams.Read(program.Stream, StreamCache.ProgramUse(program.Kind), () => ReadProgram(program));
        AddWarnings(info.Warnings);

        // The font matrix the program states, where it states a usable one; CFF programs default to 1/1000 units
        _type1Program = info.Type1;
        if (info.Type1?.FontMatrix is { } type1Values && TryCreateMatrix(type1Values, out var type1Matrix))
        {
            ProgramFontMatrix = type1Matrix;
        }

        _cffProgram = info.Cff;
        DetectedProgramKind = info.DetectedKind;
        if (info.Cff is { FontMatrix: null })
        {
            ProgramFontMatrix = DefaultProgramFontMatrix;
        }
        else if (info.Cff?.FontMatrix is { } cffValues && TryCreateMatrix(cffValues, out var cffMatrix))
        {
            ProgramFontMatrix = cffMatrix;
        }

        // A simple TrueType font without a CFF program needs the character map to select glyphs
        if (info.IsSfnt && !info.HasCmapTable && !IsComposite && info.Cff is null)
        {
            AddWarning("The embedded TrueType font program has no cmap table; its codes select no glyphs.");
        }

        _unicodeCmap = info.UnicodeCmap;
        _symbolCmap = info.SymbolCmap;
        _macRomanCmap = info.MacRomanCmap;
        _postNames = info.PostNames;
        _programAdvances = info.Advances;
        _programUnitsPerEm = info.UnitsPerEm;
        _glyphOutlines = info.Outlines;
    }

    /// <summary>
    ///     Determines whether a glyph of the embedded font program has no outline to draw, from the structure of the
    ///     program alone (see <see cref="GlyphOutlineProbe"/>).
    /// </summary>
    /// <param name="glyphId">The glyph ID in the program (<see cref="GetGlyphId"/>).</param>
    /// <returns>
    ///     <see langword="true"/> when the program is an embedded TrueType, OpenType, or CFF font whose glyph has no
    ///     outline data, no contours, or a charstring without a line or curve; <see langword="false"/> for a glyph that
    ///     draws, one that cannot be told, and a font without such a program.
    /// </returns>
    internal bool IsGlyphOutlineEmpty(int glyphId) =>
        _cffProgram is { } cff ? cff.IsCharStringEmpty(glyphId) : _glyphOutlines?.IsGlyphEmpty(glyphId) == true;

    /// <summary>
    ///     Decodes an embedded font program and reads the parts that map codes to glyphs and widths.
    /// </summary>
    /// <remarks>
    ///     Reads only the program and its stream dictionary, never the font's other state, so the result can be shared
    ///     by every font that embeds the same stream as the same format. The reader is chosen from the data
    ///     (<see cref="PdfFontProgram.Detect"/>), the declared format being only the hint for data that starts like no
    ///     known format; a program whose declared format differs from its data gets a warning.
    /// </remarks>
    /// <param name="program">The program.</param>
    /// <returns>What the program gives, with the defects found.</returns>
    /// <exception cref="PdfException">Thrown when the program stream cannot be decoded within its limit or the budget.</exception>
    private ProgramInfo ReadProgram(PdfFontProgram program)
    {
        var info = new ProgramInfo();
        var data = StreamCache.AsArray(_streams.Decode(program.Stream, _resolver, MaxProgramBytes));
        var detected = PdfFontProgram.Detect(data);
        var kind = detected ?? program.Kind;
        if (detected is { } found && !PdfFontProgram.IsSameFormat(program.Kind, found))
        {
            info.Warnings.Add(PdfFontProgram.DescribeMislabel(program.Kind, found));
        }

        switch (kind)
        {
            case PdfFontProgramKind.Type1:
                var length1 = (program.Stream.Dictionary.Get("Length1") is { } entry ? _resolver.Resolve(entry) : null) as PdfInteger;
                ReadType1Program(info, data, length1?.Value);
                break;

            case PdfFontProgramKind.Type1C or PdfFontProgramKind.CidFontType0C:
                ReadCffProgram(info, data);
                break;

            case PdfFontProgramKind.TrueType or PdfFontProgramKind.OpenType:
                ReadSfntProgram(info, data);
                break;

            default:
                info.Warnings.Add("The embedded font program's format is not known; it is not read.");
                break;
        }

        info.DetectedKind = detected is PdfFontProgramKind.Type1C && info.Cff is { IsCidKeyed: true } ? PdfFontProgramKind.CidFontType0C : detected;
        return info;
    }

    /// <summary>
    ///     Reads the cleartext part of an embedded Type 1 program.
    /// </summary>
    /// <param name="info">Receives the cleartext values and defects.</param>
    /// <param name="data">The decoded program.</param>
    /// <param name="length1">The stream's <c>/Length1</c>: the length of the cleartext part, or null.</param>
    private static void ReadType1Program(ProgramInfo info, byte[] data, long? length1)
    {
        info.Type1 = Type1FontReader.Read(data, length1);
        info.Warnings.AddRange(info.Type1.Warnings.Select(warning => $"Font program: {warning}"));
    }

    /// <summary>
    ///     Reads an embedded CFF program.
    /// </summary>
    /// <param name="info">Receives the program reader and defects.</param>
    /// <param name="data">The bare CFF data.</param>
    private static void ReadCffProgram(ProgramInfo info, ReadOnlyMemory<byte> data)
    {
        var warnings = new List<string>();
        info.Cff = CffFontReader.Read(data, warnings);
        info.Warnings.AddRange(warnings.Select(warning => $"Font program: {warning}"));
    }

    /// <summary>
    ///     Reads an embedded TrueType or OpenType program: its <c>CFF </c> table, its character map subtables, and its
    ///     horizontal advances.
    /// </summary>
    /// <param name="info">Receives what the program gives and defects.</param>
    /// <param name="data">The decoded program.</param>
    private static void ReadSfntProgram(ProgramInfo info, byte[] data)
    {
        if (SfntReader.TryReadTableDirectory(data) is not { } directory)
        {
            info.Warnings.Add("The embedded TrueType or OpenType font program is not an sfnt font; its glyphs are not mapped.");
            return;
        }

        info.IsSfnt = true;
        if (directory.Tables.TryGetValue("CFF ", out var cff))
        {
            ReadCffProgram(info, data.AsMemory(cff.Offset, cff.Length));
        }
        else
        {
            info.Outlines = GlyphOutlineProbe.Create(directory);
        }

        ReadSfntAdvances(info, directory);
        if (directory.Tables.TryGetValue("post", out var post))
        {
            info.PostNames = SfntPostNames.Read(data, post);
        }

        if (!directory.Tables.TryGetValue("cmap", out var cmap))
        {
            return;
        }

        info.HasCmapTable = true;
        var glyphCount = directory.GlyphCount ?? MaxSfntGlyphCount;
        info.UnicodeCmap = CmapTable.ReadUnicode(data, cmap, glyphCount);
        info.SymbolCmap = CmapTable.ReadSubtable(data, cmap, 3, 0, glyphCount);
        info.MacRomanCmap = CmapTable.ReadSubtable(data, cmap, 1, 0, glyphCount);
    }

    /// <summary>
    ///     Reads the advance width of each glyph from the <c>hmtx</c> table of an embedded TrueType or OpenType
    ///     program, leniently.
    /// </summary>
    /// <remarks>
    ///     Needs <c>head</c> (units per em, from 16 to 16384), <c>hhea</c> (the number of full metrics), and
    ///     <c>hmtx</c>; the full metrics the table holds are read, and glyphs beyond them share the last advance. A
    ///     program without usable tables has no advances, and nothing is reported, since the widths of the font
    ///     dictionary come first.
    /// </remarks>
    /// <param name="info">Receives the advances and units per em.</param>
    /// <param name="directory">The program's table directory.</param>
    private static void ReadSfntAdvances(ProgramInfo info, SfntTableDirectory directory)
    {
        if (!directory.Tables.TryGetValue("head", out var head) || head.Length < 20 ||
            !directory.Tables.TryGetValue("hhea", out var hhea) || hhea.Length < 36 ||
            !directory.Tables.TryGetValue("hmtx", out var hmtx))
        {
            return;
        }

        var data = directory.Data;
        var unitsPerEm = SfntReader.ReadUInt16(data.AsSpan(head.Offset, head.Length), 18);
        var count = Math.Min(SfntReader.ReadUInt16(data.AsSpan(hhea.Offset, hhea.Length), 34), hmtx.Length / 4);
        if (unitsPerEm is < SfntReader.MinUnitsPerEm or > SfntReader.MaxUnitsPerEm || count == 0)
        {
            return;
        }

        var metrics = data.AsSpan(hmtx.Offset, hmtx.Length);
        var advances = new ushort[count];
        for (var glyph = 0; glyph < count; glyph++)
        {
            advances[glyph] = SfntReader.ReadUInt16(metrics, 4 * glyph);
        }

        info.Advances = advances;
        info.UnitsPerEm = unitsPerEm;
    }

    /// <summary>
    ///     Gets the advance width of a glyph in the embedded TrueType or OpenType program, in glyph space units
    ///     (thousandths of text space units).
    /// </summary>
    /// <param name="glyphId">The glyph ID.</param>
    /// <returns>The advance scaled from the program's units per em, or null when the program gives no advances.</returns>
    private double? GetProgramAdvance(int glyphId)
    {
        if (_programAdvances is not { Length: > 0 } advances || glyphId < 0)
        {
            return null;
        }

        var advance = glyphId < advances.Length ? advances[glyphId] : advances[^1];
        return advance * 1000.0 / _programUnitsPerEm;
    }

    /// <summary>
    ///     Gets the built-in encoding of the embedded Type 1 or name-keyed CFF program.
    /// </summary>
    /// <returns>The encoding, or null when the font embeds no such program or it defines no usable encoding.</returns>
    private StandardEncoding? GetProgramEncoding() =>
        _type1Program?.Encoding ?? (_cffProgram is { IsCidKeyed: false } cff ? cff.BuiltInEncoding : null);

    /// <summary>
    ///     Gets the glyph ID a code of a simple font selects in its embedded program.
    /// </summary>
    /// <remarks>
    ///     TrueType fonts follow ISO 32000-2 §9.6.5.4 through the program's character map; fonts with a name-keyed
    ///     CFF program select the glyph whose charset name the code's glyph name is. Type 1 programs select glyphs by
    ///     name only and have no glyph IDs.
    /// </remarks>
    /// <param name="code">The single-byte code.</param>
    /// <returns>The glyph ID (0 for <c>.notdef</c>), or null when the program cannot give glyph IDs.</returns>
    private int? GetSimpleGlyphId(int code)
    {
        if (Kind == PdfDocumentFontKind.TrueType && HasProgramCmap)
        {
            return GetTrueTypeGlyphId(code);
        }

        if (_cffProgram is { IsCidKeyed: false } cff)
        {
            return GetCffGlyphId(cff, code);
        }

        return HasProgramCmap ? GetTrueTypeGlyphId(code) : null;
    }

    /// <summary>
    ///     Gets the glyph a code of a simple font selects in a name-keyed CFF program.
    /// </summary>
    /// <remarks>
    ///     The code's glyph name (from the font's encoding, whose default base is the program's built-in encoding)
    ///     selects the glyph with that charset name, else <c>.notdef</c>. When the code has no glyph name, or the
    ///     charset's names are unknown, the program's built-in encoding selects the glyph directly.
    /// </remarks>
    /// <param name="cff">The CFF program.</param>
    /// <param name="code">The single-byte code.</param>
    /// <returns>The glyph ID; 0 for <c>.notdef</c>.</returns>
    private int GetCffGlyphId(CffFontReader cff, int code)
    {
        var name = _simpleEncoding?.GetGlyphName(code);
        if (name is null || !cff.HasCharset)
        {
            return cff.GetBuiltInGlyphId(code);
        }

        return cff.GetGlyphId(name) ?? 0;
    }

    /// <summary>
    ///     Gets the glyph a code of a simple TrueType font selects through the program's character map.
    /// </summary>
    /// <remarks>
    ///     ISO 32000-2 §9.6.5.4: a nonsymbolic font maps the code to a glyph name (its encoding, undefined codes
    ///     filled from StandardEncoding), the name to Unicode through the Adobe Glyph List and then through the (3, 1)
    ///     subtable, or the name to its Mac OS Roman code and then through the (1, 0) subtable. A symbolic font uses
    ///     the single byte: in the (3, 0) subtable under the high byte 0xF0, 0xF1, or 0xF2 (or alone), else in the
    ///     (1, 0) subtable. As mainstream readers do, each kind falls back to the other's rules, and finally the code
    ///     itself is looked up as a Unicode value, because producers often mark Latin fonts symbolic. That last
    ///     fallback is not made for a nonsymbolic font whose encoding names the character of the code (a name with a
    ///     Unicode value) that the font does not map: the encoding says which character the code is, so a glyph the
    ///     code's own value happens to select (code 0xE0 is U+2021 in MacRomanEncoding, not U+00E0) would be the wrong
    ///     one, and the code selects glyph 0. The code-based (1, 0) lookup is made only when the program has a (1, 0)
    ///     subtable.
    /// </remarks>
    /// <param name="code">The single-byte code.</param>
    /// <returns>The glyph ID; 0 for <c>.notdef</c>.</returns>
    private int GetTrueTypeGlyphId(int code)
    {
        // The font's own kind of selection first, then the other kind
        int glyphId;
        if (!IsSymbolic && (glyphId = GetTrueTypeGlyphIdByName(code)) > 0)
        {
            return glyphId;
        }

        if ((glyphId = GetTrueTypeGlyphIdByCode(code)) > 0)
        {
            return glyphId;
        }

        if (IsSymbolic && (glyphId = GetTrueTypeGlyphIdByName(code)) > 0)
        {
            return glyphId;
        }

        // Last, the code as a Unicode value, unless the encoding says the code is another character the font lacks
        return EncodingNamesCharacter(code) ? 0 : _unicodeCmap?.GetGlyphId(code) ?? 0;
    }

    /// <summary>
    ///     Tells whether the encoding of a nonsymbolic font names the character of a code: a glyph name that has a
    ///     Unicode value through the Adobe Glyph List.
    /// </summary>
    /// <param name="code">The single-byte code.</param>
    /// <returns>
    ///     <see langword="true"/> when the encoding gives the code a name with a Unicode value; <see langword="false"/>
    ///     for symbolic fonts, codes the encoding leaves undefined, and names without a known Unicode value (such as
    ///     <c>g23</c> of a subset font), whose glyph the code may still select by its own value.
    /// </returns>
    private bool EncodingNamesCharacter(int code) =>
        !IsSymbolic && _simpleEncoding?.GetGlyphName(code) is { } name &&
        GlyphNames.ToUnicode(name, IsZapfDingbats, producerConventions: false) is not null;

    /// <summary>
    ///     Selects a TrueType glyph by the code's glyph name, through the (3, 1) or the (1, 0) subtable.
    /// </summary>
    /// <param name="code">The single-byte code.</param>
    /// <returns>The glyph ID; 0 when the code has no glyph name or the name selects no glyph.</returns>
    private int GetTrueTypeGlyphIdByName(int code)
    {
        // Nonsymbolic fonts fill undefined codes from StandardEncoding
        var name = _simpleEncoding?.GetGlyphName(code) ??
                   (IsSymbolic ? null : StandardEncodings.Standard.GetGlyphName(code));
        if (name is null)
        {
            return 0;
        }

        // The name's single Unicode character through the Unicode subtable
        if (_unicodeCmap is { HasMappings: true } unicode &&
            GlyphNames.ToUnicode(name, IsZapfDingbats, producerConventions: false) is { } text &&
            Rune.DecodeFromUtf16(text, out var rune, out var consumed) == System.Buffers.OperationStatus.Done &&
            consumed == text.Length &&
            unicode.GetGlyphId(rune.Value) is var byUnicode and > 0)
        {
            return byUnicode;
        }

        // The name's Mac OS Roman code through the Macintosh subtable
        return _macRomanCmap is { HasMappings: true } macRoman && MacRomanCodes.Value.TryGetValue(name, out var macCode)
            ? macRoman.GetGlyphId(macCode)
            : 0;
    }

    /// <summary>
    ///     Selects a TrueType glyph by the code's byte, through the (3, 0) or the (1, 0) subtable.
    /// </summary>
    /// <param name="code">The single-byte code.</param>
    /// <returns>The glyph ID; 0 when neither subtable maps the code.</returns>
    private int GetTrueTypeGlyphIdByCode(int code)
    {
        if (_symbolCmap is { HasMappings: true } symbol)
        {
            // A plain loop: this runs for every glyph code, so a LINQ chain here would allocate a closure and
            // iterators each time
            for (var i = 0; i < SymbolCodeRanges.Length; i++)
            {
                var glyphId = symbol.GetGlyphId(SymbolCodeRanges[i] | code);
                if (glyphId > 0)
                {
                    return glyphId;
                }
            }
        }

        return _macRomanCmap is { HasMappings: true } macRoman ? macRoman.GetGlyphId(code) : 0;
    }

    /// <summary>
    ///     Gets the glyph of a CID of a CIDFontType0 font from its CFF program.
    /// </summary>
    /// <remarks>
    ///     A CID-keyed program's charset gives each glyph's CID (ISO 32000-2 §9.7.4.2); in a name-keyed program the
    ///     CID is the glyph ID. Without a CFF program, the CID is returned.
    /// </remarks>
    /// <param name="cid">The CID.</param>
    /// <returns>The glyph ID; 0 when the program has no glyph for the CID.</returns>
    private int GetCidFontType0GlyphId(int cid)
    {
        if (_cffProgram is not { } cff)
        {
            return cid;
        }

        if (cff.IsCidKeyed)
        {
            return cff.HasCharset ? cff.GetGlyphIdForCid(cid) : cid;
        }

        return cff.GlyphCount == 0 || cid < cff.GlyphCount ? cid : 0;
    }

    /// <summary>
    ///     Gets the Unicode text of a simple font's code from its embedded program, when its encoding gives none.
    /// </summary>
    /// <remarks>
    ///     A TrueType glyph selected by the code (for example through the (3, 0) subtable of a symbolic font) that the
    ///     program's Unicode subtable also maps has that Unicode value as its text. Otherwise the glyph's name in the
    ///     program's <c>post</c> table gives the text through the Adobe Glyph List (a symbolic font with only a (1, 0)
    ///     or (3, 0) character map has no Unicode subtable, but names its glyphs).
    /// </remarks>
    /// <param name="code">The single-byte code.</param>
    /// <returns>The text, or null.</returns>
    private string? GetSimpleProgramUnicode(int code)
    {
        if (!HasProgramCmap || GetSimpleGlyphId(code) is not { } glyphId)
        {
            return null;
        }

        if (_unicodeCmap!.TryGetCode(glyphId, out var codePoint) && Rune.IsValid(codePoint))
        {
            return char.ConvertFromUtf32(codePoint);
        }

        return _postNames?.GetName(glyphId) is { } name && glyphId > 0
            ? GlyphNames.ToUnicode(name, IsZapfDingbats, producerConventions: false)
            : null;
    }

    /// <summary>
    ///     Gets the glyph name of a simple font's code from the <c>post</c> table of its embedded program, when its
    ///     encoding names no glyph for the code.
    /// </summary>
    /// <param name="code">The single-byte code.</param>
    /// <returns>The name of the glyph the code selects; null for glyph 0, unnamed glyphs, and fonts without names.</returns>
    private string? GetSimpleProgramGlyphName(int code) =>
        _postNames is not null && HasProgramCmap && GetSimpleGlyphId(code) is > 0 and var glyphId
            ? _postNames.GetName(glyphId)
            : null;

    /// <summary>
    ///     Gets the Unicode text of a composite font's code from the glyph name of its name-keyed CFF program.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>The text of the glyph's name through the Adobe Glyph List, or null.</returns>
    private string? GetCompositeProgramUnicode(int code) =>
        GetCompositeGlyphName(code) is { } name ? GlyphNames.ToUnicode(name, zapfDingbats: false, producerConventions: false) : null;

    /// <summary>
    ///     Gets the glyph name of a composite font's code from its name-keyed CFF program.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>The charset name of the code's glyph, or null when the font has no name-keyed CFF program.</returns>
    private string? GetCompositeGlyphName(int code) =>
        _cffProgram is { IsCidKeyed: false } cff && Kind == PdfDocumentFontKind.Type0CidFontType0 &&
        GetGlyphId(code) is { } glyphId
            ? cff.GetGlyphName(glyphId)
            : null;

    /// <summary>
    ///     Builds the lowest MacRomanEncoding code of each glyph name.
    /// </summary>
    /// <returns>The glyph name to code map.</returns>
    private static Dictionary<string, int> CreateMacRomanCodes()
    {
        var codes = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var code = 0; code < 256; code++)
        {
            if (StandardEncodings.MacRoman.GetGlyphName(code) is { } name)
            {
                codes.TryAdd(name, code);
            }
        }

        return codes;
    }

    /// <summary>
    ///     What an embedded font program gives a font: the readers of its parts, its character map subtables, its
    ///     horizontal advances, and the defects found reading it.
    /// </summary>
    /// <remarks>
    ///     Filled once when the program is read, then only read, so fonts that embed the same stream share it.
    /// </remarks>
    private sealed class ProgramInfo
    {
        /// <summary>
        ///     Gets the defects found reading the program, in order.
        /// </summary>
        public List<string> Warnings { get; } = [];

        /// <summary>
        ///     Gets or sets the cleartext values of a Type 1 program, or null.
        /// </summary>
        public Type1FontInfo? Type1 { get; set; }

        /// <summary>
        ///     Gets or sets the format the data was recognized as, or null when it starts like no known format.
        /// </summary>
        public PdfFontProgramKind? DetectedKind { get; set; }

        /// <summary>
        ///     Gets or sets the CFF program (bare, or the <c>CFF </c> table of an OpenType program), or null.
        /// </summary>
        public CffFontReader? Cff { get; set; }

        /// <summary>
        ///     Gets or sets a value indicating whether the program is a TrueType or OpenType font whose table
        ///     directory was read.
        /// </summary>
        public bool IsSfnt { get; set; }

        /// <summary>
        ///     Gets or sets a value indicating whether the program has a <c>cmap</c> table.
        /// </summary>
        public bool HasCmapTable { get; set; }

        /// <summary>
        ///     Gets or sets the best Unicode subtable of the <c>cmap</c> table, or null.
        /// </summary>
        public CmapTable? UnicodeCmap { get; set; }

        /// <summary>
        ///     Gets or sets the (3, 0) Windows Symbol subtable of the <c>cmap</c> table, or null.
        /// </summary>
        public CmapTable? SymbolCmap { get; set; }

        /// <summary>
        ///     Gets or sets the (1, 0) Macintosh Roman subtable of the <c>cmap</c> table, or null.
        /// </summary>
        public CmapTable? MacRomanCmap { get; set; }

        /// <summary>
        ///     Gets or sets the glyph names of the <c>post</c> table (version 1.0 or 2.0), or null.
        /// </summary>
        public SfntPostNames? PostNames { get; set; }

        /// <summary>
        ///     Gets or sets the advance width of each glyph in font units, or null when the program gives none.
        /// </summary>
        public ushort[]? Advances { get; set; }

        /// <summary>
        ///     Gets or sets the font units per em of <see cref="Advances"/>.
        /// </summary>
        public int UnitsPerEm { get; set; }

        /// <summary>
        ///     Gets or sets the probe of the TrueType outlines (the <c>glyf</c> table), or null when the program has
        ///     none.
        /// </summary>
        public GlyphOutlineProbe? Outlines { get; set; }
    }
}
