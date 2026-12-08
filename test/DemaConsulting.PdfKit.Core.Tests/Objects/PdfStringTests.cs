using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Objects;

/// <summary>
///     Unit tests for the PdfString unit, including PDFDocEncoding decoding.
/// </summary>
public class PdfStringTests
{
    /// <summary>
    ///     The Unicode replacement character that undecodable input becomes.
    /// </summary>
    private static readonly char Replacement = (char)Rune.ReplacementChar.Value;

    /// <summary>
    ///     Proves that a string keeps its bytes and syntax form.
    /// </summary>
    [Fact]
    public void PdfString_Constructor_BytesAndFormat_Preserved()
    {
        // Arrange: binary bytes, as an identifier string holds them
        byte[] bytes = [0x00, 0xFF, 0x10];

        // Act: create a hexadecimal string
        var value = new PdfString(bytes, PdfStringFormat.Hexadecimal);

        // Assert: bytes and form are preserved
        Assert.Equal(bytes, value.Bytes.ToArray());
        Assert.Equal(PdfStringFormat.Hexadecimal, value.Format);
    }

    /// <summary>
    ///     Proves that the literal form is the default.
    /// </summary>
    [Fact]
    public void PdfString_Constructor_DefaultFormat_IsLiteral()
    {
        // Arrange / Act: create a string without a format
        var value = new PdfString("abc"u8.ToArray());

        // Assert: the literal form is used
        Assert.Equal(PdfStringFormat.Literal, value.Format);
    }

    /// <summary>
    ///     Proves that an undefined syntax form is rejected.
    /// </summary>
    [Fact]
    public void PdfString_Constructor_UndefinedFormat_ThrowsArgumentOutOfRangeException()
    {
        // Arrange / Act / Assert: an out-of-range enumeration value is rejected
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfString(ReadOnlyMemory<byte>.Empty, (PdfStringFormat)7));
    }

    /// <summary>
    ///     Proves that text with the UTF-16BE byte order mark is decoded as UTF-16BE.
    /// </summary>
    [Fact]
    public void PdfString_ToText_Utf16BeBom_DecodesUtf16()
    {
        // Arrange: FE FF followed by "Aé" in UTF-16BE
        byte[] bytes = [0xFE, 0xFF, 0x00, 0x41, 0x00, 0xE9];

        // Act: decode the text
        var text = new PdfString(bytes).ToText();

        // Assert: the characters are decoded and the byte order mark is removed
        Assert.Equal("A\u00e9", text);
    }

    /// <summary>
    ///     Proves that a surrogate pair in UTF-16BE text decodes to a supplementary character.
    /// </summary>
    [Fact]
    public void PdfString_ToText_Utf16BeSurrogatePair_DecodesSupplementaryCharacter()
    {
        // Arrange: FE FF followed by U+1F600 as the surrogate pair D83D DE00
        byte[] bytes = [0xFE, 0xFF, 0xD8, 0x3D, 0xDE, 0x00];

        // Act: decode the text
        var text = new PdfString(bytes).ToText();

        // Assert: the supplementary character is produced
        Assert.Equal("\U0001F600", text);
    }

    /// <summary>
    ///     Proves that a trailing odd byte of UTF-16BE text is ignored instead of failing.
    /// </summary>
    [Fact]
    public void PdfString_ToText_Utf16BeOddLength_IgnoresTrailingByte()
    {
        // Arrange: FE FF, "A", and one stray byte
        byte[] bytes = [0xFE, 0xFF, 0x00, 0x41, 0x42];

        // Act: decode the text
        var text = new PdfString(bytes).ToText();

        // Assert: only the complete code unit is decoded
        Assert.Equal("A", text);
    }

    /// <summary>
    ///     Proves that a language escape sequence inside UTF-16BE text is removed.
    /// </summary>
    [Fact]
    public void PdfString_ToText_Utf16BeLanguageEscape_RemovesEscape()
    {
        // Arrange: FE FF, ESC "en" ESC, then "Hi"
        byte[] bytes = [0xFE, 0xFF, 0x00, 0x1B, 0x00, 0x65, 0x00, 0x6E, 0x00, 0x1B, 0x00, 0x48, 0x00, 0x69];

        // Act: decode the text
        var text = new PdfString(bytes).ToText();

        // Assert: the language code is not part of the text
        Assert.Equal("Hi", text);
    }

    /// <summary>
    ///     Proves that an unpaired escape character is dropped while the following text is kept.
    /// </summary>
    [Fact]
    public void PdfString_ToText_Utf16BeUnpairedEscape_DropsEscapeOnly()
    {
        // Arrange: FE FF, "A", a lone ESC, then "B"
        byte[] bytes = [0xFE, 0xFF, 0x00, 0x41, 0x00, 0x1B, 0x00, 0x42];

        // Act: decode the text
        var text = new PdfString(bytes).ToText();

        // Assert: the text around the lone escape survives
        Assert.Equal("AB", text);
    }

    /// <summary>
    ///     Proves that text with the UTF-8 byte order mark is decoded as UTF-8.
    /// </summary>
    [Fact]
    public void PdfString_ToText_Utf8Bom_DecodesUtf8()
    {
        // Arrange: EF BB BF followed by "€" in UTF-8
        byte[] bytes = [0xEF, 0xBB, 0xBF, 0xE2, 0x82, 0xAC];

        // Act: decode the text
        var text = new PdfString(bytes).ToText();

        // Assert: the euro sign is decoded and the byte order mark is removed
        Assert.Equal("\u20ac", text);
    }

    /// <summary>
    ///     Proves that invalid UTF-8 after the byte order mark decodes to the replacement character instead
    ///     of failing.
    /// </summary>
    [Fact]
    public void PdfString_ToText_InvalidUtf8_UsesReplacementCharacter()
    {
        // Arrange: EF BB BF, "A", and a lone continuation byte
        byte[] bytes = [0xEF, 0xBB, 0xBF, 0x41, 0x80];

        // Act: decode the text
        var text = new PdfString(bytes).ToText();

        // Assert: the valid part is kept and the invalid byte is replaced
        Assert.Equal($"A{Replacement}", text);
    }

    /// <summary>
    ///     Proves that plain ASCII bytes decode unchanged through PDFDocEncoding.
    /// </summary>
    [Fact]
    public void PdfString_ToText_AsciiBytes_DecodesAscii()
    {
        // Arrange / Act: decode a plain ASCII title
        var text = new PdfString("Hello, PDF!"u8.ToArray()).ToText();

        // Assert: the text is unchanged
        Assert.Equal("Hello, PDF!", text);
    }

    /// <summary>
    ///     Proves that the typographic symbols of PDFDocEncoding decode to their Unicode characters.
    /// </summary>
    [Fact]
    public void PdfString_ToText_PdfDocEncodingSymbols_DecodesSymbols()
    {
        // Arrange: bullet, en dash, fi ligature, trademark, Zcaron, and euro
        byte[] bytes = [0x80, 0x85, 0x93, 0x92, 0x99, 0xA0];

        // Act: decode the text
        var text = new PdfString(bytes).ToText();

        // Assert: each code maps to its PDFDocEncoding character
        Assert.Equal("\u2022\u2013\ufb01\u2122\u017d\u20ac", text);
    }

    /// <summary>
    ///     Proves that the spacing diacritics of PDFDocEncoding decode to their Unicode characters.
    /// </summary>
    [Fact]
    public void PdfString_ToText_PdfDocEncodingDiacritics_DecodesDiacritics()
    {
        // Arrange: all eight diacritic codes 0x18-0x1F
        byte[] bytes = [0x18, 0x19, 0x1A, 0x1B, 0x1C, 0x1D, 0x1E, 0x1F];

        // Act: decode the text
        var text = new PdfString(bytes).ToText();

        // Assert: breve, caron, circumflex, dot above, double acute, ogonek, ring, small tilde
        Assert.Equal("\u02d8\u02c7\u02c6\u02d9\u02dd\u02db\u02da\u02dc", text);
    }

    /// <summary>
    ///     Proves that the Latin-1 range of PDFDocEncoding and the common control codes decode unchanged.
    /// </summary>
    [Fact]
    public void PdfString_ToText_Latin1RangeAndControls_DecodesUnchanged()
    {
        // Arrange: tab, line feed, carriage return, e acute, y diaeresis, and inverted exclamation mark
        byte[] bytes = [0x09, 0x0A, 0x0D, 0xE9, 0xFF, 0xA1];

        // Act: decode the text
        var text = new PdfString(bytes).ToText();

        // Assert: each code maps to the character with the same value
        Assert.Equal("\t\n\r\u00e9\u00ff\u00a1", text);
    }

    /// <summary>
    ///     Proves that the codes PDFDocEncoding leaves undefined decode to the replacement character.
    /// </summary>
    [Fact]
    public void PdfString_ToText_UndefinedCodes_DecodeToReplacementCharacter()
    {
        // Arrange: the three undefined codes
        byte[] bytes = [0x7F, 0x9F, 0xAD];

        // Act: decode the text
        var text = new PdfString(bytes).ToText();

        // Assert: each undefined code is replaced
        Assert.Equal(new string(Replacement, 3), text);
    }

    /// <summary>
    ///     Proves that long PDFDocEncoding text decodes completely.
    /// </summary>
    [Fact]
    public void PdfString_ToText_LongPdfDocEncodingText_DecodesAllBytes()
    {
        // Arrange: a string longer than any small-buffer optimization
        var bytes = Enumerable.Repeat((byte)'x', 1000).ToArray();

        // Act: decode the text
        var text = new PdfString(bytes).ToText();

        // Assert: every byte was decoded
        Assert.Equal(new string('x', 1000), text);
    }

    /// <summary>
    ///     Proves that empty and byte-order-mark-only strings decode to empty text.
    /// </summary>
    [Fact]
    public void PdfString_ToText_EmptyOrBomOnly_ReturnsEmpty()
    {
        // Arrange / Act: decode an empty string and the bare byte order marks
        var empty = new PdfString(ReadOnlyMemory<byte>.Empty).ToText();
        var utf16 = new PdfString(new byte[] { 0xFE, 0xFF }).ToText();
        var utf8 = new PdfString(new byte[] { 0xEF, 0xBB, 0xBF }).ToText();

        // Assert: all are empty, and formatting matches decoding
        Assert.Equal(string.Empty, empty);
        Assert.Equal(string.Empty, utf16);
        Assert.Equal(string.Empty, utf8);
        Assert.Equal("Hi", new PdfString("Hi"u8.ToArray()).ToString());
    }

    /// <summary>
    ///     Proves that text PDFDocEncoding can represent becomes a literal string in that encoding.
    /// </summary>
    [Fact]
    public void PdfString_FromText_PdfDocEncodableText_ReturnsLiteralPdfDocBytes()
    {
        // Arrange: text with a Latin-1 letter and the euro sign (0xA0 in PDFDocEncoding)
        const string text = "Café €";

        // Act: create the string
        var value = PdfString.FromText(text);

        // Assert: one PDFDocEncoding byte per character, literal syntax, and the text reads back
        Assert.Equal(PdfStringFormat.Literal, value.Format);
        Assert.Equal(new byte[] { 0x43, 0x61, 0x66, 0xE9, 0x20, 0xA0 }, value.Bytes.ToArray());
        Assert.Equal(text, value.ToText());
    }

    /// <summary>
    ///     Proves that text PDFDocEncoding cannot represent becomes a hexadecimal UTF-16BE string with a byte
    ///     order mark.
    /// </summary>
    [Fact]
    public void PdfString_FromText_NonEncodableText_ReturnsHexUtf16()
    {
        // Arrange: Japanese text and a supplementary-plane character
        const string text = "日本 \U0001F600";

        // Act: create the string
        var value = PdfString.FromText(text);

        // Assert: hexadecimal syntax, the byte order mark, and the text reads back
        Assert.Equal(PdfStringFormat.Hexadecimal, value.Format);
        Assert.Equal(new byte[] { 0xFE, 0xFF, 0x65, 0xE5 }, value.Bytes[..4].ToArray());
        Assert.Equal(text, value.ToText());
    }

    /// <summary>
    ///     Proves that text whose PDFDocEncoding bytes would look like a byte order mark is written as
    ///     UTF-16BE, so it reads back unchanged.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("þÿ")]
    [InlineData("ï»¿")]
    public void PdfString_FromText_TextLookingLikeByteOrderMark_ReturnsUtf16(string text)
    {
        // Arrange / Act: create the string
        var value = PdfString.FromText(text);

        // Assert: the text is not mistaken for a marked string when read back
        Assert.Equal(PdfStringFormat.Hexadecimal, value.Format);
        Assert.Equal(text, value.ToText());
    }

    /// <summary>
    ///     Proves that empty text becomes an empty literal string and that null is rejected.
    /// </summary>
    [Fact]
    public void PdfString_FromText_EmptyOrNull_ReturnsEmptyOrThrows()
    {
        // Arrange / Act: create an empty string
        var value = PdfString.FromText(string.Empty);

        // Assert: empty literal, and null text is rejected
        Assert.Equal(PdfStringFormat.Literal, value.Format);
        Assert.True(value.Bytes.IsEmpty);
        Assert.Throws<ArgumentNullException>(() => PdfString.FromText(null!));
    }
}
