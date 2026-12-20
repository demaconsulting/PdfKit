using System.Text;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     The glyph names of the <c>post</c> table of a TrueType or OpenType font program: format 1.0 (the 258 standard
///     Macintosh glyph names) and format 2.0 (indices into the standard names, then names stored in the table).
/// </summary>
/// <remarks>
///     <para>
///         Used for the glyphs of the fonts of existing documents: a simple TrueType font without a usable
///         <c>/Encoding</c> still names its glyphs in its <c>post</c> table, and a name gives the glyph's Unicode text
///         through the Adobe Glyph List (<see cref="GlyphNames.ToUnicode"/>). Format 3.0 (no names), the deprecated
///         format 2.5, and unknown versions have no names, so no instance is read for them.
///     </para>
///     <para>
///         Reading is lenient and bounded by the table: names that run past its end, and glyphs beyond the table's
///         glyph count, have no name; at most 65,535 glyphs are read. The instance is immutable and safe for
///         concurrent use.
///     </para>
/// </remarks>
internal sealed class SfntPostNames
{
    /// <summary>
    ///     The number of standard Macintosh glyph names, which glyph name indices below 258 select.
    /// </summary>
    public const int MacintoshGlyphCount = 258;

    /// <summary>
    ///     The length of the <c>post</c> table header, which every version has.
    /// </summary>
    private const int HeaderLength = 32;

    /// <summary>
    ///     The version 1.0 header value (16.16 fixed point).
    /// </summary>
    private const uint Version1 = 0x00010000;

    /// <summary>
    ///     The version 2.0 header value (16.16 fixed point).
    /// </summary>
    private const uint Version2 = 0x00020000;

    /// <summary>
    ///     The standard Macintosh glyph names in glyph name index order (the Apple TrueType Reference Manual's
    ///     "Macintosh standard order", 258 names).
    /// </summary>
    private static readonly string[] MacintoshNames =
    [
        ".notdef", ".null", "nonmarkingreturn", "space", "exclam", "quotedbl", "numbersign", "dollar", "percent",
        "ampersand", "quotesingle", "parenleft", "parenright", "asterisk", "plus", "comma", "hyphen", "period",
        "slash", "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "colon", "semicolon",
        "less", "equal", "greater", "question", "at", "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M",
        "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z", "bracketleft", "backslash", "bracketright",
        "asciicircum", "underscore", "grave", "a", "b", "c", "d", "e", "f", "g", "h", "i", "j", "k", "l", "m", "n",
        "o", "p", "q", "r", "s", "t", "u", "v", "w", "x", "y", "z", "braceleft", "bar", "braceright", "asciitilde",
        "Adieresis", "Aring", "Ccedilla", "Eacute", "Ntilde", "Odieresis", "Udieresis", "aacute", "agrave",
        "acircumflex", "adieresis", "atilde", "aring", "ccedilla", "eacute", "egrave", "ecircumflex", "edieresis",
        "iacute", "igrave", "icircumflex", "idieresis", "ntilde", "oacute", "ograve", "ocircumflex", "odieresis",
        "otilde", "uacute", "ugrave", "ucircumflex", "udieresis", "dagger", "degree", "cent", "sterling", "section",
        "bullet", "paragraph", "germandbls", "registered", "copyright", "trademark", "acute", "dieresis", "notequal",
        "AE", "Oslash", "infinity", "plusminus", "lessequal", "greaterequal", "yen", "mu", "partialdiff", "summation",
        "product", "pi", "integral", "ordfeminine", "ordmasculine", "Omega", "ae", "oslash", "questiondown",
        "exclamdown", "logicalnot", "radical", "florin", "approxequal", "Delta", "guillemotleft", "guillemotright",
        "ellipsis", "nonbreakingspace", "Agrave", "Atilde", "Otilde", "OE", "oe", "endash", "emdash", "quotedblleft",
        "quotedblright", "quoteleft", "quoteright", "divide", "lozenge", "ydieresis", "Ydieresis", "fraction",
        "currency", "guilsinglleft", "guilsinglright", "fi", "fl", "daggerdbl", "periodcentered", "quotesinglbase",
        "quotedblbase", "perthousand", "Acircumflex", "Ecircumflex", "Aacute", "Edieresis", "Egrave", "Iacute",
        "Icircumflex", "Idieresis", "Igrave", "Oacute", "Ocircumflex", "apple", "Ograve", "Uacute", "Ucircumflex",
        "Ugrave", "dotlessi", "circumflex", "tilde", "macron", "breve", "dotaccent", "ring", "cedilla", "hungarumlaut",
        "ogonek", "caron", "Lslash", "lslash", "Scaron", "scaron", "Zcaron", "zcaron", "brokenbar", "Eth", "eth",
        "Yacute", "yacute", "Thorn", "thorn", "minus", "multiply", "onesuperior", "twosuperior", "threesuperior",
        "onehalf", "onequarter", "threequarters", "franc", "Gbreve", "gbreve", "Idotaccent", "Scedilla", "scedilla",
        "Cacute", "cacute", "Ccaron", "ccaron", "dcroat",
    ];

    /// <summary>
    ///     The glyph name index of each glyph (format 2.0), or null for format 1.0, where the glyph ID is the index.
    /// </summary>
    private readonly ushort[]? _indices;

    /// <summary>
    ///     The names stored in the table (format 2.0), for the indices from 258 on; empty for format 1.0.
    /// </summary>
    private readonly string[] _storedNames;

    /// <summary>
    ///     Initializes a new instance of the <see cref="SfntPostNames"/> class.
    /// </summary>
    /// <param name="indices">The glyph name index of each glyph, or null for format 1.0.</param>
    /// <param name="storedNames">The names stored in the table.</param>
    private SfntPostNames(ushort[]? indices, string[] storedNames)
    {
        _indices = indices;
        _storedNames = storedNames;
    }

    /// <summary>
    ///     Gets the standard Macintosh glyph name of an index.
    /// </summary>
    /// <param name="index">The glyph name index, from 0 to 257.</param>
    /// <returns>The name, or null when the index is outside the 258 standard names.</returns>
    public static string? GetMacintoshName(int index) =>
        (uint)index < MacintoshGlyphCount ? MacintoshNames[index] : null;

    /// <summary>
    ///     Reads the glyph names of a <c>post</c> table.
    /// </summary>
    /// <param name="data">The font data; must not be null.</param>
    /// <param name="table">The position of the <c>post</c> table, inside the data.</param>
    /// <returns>
    ///     The names of a version 1.0 or 2.0 table; null for other versions, a table shorter than its header, and a
    ///     version 2.0 table too short for its glyph count.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    public static SfntPostNames? Read(byte[] data, SfntTable table)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (table.Length < HeaderLength || (long)table.Offset + table.Length > data.Length)
        {
            return null;
        }

        var post = data.AsSpan(table.Offset, table.Length);
        var version = SfntReader.ReadUInt32(post, 0);
        if (version == Version1)
        {
            return new SfntPostNames(null, []);
        }

        return version == Version2 ? ReadVersion2(post) : null;
    }

    /// <summary>
    ///     Gets the name of a glyph.
    /// </summary>
    /// <param name="glyphId">The glyph ID.</param>
    /// <returns>
    ///     The name; null when the glyph has none (an index with no or an empty stored name, or a glyph beyond the
    ///     table).
    /// </returns>
    public string? GetName(int glyphId)
    {
        if (glyphId < 0)
        {
            return null;
        }

        if (_indices is null)
        {
            return GetMacintoshName(glyphId);
        }

        if (glyphId >= _indices.Length)
        {
            return null;
        }

        var index = _indices[glyphId];
        if (index < MacintoshGlyphCount)
        {
            return MacintoshNames[index];
        }

        var stored = index - MacintoshGlyphCount;
        return stored < _storedNames.Length && _storedNames[stored].Length > 0 ? _storedNames[stored] : null;
    }

    /// <summary>
    ///     Reads a version 2.0 table: the glyph count, the glyph name index of each glyph, and the Pascal strings that
    ///     follow.
    /// </summary>
    /// <param name="post">The table.</param>
    /// <returns>The names; null when the table is too short for its glyph count.</returns>
    private static SfntPostNames? ReadVersion2(ReadOnlySpan<byte> post)
    {
        // The glyph count and the index array must fit
        if (post.Length < HeaderLength + 2)
        {
            return null;
        }

        var glyphCount = SfntReader.ReadUInt16(post, HeaderLength);
        var indicesEnd = HeaderLength + 2 + 2 * glyphCount;
        if (indicesEnd > post.Length)
        {
            return null;
        }

        var indices = new ushort[glyphCount];
        var highest = -1;
        for (var glyph = 0; glyph < glyphCount; glyph++)
        {
            indices[glyph] = SfntReader.ReadUInt16(post, HeaderLength + 2 + 2 * glyph);
            highest = Math.Max(highest, indices[glyph] - MacintoshGlyphCount);
        }

        // The stored names are Pascal strings (a length byte, then that many characters) up to the end of the table;
        // a name cut off by the end of the table ends the list. Names no glyph uses are not decoded
        var names = new List<string>();
        var position = indicesEnd;
        while (position < post.Length && names.Count <= highest)
        {
            var length = post[position];
            if (position + 1 + length > post.Length)
            {
                break;
            }

            names.Add(Encoding.Latin1.GetString(post.Slice(position + 1, length)));
            position += 1 + length;
        }

        return new SfntPostNames(indices, [.. names]);
    }
}
