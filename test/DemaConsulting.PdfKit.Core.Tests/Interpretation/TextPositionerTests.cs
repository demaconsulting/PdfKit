using DemaConsulting.PdfKit.Interpretation;

namespace DemaConsulting.PdfKit.Core.Tests.Interpretation;

/// <summary>
///     Unit tests for the TextPositioner unit: the text matrices and the text arithmetic of ISO 32000-2 §9.4.
/// </summary>
/// <remarks>
///     Every expected value is computed by hand from the formulas of ISO 32000-2 §9.4.3 and §9.4.4 and written out in
///     the test. The graphics state record is a documented dependency used as it is.
/// </remarks>
public class TextPositionerTests
{
    /// <summary>
    ///     Proves that <c>Tm</c> sets both matrices, that <c>Td</c> moves from the line matrix, that glyph advances move
    ///     only the text matrix, and that <c>BT</c> resets both.
    /// </summary>
    [Fact]
    public void TextPositioner_MoveLine_FromLineMatrix_TextAndLineMatricesUpdated()
    {
        // Arrange: a text matrix scaled by 2 at (10, 20)
        var positioner = new TextPositioner();
        positioner.SetMatrix(new PdfMatrix(2, 0, 0, 2, 10, 20));

        // Act: move the line by (5, -3), advance within the line by 7, then move the next line down by 10
        var firstMove = positioner.MoveLine(5, -3);
        var advanced = positioner.Advance(7, 0);
        var afterAdvance = (positioner.TextMatrix, positioner.LineMatrix);
        var secondMove = positioner.MoveLine(0, -10);

        // Assert: offsets are scaled by the matrix; advances leave the line matrix alone; the next line starts from it
        Assert.True(firstMove && advanced && secondMove);
        Assert.Equal(new PdfMatrix(2, 0, 0, 2, 34, 14), afterAdvance.TextMatrix);
        Assert.Equal(new PdfMatrix(2, 0, 0, 2, 20, 14), afterAdvance.LineMatrix);
        Assert.Equal(new PdfMatrix(2, 0, 0, 2, 20, -6), positioner.TextMatrix);
        Assert.Equal(positioner.TextMatrix, positioner.LineMatrix);

        // Act / Assert: BT resets both matrices to the identity
        positioner.Reset();
        Assert.Equal(PdfMatrix.Identity, positioner.TextMatrix);
        Assert.Equal(PdfMatrix.Identity, positioner.LineMatrix);
    }

    /// <summary>
    ///     Proves the horizontal glyph displacement: (w0 × Tfs + Tc + Tw) × Th, with word spacing only when it
    ///     applies.
    /// </summary>
    [Fact]
    public void TextPositioner_GetGlyphDisplacement_Horizontal_SpacingAndScalingApplied()
    {
        // Arrange: font size 12, character spacing 1, word spacing 2, horizontal scaling 50 %
        var state = PdfGraphicsState.Initial with { FontSize = 12, CharacterSpacing = 1, WordSpacing = 2, HorizontalScaling = 50 };

        // Act: the displacement of a 0.5 wide glyph without and with word spacing
        var plain = TextPositioner.GetGlyphDisplacement(0.5, state, applyWordSpacing: false, vertical: false);
        var space = TextPositioner.GetGlyphDisplacement(0.5, state, applyWordSpacing: true, vertical: false);

        // Assert: (6 + 1) × 0.5 and (6 + 1 + 2) × 0.5, no vertical movement
        Assert.Equal((3.5, 0.0), plain);
        Assert.Equal((4.5, 0.0), space);
    }

    /// <summary>
    ///     Proves the vertical glyph displacement: w1 × Tfs + Tc + Tw downward, without horizontal scaling.
    /// </summary>
    [Fact]
    public void TextPositioner_GetGlyphDisplacement_Vertical_MovesDownWithoutScaling()
    {
        // Arrange: font size 10, character spacing 1, word spacing 3, horizontal scaling 200 %
        var state = PdfGraphicsState.Initial with { FontSize = 10, CharacterSpacing = 1, WordSpacing = 3, HorizontalScaling = 200 };

        // Act: the displacement of a glyph with vertical advance w1 = -1
        var plain = TextPositioner.GetGlyphDisplacement(-1, state, applyWordSpacing: false, vertical: true);
        var space = TextPositioner.GetGlyphDisplacement(-1, state, applyWordSpacing: true, vertical: true);

        // Assert: -10 + 1 and -10 + 1 + 3, with no horizontal movement and no scaling
        Assert.Equal((0.0, -9.0), plain);
        Assert.Equal((0.0, -6.0), space);
    }

    /// <summary>
    ///     Proves the <c>TJ</c> adjustment: −n / 1000 × Tfs × Th horizontally and −n / 1000 × Tfs vertically.
    /// </summary>
    [Fact]
    public void TextPositioner_GetAdjustment_TjNumbers_SubtractedInThousandths()
    {
        // Arrange: font size 10, horizontal scaling 200 %
        var state = PdfGraphicsState.Initial with { FontSize = 10, HorizontalScaling = 200 };

        // Act: adjustments of 500 and -250
        var horizontal = TextPositioner.GetAdjustment(500, state, vertical: false);
        var backward = TextPositioner.GetAdjustment(-250, state, vertical: false);
        var vertical = TextPositioner.GetAdjustment(500, state, vertical: true);

        // Assert: a positive number moves left (or down), a negative one right
        Assert.Equal((-10.0, 0.0), horizontal);
        Assert.Equal((5.0, 0.0), backward);
        Assert.Equal((0.0, -5.0), vertical);
    }

    /// <summary>
    ///     Proves the text rendering matrix [Tfs × Th 0 0 Tfs 0 Trise] × Tm × CTM, with rise and scaling.
    /// </summary>
    [Fact]
    public void TextPositioner_TryGetRenderingMatrix_RiseScalingAndCtm_Combined()
    {
        // Arrange: Tm at (100, 200), font size 10, horizontal scaling 50 %, rise 3, CTM scaled by 2
        var positioner = new TextPositioner();
        positioner.SetMatrix(PdfMatrix.Translation(100, 200));
        var state = PdfGraphicsState.Initial with
        {
            FontSize = 10,
            HorizontalScaling = 50,
            TextRise = 3,
            Transform = PdfMatrix.Scaling(2, 2),
        };

        // Act: compute the matrix
        var ok = positioner.TryGetRenderingMatrix(state, out var matrix);

        // Assert: [5 0 0 10 0 3] × [1 0 0 1 100 200] × [2 0 0 2 0 0] = [10 0 0 20 200 406]
        Assert.True(ok);
        Assert.Equal(new PdfMatrix(10, 0, 0, 20, 200, 406), matrix);
    }

    /// <summary>
    ///     Proves that results that are not finite are refused without throwing and leave the matrices unchanged.
    /// </summary>
    [Fact]
    public void TextPositioner_OutOfRange_RefusedAndUnchanged()
    {
        // Arrange: a text matrix with a huge scale
        var positioner = new TextPositioner();
        var huge = new PdfMatrix(1e300, 0, 0, 1e300, 0, 0);
        positioner.SetMatrix(huge);

        // Act: move and advance by huge offsets, and multiply huge matrices
        var moved = positioner.MoveLine(1e300, 0);
        var advanced = positioner.Advance(0, 1e300);
        var multiplied = TextPositioner.TryMultiply(huge, huge, out var product);
        var created = TextPositioner.TryCreate(double.NaN, 0, 0, 1, 0, 0, out var created1);
        var rendered = positioner.TryGetRenderingMatrix(PdfGraphicsState.Initial with { FontSize = 1e300 }, out _);

        // Assert: each is refused, the matrices are unchanged, and the identity is returned
        Assert.False(moved);
        Assert.False(advanced);
        Assert.False(multiplied);
        Assert.False(created);
        Assert.False(rendered);
        Assert.Equal(huge, positioner.TextMatrix);
        Assert.Equal(huge, positioner.LineMatrix);
        Assert.Equal(PdfMatrix.Identity, product);
        Assert.Equal(PdfMatrix.Identity, created1);
    }
}
