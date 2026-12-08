using System.Text;

namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     A PDF string object: a sequence of bytes that may hold text or binary data.
/// </summary>
/// <remarks>
///     <para>
///         The bytes are the decoded value: escape sequences of a literal string and the digits of a
///         hexadecimal string are already resolved, and, in an encrypted document, the bytes are already
///         decrypted. <see cref="Format"/> records the syntax the string was written in.
///     </para>
///     <para>
///         Whether the bytes are text depends on where the string is used, so decoding is an explicit call:
///         <see cref="ToText"/> applies the text string rules of ISO 32000-2 §7.9.2.2. Instances are
///         immutable and thread-safe, provided the caller does not modify the memory passed to the
///         constructor.
///     </para>
/// </remarks>
public sealed class PdfString : PdfObject
{
    /// <summary>
    ///     The UTF-16BE byte order mark that starts a Unicode text string.
    /// </summary>
    private static readonly byte[] Utf16ByteOrderMark = [0xFE, 0xFF];

    /// <summary>
    ///     The UTF-8 byte order mark that starts a PDF 2.0 UTF-8 text string.
    /// </summary>
    private static readonly byte[] Utf8ByteOrderMark = [0xEF, 0xBB, 0xBF];

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfString"/> class.
    /// </summary>
    /// <param name="bytes">
    ///     The decoded bytes of the string; may be empty. The memory is not copied, so the caller must not
    ///     modify it afterwards.
    /// </param>
    /// <param name="format">The syntax the string is written in; defaults to <see cref="PdfStringFormat.Literal"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="format"/> is not a defined <see cref="PdfStringFormat"/> value.
    /// </exception>
    public PdfString(ReadOnlyMemory<byte> bytes, PdfStringFormat format = PdfStringFormat.Literal)
    {
        // Reject undefined formats so that a writer can always reproduce the string
        if (format is not (PdfStringFormat.Literal or PdfStringFormat.Hexadecimal))
        {
            throw new ArgumentOutOfRangeException(nameof(format), format, "The string format is not defined.");
        }

        Bytes = bytes;
        Format = format;
    }

    /// <summary>
    ///     Gets the decoded bytes of the string.
    /// </summary>
    public ReadOnlyMemory<byte> Bytes { get; }

    /// <summary>
    ///     Gets the syntax the string is written in.
    /// </summary>
    public PdfStringFormat Format { get; }

    /// <summary>
    ///     Creates a PDF text string that holds the given text.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Text strings (ISO 32000-2 §7.9.2.2) such as document titles are written in PDFDocEncoding when
    ///         every character can be represented, because that is the most compact and most widely readable
    ///         form; the result is then a literal string. Otherwise the text is written as UTF-16BE preceded by
    ///         the byte order mark <c>FE FF</c>, and the result is a hexadecimal string so that the binary bytes
    ///         stay readable in the file. Text whose PDFDocEncoding bytes would begin like a byte order mark
    ///         (<c>þÿ</c> or <c>ï»¿</c>) is also written as UTF-16BE, so that <see cref="ToText"/> always returns
    ///         the original text.
    ///     </para>
    ///     <para>
    ///         The method has no side effects and is thread-safe. UTF-8 text strings are not produced, because
    ///         PDF readers before PDF 2.0 do not understand them.
    ///     </para>
    /// </remarks>
    /// <param name="text">
    ///     The text; must not be null; may be empty. Unpaired surrogates are written as U+FFFD, and U+001B
    ///     characters, which text strings reserve for language escapes, are not preserved by <see cref="ToText"/>.
    /// </param>
    /// <returns>A new string whose <see cref="ToText"/> equals <paramref name="text"/> (see above for exceptions).</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public static PdfString FromText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // PDFDocEncoding first, unless the bytes would be mistaken for a byte order mark when read back
        if (PdfDocEncoding.TryEncode(text, out var docBytes) &&
            !docBytes.AsSpan().StartsWith(Utf16ByteOrderMark) &&
            !docBytes.AsSpan().StartsWith(Utf8ByteOrderMark))
        {
            return new PdfString(docBytes, PdfStringFormat.Literal);
        }

        // UTF-16BE with its byte order mark, written in hexadecimal because the bytes are binary
        var utf16 = Encoding.BigEndianUnicode.GetBytes(text);
        var bytes = new byte[Utf16ByteOrderMark.Length + utf16.Length];
        Utf16ByteOrderMark.CopyTo(bytes, 0);
        utf16.CopyTo(bytes, Utf16ByteOrderMark.Length);
        return new PdfString(bytes, PdfStringFormat.Hexadecimal);
    }

    /// <summary>
    ///     Decodes the bytes as a PDF text string.
    /// </summary>
    /// <remarks>
    ///     Applies ISO 32000-2 §7.9.2.2: bytes that start with the UTF-16BE byte order mark <c>FE FF</c> are
    ///     UTF-16BE, and language escape sequences (text between two U+001B characters) are removed; bytes
    ///     that start with the UTF-8 byte order mark <c>EF BB BF</c> are UTF-8; all other bytes are
    ///     PDFDocEncoding. Decoding never throws: a trailing odd byte of UTF-16BE is ignored, and invalid
    ///     UTF-8 sequences and undefined PDFDocEncoding codes become U+FFFD. The method has no side effects.
    /// </remarks>
    /// <returns>The decoded text; empty for an empty string.</returns>
    public string ToText()
    {
        var bytes = Bytes.Span;

        // UTF-16BE: byte order mark FE FF, then big-endian code units
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            var units = bytes[2..];
            var text = Encoding.BigEndianUnicode.GetString(units[..(units.Length & ~1)]);
            return RemoveLanguageEscapes(text);
        }

        // UTF-8 (PDF 2.0): byte order mark EF BB BF
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes[3..]);
        }

        // Otherwise the bytes are PDFDocEncoding
        return PdfDocEncoding.Decode(bytes);
    }

    /// <summary>
    ///     Returns the decoded text, for diagnostics.
    /// </summary>
    /// <returns>The result of <see cref="ToText"/>.</returns>
    public override string ToString() => ToText();

    /// <summary>
    ///     Removes the language escape sequences that ISO 32000-2 §7.9.2.2.1 allows inside UTF-16BE text.
    /// </summary>
    /// <remarks>
    ///     An escape sequence is a U+001B character, a language code, an optional country code, and a closing
    ///     U+001B. These codes are metadata, not text, so they are dropped. A U+001B without a closing partner
    ///     is dropped on its own and the rest of the text is kept.
    /// </remarks>
    /// <param name="text">The decoded UTF-16 text.</param>
    /// <returns>The text without escape sequences.</returns>
    private static string RemoveLanguageEscapes(string text)
    {
        const char escape = '\u001B';

        // Fast path: most text has no escape sequences
        if (!text.Contains(escape))
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        var index = 0;
        while (index < text.Length)
        {
            var start = text.IndexOf(escape, index);
            if (start < 0)
            {
                // No more escapes: keep the remainder
                builder.Append(text, index, text.Length - index);
                break;
            }

            // Keep the text before the escape, then skip to just after the closing escape
            builder.Append(text, index, start - index);
            var end = text.IndexOf(escape, start + 1);
            index = end < 0 ? start + 1 : end + 1;
        }

        return builder.ToString();
    }
}
