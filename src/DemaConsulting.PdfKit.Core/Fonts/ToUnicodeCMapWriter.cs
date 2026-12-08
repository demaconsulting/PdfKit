using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Writes ToUnicode CMaps that map the two-byte codes of a composite font back to the Unicode text they show.
/// </summary>
/// <remarks>
///     <para>
///         Text drawn with an embedded font is written as glyph IDs, which carry no meaning for text extraction,
///         search, or copy and paste. A ToUnicode CMap (ISO 32000-2 §9.10.3, Adobe Technical Note 5411) gives each
///         code its text. The writer produces the standard form that readers expect: the <c>Adobe-Identity-UCS</c>
///         CMap with a two-byte codespace <c>&lt;0000&gt; &lt;FFFF&gt;</c>, and one <c>bfchar</c> entry per code in
///         ascending code order, in blocks of at most 100 entries (the PostScript limit for one block). Each
///         destination is the UTF-16BE encoding of the text, so characters beyond the Basic Multilingual Plane are
///         written as surrogate pairs and ligatures as several characters. Codes that show no text of their own (the
///         other glyphs of a multi-glyph cluster) can be given an empty destination, so readers extract nothing for
///         them instead of an arbitrary character.
///     </para>
///     <para>
///         The output is ASCII with LF line endings and depends only on the entries, so the same entries always
///         produce the same bytes. No entries produce a CMap without mappings. The class is stateless and
///         thread-safe.
///     </para>
/// </remarks>
internal static class ToUnicodeCMapWriter
{
    /// <summary>
    ///     The maximum number of entries in one <c>bfchar</c> block.
    /// </summary>
    public const int MaxBlockEntries = 100;

    /// <summary>
    ///     The maximum length of a destination text in UTF-16 code units (512 bytes, the CMap string limit).
    /// </summary>
    public const int MaxTextLength = 256;

    /// <summary>
    ///     The lines that start every ToUnicode CMap, up to and including the codespace range.
    /// </summary>
    private const string Header =
        "/CIDInit /ProcSet findresource begin\n" +
        "12 dict begin\n" +
        "begincmap\n" +
        "/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n" +
        "/CMapName /Adobe-Identity-UCS def\n" +
        "/CMapType 2 def\n" +
        "1 begincodespacerange\n" +
        "<0000> <FFFF>\n" +
        "endcodespacerange\n";

    /// <summary>
    ///     The lines that end every ToUnicode CMap.
    /// </summary>
    private const string Trailer =
        "endcmap\n" +
        "CMapName currentdict /CMap defineresource pop\n" +
        "end\n" +
        "end\n";

    /// <summary>
    ///     Writes a ToUnicode CMap.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The codes of <paramref name="map"/> are written with their text. The codes of
    ///         <paramref name="emptyCodes"/> are written with an empty destination (<c>&lt;code&gt; &lt;&gt;</c>), which
    ///         states that the code shows no text of its own, such as the second glyph of a cluster whose text the first
    ///         glyph already carries. Without an entry, readers extract such a code as an arbitrary character (often the
    ///         glyph ID taken as a character); with the empty destination they extract nothing for it.
    ///     </para>
    ///     <para>
    ///         Both kinds of entries are merged and written in ascending code order, in blocks of at most
    ///         <see cref="MaxBlockEntries"/> entries.
    ///     </para>
    /// </remarks>
    /// <param name="map">
    ///     The text of each code: codes 0 to 65535 (glyph IDs for an Identity-H font), each with a non-empty text of
    ///     at most <see cref="MaxTextLength"/> UTF-16 code units. Must not be null.
    /// </param>
    /// <param name="emptyCodes">
    ///     The codes to map to no text, each from 0 to 65535 and not a key of <paramref name="map"/>; a code listed
    ///     more than once is written once. <see langword="null"/> or empty writes none.
    /// </param>
    /// <returns>The CMap stream data as ASCII bytes.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="map"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when a code of <paramref name="map"/> or <paramref name="emptyCodes"/> is outside 0 to 65535.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when a text is null, empty, or longer than 256 code units, or when a code of
    ///     <paramref name="emptyCodes"/> is also a key of <paramref name="map"/>.
    /// </exception>
    public static byte[] Write(IReadOnlyDictionary<int, string> map, IReadOnlyCollection<int>? emptyCodes = null)
    {
        ArgumentNullException.ThrowIfNull(map);

        // Validate every entry before writing, collecting the entries sorted by code for a deterministic output
        var entries = new SortedDictionary<int, string>();
        foreach (var (code, text) in map)
        {
            ValidateCode(code, nameof(map));
            if (string.IsNullOrEmpty(text) || text.Length > MaxTextLength)
            {
                throw new ArgumentException(
                    $"The text of a ToUnicode code must have 1 to {MaxTextLength} UTF-16 code units.", nameof(map));
            }

            entries[code] = text;
        }

        // Merge the codes without text, which must not also have a text
        foreach (var code in emptyCodes ?? [])
        {
            ValidateCode(code, nameof(emptyCodes));
            if (map.ContainsKey(code))
            {
                throw new ArgumentException(
                    $"The ToUnicode code {code} cannot have both a text and no text.", nameof(emptyCodes));
            }

            entries[code] = string.Empty;
        }

        // Write the header, the bfchar blocks, and the trailer
        var builder = new StringBuilder(Header);
        foreach (var block in entries.Chunk(MaxBlockEntries))
        {
            builder.Append(CultureInfo.InvariantCulture, $"{block.Length} beginbfchar\n");
            foreach (var (code, text) in block)
            {
                builder.Append(CultureInfo.InvariantCulture, $"<{code:X4}> <");
                foreach (var unit in text)
                {
                    builder.Append(CultureInfo.InvariantCulture, $"{(int)unit:X4}");
                }

                builder.Append(">\n");
            }

            builder.Append("endbfchar\n");
        }

        builder.Append(Trailer);
        return Encoding.ASCII.GetBytes(builder.ToString());
    }

    /// <summary>
    ///     Checks that a code fits the two-byte codespace.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="parameterName">The name of the parameter the code came from, for the exception.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the code is outside 0 to 65535.</exception>
    private static void ValidateCode(int code, string parameterName)
    {
        if (code is < 0 or > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(parameterName, code, "A ToUnicode code must be between 0 and 65535.");
        }
    }
}
