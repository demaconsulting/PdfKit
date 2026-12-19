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
    ///     Proves that the soft-mask entry that the resource cache built is written as /SMask, and that it is left out
    ///     when none is given.
    /// </summary>
    [Fact]
    public void PdfExtGState_ToDictionary_SoftMaskEntry_WrittenAsSMask()
    {
        // Arrange: a state with a soft mask, and the soft-mask dictionary the cache would have built
        var state = new PdfExtGState { SoftMask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 1, 1), _ => { }) };
        var entry = new PdfDictionary { ["S"] = new PdfName("Alpha") };

        // Act
        var withEntry = state.ToDictionary(entry);
        var without = state.ToDictionary();

        // Assert: the entry is written as given, and nothing without one
        Assert.Same(entry, withEntry["SMask"]);
        Assert.False(without.ContainsKey("SMask"));
    }

    /// <summary>
    ///     Proves that the clearing soft mask is written as the name /None next to the other parameters.
    /// </summary>
    [Fact]
    public void PdfExtGState_ToDictionary_SoftMaskNone_WritesName()
    {
        // Arrange: a state that clears the mask and sets an opacity
        var state = new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None, FillAlpha = 0.5 };

        // Act
        var dictionary = state.ToDictionary(PdfSoftMaskDefinition.None.CreateEntry(null));

        // Assert
        Assert.Equal(new PdfName("None"), dictionary["SMask"]);
        Assert.Equal(0.5, Assert.IsType<PdfReal>(dictionary["ca"]).Value);
    }

    /// <summary>
    ///     Proves that states with the same soft mask instance are equal and states with different instances are not,
    ///     because a soft mask is compared by instance.
    /// </summary>
    [Fact]
    public void PdfExtGState_Equality_SoftMaskInstances_ComparedByInstance()
    {
        // Arrange: two masks with the same definition and one state with each
        var box = PdfRectangle.FromSize(0, 0, 1, 1);
        var first = PdfSoftMaskDefinition.Alpha(box, _ => { });
        var second = PdfSoftMaskDefinition.Alpha(box, _ => { });

        // Act / Assert
        Assert.Equal(new PdfExtGState { SoftMask = first }, new PdfExtGState { SoftMask = first });
        Assert.NotEqual(new PdfExtGState { SoftMask = first }, new PdfExtGState { SoftMask = second });
        Assert.NotEqual(new PdfExtGState { SoftMask = first }, new PdfExtGState());
        Assert.Equal(new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None }, new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None });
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
