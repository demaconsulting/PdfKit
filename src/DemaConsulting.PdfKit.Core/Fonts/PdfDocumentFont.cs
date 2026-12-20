using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A font read from a document, decoded from its font dictionary: how its strings split into character codes, and
///     each code's Unicode text, CID, glyph ID, glyph name, and widths.
/// </summary>
/// <remarks>
///     <para>
///         Text extraction, content interpretation, and rendering need to turn the bytes a content stream shows into
///         codes, text, glyphs, and advances. <see cref="Load(PdfDictionary, IPdfObjectResolver)"/> reads a font dictionary of any type — simple
///         (Type 1, MMType1, TrueType, Type 3) or composite (Type 0 over a CIDFontType0 or CIDFontType2 CIDFont) —
///         together with its encoding or CMap, ToUnicode CMap, widths, font descriptor, and embedded font program
///         stream. It is not a <see cref="PdfFont"/>: those fonts write new text, while a decoded font only reads
///         existing text.
///     </para>
///     <para>
///         <b>Codes.</b> Simple fonts use one byte per code. Composite fonts split strings with their CMap's
///         codespace ranges: Identity-H and Identity-V use two bytes; an embedded CMap stream states its own ranges
///         (with <c>usecmap</c> parents); a predefined CJK CMap (<c>UniJIS-UCS2-H</c>, <c>90ms-RKSJ-V</c>, and the like)
///         comes from a registered <see cref="IPdfPredefinedCMapProvider"/> (the optional
///         <c>DemaConsulting.PdfKit.CJK</c> package), and without one falls back to two-byte codes with no CIDs.
///     </para>
///     <para>
///         <b>Unicode.</b> The <c>/ToUnicode</c> CMap comes first, for the codes it maps (single codes, ranges,
///         destination arrays, surrogate pairs, and several characters for ligatures; an empty destination such as
///         <c>&lt;41&gt; &lt;&gt;</c> gives its code no text, and no other source is consulted for it; a CMap that
///         maps nothing is ignored; a code the CMap does not map falls through to the sources below, as in pdf.js).
///         Simple fonts then map the code to a glyph name
///         through their encoding — <c>/Differences</c> over <c>/BaseEncoding</c> (StandardEncoding,
///         MacRomanEncoding, MacExpertEncoding, WinAnsiEncoding, or PDFDocEncoding), else the built-in encoding
///         PdfKit knows: StandardEncoding for nonsymbolic Type 1 and Type 3 fonts, the AFM encodings of Symbol and
///         ZapfDingbats, WinAnsiEncoding for nonsymbolic TrueType fonts — and the glyph name to text through the
///         Adobe Glyph List and its naming conventions. When the font embeds a Type 1 or CFF program, that
///         program's built-in encoding replaces PdfKit's default as the base. A TrueType code whose glyph the
///         program's Unicode character map also maps has that character as its text, and failing that the text of the
///         glyph's name in the program's <c>post</c> table (a symbolic font without <c>/Encoding</c> that has only a
///         (1, 0) or (3, 0) character map), which also gives <see cref="GetGlyphName"/> for such codes. Composite fonts have no
///         Unicode text without a ToUnicode CMap, because CIDs are not text, except through the CID to Unicode map of
///         an Adobe CJK character collection (<c>Adobe-Japan1-UCS2</c> and the like, from a registered
///         <see cref="IPdfPredefinedCMapProvider"/>) and through the glyph names of a name-keyed CFF program.
///     </para>
///     <para>
///         <b>Glyphs.</b> The embedded program is read as far as needed to select glyphs, never its outlines:
///         composite TrueType fonts map CIDs through <c>/CIDToGIDMap</c>, CID-keyed CFF programs through their
///         charset; simple TrueType fonts map codes through the program's character map by ISO 32000-2 §9.6.5.4,
///         and simple fonts with a CFF program by glyph name through the charset.
///     </para>
///     <para>
///         <b>Widths.</b> Simple fonts take <c>/Widths</c> from <c>/FirstChar</c> to <c>/LastChar</c> (a TrueType
///         font without <c>/Widths</c> takes the advances of its embedded program's glyphs), else the descriptor's
///         <c>/MissingWidth</c>, else the standard 14 font's AFM width by glyph name, else 0; composite
///         fonts take <c>/W</c>, else <c>/DW</c> (default 1000), and for vertical writing <c>/W2</c>, else
///         <c>/DW2</c> (default [880 −1000]). Widths are reported in text space units at font size 1 (glyph space
///         divided by 1000, or scaled by the font matrix for Type 3 fonts).
///     </para>
///     <para>
///         <b>Tolerance.</b> Loading never throws for malformed font data: unusable entries are skipped, defaults
///         apply, and each defect is described in <see cref="Issues"/>. Each font stream is decoded within a size
///         limit (64 MiB for an embedded program, 16 MiB for a CMap, 1 MiB for a CIDToGIDMap), and a stream beyond it
///         is ignored with a warning, so a hostile font costs bounded memory and time. A decoded font is immutable
///         after loading and safe for concurrent use; members that read further objects
///         (<see cref="GetType3CharProc"/> and the program's data) are as thread-safe as the document.
///     </para>
///     <para>
///         <b>What a renderer gets, and what it supplies.</b> PdfKit decodes the font dictionary: per code the Unicode
///         text, glyph id or CID, glyph name, and width, and per font the embedded font file
///         (<see cref="Program"/> and <see cref="PdfFontProgram.GetData"/>, with the kind that says whether it is
///         TrueType, OpenType, Type 1, or CFF data). It never parses outlines, rasterizes, or substitutes a font that is not
///         embedded: the renderer passes the font file and the glyph id to its own font engine, and picks a substitute for
///         a font without a program from <see cref="BaseFontName"/>, <see cref="Descriptor"/>, and
///         <see cref="StandardFont"/>. The glyphs of a Type 3 font are content (<see cref="GetType3CharProc"/>, or
///         <see cref="PdfInterpreterOptions.InterpretType3Glyphs"/> to receive their paths and images as events).
///     </para>
/// </remarks>
/// <example>
///     Interpret a page and hand each glyph and each font program to a renderer's font engine (the file of an embedded
///     font, the glyph id of each glyph, its width, and where it goes):
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     // A page with text in an embedded font, saved and opened again as a renderer would find it
///     using var created = PdfDocument.Create();
///     var font = PdfEmbeddedFont.Load(File.ReadAllBytes("OpenSans-Regular.ttf"));
///     created.AddPage(PdfPageSize.A4).BeginContent().BeginText().SetFont(font, 24).MoveText(72, 700).ShowText("Hello").EndText().Finish();
///     using var document = PdfDocument.Open(created.ToArray());
///
///     new PdfContentInterpreter(new GlyphHandoff()).Run(document.Pages[0]);
///
///     sealed class GlyphHandoff : PdfContentDevice
///     {
///         private readonly HashSet&lt;PdfDocumentFont&gt; _seen = [];
///
///         public override void ShowGlyph(in PdfGlyphEvent e)
///         {
///             // What PdfKit gives per glyph: the character code, Unicode text, glyph id, width (at font size 1), and where the glyph goes
///             Console.WriteLine($"code {e.CharacterCode} '{e.Unicode}' glyph {e.GlyphId} width {e.Width} at ({e.Origin.X:F1}, {e.Origin.Y:F1})");
///
///             // What it gives per font, once: the font file of an embedded font, and the kind that says how to read it
///             var font = e.Font;
///             if (!_seen.Add(font))
///             {
///                 return;
///             }
///
///             if (font.Kind == PdfDocumentFontKind.Type3)
///             {
///                 // Glyphs of a Type 3 font are content streams (font.GetType3CharProc(code)); set InterpretType3Glyphs
///                 // to receive their paths and images as events instead
///                 return;
///             }
///
///             if (font.Program is { } program)
///             {
///                 // TrueType, OpenType, Type 1, or CFF data as embedded (reduced to the glyphs used, so use the glyph id
///                 // or CID of the event, not the Unicode text). PdfKit does not parse outlines: hand the bytes to a font
///                 // engine
///                 var file = program.GetData(e.Location.Scope.Resolver);
///                 Console.WriteLine($"font {font.BaseFontName}: {program.Kind}, {file.Length} bytes, font matrix {font.ProgramFontMatrix ?? font.FontMatrix}");
///             }
///             else
///             {
///                 // Not embedded (a standard 14 font, or a font the file leaves to the viewer): the renderer substitutes a font of
///                 // its own, by name, flags (font.Descriptor), and widths (font.GetWidth), and maps the glyph from the text
///                 Console.WriteLine($"font {font.BaseFontName} is not embedded: substitute; standard font {font.StandardFont}");
///             }
///         }
///     }
///     </code>
/// </example>
public sealed partial class PdfDocumentFont
{
    /// <summary>
    ///     The largest number of issues a font records; later defects are not described.
    /// </summary>
    private const int MaxIssues = 100;

    /// <summary>
    ///     The largest nesting of <c>usecmap</c> CMaps followed.
    /// </summary>
    private const int MaxUseCMapDepth = 4;

    /// <summary>
    ///     The font matrix of every font type except Type 3: 1000 glyph space units per text space unit.
    /// </summary>
    private static readonly PdfMatrix DefaultFontMatrix = new(0.001, 0, 0, 0.001, 0, 0);

    /// <summary>
    ///     The fallback font, built on first use.
    /// </summary>
    private static readonly Lazy<PdfDocumentFont> FallbackFont = new(CreateFallback);

    /// <summary>
    ///     The resolver of the document the font belongs to.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     The font streams already read, and the budget decoding is charged to.
    /// </summary>
    private readonly StreamCache _streams;

    /// <summary>
    ///     The defects found while loading.
    /// </summary>
    private readonly List<PdfIssue> _issues = [];

    /// <summary>
    ///     The ToUnicode CMap, or null when the font has none that states any mapping. A CMap whose every mapping has an
    ///     empty destination is kept, so that those codes explicitly give no text, but it is not
    ///     <see cref="HasToUnicode"/>.
    /// </summary>
    private CMap? _toUnicode;

    /// <summary>
    ///     Whether the <c>/BaseFont</c> entry was a string rather than a name.
    /// </summary>
    private bool _baseFontIsString;

    /// <summary>
    ///     Whether <see cref="_toUnicode"/> maps at least one code to non-empty text.
    /// </summary>
    private bool _toUnicodeMapsText;

    /// <summary>
    ///     Gets a value indicating whether the font has a usable ToUnicode CMap: a <c>/ToUnicode</c> stream that
    ///     decodes and maps at least one code to non-empty text.
    /// </summary>
    /// <remarks>
    ///     A missing entry, a dangling reference, a value that is not a stream, a stream that cannot be decoded, a CMap
    ///     without mappings, and a CMap whose every mapping has an explicit empty destination all leave this false (the
    ///     last one maps nothing to text; its empty destinations still give those codes no text when the text of a code
    ///     is looked up); <see cref="Issues"/> describes the damaged ones.
    /// </remarks>
    internal bool HasToUnicode => _toUnicodeMapsText;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfDocumentFont"/> class before its entries are loaded.
    /// </summary>
    /// <param name="dictionary">The font dictionary.</param>
    /// <param name="resolver">The resolver of the document.</param>
    /// <param name="streams">The font streams already read, and the budget decoding is charged to.</param>
    private PdfDocumentFont(PdfDictionary dictionary, IPdfObjectResolver resolver, StreamCache streams)
    {
        Dictionary = dictionary;
        _resolver = resolver;
        _streams = streams;
    }

    /// <summary>
    ///     Gets the font used when a content stream names a font that is missing or not a font dictionary.
    /// </summary>
    /// <remarks>
    ///     A simple Type 1 font named Helvetica without <c>/Encoding</c> or <c>/Widths</c>: one-byte codes,
    ///     StandardEncoding, and Helvetica's AFM widths, so that text shown with an unusable font still decodes and
    ///     advances plausibly. The same instance on every call.
    /// </remarks>
    public static PdfDocumentFont Fallback => FallbackFont.Value;

    /// <summary>
    ///     Gets the kind of the font.
    /// </summary>
    public PdfDocumentFontKind Kind { get; private set; } = PdfDocumentFontKind.Unknown;

    /// <summary>
    ///     Gets a value indicating whether the font is a composite (Type 0) font, whose codes may be several bytes
    ///     long.
    /// </summary>
    public bool IsComposite { get; private set; }

    /// <summary>
    ///     Gets the font's PostScript name (<c>/BaseFont</c>), including any subset tag such as <c>ABCDEF+</c>; empty
    ///     when the dictionary names none (Type 3 fonts usually do not).
    /// </summary>
    public string BaseFontName { get; private set; } = string.Empty;

    /// <summary>
    ///     Gets the standard 14 font the font's name refers to (directly or through a common alias such as
    ///     <c>Arial,Bold</c>), or null; only simple Type 1 and TrueType fonts are matched.
    /// </summary>
    public PdfStandardFontName? StandardFont { get; private set; }

    /// <summary>
    ///     Gets the font dictionary the font was loaded from.
    /// </summary>
    /// <remarks>
    ///     The document's live dictionary (the font is decoded once when it is loaded, so a direct edit is saved but
    ///     does not change this decoded font).
    /// </remarks>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets the font descriptor (the descendant CIDFont's for composite fonts), or null when there is none.
    /// </summary>
    public PdfFontDescriptor? Descriptor { get; private set; }

    /// <summary>
    ///     Gets the font matrix, which maps glyph space to text space: [0.001 0 0 0.001 0 0] for every font type except
    ///     Type 3, whose <c>/FontMatrix</c> it is.
    /// </summary>
    public PdfMatrix FontMatrix { get; private set; } = DefaultFontMatrix;

    /// <summary>
    ///     Gets a value indicating whether the font writes vertically (a composite font whose CMap has writing mode 1,
    ///     such as Identity-V).
    /// </summary>
    public bool IsVertical { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the font is symbolic: its descriptor's symbolic flag (bit 3), or, without a
    ///     descriptor, whether it is Symbol or ZapfDingbats.
    /// </summary>
    public bool IsSymbolic { get; private set; }

    /// <summary>
    ///     Gets the embedded font program, or null when the font embeds none.
    /// </summary>
    public PdfFontProgram? Program { get; private set; }

    /// <summary>
    ///     Gets the defects found while loading the font, in the order found (at most 100).
    /// </summary>
    /// <remarks>
    ///     Loading is tolerant and never throws for font data, so this list is how a caller learns that a font was
    ///     damaged. Each issue is a <see cref="PdfIssueKind.FontDefect"/> warning with the code
    ///     <see cref="PdfErrorCodes.FontDefect"/>; its message describes the defect without naming the font. The list is
    ///     complete once the font is loaded and does not change afterwards.
    /// </remarks>
    public IReadOnlyList<PdfIssue> Issues => _issues;

    /// <summary>
    ///     Loads a font from its font dictionary.
    /// </summary>
    /// <remarks>
    ///     Reads the dictionary and the objects it refers to (encoding and ToUnicode CMap streams, descendant
    ///     CIDFont, CIDToGIDMap, font descriptor, and the parts of the embedded font program that map codes to glyphs
    ///     and widths). Each font stream is decoded within a size limit: 64 MiB for an embedded font program, 16 MiB
    ///     for a CMap, and 1 MiB for a CIDToGIDMap. Malformed entries, and streams beyond their limit, never make the
    ///     load fail: they are skipped and described in <see cref="Issues"/>.
    /// </remarks>
    /// <param name="fontDictionary">The font dictionary; must not be null.</param>
    /// <param name="resolver">The document the dictionary belongs to, to follow references; must not be null.</param>
    /// <returns>The decoded font.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public static PdfDocumentFont Load(PdfDictionary fontDictionary, IPdfObjectResolver resolver) =>
        Load(fontDictionary, resolver, new StreamCache(null));

    /// <summary>
    ///     Loads a font from its font dictionary, sharing the font streams other fonts read and charging what it
    ///     decodes to their budget.
    /// </summary>
    /// <remarks>
    ///     A stream another font of the same cache read is not decoded again. A stream that cannot be decoded within
    ///     what the budget has left is not read: the font loads without it, with a warning, and the cache counts the
    ///     refusal (<see cref="StreamCache.BudgetRefusals"/>).
    /// </remarks>
    /// <param name="fontDictionary">The font dictionary; must not be null.</param>
    /// <param name="resolver">The document the dictionary belongs to, to follow references; must not be null.</param>
    /// <param name="streams">The font streams already read, and the budget; must not be null.</param>
    /// <returns>The decoded font.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static PdfDocumentFont Load(PdfDictionary fontDictionary, IPdfObjectResolver resolver, StreamCache streams)
    {
        ArgumentNullException.ThrowIfNull(fontDictionary);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(streams);

        var font = new PdfDocumentFont(fontDictionary, resolver, streams);
        font.LoadEntries();
        return font;
    }

    /// <summary>
    ///     Reads one character code from the start of a string.
    /// </summary>
    /// <remarks>
    ///     Simple fonts read one byte. Composite fonts follow ISO 32000-2 §9.7.6.2: the code grows a byte at a time
    ///     until a codespace range of that length contains it; bytes no range contains form a code as long as the
    ///     shortest range whose first byte matches, which maps to CID 0 (§9.7.6.3).
    /// </remarks>
    /// <param name="bytes">The string bytes; must not be empty.</param>
    /// <param name="length">The number of bytes the code took, from 1 to 4.</param>
    /// <returns>The code value.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="bytes"/> is empty.</exception>
    public int ReadCode(ReadOnlySpan<byte> bytes, out int length)
    {
        if (bytes.IsEmpty)
        {
            throw new ArgumentException("A code needs at least one byte.", nameof(bytes));
        }

        if (!IsComposite || _encoding is null)
        {
            length = 1;
            return bytes[0];
        }

        return _encoding.ReadCode(bytes, out length, out _);
    }

    /// <summary>
    ///     Splits a whole string into character codes.
    /// </summary>
    /// <param name="bytes">The string bytes; may be empty.</param>
    /// <returns>The codes, in order; their lengths add up to the string's length.</returns>
    public IReadOnlyList<PdfCharacterCode> ReadCodes(ReadOnlySpan<byte> bytes)
    {
        var codes = new List<PdfCharacterCode>(IsComposite ? bytes.Length / 2 : bytes.Length);
        while (!bytes.IsEmpty)
        {
            var code = ReadCode(bytes, out var length);
            codes.Add(new PdfCharacterCode(code, length));
            bytes = bytes[length..];
        }

        return codes;
    }

    /// <summary>
    ///     Gets the Unicode text a code shows.
    /// </summary>
    /// <remarks>
    ///     The ToUnicode CMap first, for the codes it maps (a code it explicitly maps to an empty destination has no
    ///     text and no other source is consulted; a code it does not map falls through); then, for simple fonts, the
    ///     text of the code's glyph name in the font's encoding, else the Unicode value the embedded TrueType program's
    ///     Unicode character map gives the code's glyph, else the text of the glyph's name in the program's
    ///     <c>post</c> table; for
    ///     composite fonts, the text the CID gives in the CID to Unicode map of an Adobe CJK character collection when a
    ///     provider has it, else for a name-keyed CFF program the text of the glyph's charset name. The text may be
    ///     several characters (a ligature) or a surrogate pair.
    /// </remarks>
    /// <param name="code">The code.</param>
    /// <returns>
    ///     The text, never empty; or null when it is unknown, or when the ToUnicode CMap explicitly gives the code no
    ///     text (an empty destination), in which case no other source is consulted.
    /// </returns>
    public string? GetUnicode(int code)
    {
        if (_toUnicode is not null && _toUnicode.TryGetUnicode(code, out var text))
        {
            return text;
        }

        if (IsComposite)
        {
            return GetCollectionUnicode(code) ?? GetCompositeProgramUnicode(code);
        }

        return _simpleEncoding?.GetUnicode(code) ?? GetSimpleProgramUnicode(code);
    }

    /// <summary>
    ///     Gets the CID of a code of a composite font.
    /// </summary>
    /// <remarks>
    ///     The CMap's mappings first, then its notdef mappings, else CID 0. Codes of a predefined CMap no registered
    ///     provider has map to no CID.
    /// </remarks>
    /// <param name="code">The code.</param>
    /// <returns>The CID; null for simple fonts and for codes of unsupported predefined CMaps.</returns>
    public int? GetCid(int code)
    {
        if (!IsComposite || _encoding is null || _encoding.IsUnknownPredefined)
        {
            return null;
        }

        return _encoding.GetCid(code) ?? 0;
    }

    /// <summary>
    ///     Gets the glyph ID a code selects in the embedded font program.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         For CIDFontType2 fonts the CID maps through <c>/CIDToGIDMap</c> (a stream of two-byte glyph IDs, or
    ///         Identity, the default); CIDs beyond the end of the map stream select glyph 0. For CIDFontType0 fonts a
    ///         CID-keyed CFF program's charset gives the glyph of each CID (glyph 0 for CIDs it lacks); in a name-keyed
    ///         CFF program, or without a program, the CID is the glyph ID.
    ///     </para>
    ///     <para>
    ///         For simple fonts the embedded program decides: TrueType programs map the code through their character
    ///         map by ISO 32000-2 §9.6.5.4 (by glyph name through the (3, 1) or (1, 0) subtable for nonsymbolic fonts,
    ///         by byte through the (3, 0) subtable under 0xF000, 0xF100, or 0xF200, or the (1, 0) subtable, for
    ///         symbolic fonts); CFF programs select the glyph whose charset name the code's glyph name is. Type 1
    ///         programs select glyphs by name only, so they, Type 3 fonts, and fonts without a program have none.
    ///     </para>
    /// </remarks>
    /// <param name="code">The code.</param>
    /// <returns>The glyph ID (0 for <c>.notdef</c>), or null when it cannot be determined.</returns>
    public int? GetGlyphId(int code)
    {
        if (!IsComposite)
        {
            return GetSimpleGlyphId(code);
        }

        if (GetCid(code) is not { } cid)
        {
            return null;
        }

        if (_cidToGid is not null)
        {
            return cid < _cidToGid.Length ? _cidToGid[cid] : 0;
        }

        return Kind == PdfDocumentFontKind.Type0CidFontType0 ? GetCidFontType0GlyphId(cid) : cid;
    }

    /// <summary>
    ///     Gets the glyph name a code selects: in a simple font's encoding, else in the <c>post</c> table of its
    ///     embedded TrueType program (for the glyph the code selects there), or in the charset of a composite font's
    ///     name-keyed CFF program.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>
    ///     The glyph name; null for undefined codes, glyphs without a name, and composite fonts without a name-keyed CFF
    ///     program.
    /// </returns>
    public string? GetGlyphName(int code) =>
        IsComposite ? GetCompositeGlyphName(code) : _simpleEncoding?.GetGlyphName(code) ?? GetSimpleProgramGlyphName(code);

    /// <summary>
    ///     Describes why codes of this font can have no Unicode text (<see cref="GetUnicode"/> returns null), for
    ///     diagnostics.
    /// </summary>
    /// <remarks>
    ///     The reason depends on the font, not on a particular code, so that one sentence explains every unmapped
    ///     glyph of the font: a composite font without a ToUnicode CMap (CIDs are not text; a predefined CMap PdfKit
    ///     does not ship, such as the CJK ones, is named with its character collection), a ToUnicode CMap that lacks
    ///     the codes, or a simple font whose encoding and glyph names give no text. It reads the font dictionary again
    ///     for the character collection, never throws for damaged entries, and is thread-safe as the document is.
    /// </remarks>
    /// <returns>A short English description, never null or empty.</returns>
    public string GetUnmappedReason()
    {
        // A ToUnicode CMap exists but does not cover the code; a simple font then also tried its encoding and program
        if (_toUnicode is not null)
        {
            return IsComposite
                ? "the ToUnicode map has no entry for these codes"
                : $"the ToUnicode map has no entry for these codes, and {DescribeSimpleSources()} for them";
        }

        if (!IsComposite)
        {
            return $"no ToUnicode map, and {DescribeSimpleSources()} for these codes";
        }

        // A composite font's CIDs are not text; name the predefined CMap PdfKit does not have when that is why the
        // codes cannot even be mapped to CIDs
        if (_encoding is { IsUnknownPredefined: true } encoding)
        {
            var collection = DescribeCharacterCollection();
            var detail = collection is null ? string.Empty : $" (character collection {collection})";
            return $"CID font without ToUnicode; predefined CMap {encoding.Name}{detail} is not available{PackageHint()}";
        }

        // An Adobe CJK collection gives text to its CIDs when the CID to Unicode map is there
        if (_unavailableCollectionMap is { } collectionMap)
        {
            return $"CID font without ToUnicode; the CID to Unicode map {collectionMap} is not available{PackageHint()}";
        }

        return "CID font without ToUnicode";
    }

    /// <summary>
    ///     Describes the sources of text a simple font has besides a ToUnicode CMap, as far as the font has them, for
    ///     <see cref="GetUnmappedReason"/>: only the sources that were actually consulted are named.
    /// </summary>
    /// <returns>A clause such as <c>the encoding gives no text</c>.</returns>
    private string DescribeSimpleSources()
    {
        if (_postNames is not null && HasProgramCmap)
        {
            return "the encoding, and the character map and glyph names of the font program, give no text";
        }

        return HasProgramCmap
            ? "the encoding and the character map of the font program give no text"
            : "the encoding gives no text";
    }

    /// <summary>
    ///     Gets the suggestion appended to the reasons that a predefined CMap is not available.
    /// </summary>
    /// <returns>
    ///     <c>; reference DemaConsulting.PdfKit.CJK</c> when no provider of predefined CMaps is registered, which
    ///     is when the optional package is the remedy; otherwise empty.
    /// </returns>
    private static string PackageHint() =>
        PdfPredefinedCMaps.HasProvider() ? string.Empty : $"; reference {PdfPredefinedCMaps.CjkAssemblyName}";

    /// <summary>
    ///     Returns the font's kind and name, for diagnostics.
    /// </summary>
    /// <returns>For example <c>TrueType ABCDEF+Arial</c>.</returns>
    public override string ToString() => $"{Kind} {BaseFontName}".TrimEnd();

    /// <summary>
    ///     Removes a subset tag (six uppercase letters and a plus sign) from a font name.
    /// </summary>
    /// <param name="name">The font name.</param>
    /// <returns>The name without its subset tag.</returns>
    internal static string StripSubsetTag(string name) =>
        name.Length > 7 && name[6] == '+' && name.AsSpan(0, 6).IndexOfAnyExceptInRange('A', 'Z') < 0 ? name[7..] : name;

    /// <summary>
    ///     Builds the fallback font.
    /// </summary>
    /// <returns>The fallback font.</returns>
    private static PdfDocumentFont CreateFallback()
    {
        var dictionary = new PdfDictionary
        {
            [PdfNames.Type] = new PdfName("Font"),
            [PdfNames.Subtype] = new PdfName("Type1"),
            ["BaseFont"] = new PdfName("Helvetica"),
        };
        return Load(dictionary, NoReferences.Instance);
    }

    /// <summary>
    ///     Loads every entry of the font dictionary, recording defects instead of failing.
    /// </summary>
    private void LoadEntries()
    {
        // Identify the font type and name first: every later step depends on them
        Guard("font type", LoadKindAndName);

        // The ToUnicode CMap is independent of the font type, and decides whether glyph-name heuristics apply
        Guard("ToUnicode CMap", LoadToUnicode);

        // Read the type-specific entries
        if (IsComposite)
        {
            LoadComposite();
        }
        else
        {
            if (Kind == PdfDocumentFontKind.Type3)
            {
                Guard("Type 3 font entries", LoadType3);
            }

            LoadSimple();
        }

        // A /BaseFont string with no usable text leaves the font descriptor's name (a composite font's descriptor is
        // read by now; a simple font applied it right after reading its descriptor, before the standard font mattered)
        ApplyDescriptorName();
    }

    /// <summary>
    ///     Takes the font descriptor's <c>/FontName</c> as the font's name when the <c>/BaseFont</c> was a string with
    ///     no usable text, and looks up the standard font the new name refers to, which must happen before the widths
    ///     and the default encoding are chosen. Does nothing otherwise, and when called again.
    /// </summary>
    private void ApplyDescriptorName()
    {
        if (_baseFontIsString && BaseFontName.Length == 0 && Descriptor?.FontName is { Length: > 0 } descriptorName)
        {
            BaseFontName = descriptorName;
            FindStandardFont();
        }
    }

    /// <summary>
    ///     Finds the standard font the font's name refers to, for Type 1, MMType1, and TrueType fonts.
    /// </summary>
    private void FindStandardFont()
    {
        if (Kind is PdfDocumentFontKind.Type1 or PdfDocumentFontKind.MMType1 or PdfDocumentFontKind.TrueType &&
            PdfStandardFont.TryGetByName(StripSubsetTag(BaseFontName), out var standard))
        {
            StandardFont = standard.Name;
        }
    }

    /// <summary>
    ///     Reads the subtype and the font name, and finds the standard font the name refers to.
    /// </summary>
    private void LoadKindAndName()
    {
        var subtype = Dictionary.Get<PdfName>(PdfNames.Subtype, _resolver)?.Value;
        IsComposite = subtype == "Type0" || (subtype is null && Dictionary.ContainsKey("DescendantFonts"));
        Kind = subtype switch
        {
            "Type1" => PdfDocumentFontKind.Type1,
            "MMType1" => PdfDocumentFontKind.MMType1,
            "TrueType" => PdfDocumentFontKind.TrueType,
            "Type3" => PdfDocumentFontKind.Type3,
            _ => PdfDocumentFontKind.Unknown,
        };
        if (Kind == PdfDocumentFontKind.Unknown && !IsComposite)
        {
            AddWarning($"The font subtype /{subtype ?? "(missing)"} is not known; the font is decoded as a simple font.");
        }

        BaseFontName = ReadBaseFontName();
        FindStandardFont();
    }

    /// <summary>
    ///     Reads the <c>/BaseFont</c> entry as the font's name.
    /// </summary>
    /// <remarks>
    ///     The entry is a name. Some producers write a string instead (a UTF-16BE string with a byte order mark, or
    ///     PDFDocEncoding), sometimes with embedded NUL characters; such a string is decoded as a text string with the
    ///     NULs removed, and the defect is recorded. When nothing usable remains, <see cref="LoadEntries"/> falls back
    ///     to the font descriptor's <c>/FontName</c> once the descriptor is read.
    /// </remarks>
    /// <returns>The name; empty when the font has none, or the string holds no usable text.</returns>
    private string ReadBaseFontName()
    {
        var entry = _resolver.Resolve(Dictionary.Get("BaseFont"));
        if (entry is PdfName name)
        {
            return name.Value;
        }

        if (entry is not PdfString text)
        {
            return string.Empty;
        }

        _baseFontIsString = true;
        var decoded = text.ToText().Replace("\0", string.Empty, StringComparison.Ordinal).Trim();
        AddWarning(decoded.Length > 0
            ? "The /BaseFont entry is a string, not a name; its text is used as the font name."
            : "The /BaseFont entry is a string that holds no usable text; the font descriptor's /FontName is used when it has one.");
        return decoded;
    }

    /// <summary>
    ///     Reads the ToUnicode CMap stream.
    /// </summary>
    private void LoadToUnicode()
    {
        var entry = _resolver.Resolve(Dictionary.Get("ToUnicode"));
        if (entry is PdfNull)
        {
            return;
        }

        if (entry is not PdfStream stream)
        {
            AddWarning("The /ToUnicode entry is not a stream; it is ignored.");
            return;
        }

        var cmap = LoadCMap(stream);
        if (cmap.HasUnicodeMappings)
        {
            _toUnicode = cmap;
            _toUnicodeMapsText = cmap.HasUnicodeText;
        }
        else
        {
            AddWarning("The ToUnicode CMap maps no codes; it is ignored.");
        }
    }

    /// <summary>
    ///     Reads a CMap stream the font names (its ToUnicode or encoding CMap), once per stream cache.
    /// </summary>
    /// <param name="stream">The CMap stream.</param>
    /// <returns>The CMap, with its used CMaps; its warnings are copied into the font's.</returns>
    /// <exception cref="PdfException">Thrown when the stream, or a CMap it uses, cannot be decoded.</exception>
    private CMap LoadCMap(PdfStream stream)
    {
        var loaded = _streams.Read(stream, StreamCache.CMapUse, () =>
        {
            var warnings = new List<string>();
            var chain = new HashSet<object>(ReferenceEqualityComparer.Instance) { stream };
            return new LoadedCMap(LoadCMapStream(stream, 0, chain, warnings), warnings);
        });
        AddWarnings(loaded.Warnings);
        return loaded.CMap;
    }

    /// <summary>
    ///     Reads a CMap stream and, recursively, the CMaps it uses.
    /// </summary>
    /// <remarks>
    ///     The parent CMap is the stream dictionary's <c>/UseCMap</c> (a stream, or a predefined CMap name), else
    ///     the name of the CMap's <c>usecmap</c> operator. Identity-H and Identity-V are supported as parents; other
    ///     predefined names become a stand-in that maps nothing. At most <see cref="MaxUseCMapDepth"/> levels are
    ///     followed and a stream already on the chain is not read again, so cycles end.
    /// </remarks>
    /// <param name="stream">The CMap stream.</param>
    /// <param name="depth">The number of CMaps above this one.</param>
    /// <param name="chain">The streams on the chain so far, compared by identity.</param>
    /// <param name="warnings">Receives the defects found.</param>
    /// <returns>The CMap.</returns>
    /// <exception cref="PdfException">Thrown when the stream cannot be decoded.</exception>
    private CMap LoadCMapStream(PdfStream stream, int depth, HashSet<object> chain, List<string> warnings)
    {
        var cmap = CMapParser.Parse(_streams.Decode(stream, _resolver, MaxCMapBytes));
        foreach (var warning in cmap.Warnings)
        {
            warnings.Add($"CMap: {warning}");
        }

        // Find the parent: the stream's /UseCMap entry, else the usecmap operator's name
        var useEntry = _resolver.Resolve(stream.Dictionary.Get("UseCMap"));
        var parentName = (useEntry as PdfName)?.Value ?? cmap.UseCMapName;
        CMap? parent = null;
        if (useEntry is PdfStream parentStream)
        {
            if (depth + 1 > MaxUseCMapDepth || !chain.Add(parentStream))
            {
                warnings.Add("The CMap's usecmap chain is too deep or cyclic; the used CMap is ignored.");
            }
            else
            {
                parent = LoadCMapStream(parentStream, depth + 1, chain, warnings);
            }
        }
        else if (parentName is not null)
        {
            parent = CreatePredefinedCMap(parentName, warnings);
        }

        if (parent is not null)
        {
            cmap.AttachParent(parent);
        }

        return cmap;
    }

    /// <summary>
    ///     Creates a predefined CMap by name: Identity-H and Identity-V, a CMap a registered provider has (the CJK
    ///     CMaps of the optional CJK package), or the stand-in for any other name.
    /// </summary>
    /// <param name="name">The predefined CMap's name.</param>
    /// <param name="warnings">Receives a stand-in's warning.</param>
    /// <returns>The CMap.</returns>
    private static CMap CreatePredefinedCMap(string name, List<string> warnings)
    {
        if (PdfPredefinedCMaps.TryGetCMap(name, out var predefined))
        {
            foreach (var warning in predefined.Warnings)
            {
                warnings.Add($"CMap: {warning}");
            }

            return predefined;
        }

        var cmap = CMap.CreateUnknownPredefined(name);
        warnings.AddRange(cmap.Warnings);
        return cmap;
    }

    /// <summary>
    ///     Reads the font descriptor and the embedded font program it refers to.
    /// </summary>
    /// <param name="owner">The dictionary holding <c>/FontDescriptor</c>: the font, or a composite font's CIDFont.</param>
    private void LoadDescriptor(PdfDictionary owner)
    {
        var entry = _resolver.Resolve(owner.Get("FontDescriptor"));
        if (entry is PdfDictionary descriptor)
        {
            Descriptor = PdfFontDescriptor.Read(descriptor, _resolver);
            Program = PdfFontProgram.Find(descriptor, _resolver);
        }
        else if (entry is not PdfNull)
        {
            AddWarning("The /FontDescriptor entry is not a dictionary; it is ignored.");
        }
    }

    /// <summary>
    ///     Runs one loading step, recording a failure to read the document as a warning.
    /// </summary>
    /// <param name="part">The part of the font the step reads, for the message.</param>
    /// <param name="step">The step.</param>
    private void Guard(string part, Action step)
    {
        try
        {
            step();
        }
        catch (PdfException exception)
        {
            AddWarning($"The {part} could not be read and is ignored: {exception.Message}");
        }
    }

    /// <summary>
    ///     Runs one loading step that yields a value, recording a failure to read the document as a warning.
    /// </summary>
    /// <typeparam name="T">The type of the value the step yields.</typeparam>
    /// <param name="part">The part of the font the step reads, for the message.</param>
    /// <param name="step">The step.</param>
    /// <returns>The value the step yielded, or null when the step failed or found nothing.</returns>
    private T? GuardResult<T>(string part, Func<T?> step)
        where T : class
    {
        T? result = null;
        Guard(part, () => result = step());
        return result;
    }

    /// <summary>
    ///     Records a defect found while loading.
    /// </summary>
    /// <param name="message">The description of the defect.</param>
    private void AddWarning(string message)
    {
        if (_issues.Count < MaxIssues)
        {
            var issue = new PdfIssue(PdfIssueKind.FontDefect, PdfIssueSeverity.Warning, message);
            _issues.Add(message.EndsWith(CMap.UnavailableTail, StringComparison.Ordinal)
                ? issue with { Code = PdfErrorCodes.FontCMapUnavailable }
                : issue);
        }
    }

    /// <summary>
    ///     Records several defects found while loading.
    /// </summary>
    /// <param name="messages">The descriptions of the defects, in order.</param>
    private void AddWarnings(IEnumerable<string> messages)
    {
        foreach (var message in messages)
        {
            AddWarning(message);
        }
    }

    /// <summary>
    ///     A CMap read from a stream, with the defects found reading it and the CMaps it uses.
    /// </summary>
    /// <param name="CMap">The CMap, complete and only read from now on.</param>
    /// <param name="Warnings">The defects found.</param>
    private sealed record LoadedCMap(CMap CMap, IReadOnlyList<string> Warnings);

    /// <summary>
    ///     A resolver for direct objects only, used to build the fallback font.
    /// </summary>
    /// <remarks>
    ///     The fallback font's dictionary is built in memory without references. Stateless and thread-safe.
    /// </remarks>
    private sealed class NoReferences : IPdfObjectResolver
    {
        /// <summary>
        ///     The shared instance.
        /// </summary>
        public static readonly NoReferences Instance = new();

        /// <summary>
        ///     Returns the null object for every identity, since there are no indirect objects.
        /// </summary>
        /// <param name="id">The requested identity.</param>
        /// <returns><see cref="PdfNull.Instance"/>.</returns>
        public PdfObject GetObject(PdfObjectId id) => PdfNull.Instance;

        /// <summary>
        ///     Returns a direct value unchanged, and the null object for a reference or null.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The value, or <see cref="PdfNull.Instance"/>.</returns>
        public PdfObject Resolve(PdfObject? value) => value is null or PdfReference ? PdfNull.Instance : value;
    }
}
