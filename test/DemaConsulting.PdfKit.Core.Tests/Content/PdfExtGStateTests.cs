using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the <see cref="PdfExtGState"/> record and the <see cref="PdfBlendMode"/> enumeration.
/// </summary>
public class PdfExtGStateTests
{
    /// <summary>
    ///     Proves that the set parameters are written as /ca, /CA, and /BM and the others are left out.
    /// </summary>
    [Fact]
    public void PdfExtGState_ToDictionary_SetParameters_WrittenAndOthersOmitted()
    {
        // Arrange: a state with every parameter, and an empty state
        var full = new PdfExtGState { FillAlpha = 0.5, StrokeAlpha = 0.25, BlendMode = PdfBlendMode.ColorDodge };
        var empty = new PdfExtGState();

        // Act: build the dictionaries
        var fullDictionary = full.ToDictionary();
        var emptyDictionary = empty.ToDictionary();

        // Assert: the type, the opacities, and the blend mode name; only the type when nothing is set
        Assert.Equal(new PdfName("ExtGState"), fullDictionary["Type"]);
        Assert.Equal(0.5, Assert.IsType<PdfReal>(fullDictionary["ca"]).Value);
        Assert.Equal(0.25, Assert.IsType<PdfReal>(fullDictionary["CA"]).Value);
        Assert.Equal(new PdfName("ColorDodge"), fullDictionary["BM"]);
        Assert.Single(emptyDictionary);
    }

    /// <summary>
    ///     Proves that every blend mode is written with its PDF name.
    /// </summary>
    [Fact]
    public void PdfExtGState_BlendMode_EveryMode_WrittenWithPdfName()
    {
        // Arrange: the 16 PDF blend mode names in order
        string[] names =
        [
            "Normal", "Multiply", "Screen", "Overlay", "Darken", "Lighten", "ColorDodge", "ColorBurn", "HardLight",
            "SoftLight", "Difference", "Exclusion", "Hue", "Saturation", "Color", "Luminosity",
        ];

        // Act: write each mode
        var written = Enum.GetValues<PdfBlendMode>()
            .Select(mode => ((PdfName)new PdfExtGState { BlendMode = mode }.ToDictionary()["BM"]).Value);

        // Assert: the names of ISO 32000-2 Tables 134 and 135
        Assert.Equal(names, written);
    }

    /// <summary>
    ///     Proves that equal states are equal values, so documents share one dictionary for them.
    /// </summary>
    [Fact]
    public void PdfExtGState_Equality_EqualParameters_AreEqual()
    {
        // Act / Assert: value equality
        Assert.Equal(new PdfExtGState { FillAlpha = 0.3 }, new PdfExtGState { FillAlpha = 0.3 });
        Assert.NotEqual(new PdfExtGState { FillAlpha = 0.3 }, new PdfExtGState { StrokeAlpha = 0.3 });
    }

    /// <summary>
    ///     Proves that opacities outside 0 to 1 and undefined blend modes are refused when set.
    /// </summary>
    /// <param name="value">The invalid opacity.</param>
    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public void PdfExtGState_Init_InvalidValues_ThrowArgumentOutOfRangeException(double value)
    {
        // Act / Assert: both opacities and the blend mode are checked
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfExtGState { FillAlpha = value });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfExtGState { StrokeAlpha = value });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfExtGState { BlendMode = (PdfBlendMode)99 });
    }
}
