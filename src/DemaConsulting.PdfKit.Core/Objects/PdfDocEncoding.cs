using System.Text;

namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     Decodes and encodes PDFDocEncoding, the single-byte encoding of PDF text strings that have no byte order
///     mark.
/// </summary>
/// <remarks>
///     PDFDocEncoding (ISO 32000-2 Annex D.2 and D.3) matches ISO Latin-1 except in three ranges:
///     <c>0x18</c>–<c>0x1F</c> hold spacing diacritics, <c>0x80</c>–<c>0x9F</c> hold typographic symbols, and
///     <c>0xA0</c> is the euro sign. The codes <c>0x7F</c>, <c>0x9F</c>, and <c>0xAD</c> are undefined and
///     decode to U+FFFD. Control codes <c>0x00</c>–<c>0x17</c> keep their own values so that tab, line feed,
///     and carriage return survive. Encoding is the exact inverse of decoding: a character is encodable only
///     when some defined code decodes to it. The class is stateless and thread-safe.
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
    ///     The byte for each character that PDFDocEncoding can represent, built once from the decoding table.
    /// </summary>
    /// <remarks>
    ///     Built by decoding every defined code, so encoding can never disagree with decoding. Only read after
    ///     construction, so concurrent lookups are safe.
    /// </remarks>
    private static readonly Dictionary<char, byte> EncodeTable = CreateEncodeTable();

    /// <summary>
    ///     Encodes text as PDFDocEncoding bytes when every character can be represented.
    /// </summary>
    /// <remarks>
    ///     Used to write text strings in their most compact and widely readable form; a caller falls back to
    ///     UTF-16BE when this method returns <see langword="false"/>. The method has no side effects.
    /// </remarks>
    /// <param name="text">The text to encode; must not be null; may be empty.</param>
    /// <param name="bytes">The encoded bytes, one per character, when the method succeeds; otherwise empty.</param>
    /// <returns>
    ///     <see langword="true"/> when every character has a PDFDocEncoding code; <see langword="false"/> when
    ///     any character (for example a CJK character or an unpaired surrogate) has none.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public static bool TryEncode(string text, out byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(text);

        // One character always becomes one byte; stop at the first character with no code
        var result = new byte[text.Length];
        for (var i = 0; i < text.Length; i++)
        {
            if (!EncodeTable.TryGetValue(text[i], out var code))
            {
                bytes = [];
                return false;
            }

            result[i] = code;
        }

        bytes = result;
        return true;
    }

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
    ///     Builds the encoding table by decoding every code that PDFDocEncoding defines.
    /// </summary>
    /// <returns>The map from character to code.</returns>
    private static Dictionary<char, byte> CreateEncodeTable()
    {
        // Undefined codes decode to U+FFFD and are skipped, so U+FFFD itself is not encodable
        var table = new Dictionary<char, byte>();
        for (var code = 0; code <= byte.MaxValue; code++)
        {
            var character = DecodeByte((byte)code);
            if (character != Undefined)
            {
                table[character] = (byte)code;
            }
        }

        return table;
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
