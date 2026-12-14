using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the PdfFont unit (PdfFont, PdfGlyph, PdfFontResource, PdfFontMetrics, and
///     PdfUnmappableCharacterHandling).
/// </summary>
/// <remarks>
///     The abstract font is exercised through <see cref="TestFont"/>, a test double whose character mapping, widths,
///     and kerning are chosen so every result can be computed by hand, including a two-byte code for a character
///     outside the Basic Multilingual Plane as the planned composite fonts will produce.
/// </remarks>
public class PdfFontTests
{
    /// <summary>
    ///     Proves that mapped characters encode to their one-byte codes.
    /// </summary>
    [Fact]
    public void PdfFont_Encode_MappedText_ReturnsCodes()
    {
        // Act: encode two mapped characters
        var codes = new TestFont().Encode("AB");

        // Assert: their codes
        Assert.Equal([0x41, 0x42], codes);
    }

    /// <summary>
    ///     Proves that a surrogate pair is one character and its two-byte code is written most significant byte first.
    /// </summary>
    [Fact]
    public void PdfFont_Encode_SurrogatePair_WritesTwoByteCodeBigEndian()
    {
        // Act: encode a letter and an emoji (one surrogate pair)
        var codes = new TestFont().Encode("A\U0001F600");

        // Assert: one byte for the letter, two for the emoji
        Assert.Equal([0x41, 0x01, 0x02], codes);
    }

    /// <summary>
    ///     Proves that unmappable characters, including an unpaired surrogate, are replaced by the substitute glyph
    ///     by default.
    /// </summary>
    [Fact]
    public void PdfFont_Encode_UnmappableWithSubstitute_UsesSubstituteGlyph()
    {
        // Act: encode text with an unmapped letter and an unpaired surrogate
        var codes = new TestFont().Encode("AxB\uD800");

        // Assert: each unmappable character becomes the substitute code
        Assert.Equal([0x41, 0x3F, 0x42, 0x3F], codes);
    }

    /// <summary>
    ///     Proves that rejecting unmappable characters names the character and its index.
    /// </summary>
    [Fact]
    public void PdfFont_Encode_UnmappableWithThrow_ThrowsNamingCharacterAndIndex()
    {
        // Arrange: a font and text whose fourth UTF-16 unit (after a surrogate pair) cannot be encoded
        var font = new TestFont();

        // Act: encode with rejection
        var exception = Assert.Throws<ArgumentException>(
            () => font.Encode("A\U0001F600x", PdfUnmappableCharacterHandling.Throw));

        // Assert: the message names U+0078 at index 3 and the parameter
        Assert.Contains("U+0078", exception.Message, StringComparison.Ordinal);
        Assert.Contains("index 3", exception.Message, StringComparison.Ordinal);
        Assert.Equal("text", exception.ParamName);
    }

    /// <summary>
    ///     Proves that encoding rejects a null text and an undefined handling value.
    /// </summary>
    [Fact]
    public void PdfFont_Encode_InvalidArguments_Throw()
    {
        // Arrange: a font
        var font = new TestFont();

        // Act / Assert: null text and an undefined handling value are rejected
        Assert.Throws<ArgumentNullException>(() => font.Encode(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => font.Encode("A", (PdfUnmappableCharacterHandling)7));
    }

    /// <summary>
    ///     Proves that whether a text can be encoded is reported by Unicode scalar value.
    /// </summary>
    [Fact]
    public void PdfFont_CanEncode_MappedAndUnmappedText_ReportsWhetherAllMap()
    {
        // Arrange: a font
        var font = new TestFont();

        // Act / Assert: mapped text (including a surrogate pair) and the empty text can be encoded; others cannot
        Assert.True(font.CanEncode("AB\U0001F600"));
        Assert.True(font.CanEncode(string.Empty));
        Assert.False(font.CanEncode("Ax"));
        Assert.False(font.CanEncode("\uD800"));
        Assert.Throws<ArgumentNullException>(() => font.CanEncode(null!));
    }

    /// <summary>
    ///     Proves that the width without kerning is the sum of the glyph widths scaled by the font size.
    /// </summary>
    [Fact]
    public void PdfFont_MeasureWidth_WithoutKerning_SumsGlyphWidths()
    {
        // Act: measure a kerned pair without kerning at 10 points
        var width = new TestFont().MeasureWidth("AB", 10);

        // Assert: (500 + 600) / 1000 × 10
        Assert.Equal(11.0, width, 10);
    }

    /// <summary>
    ///     Proves that kerning adds the adjustment of each kerned neighbor pair only.
    /// </summary>
    [Fact]
    public void PdfFont_MeasureWidth_WithKerning_AddsPairAdjustments()
    {
        // Arrange: a font whose pair A-B is kerned by -50 and B-A is not
        var font = new TestFont();

        // Act: measure both orders with kerning
        var kerned = font.MeasureWidth("AB", 10, kerning: true);
        var notKerned = font.MeasureWidth("BA", 10, kerning: true);

        // Assert: only the kerned pair is closer
        Assert.Equal(10.5, kerned, 10);
        Assert.Equal(11.0, notKerned, 10);
    }

    /// <summary>
    ///     Proves that unmappable characters are measured as the substitute glyph, matching what is drawn by default.
    /// </summary>
    [Fact]
    public void PdfFont_MeasureWidth_UnmappableCharacter_MeasuresSubstitute()
    {
        // Act: measure an unmapped letter at 10 points
        var width = new TestFont().MeasureWidth("x", 10);

        // Assert: the substitute's width of 250
        Assert.Equal(2.5, width, 10);
    }

    /// <summary>
    ///     Proves that measuring rejects a null text and a non-finite font size.
    /// </summary>
    [Fact]
    public void PdfFont_MeasureWidth_InvalidArguments_Throw()
    {
        // Arrange: a font
        var font = new TestFont();

        // Act / Assert: null text and non-finite sizes are rejected
        Assert.Throws<ArgumentNullException>(() => font.MeasureWidth(null!, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => font.MeasureWidth("A", double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => font.MeasureWidth("A", double.PositiveInfinity));
    }

    /// <summary>
    ///     Proves that the pair adjustment of two characters is the adjustment of the font scaled by the font size,
    ///     looked up for the substitute glyph when a character cannot be encoded.
    /// </summary>
    [Fact]
    public void PdfFont_GetKerning_CharacterPair_ScalesAdjustmentBySize()
    {
        // Arrange: a font whose pair A-B is kerned by -50 and whose substitute glyph is not kerned
        var font = new TestFont();

        // Act / Assert: -50 / 1000 × 10 for A-B, nothing for B-A, an unmappable character, or an unpaired surrogate
        Assert.Equal(-0.5, font.GetKerning('A', 'B', 10), 10);
        Assert.Equal(-1.0, font.GetKerning('A', 'B', 20), 10);
        Assert.Equal(0.0, font.GetKerning('B', 'A', 10));
        Assert.Equal(0.0, font.GetKerning('A', 'x', 10));
        Assert.Equal(0.0, font.GetKerning(0xD800, 'B', 10));
    }

    /// <summary>
    ///     Proves that the pair adjustment is the adjustment measuring adds for the pair, and that a non-finite font
    ///     size is rejected.
    /// </summary>
    [Fact]
    public void PdfFont_GetKerning_Pair_MatchesMeasureWidth()
    {
        // Arrange: a font
        var font = new TestFont();

        // Act: the measured difference of a kerned pair and the pair adjustment
        var difference = font.MeasureWidth("AB", 12, kerning: true) - font.MeasureWidth("AB", 12);

        // Assert: both are -50 / 1000 × 12, and non-finite sizes are rejected
        Assert.Equal(difference, font.GetKerning('A', 'B', 12), 10);
        Assert.Throws<ArgumentOutOfRangeException>(() => font.GetKerning('A', 'B', double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => font.GetKerning('A', 'B', double.NegativeInfinity));
    }

    /// <summary>
    ///     Proves that the advances are one per Unicode scalar value, with the kerning adjustment added to the advance
    ///     of the first character of a pair, and that they sum to the measured width.
    /// </summary>
    [Fact]
    public void PdfFont_GetAdvances_Text_OnePerCharacterWithKerningAfterFirst()
    {
        // Arrange: a font whose widths are A 500, B 600, emoji 1000, substitute 250, and A-B kerned by -50
        var font = new TestFont();

        // Act: the advances with and without kerning at 10 points, and of text with a surrogate pair
        var kerned = font.GetAdvances("ABA", 10, kerning: true);
        var plain = font.GetAdvances("ABA", 10);
        var wide = font.GetAdvances("A\U0001F600x\uD800", 10, kerning: true);

        // Assert: the kerning shortens the advance of A only before B; a surrogate pair is one element and the
        // unmappable characters are the substitute glyph
        Assert.Equal([4.5, 6.0, 5.0], kerned);
        Assert.Equal([5.0, 6.0, 5.0], plain);
        Assert.Equal([5.0, 10.0, 2.5, 2.5], wide);
        Assert.Equal(font.MeasureWidth("ABA", 10, kerning: true), kerned.Sum(), 10);
        Assert.Equal(font.MeasureWidth("ABA", 10), plain.Sum(), 10);
        Assert.Empty(font.GetAdvances(string.Empty, 10, kerning: true));
    }

    /// <summary>
    ///     Proves that the advances reject a null text and a non-finite font size.
    /// </summary>
    [Fact]
    public void PdfFont_GetAdvances_InvalidArguments_Throw()
    {
        // Arrange: a font
        var font = new TestFont();

        // Act / Assert: null text and non-finite sizes are rejected
        Assert.Throws<ArgumentNullException>(() => font.GetAdvances(null!, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => font.GetAdvances("A", double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => font.GetAdvances("A", double.PositiveInfinity, kerning: true));
    }

    /// <summary>
    ///     Proves that the line height is the ascent minus the descent, scaled by the font size.
    /// </summary>
    [Fact]
    public void PdfFont_GetLineHeight_FontSize_ScalesAscentMinusDescent()
    {
        // Arrange: a font with ascent 800 and descent -200
        var font = new TestFont();

        // Act: compute the line height at 12 points
        var height = font.GetLineHeight(12);

        // Assert: (800 + 200) / 1000 × 12, and a non-finite size is rejected
        Assert.Equal(12.0, height, 10);
        Assert.Throws<ArgumentOutOfRangeException>(() => font.GetLineHeight(double.NaN));
    }

    /// <summary>
    ///     Proves that a font describes itself by its PostScript name.
    /// </summary>
    [Fact]
    public void PdfFont_ToString_ReturnsBaseFontName()
    {
        // Act / Assert: the base font name
        Assert.Equal("Test-Font", new TestFont().ToString());
    }

    /// <summary>
    ///     Proves that a font resource keeps its reference, accepts glyph records, and requires a reference.
    /// </summary>
    [Fact]
    public void PdfFontResource_Constructor_Reference_KeptAndRequired()
    {
        // Arrange: a reference
        var reference = new PdfReference(7, 0);

        // Act: create a resource and record a use
        var resource = new PdfFontResource(reference);
        resource.RecordUse([new PdfGlyph(0x41, 1, 500)]);

        // Assert: the reference is kept, and null is rejected
        Assert.Same(reference, resource.Reference);
        Assert.Throws<ArgumentNullException>(() => new PdfFontResource(null!));
    }

    /// <summary>
    ///     Proves that completing a resource of a font that embeds nothing replaces no object and requires the
    ///     callback.
    /// </summary>
    [Fact]
    public void PdfFontResource_Complete_BaseResource_ReplacesNothing()
    {
        // Arrange: a base resource with a recorded use
        var resource = new PdfFontResource(new PdfReference(7, 0));
        resource.RecordUse([new PdfGlyph(0x41, 1, 500)]);
        var replaced = new List<PdfObjectId>();

        // Act: complete it
        resource.Complete((id, _) => replaced.Add(id));

        // Assert: nothing was replaced, and a null callback is rejected
        Assert.Empty(replaced);
        Assert.Throws<ArgumentNullException>(() => resource.Complete(null!));
    }

    /// <summary>
    ///     Proves that a glyph carries no text unless one is given, and keeps the text it is given.
    /// </summary>
    [Fact]
    public void PdfGlyph_Text_DefaultAndInitialized_NullOrKept()
    {
        // Act: create a glyph without and with a text
        var plain = new PdfGlyph(0x41, 1, 500);
        var withText = new PdfGlyph(36, 2, 600) { Text = "\U0001F600" };

        // Assert: no text by default; the given text otherwise, which takes part in equality
        Assert.Null(plain.Text);
        Assert.Equal("\U0001F600", withText.Text);
        Assert.NotEqual(withText, withText with { Text = null });
    }

    /// <summary>
    ///     A font with hand-picked mapping, widths, kerning, and metrics.
    /// </summary>
    private sealed class TestFont : PdfFont
    {
        /// <inheritdoc/>
        public override string BaseFontName => "Test-Font";

        /// <inheritdoc/>
        public override PdfFontMetrics Metrics { get; } = new()
        {
            Ascent = 800,
            Descent = -200,
            CapHeight = 700,
            XHeight = 500,
            BoundingBox = new PdfRectangle(0, -200, 1000, 800),
            ItalicAngle = 0,
            IsFixedPitch = false,
            UnderlinePosition = -100,
            UnderlineThickness = 50,
        };

        /// <inheritdoc/>
        internal override PdfGlyph SubstituteGlyph => new(0x3F, 1, 250);

        /// <inheritdoc/>
        internal override bool TryMapCodePoint(int codePoint, out PdfGlyph glyph)
        {
            glyph = codePoint switch
            {
                'A' => new PdfGlyph(0x41, 1, 500),
                'B' => new PdfGlyph(0x42, 1, 600),
                0x1F600 => new PdfGlyph(0x0102, 2, 1000),
                _ => default,
            };
            return glyph.CodeLength > 0;
        }

        /// <inheritdoc/>
        internal override double GetKerning(PdfGlyph left, PdfGlyph right) =>
            left.Code == 0x41 && right.Code == 0x42 ? -50 : 0;

        /// <inheritdoc/>
        internal override PdfFontResource CreateResource(Func<PdfObject, PdfReference> addObject) =>
            new(addObject(PdfNull.Instance));
    }
}
