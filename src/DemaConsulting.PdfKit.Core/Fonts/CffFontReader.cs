using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Reads the structures of an embedded CFF font program that map codes, glyph names, and CIDs to glyph IDs: the
///     header, the Name, Top DICT, and String INDEXes, the Top DICT's <c>ROS</c>, <c>FontMatrix</c>, <c>charset</c>,
///     <c>Encoding</c>, and <c>CharStrings</c> entries, the charset, and the built-in encoding.
/// </summary>
/// <remarks>
///     <para>
///         A CFF program (Adobe Technical Note #5176, The Compact Font Format Specification) embedded as
///         <c>/FontFile3</c> with subtype <c>Type1C</c> or <c>CIDFontType0C</c>, or as the <c>CFF </c> table of an
///         OpenType program, selects glyphs by glyph ID (GID). Its charset gives each GID a string ID (SID) naming the
///         glyph — or, in a CID-keyed program (one whose Top DICT starts with <c>ROS</c>), the glyph's CID. Its
///         encoding gives the codes of a name-keyed program's built-in encoding. A decoded font needs exactly these
///         mappings, so they are read and nothing else: charstrings, subroutines, and private dictionaries are never
///         interpreted, and only the CharStrings INDEX count is read (it is the glyph count).
///     </para>
///     <para>
///         The charset is the predefined ISOAdobe charset (0, glyph <c>i</c> has SID <c>i</c>) or a custom charset in
///         format 0, 1, or 2; the predefined Expert and ExpertSubset charsets are not supported (glyph names are then
///         unknown, with a warning). The encoding is the predefined Standard encoding (0) or a custom encoding in
///         format 0 or 1 with optional supplements; the predefined Expert encoding is not supported (no built-in
///         encoding, with a warning). SIDs from 0 to 390 are the <see cref="CffStandardStrings"/>; higher SIDs index
///         the String INDEX. CID-keyed programs have no encoding.
///     </para>
///     <para>
///         The reader treats the program as hostile and never throws: every offset is checked against the data in
///         64-bit arithmetic, a DICT keeps at most 48 operands per operator (the format's limit), names are at most
///         255 bytes, and the charset and encoding loops are bounded by the glyph count and the 255-entry format
///         limits. A malformed header or INDEX makes the program unusable (null, with a warning); a malformed charset
///         or encoding leaves the names or the built-in encoding unknown, with a warning. Instances are immutable and
///         thread-safe. The INDEX and charset reading is ported from the CanvasNet <c>CffTable</c> (DEMA Consulting,
///         MIT license); the encoding reader is new.
///     </para>
/// </remarks>
internal sealed class CffFontReader
{
    /// <summary>
    ///     The largest number of operands a DICT operator takes (the format's argument stack limit).
    /// </summary>
    public const int MaxDictOperands = 48;

    /// <summary>
    ///     The largest number of bytes of a font or glyph name read; longer names are truncated.
    /// </summary>
    public const int MaxNameLength = 255;

    /// <summary>
    ///     The Top DICT key of the <c>charset</c> offset or predefined charset ID.
    /// </summary>
    private const int CharsetOperator = 15;

    /// <summary>
    ///     The Top DICT key of the <c>Encoding</c> offset or predefined encoding ID.
    /// </summary>
    private const int EncodingOperator = 16;

    /// <summary>
    ///     The Top DICT key of the CharStrings INDEX offset.
    /// </summary>
    private const int CharStringsOperator = 17;

    /// <summary>
    ///     The key of the escaped operator 12 7, <c>FontMatrix</c>; escaped operators are keyed 1200 plus their
    ///     second byte.
    /// </summary>
    private const int FontMatrixOperator = 1207;

    /// <summary>
    ///     The key of the escaped operator 12 30, <c>ROS</c>, which marks a CID-keyed program.
    /// </summary>
    private const int RosOperator = 1230;

    /// <summary>
    ///     The predefined charset ID of ISOAdobe (also the default).
    /// </summary>
    private const int IsoAdobeCharset = 0;

    /// <summary>
    ///     The largest predefined charset ID (ExpertSubset); larger values are offsets.
    /// </summary>
    private const int LastPredefinedCharset = 2;

    /// <summary>
    ///     The predefined encoding ID of the Standard encoding (also the default).
    /// </summary>
    private const int StandardEncodingId = 0;

    /// <summary>
    ///     The predefined encoding ID of the Expert encoding.
    /// </summary>
    private const int ExpertEncodingId = 1;

    /// <summary>
    ///     The flag of a custom encoding's format byte that announces supplements.
    /// </summary>
    private const int SupplementsFlag = 0x80;

    /// <summary>
    ///     The value marking a glyph whose SID or CID is unknown.
    /// </summary>
    private const int Unknown = -1;

    /// <summary>
    ///     The text of each nibble of a real number operand: digits, the decimal point, the exponent markers, a
    ///     reserved nibble (which makes the number unparsable), and the minus sign; nibble 15 ends the number.
    /// </summary>
    private static readonly string[] RealNibbles =
        ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "E", "E-", "?", "-", string.Empty];

    /// <summary>
    ///     The SID or CID of each glyph by GID, or <see cref="Unknown"/>; empty when the charset was not read.
    /// </summary>
    private readonly int[] _charset;

    /// <summary>
    ///     The glyph name of each glyph by GID (name-keyed programs), or null when unknown.
    /// </summary>
    private readonly string?[] _glyphNames;

    /// <summary>
    ///     The GID of each glyph name (name-keyed programs); the lowest GID wins for a repeated name.
    /// </summary>
    private readonly Dictionary<string, int> _nameToGlyphId;

    /// <summary>
    ///     The GID of each CID (CID-keyed programs); the lowest GID wins for a repeated CID.
    /// </summary>
    private readonly Dictionary<int, int> _cidToGlyphId;

    /// <summary>
    ///     The GID of each code of the built-in encoding (0 when the code selects none), or null when there is none.
    /// </summary>
    private readonly int[]? _encodingGlyphIds;

    /// <summary>
    ///     The program bytes.
    /// </summary>
    private readonly ReadOnlyMemory<byte> _data;

    /// <summary>
    ///     The position of the CharStrings INDEX, or -1 when it could not be read.
    /// </summary>
    private readonly int _charStringsOffset;

    /// <summary>
    ///     The position and length of each charstring, read once when first needed (an INDEX that cannot be read is
    ///     remembered as having no charstrings, so a damaged INDEX is never parsed again).
    /// </summary>
    private readonly Lazy<(int Offset, int Length)[]> _charStrings;

    /// <summary>
    ///     The number of times the CharStrings INDEX was parsed (a hook for the tests of the read-once behavior).
    /// </summary>
    private int _charStringParses;

    /// <summary>
    ///     Gets the number of times the CharStrings INDEX was parsed, which is at most one.
    /// </summary>
    internal int CharStringParseCount => Volatile.Read(ref _charStringParses);

    /// <summary>
    ///     Initializes a new instance of the <see cref="CffFontReader"/> class from its parsed parts.
    /// </summary>
    /// <param name="parts">The parsed program.</param>
    /// <param name="data">The program bytes.</param>
    private CffFontReader(Parts parts, ReadOnlyMemory<byte> data)
    {
        _data = data;
        _charStringsOffset = parts.CharStringsOffset;
        _charStrings = new Lazy<(int Offset, int Length)[]>(ReadCharStrings, LazyThreadSafetyMode.ExecutionAndPublication);
        FontName = parts.FontName;
        IsCidKeyed = parts.IsCidKeyed;
        FontMatrix = parts.FontMatrix;
        GlyphCount = parts.GlyphCount;
        _charset = parts.Charset;
        _glyphNames = parts.GlyphNames;
        _encodingGlyphIds = parts.EncodingGlyphIds;
        BuiltInEncoding = parts.EncodingNames is null
            ? null
            : new StandardEncoding(parts.EncodingNames, new Dictionary<int, byte>());

        // Index a CID-keyed charset for lookups by CID, the lowest GID first; names are indexed while reading
        _nameToGlyphId = parts.NameToGlyphId;
        _cidToGlyphId = [];
        if (IsCidKeyed)
        {
            for (var glyphId = 0; glyphId < _charset.Length; glyphId++)
            {
                if (_charset[glyphId] != Unknown)
                {
                    _cidToGlyphId.TryAdd(_charset[glyphId], glyphId);
                }
            }
        }
    }

    /// <summary>
    ///     Gets the program's font name (the first entry of the Name INDEX), or null when it is empty.
    /// </summary>
    public string? FontName { get; }

    /// <summary>
    ///     Gets a value indicating whether the program is CID-keyed: its charset gives CIDs instead of glyph names.
    /// </summary>
    public bool IsCidKeyed { get; }

    /// <summary>
    ///     Gets the six finite numbers of the Top DICT's <c>FontMatrix</c>, or null when it states none (the format's
    ///     default is [0.001 0 0 0.001 0 0]).
    /// </summary>
    public double[]? FontMatrix { get; }

    /// <summary>
    ///     Gets the number of glyphs (the CharStrings INDEX count); 0 when the CharStrings INDEX could not be read.
    /// </summary>
    public int GlyphCount { get; }

    /// <summary>
    ///     Gets a value indicating whether the charset was read, so glyph names or CIDs are known.
    /// </summary>
    public bool HasCharset => _charset.Length > 0;

    /// <summary>
    ///     Gets the built-in encoding of a name-keyed program as glyph names (codes whose glyph name is unknown are
    ///     undefined), or null for CID-keyed programs and unsupported or malformed encodings.
    /// </summary>
    public StandardEncoding? BuiltInEncoding { get; }

    /// <summary>
    ///     Reads a CFF font program.
    /// </summary>
    /// <param name="data">The program bytes (the bare CFF data, not an OpenType wrapper); must not be null.</param>
    /// <param name="warnings">Receives a description of each defect; must not be null.</param>
    /// <returns>The program, or null when its header or INDEXes are unusable or it is not CFF version 1.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static CffFontReader? Read(ReadOnlyMemory<byte> data, ICollection<string> warnings)
    {
        ArgumentNullException.ThrowIfNull(warnings);

        try
        {
            var parts = ReadParts(data.Span, warnings);
            return parts is null ? null : new CffFontReader(parts, data);
        }
        catch (PdfFormatException exception)
        {
            warnings.Add($"The CFF font program is malformed and is not used: {exception.Message}");
            return null;
        }
    }

    /// <summary>
    ///     Gets the glyph name of a glyph of a name-keyed program.
    /// </summary>
    /// <param name="glyphId">The GID.</param>
    /// <returns>The name; null for CID-keyed programs, unknown names, and GIDs outside the font.</returns>
    public string? GetGlyphName(int glyphId) =>
        glyphId >= 0 && glyphId < _glyphNames.Length ? _glyphNames[glyphId] : null;

    /// <summary>
    ///     Finds the glyph of a glyph name in a name-keyed program.
    /// </summary>
    /// <param name="glyphName">The glyph name; must not be null.</param>
    /// <returns>The GID, or null when the program has no glyph of that name (always null for CID-keyed programs).</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="glyphName"/> is null.</exception>
    public int? GetGlyphId(string glyphName)
    {
        ArgumentNullException.ThrowIfNull(glyphName);
        return _nameToGlyphId.TryGetValue(glyphName, out var glyphId) ? glyphId : null;
    }

    /// <summary>
    ///     Finds the glyph of a CID in a CID-keyed program.
    /// </summary>
    /// <param name="cid">The CID.</param>
    /// <returns>The GID; 0 (<c>.notdef</c>) when the charset has no glyph for the CID.</returns>
    public int GetGlyphIdForCid(int cid) => _cidToGlyphId.TryGetValue(cid, out var glyphId) ? glyphId : 0;

    /// <summary>
    ///     Gets the glyph a code selects through the built-in encoding of a name-keyed program.
    /// </summary>
    /// <param name="code">The single-byte code.</param>
    /// <returns>The GID; 0 when the code selects no glyph or there is no built-in encoding.</returns>
    public int GetBuiltInGlyphId(int code) =>
        _encodingGlyphIds is not null && code is >= 0 and < 256 ? _encodingGlyphIds[code] : 0;

    /// <summary>
    ///     Determines whether a glyph's charstring draws nothing (see <see cref="GlyphOutlineProbe.IsCharStringEmpty"/>).
    /// </summary>
    /// <param name="glyphId">The GID.</param>
    /// <returns><see langword="true"/> when the charstring is provably empty; false when it draws, cannot be told, or does not exist.</returns>
    public bool IsCharStringEmpty(int glyphId)
    {
        if (glyphId < 0 || glyphId >= GlyphCount || _charStringsOffset < 0)
        {
            return false;
        }

        var charStrings = _charStrings.Value;
        if (glyphId >= charStrings.Length)
        {
            return false;
        }

        var (offset, length) = charStrings[glyphId];
        return GlyphOutlineProbe.IsCharStringEmpty(_data.Span.Slice(offset, length));
    }

    /// <summary>
    ///     Reads the CharStrings INDEX, once.
    /// </summary>
    /// <returns>The position and length of each charstring; empty when the INDEX cannot be read.</returns>
    private (int Offset, int Length)[] ReadCharStrings()
    {
        Interlocked.Increment(ref _charStringParses);
        try
        {
            var position = _charStringsOffset;
            return ReadIndex(_data.Span, ref position);
        }
        catch (PdfFormatException)
        {
            return [];
        }
    }

    /// <summary>
    ///     Reads every structure of the program.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="warnings">Receives a description of each defect.</param>
    /// <returns>The parts, or null for a program that is not CFF version 1.</returns>
    /// <exception cref="PdfFormatException">Thrown when the header, an INDEX, or the Top DICT is malformed.</exception>
    private static Parts? ReadParts(ReadOnlySpan<byte> data, ICollection<string> warnings)
    {
        // The header states the major version and its own size
        Require(data, 0, 4);
        if (data[0] != 1)
        {
            warnings.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"The CFF font program has major version {data[0]}; only version 1 is read."));
            return null;
        }

        // The Name, Top DICT, and String INDEXes follow the header in that order
        var position = (int)data[2];
        var names = ReadIndex(data, ref position);
        var topDicts = ReadIndex(data, ref position);
        var strings = ReadIndex(data, ref position);
        if (topDicts.Length == 0)
        {
            throw new PdfFormatException("The CFF Top DICT INDEX is empty.", position) { Code = PdfErrorCodes.FontProgramInvalid };
        }

        var topDict = ReadDict(data, topDicts[0].Offset, topDicts[0].Length);
        var parts = new Parts
        {
            FontName = names.Length > 0 ? ReadString(data, names[0]) : null,
            IsCidKeyed = topDict.ContainsKey(RosOperator),
            FontMatrix = ReadFontMatrix(topDict, warnings),
            GlyphCount = ReadGlyphCount(data, topDict, warnings),
            CharStringsOffset = TryGetOffset(topDict, CharStringsOperator, data.Length, out var charStrings) ? charStrings : -1,
        };

        // The charset names (or gives the CIDs of) every glyph; the encoding exists only in name-keyed programs
        ReadCharset(data, topDict, strings, parts, warnings);
        if (!parts.IsCidKeyed)
        {
            ReadEncoding(data, topDict, strings, parts, warnings);
        }

        return parts;
    }

    /// <summary>
    ///     Reads the Top DICT's font matrix.
    /// </summary>
    /// <param name="topDict">The Top DICT.</param>
    /// <param name="warnings">Receives a warning for a malformed matrix.</param>
    /// <returns>The six numbers, or null when absent or malformed.</returns>
    private static double[]? ReadFontMatrix(Dictionary<int, double[]> topDict, ICollection<string> warnings)
    {
        if (!topDict.TryGetValue(FontMatrixOperator, out var operands))
        {
            return null;
        }

        if (operands.Length != 6 || !Array.TrueForAll(operands, double.IsFinite))
        {
            warnings.Add("The CFF FontMatrix is not six numbers; it is ignored.");
            return null;
        }

        return operands;
    }

    /// <summary>
    ///     Reads the glyph count from the count of the CharStrings INDEX.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="topDict">The Top DICT.</param>
    /// <param name="warnings">Receives a warning when the INDEX cannot be found.</param>
    /// <returns>The glyph count; 0 when unknown.</returns>
    private static int ReadGlyphCount(ReadOnlySpan<byte> data, Dictionary<int, double[]> topDict, ICollection<string> warnings)
    {
        // The whole INDEX (offset size, offsets, and data range) must be usable before its count is believed
        if (!TryGetOffset(topDict, CharStringsOperator, data.Length, out var offset))
        {
            warnings.Add("The CFF program has no readable CharStrings INDEX; its glyphs are not mapped.");
            return 0;
        }

        try
        {
            var position = offset;
            return ReadIndex(data, ref position).Length;
        }
        catch (PdfFormatException)
        {
            warnings.Add("The CFF program has no readable CharStrings INDEX; its glyphs are not mapped.");
            return 0;
        }
    }

    /// <summary>
    ///     Validates the INDEXes a CFF program must hold: the Name, Top DICT, String, and global subroutine INDEXes and a
    ///     non-empty CharStrings INDEX that the first Top DICT locates.
    /// </summary>
    /// <param name="data">The program bytes (the bare CFF data).</param>
    /// <exception cref="PdfFormatException">
    ///     Thrown when an INDEX is truncated or has invalid offsets, the Top DICT is empty or malformed, or the
    ///     CharStrings INDEX is missing or empty.
    /// </exception>
    public static void ValidateStructure(ReadOnlySpan<byte> data)
    {
        Require(data, 0, 4);
        var position = (int)data[2];
        ReadIndex(data, ref position);
        var topDicts = ReadIndex(data, ref position);
        ReadIndex(data, ref position);
        ReadIndex(data, ref position);
        if (topDicts.Length == 0)
        {
            throw new PdfFormatException("The CFF Top DICT INDEX is empty.", position) { Code = PdfErrorCodes.FontProgramInvalid };
        }

        var topDict = ReadDict(data, topDicts[0].Offset, topDicts[0].Length);
        if (!TryGetOffset(topDict, CharStringsOperator, data.Length, out var offset))
        {
            throw new PdfFormatException("The CFF program has no CharStrings INDEX.", position) { Code = PdfErrorCodes.FontProgramInvalid };
        }

        position = offset;
        if (ReadIndex(data, ref position).Length == 0)
        {
            throw new PdfFormatException("The CFF CharStrings INDEX is empty.", offset) { Code = PdfErrorCodes.FontProgramInvalid };
        }
    }

    /// <summary>
    ///     Reads the charset: the SID (or CID) of every glyph.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="topDict">The Top DICT.</param>
    /// <param name="strings">The String INDEX entries.</param>
    /// <param name="parts">Receives the charset and the glyph names.</param>
    /// <param name="warnings">Receives a warning for an unsupported or malformed charset.</param>
    private static void ReadCharset(
        ReadOnlySpan<byte> data,
        Dictionary<int, double[]> topDict,
        (int Offset, int Length)[] strings,
        Parts parts,
        ICollection<string> warnings)
    {
        if (parts.GlyphCount == 0)
        {
            return;
        }

        // Glyph 0 is always .notdef (SID 0, CID 0); the charset lists the others
        var charset = new int[parts.GlyphCount];
        var charsetId = topDict.TryGetValue(CharsetOperator, out var operands) && operands.Length > 0
            ? operands[^1]
            : IsoAdobeCharset;
        if (charsetId is IsoAdobeCharset)
        {
            for (var glyphId = 1; glyphId < charset.Length; glyphId++)
            {
                charset[glyphId] = glyphId;
            }
        }
        else if (charsetId is > IsoAdobeCharset and <= LastPredefinedCharset)
        {
            warnings.Add("The CFF program uses the predefined Expert or ExpertSubset charset, which is not supported; its glyph names are unknown.");
            return;
        }
        else if (!TryReadCustomCharset(data, charsetId, charset))
        {
            warnings.Add("The CFF charset is outside the program or of an unknown format; its glyph names are unknown.");
            return;
        }

        parts.Charset = charset;
        if (parts.IsCidKeyed)
        {
            return;
        }

        // Name every glyph and index the names, the lowest GID first
        parts.GlyphNames = new string?[charset.Length];
        for (var glyphId = 0; glyphId < charset.Length; glyphId++)
        {
            if (charset[glyphId] != Unknown && GetString(data, strings, charset[glyphId]) is { } name)
            {
                parts.GlyphNames[glyphId] = name;
                parts.NameToGlyphId.TryAdd(name, glyphId);
            }
        }
    }

    /// <summary>
    ///     Reads a custom charset in format 0, 1, or 2.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="offset">The charset's offset from the Top DICT.</param>
    /// <param name="charset">Receives the SID or CID of each glyph from GID 1.</param>
    /// <returns><see langword="false"/> when the charset lies outside the data or has an unknown format.</returns>
    private static bool TryReadCustomCharset(ReadOnlySpan<byte> data, double offset, int[] charset)
    {
        if (offset < 0 || offset >= data.Length || !double.IsInteger(offset))
        {
            return false;
        }

        var position = (int)offset;
        var format = data[position++];
        int glyphId;
        switch (format)
        {
            case 0:
                glyphId = ReadCharsetSids(data, position, charset);
                break;

            case 1:
            case 2:
                glyphId = ReadCharsetRanges(data, position, format, charset);
                break;

            default:
                return false;
        }

        // A charset cut short by the end of the data leaves its last glyphs unknown
        for (; glyphId < charset.Length; glyphId++)
        {
            charset[glyphId] = Unknown;
        }

        return true;
    }

    /// <summary>
    ///     Reads the glyph SIDs of a format 0 charset: one two-byte SID per glyph, from GID 1.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="position">The position of the first SID.</param>
    /// <param name="charset">Receives the SID of each glyph from GID 1.</param>
    /// <returns>The first GID that received no SID because the data or the glyphs ran out.</returns>
    private static int ReadCharsetSids(ReadOnlySpan<byte> data, int position, int[] charset)
    {
        var glyphId = 1;
        for (; glyphId < charset.Length && position + 2L <= data.Length; glyphId++, position += 2)
        {
            charset[glyphId] = (data[position] << 8) | data[position + 1];
        }

        return glyphId;
    }

    /// <summary>
    ///     Reads the ranges of a format 1 or 2 charset: ranges of consecutive SIDs, each a first SID and a one-byte
    ///     (format 1) or two-byte (format 2) count of further SIDs.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="position">The position of the first range.</param>
    /// <param name="format">The charset format, 1 or 2.</param>
    /// <param name="charset">Receives the SID of each glyph from GID 1.</param>
    /// <returns>The first GID that received no SID because the data or the glyphs ran out.</returns>
    private static int ReadCharsetRanges(ReadOnlySpan<byte> data, int position, int format, int[] charset)
    {
        var glyphId = 1;
        var rangeLength = format == 1 ? 3 : 4;
        while (glyphId < charset.Length && position + (long)rangeLength <= data.Length)
        {
            var first = (data[position] << 8) | data[position + 1];
            var left = format == 1 ? data[position + 2] : (data[position + 2] << 8) | data[position + 3];
            position += rangeLength;
            for (var step = 0; step <= left && glyphId < charset.Length; step++)
            {
                charset[glyphId++] = first + step;
            }
        }

        return glyphId;
    }

    /// <summary>
    ///     Reads the built-in encoding of a name-keyed program.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="topDict">The Top DICT.</param>
    /// <param name="strings">The String INDEX entries.</param>
    /// <param name="parts">Receives the encoding's glyph names and glyph IDs.</param>
    /// <param name="warnings">Receives a warning for an unsupported or malformed encoding.</param>
    private static void ReadEncoding(
        ReadOnlySpan<byte> data,
        Dictionary<int, double[]> topDict,
        (int Offset, int Length)[] strings,
        Parts parts,
        ICollection<string> warnings)
    {
        var encodingId = topDict.TryGetValue(EncodingOperator, out var operands) && operands.Length > 0
            ? operands[^1]
            : StandardEncodingId;
        var glyphIds = new int[256];
        switch (encodingId)
        {
            case StandardEncodingId:
                // The Standard encoding names codes; each name selects the glyph the charset gives it
                ReadStandardEncoding(parts, glyphIds);
                return;

            case ExpertEncodingId:
                warnings.Add("The CFF program uses the predefined Expert encoding, which is not supported; it has no built-in encoding.");
                return;

            default:
                if (!TryReadCustomEncoding(data, encodingId, strings, parts, glyphIds))
                {
                    warnings.Add("The CFF encoding is outside the program or of an unknown format; it has no built-in encoding.");
                    return;
                }

                NameEncodedCodes(parts, glyphIds);
                return;
        }
    }

    /// <summary>
    ///     Builds the built-in encoding of a program that uses the Standard encoding.
    /// </summary>
    /// <param name="parts">The parsed program; receives the encoding's glyph names and glyph IDs.</param>
    /// <param name="glyphIds">Receives the GID of each code, 0 when the charset has no glyph of the code's name.</param>
    private static void ReadStandardEncoding(Parts parts, int[] glyphIds)
    {
        parts.EncodingNames = new string?[256];
        for (var code = 0; code < 256; code++)
        {
            var name = StandardEncodings.Standard.GetGlyphName(code);
            parts.EncodingNames[code] = name;
            glyphIds[code] = name is not null && FindGlyph(parts, name) is { } glyphId ? glyphId : 0;
        }

        parts.EncodingGlyphIds = glyphIds;
    }

    /// <summary>
    ///     Completes the built-in encoding of a program with a custom encoding by naming each code after the glyph it
    ///     selects, where a supplement has not named it already.
    /// </summary>
    /// <param name="parts">The parsed program; receives the encoding's glyph names and glyph IDs.</param>
    /// <param name="glyphIds">The GID of each code.</param>
    private static void NameEncodedCodes(Parts parts, int[] glyphIds)
    {
        parts.EncodingGlyphIds = glyphIds;
        parts.EncodingNames ??= new string?[256];
        for (var code = 0; code < 256; code++)
        {
            parts.EncodingNames[code] ??= glyphIds[code] > 0 && glyphIds[code] < parts.GlyphNames.Length
                ? parts.GlyphNames[glyphIds[code]]
                : null;
        }
    }

    /// <summary>
    ///     Reads a custom encoding in format 0 or 1, with its supplements.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="offset">The encoding's offset from the Top DICT.</param>
    /// <param name="strings">The String INDEX entries, for supplement names.</param>
    /// <param name="parts">The parsed program; receives the names of supplement codes.</param>
    /// <param name="glyphIds">Receives the GID of each code.</param>
    /// <returns><see langword="false"/> when the encoding lies outside the data or has an unknown format.</returns>
    private static bool TryReadCustomEncoding(
        ReadOnlySpan<byte> data,
        double offset,
        (int Offset, int Length)[] strings,
        Parts parts,
        int[] glyphIds)
    {
        if (offset < 0 || offset + 2 > data.Length || !double.IsInteger(offset))
        {
            return false;
        }

        // The format byte's high bit announces supplements; its low bits select format 0 or 1
        var position = (int)offset;
        var format = data[position++];
        var count = data[position++];
        var glyphId = 1;
        switch (format & ~SupplementsFlag)
        {
            case 0:
                // One code per glyph, from GID 1
                for (var index = 0; index < count && position < data.Length; index++, glyphId++)
                {
                    SetCode(glyphIds, data[position++], glyphId, parts.GlyphCount);
                }

                break;

            case 1:
                // Ranges of consecutive codes for consecutive glyphs: first code and a count of further codes
                for (var index = 0; index < count && position + 2L <= data.Length; index++, position += 2)
                {
                    for (var step = 0; step <= data[position + 1]; step++, glyphId++)
                    {
                        SetCode(glyphIds, data[position] + step, glyphId, parts.GlyphCount);
                    }
                }

                break;

            default:
                return false;
        }

        if ((format & SupplementsFlag) != 0)
        {
            ReadSupplements(data, position, strings, parts, glyphIds);
        }

        return true;
    }

    /// <summary>
    ///     Reads the supplements of a custom encoding: further codes for glyphs given by SID.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="position">The position of the supplement count.</param>
    /// <param name="strings">The String INDEX entries.</param>
    /// <param name="parts">The parsed program; receives the names of supplement codes.</param>
    /// <param name="glyphIds">Receives the GID of each supplement code.</param>
    private static void ReadSupplements(
        ReadOnlySpan<byte> data,
        int position,
        (int Offset, int Length)[] strings,
        Parts parts,
        int[] glyphIds)
    {
        if (position >= data.Length)
        {
            return;
        }

        // Each supplement is a code and the SID of the glyph it selects
        var count = data[position++];
        for (var index = 0; index < count && position + 3L <= data.Length; index++, position += 3)
        {
            var code = data[position];
            var sid = (data[position + 1] << 8) | data[position + 2];
            if (GetString(data, strings, sid) is not { } name)
            {
                continue;
            }

            parts.EncodingNames ??= new string?[256];
            parts.EncodingNames[code] = name;
            glyphIds[code] = FindGlyph(parts, name) ?? 0;
        }
    }

    /// <summary>
    ///     Records the glyph of a code, ignoring codes beyond 255 and glyphs beyond the glyph count.
    /// </summary>
    /// <param name="glyphIds">The GID of each code.</param>
    /// <param name="code">The code.</param>
    /// <param name="glyphId">The GID.</param>
    /// <param name="glyphCount">The glyph count.</param>
    private static void SetCode(int[] glyphIds, int code, int glyphId, int glyphCount)
    {
        if (code < 256 && glyphId < glyphCount)
        {
            glyphIds[code] = glyphId;
        }
    }

    /// <summary>
    ///     Finds the lowest GID of a glyph name in the parsed charset.
    /// </summary>
    /// <param name="parts">The parsed program.</param>
    /// <param name="name">The glyph name.</param>
    /// <returns>The GID, or null when no glyph has the name.</returns>
    private static int? FindGlyph(Parts parts, string name) =>
        parts.NameToGlyphId.TryGetValue(name, out var glyphId) ? glyphId : null;

    /// <summary>
    ///     Gets the string of a SID: a standard string, or an entry of the String INDEX.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="strings">The String INDEX entries.</param>
    /// <param name="sid">The SID.</param>
    /// <returns>The string, or null when the SID is unknown or beyond the String INDEX.</returns>
    private static string? GetString(ReadOnlySpan<byte> data, (int Offset, int Length)[] strings, int sid)
    {
        if (sid < CffStandardStrings.Count)
        {
            return CffStandardStrings.Get(sid);
        }

        var index = sid - CffStandardStrings.Count;
        return index < strings.Length ? ReadString(data, strings[index]) : null;
    }

    /// <summary>
    ///     Reads an INDEX entry as a string.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="entry">The entry, known to lie inside the data.</param>
    /// <returns>The entry's first 255 bytes read as ISO 8859-1.</returns>
    private static string ReadString(ReadOnlySpan<byte> data, (int Offset, int Length) entry) =>
        Encoding.Latin1.GetString(data.Slice(entry.Offset, Math.Min(entry.Length, MaxNameLength)));

    /// <summary>
    ///     Gets the last operand of a DICT operator as an offset inside the data.
    /// </summary>
    /// <param name="dict">The DICT.</param>
    /// <param name="key">The operator key.</param>
    /// <param name="length">The data length.</param>
    /// <param name="offset">The offset.</param>
    /// <returns><see langword="true"/> when the operator is present with an integer offset inside the data.</returns>
    private static bool TryGetOffset(Dictionary<int, double[]> dict, int key, int length, out int offset)
    {
        offset = 0;
        if (!dict.TryGetValue(key, out var operands) || operands.Length == 0)
        {
            return false;
        }

        var value = operands[^1];
        if (value < 0 || value >= length || !double.IsInteger(value))
        {
            return false;
        }

        offset = (int)value;
        return true;
    }

    /// <summary>
    ///     Reads an INDEX and advances past it.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="position">The INDEX position; advanced past the INDEX.</param>
    /// <returns>The position and length of each entry, all inside the data.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the INDEX is truncated, its offset size is not 1 to 4, or its offsets decrease or leave the data.
    /// </exception>
    internal static (int Offset, int Length)[] ReadIndex(ReadOnlySpan<byte> data, ref int position)
    {
        // An empty INDEX is only its two-byte count
        Require(data, position, 2);
        var count = (data[position] << 8) | data[position + 1];
        position += 2;
        if (count == 0)
        {
            return [];
        }

        Require(data, position, 1);
        var offsetSize = data[position++];
        if (offsetSize is < 1 or > 4)
        {
            throw new PdfFormatException("A CFF INDEX has an offset size other than 1 to 4.", position - 1) { Code = PdfErrorCodes.FontProgramInvalid };
        }

        // The count + 1 offsets are relative to the byte before the entry data
        Require(data, position, (count + 1L) * offsetSize);
        var dataStart = position + (count + 1L) * offsetSize - 1;
        var entries = new (int Offset, int Length)[count];
        var previous = ReadOffset(data, position, offsetSize);
        for (var index = 0; index < count; index++)
        {
            var next = ReadOffset(data, position + (index + 1) * offsetSize, offsetSize);
            if (previous < 1 || next < previous || dataStart + next > data.Length)
            {
                throw new PdfFormatException("A CFF INDEX has offsets that decrease or leave the data.", position) { Code = PdfErrorCodes.FontProgramInvalid };
            }

            entries[index] = ((int)(dataStart + previous), (int)(next - previous));
            previous = next;
        }

        position = (int)(dataStart + previous);
        return entries;
    }

    /// <summary>
    ///     Reads a big-endian offset of one to four bytes.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="position">The offset's position, known to be inside the data.</param>
    /// <param name="size">The offset size, 1 to 4.</param>
    /// <returns>The offset.</returns>
    private static long ReadOffset(ReadOnlySpan<byte> data, int position, int size)
    {
        long value = 0;
        for (var index = 0; index < size; index++)
        {
            value = (value << 8) | data[position + index];
        }

        return value;
    }

    /// <summary>
    ///     Reads a DICT into its operators and operands.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="offset">The DICT position, inside the data.</param>
    /// <param name="length">The DICT length, inside the data.</param>
    /// <returns>The operands of each operator (escaped operators keyed 1200 plus their second byte); the last wins.</returns>
    /// <exception cref="PdfFormatException">Thrown for a truncated operand or operator or a reserved byte.</exception>
    internal static Dictionary<int, double[]> ReadDict(ReadOnlySpan<byte> data, int offset, int length)
    {
        var dict = new Dictionary<int, double[]>();
        var operands = new List<double>();
        var position = offset;
        var end = offset + length;
        while (position < end)
        {
            // Bytes 0 to 21 are operators; the others start operands
            if (data[position] <= 21)
            {
                int key = data[position++];
                if (key == 12)
                {
                    Require(end, position, 1);
                    key = 1200 + data[position++];
                }

                dict[key] = [.. operands];
                operands.Clear();
                continue;
            }

            var operand = ReadOperand(data, ref position, end);
            if (operands.Count < MaxDictOperands)
            {
                operands.Add(operand);
            }
        }

        return dict;
    }

    /// <summary>
    ///     Reads one DICT operand: an integer in one of its encodings, or a real number.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="position">The operand position; advanced past the operand.</param>
    /// <param name="end">The end of the DICT.</param>
    /// <returns>The operand's value; NaN for a real number that does not parse.</returns>
    /// <exception cref="PdfFormatException">Thrown for a truncated operand or a reserved byte.</exception>
    private static double ReadOperand(ReadOnlySpan<byte> data, ref int position, int end)
    {
        var first = data[position];
        switch (first)
        {
            case 28:
                Require(end, position, 3);
                position += 3;
                return (short)((data[position - 2] << 8) | data[position - 1]);

            case 29:
                Require(end, position, 5);
                position += 5;
                return (data[position - 4] << 24) | (data[position - 3] << 16) | (data[position - 2] << 8) | data[position - 1];

            case 30:
                return ReadReal(data, ref position, end);

            case >= 32 and <= 246:
                position++;
                return first - 139;

            case >= 247 and <= 250:
                Require(end, position, 2);
                position += 2;
                return ((first - 247) * 256.0) + data[position - 1] + 108;

            case >= 251 and <= 254:
                Require(end, position, 2);
                position += 2;
                return (-(first - 251) * 256.0) - data[position - 1] - 108;

            default:
                throw new PdfFormatException(
                    string.Create(CultureInfo.InvariantCulture, $"A CFF DICT holds the reserved byte {first}."),
                    position)
                {
                    Code = PdfErrorCodes.FontProgramInvalid,
                };
        }
    }

    /// <summary>
    ///     Reads a real number operand: nibbles for digits, the decimal point, exponents, and the minus sign.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="position">The position of the operand's first byte (30); advanced past the operand.</param>
    /// <param name="end">The end of the DICT.</param>
    /// <returns>The value; NaN when the nibbles do not form a finite number.</returns>
    private static double ReadReal(ReadOnlySpan<byte> data, ref int position, int end)
    {
        var text = new StringBuilder();
        position++;
        while (position < end)
        {
            var value = data[position++];
            ReadOnlySpan<int> nibbles = [value >> 4, value & 0x0F];
            foreach (var nibble in nibbles)
            {
                if (nibble == 0x0F)
                {
                    return ParseReal(text.ToString());
                }

                text.Append(RealNibbles[nibble]);
            }
        }

        return double.NaN;
    }

    /// <summary>
    ///     Parses the text a real number's nibbles spell.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The value; NaN when the text is not a finite number.</returns>
    private static double ParseReal(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? value
            : double.NaN;

    /// <summary>
    ///     Checks that a range lies inside the data.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="position">The range start.</param>
    /// <param name="count">The range length.</param>
    /// <exception cref="PdfFormatException">Thrown when the range leaves the data.</exception>
    private static void Require(ReadOnlySpan<byte> data, long position, long count) => Require(data.Length, position, count);

    /// <summary>
    ///     Checks that a range ends at or before a limit.
    /// </summary>
    /// <param name="end">The limit.</param>
    /// <param name="position">The range start.</param>
    /// <param name="count">The range length.</param>
    /// <exception cref="PdfFormatException">Thrown when the range passes the limit.</exception>
    private static void Require(int end, long position, long count)
    {
        if (position < 0 || position + count > end)
        {
            throw new PdfFormatException("The CFF data is truncated.", Math.Max(0, position)) { Code = PdfErrorCodes.FontProgramInvalid };
        }
    }

    /// <summary>
    ///     The parts of a program as they are read.
    /// </summary>
    private sealed class Parts
    {
        /// <summary>
        ///     Gets or sets the font name.
        /// </summary>
        public string? FontName { get; init; }

        /// <summary>
        ///     Gets or sets a value indicating whether the program is CID-keyed.
        /// </summary>
        public bool IsCidKeyed { get; init; }

        /// <summary>
        ///     Gets or sets the font matrix numbers.
        /// </summary>
        public double[]? FontMatrix { get; init; }

        /// <summary>
        ///     Gets or sets the glyph count.
        /// </summary>
        public int GlyphCount { get; init; }

        /// <summary>
        ///     Gets the position of the CharStrings INDEX, or -1 when the Top DICT gives none.
        /// </summary>
        public int CharStringsOffset { get; init; } = -1;

        /// <summary>
        ///     Gets or sets the SID or CID of each glyph; empty until the charset is read.
        /// </summary>
        public int[] Charset { get; set; } = [];

        /// <summary>
        ///     Gets or sets the glyph name of each glyph; empty for CID-keyed programs and unread charsets.
        /// </summary>
        public string?[] GlyphNames { get; set; } = [];

        /// <summary>
        ///     Gets the GID of each glyph name, the lowest GID for a repeated name; empty for CID-keyed programs.
        /// </summary>
        public Dictionary<string, int> NameToGlyphId { get; } = new(StringComparer.Ordinal);

        /// <summary>
        ///     Gets or sets the glyph name of each code of the built-in encoding, or null.
        /// </summary>
        public string?[]? EncodingNames { get; set; }

        /// <summary>
        ///     Gets or sets the GID of each code of the built-in encoding, or null.
        /// </summary>
        public int[]? EncodingGlyphIds { get; set; }
    }
}
