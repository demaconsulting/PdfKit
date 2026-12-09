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
    ///     Gets a value indicating whether an embedded TrueType or OpenType program's <c>cmap</c> table was read.
    /// </summary>
    private bool HasProgramCmap => _unicodeCmap is not null;

    /// <summary>
    ///     Decodes the embedded font program and reads the parts that map codes to glyphs.
    /// </summary>
    /// <remarks>
    ///     Type 1 programs give their cleartext font matrix and built-in encoding; CFF programs (bare or inside
    ///     OpenType) their charset, built-in encoding, and font matrix; TrueType and OpenType programs the (3, 1),
    ///     (3, 0), and (1, 0) subtables of their character map. Outlines are never read. Defects become warnings.
    /// </remarks>
    /// <exception cref="PdfException">Thrown when the program stream cannot be decoded.</exception>
    private void LoadProgram()
    {
        if (Program is null)
        {
            return;
        }

        var data = Program.GetData(_resolver);
        switch (Program.Kind)
        {
            case PdfFontProgramKind.Type1:
                ReadType1Program(data);
                break;

            case PdfFontProgramKind.Type1C or PdfFontProgramKind.CidFontType0C:
                ReadCffProgram(data);
                break;

            case PdfFontProgramKind.TrueType or PdfFontProgramKind.OpenType:
                ReadSfntProgram(data);
                break;

            default:
                AddWarning("The embedded font program's format is not known; it is not read.");
                break;
        }
    }

    /// <summary>
    ///     Reads the cleartext part of an embedded Type 1 program.
    /// </summary>
    /// <param name="data">The decoded program.</param>
    private void ReadType1Program(byte[] data)
    {
        var length1 = (Program!.Stream.Dictionary.Get("Length1") is { } entry ? _resolver.Resolve(entry) : null) as PdfInteger;
        var info = Type1FontReader.Read(data, length1?.Value);
        foreach (var warning in info.Warnings)
        {
            AddWarning($"Font program: {warning}");
        }

        _type1Program = info;
        if (info.FontMatrix is { } values && TryCreateMatrix(values, out var matrix))
        {
            ProgramFontMatrix = matrix;
        }
    }

    /// <summary>
    ///     Reads an embedded CFF program.
    /// </summary>
    /// <param name="data">The bare CFF data.</param>
    private void ReadCffProgram(ReadOnlyMemory<byte> data)
    {
        var warnings = new List<string>();
        _cffProgram = CffFontReader.Read(data, warnings);
        foreach (var warning in warnings)
        {
            AddWarning($"Font program: {warning}");
        }

        if (_cffProgram is null)
        {
            return;
        }

        if (_cffProgram.FontMatrix is null)
        {
            ProgramFontMatrix = DefaultProgramFontMatrix;
        }
        else if (TryCreateMatrix(_cffProgram.FontMatrix, out var matrix))
        {
            ProgramFontMatrix = matrix;
        }
    }

    /// <summary>
    ///     Reads an embedded TrueType or OpenType program: its <c>CFF </c> table and its character map subtables.
    /// </summary>
    /// <param name="data">The decoded program.</param>
    private void ReadSfntProgram(byte[] data)
    {
        if (SfntReader.TryReadTableDirectory(data) is not { } directory)
        {
            AddWarning("The embedded TrueType or OpenType font program is not an sfnt font; its glyphs are not mapped.");
            return;
        }

        if (directory.Tables.TryGetValue("CFF ", out var cff))
        {
            ReadCffProgram(data.AsMemory(cff.Offset, cff.Length));
        }

        if (!directory.Tables.TryGetValue("cmap", out var cmap))
        {
            if (!IsComposite && _cffProgram is null)
            {
                AddWarning("The embedded TrueType font program has no cmap table; its codes select no glyphs.");
            }

            return;
        }

        var glyphCount = directory.GlyphCount ?? MaxSfntGlyphCount;
        _unicodeCmap = CmapTable.ReadUnicode(data, cmap, glyphCount);
        _symbolCmap = CmapTable.ReadSubtable(data, cmap, 3, 0, glyphCount);
        _macRomanCmap = CmapTable.ReadSubtable(data, cmap, 1, 0, glyphCount);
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
    ///     itself is looked up as a Unicode value, because producers often mark Latin fonts symbolic.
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

        // Last, the code as a Unicode value
        return _unicodeCmap?.GetGlyphId(code) ?? 0;
    }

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
            foreach (var range in SymbolCodeRanges)
            {
                var glyphId = symbol.GetGlyphId(range | code);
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
    ///     program's Unicode subtable also maps has that Unicode value as its text.
    /// </remarks>
    /// <param name="code">The single-byte code.</param>
    /// <returns>The text, or null.</returns>
    private string? GetSimpleProgramUnicode(int code)
    {
        if (!HasProgramCmap || GetSimpleGlyphId(code) is not { } glyphId)
        {
            return null;
        }

        return _unicodeCmap!.TryGetCode(glyphId, out var codePoint) && Rune.IsValid(codePoint)
            ? char.ConvertFromUtf32(codePoint)
            : null;
    }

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
}
