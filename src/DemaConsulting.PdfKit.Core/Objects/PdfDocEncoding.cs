using System.Text;

namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     Decodes PDFDocEncoding, the single-byte encoding of PDF text strings that have no byte order mark.
/// </summary>
/// <remarks>
///     PDFDocEncoding (ISO 32000-2 Annex D.2 and D.3) matches ISO Latin-1 except in three ranges:
///     <c>0x18</c>–<c>0x1F</c> hold spacing diacritics, <c>0x80</c>–<c>0x9F</c> hold typographic symbols, and
///     <c>0xA0</c> is the euro sign. The codes <c>0x7F</c>, <c>0x9F</c>, and <c>0xAD</c> are undefined and
///     decode to U+FFFD. Control codes <c>0x00</c>–<c>0x17</c> keep their own values so that tab, line feed,
///     and carriage return survive. The class is stateless and thread-safe.
/// </remarks>
internal static class PdfDocEncoding
{
    /// <summary>
    ///     The character for codes that PDFDocEncoding leaves undefined: the Unicode replacement character.
    /// </summary>
    private static readonly char Undefined = (char)Rune.ReplacementChar.Value;

    /// <summary>
    ///     The characters for codes <c>0x18</c>–<c>0x1F</c>: breve, caron, circumflex, dot above, double
    ///     acute, ogonek, ring, and small tilde.
    /// </summary>
    private static readonly char[] Diacritics =
    [
        '\u02D8', '\u02C7', '\u02C6', '\u02D9', '\u02DD', '\u02DB', '\u02DA', '\u02DC',
    ];

    /// <summary>
    ///     The characters for codes <c>0x80</c>–<c>0xA0</c>, in code order.
    /// </summary>
    private static readonly char[] Symbols =
    [
        '\u2022', '\u2020', '\u2021', '\u2026', '\u2014', '\u2013', '\u0192', '\u2044', // 0x80-0x87
        '\u2039', '\u203A', '\u2212', '\u2030', '\u201E', '\u201C', '\u201D', '\u2018', // 0x88-0x8F
        '\u2019', '\u201A', '\u2122', '\uFB01', '\uFB02', '\u0141', '\u0152', '\u0160', // 0x90-0x97
        '\u0178', '\u017D', '\u0131', '\u0142', '\u0153', '\u0161', '\u017E', Undefined, // 0x98-0x9F
        '\u20AC', // 0xA0
    ];

    /// <summary>
    ///     Decodes PDFDocEncoding bytes to text.
    /// </summary>
    /// <param name="bytes">The encoded bytes; may be empty.</param>
    /// <returns>The decoded text, one character per byte.</returns>
    public static string Decode(ReadOnlySpan<byte> bytes)
    {
        // One byte always decodes to one UTF-16 character; small strings decode on the stack
        const int stackLimit = 256;
        var chars = bytes.Length <= stackLimit ? stackalloc char[bytes.Length] : new char[bytes.Length];
        for (var i = 0; i < bytes.Length; i++)
        {
            chars[i] = DecodeByte(bytes[i]);
        }

        return new string(chars);
    }

    /// <summary>
    ///     Decodes one PDFDocEncoding byte.
    /// </summary>
    /// <param name="value">The byte.</param>
    /// <returns>The character the byte stands for, or U+FFFD for an undefined code.</returns>
    private static char DecodeByte(byte value) => value switch
    {
        >= 0x18 and <= 0x1F => Diacritics[value - 0x18],
        0x7F or 0xAD => Undefined,
        >= 0x80 and <= 0xA0 => Symbols[value - 0x80],
        _ => (char)value,
    };
}
