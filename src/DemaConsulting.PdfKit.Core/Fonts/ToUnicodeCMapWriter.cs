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
///         written as surrogate pairs and ligatures as several characters.
///     </para>
///     <para>
///         The output is ASCII with LF line endings and depends only on the map, so the same map always produces the
///         same bytes. An empty map produces a CMap without mappings. The class is stateless and thread-safe.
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
    /// <param name="map">
    ///     The text of each code: codes 0 to 65535 (glyph IDs for an Identity-H font), each with a non-empty text of
    ///     at most <see cref="MaxTextLength"/> UTF-16 code units. Must not be null.
    /// </param>
    /// <returns>The CMap stream data as ASCII bytes.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="map"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a code is outside 0 to 65535.</exception>
    /// <exception cref="ArgumentException">Thrown when a text is null, empty, or longer than 256 code units.</exception>
    public static byte[] Write(IReadOnlyDictionary<int, string> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        // Validate every entry before writing, then sort by code for a deterministic output
        foreach (var (code, text) in map)
        {
            if (code is < 0 or > ushort.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(map), code, "A ToUnicode code must be between 0 and 65535.");
            }

            if (string.IsNullOrEmpty(text) || text.Length > MaxTextLength)
            {
                throw new ArgumentException(
                    $"The text of a ToUnicode code must have 1 to {MaxTextLength} UTF-16 code units.", nameof(map));
            }
        }

        var entries = map.OrderBy(entry => entry.Key).ToList();

        // Write the header, the bfchar blocks, and the trailer
        var builder = new StringBuilder(Header);
        for (var start = 0; start < entries.Count; start += MaxBlockEntries)
        {
            var block = entries.Skip(start).Take(MaxBlockEntries).ToList();
            builder.Append(CultureInfo.InvariantCulture, $"{block.Count} beginbfchar\n");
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
}
