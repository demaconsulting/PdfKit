namespace DemaConsulting.PdfKit.Interpretation;

/// <summary>
///     The text matrices of content interpretation and the arithmetic of ISO 32000-2 §9.4: positioning operators,
///     glyph displacements, <c>TJ</c> adjustments, and the text rendering matrix.
/// </summary>
/// <remarks>
///     <para>
///         The text matrix Tm and the text line matrix Tlm live outside the graphics state (they are not saved by
///         <c>q</c>), so one positioner belongs to each running content stream. Matrix products whose elements are
///         not finite numbers are refused rather than thrown, so hostile operands (very large numbers) leave the
///         matrices unchanged instead of stopping interpretation; the callers report such operations.
///     </para>
///     <para>
///         Matrices follow PDF's row-vector convention: <c>A.Multiply(B)</c> applies A first. Not thread-safe.
///     </para>
/// </remarks>
internal sealed class TextPositioner
{
    /// <summary>
    ///     Gets the text matrix Tm: where the next glyph is placed, in user space.
    /// </summary>
    public PdfMatrix TextMatrix { get; private set; } = PdfMatrix.Identity;

    /// <summary>
    ///     Gets the text line matrix Tlm: the start of the current line, which <c>Td</c>, <c>TD</c>, and <c>T*</c>
    ///     move from.
    /// </summary>
    public PdfMatrix LineMatrix { get; private set; } = PdfMatrix.Identity;

    /// <summary>
    ///     Resets both matrices to the identity, as <c>BT</c> does.
    /// </summary>
    public void Reset()
    {
        TextMatrix = PdfMatrix.Identity;
        LineMatrix = PdfMatrix.Identity;
    }

    /// <summary>
    ///     Sets both matrices (<c>Tm</c>).
    /// </summary>
    /// <param name="matrix">The new text matrix.</param>
    public void SetMatrix(PdfMatrix matrix)
    {
        TextMatrix = matrix;
        LineMatrix = matrix;
    }

    /// <summary>
    ///     Moves to the start of the next line, offset from the start of the current line (<c>Td</c>; <c>TD</c> and
    ///     <c>T*</c> after setting the leading): Tlm = [1 0 0 1 tx ty] × Tlm, and Tm = Tlm.
    /// </summary>
    /// <param name="tx">The horizontal offset in unscaled text space units.</param>
    /// <param name="ty">The vertical offset in unscaled text space units.</param>
    /// <returns><see langword="true"/> when moved; false when the result is out of range (nothing changes).</returns>
    public bool MoveLine(double tx, double ty)
    {
        if (!TryTranslate(LineMatrix, tx, ty, out var line))
        {
            return false;
        }

        SetMatrix(line);
        return true;
    }

    /// <summary>
    ///     Moves the text matrix within the line (after a glyph, or by a <c>TJ</c> adjustment): Tm = [1 0 0 1 tx ty]
    ///     × Tm. The line matrix does not change.
    /// </summary>
    /// <param name="tx">The horizontal displacement in text space units.</param>
    /// <param name="ty">The vertical displacement in text space units.</param>
    /// <returns><see langword="true"/> when moved; false when the result is out of range (nothing changes).</returns>
    public bool Advance(double tx, double ty)
    {
        if (!TryTranslate(TextMatrix, tx, ty, out var text))
        {
            return false;
        }

        TextMatrix = text;
        return true;
    }

    /// <summary>
    ///     Computes the displacement after showing a glyph (ISO 32000-2 §9.4.4).
    /// </summary>
    /// <remarks>
    ///     Horizontal writing: tx = (w0 × Tfs + Tc + Tw) × Th, ty = 0. Vertical writing: tx = 0,
    ///     ty = w1 × Tfs + Tc + Tw. Tw applies only when <paramref name="applyWordSpacing"/> is set: for the
    ///     single-byte code 32.
    /// </remarks>
    /// <param name="width">The glyph's w0 (horizontal) or w1 (vertical) in text space units at font size 1.</param>
    /// <param name="state">The graphics state with the text state parameters.</param>
    /// <param name="applyWordSpacing">Whether word spacing applies to this code.</param>
    /// <param name="vertical">Whether the font writes vertically.</param>
    /// <returns>The displacement (tx, ty) in text space units.</returns>
    public static (double Tx, double Ty) GetGlyphDisplacement(double width, PdfGraphicsState state, bool applyWordSpacing, bool vertical)
    {
        var spacing = state.CharacterSpacing + (applyWordSpacing ? state.WordSpacing : 0.0);
        return vertical
            ? (0.0, (width * state.FontSize) + spacing)
            : (((width * state.FontSize) + spacing) * HorizontalScale(state), 0.0);
    }

    /// <summary>
    ///     Computes the displacement of a number in a <c>TJ</c> array (ISO 32000-2 §9.4.3).
    /// </summary>
    /// <remarks>
    ///     The number is in thousandths of text space and is subtracted: horizontal writing moves by
    ///     −n / 1000 × Tfs × Th, vertical writing by −n / 1000 × Tfs.
    /// </remarks>
    /// <param name="amount">The number from the array.</param>
    /// <param name="state">The graphics state with the text state parameters.</param>
    /// <param name="vertical">Whether the font writes vertically.</param>
    /// <returns>The displacement (tx, ty) in text space units.</returns>
    public static (double Tx, double Ty) GetAdjustment(double amount, PdfGraphicsState state, bool vertical)
    {
        var distance = -amount / 1000.0 * state.FontSize;
        return vertical ? (0.0, distance) : (distance * HorizontalScale(state), 0.0);
    }

    /// <summary>
    ///     Computes the text rendering matrix Trm = [Tfs × Th 0 0 Tfs 0 Trise] × Tm × CTM (ISO 32000-2 §9.4.4), which
    ///     maps text space at font size 1 to page space.
    /// </summary>
    /// <param name="state">The graphics state with the text state parameters and the CTM.</param>
    /// <param name="matrix">The text rendering matrix.</param>
    /// <returns><see langword="true"/> when every element is finite.</returns>
    public bool TryGetRenderingMatrix(PdfGraphicsState state, out PdfMatrix matrix)
    {
        matrix = PdfMatrix.Identity;
        return TryCreate(state.FontSize * HorizontalScale(state), 0, 0, state.FontSize, 0, state.TextRise, out var parameters) &&
               TryMultiply(parameters, TextMatrix, out var text) &&
               TryMultiply(text, state.Transform, out matrix);
    }

    /// <summary>
    ///     Multiplies two matrices without throwing: the product applies <paramref name="first"/> first.
    /// </summary>
    /// <param name="first">The matrix applied first.</param>
    /// <param name="second">The matrix applied second.</param>
    /// <param name="product">The product, or the identity when it is out of range.</param>
    /// <returns><see langword="true"/> when every element of the product is finite.</returns>
    public static bool TryMultiply(PdfMatrix first, PdfMatrix second, out PdfMatrix product) =>
        TryCreate(
            (first.A * second.A) + (first.B * second.C),
            (first.A * second.B) + (first.B * second.D),
            (first.C * second.A) + (first.D * second.C),
            (first.C * second.B) + (first.D * second.D),
            (first.E * second.A) + (first.F * second.C) + second.E,
            (first.E * second.B) + (first.F * second.D) + second.F,
            out product);

    /// <summary>
    ///     Creates a matrix without throwing.
    /// </summary>
    /// <param name="a">Element a.</param>
    /// <param name="b">Element b.</param>
    /// <param name="c">Element c.</param>
    /// <param name="d">Element d.</param>
    /// <param name="e">Element e.</param>
    /// <param name="f">Element f.</param>
    /// <param name="matrix">The matrix, or the identity when an element is not finite.</param>
    /// <returns><see langword="true"/> when every element is finite.</returns>
    public static bool TryCreate(double a, double b, double c, double d, double e, double f, out PdfMatrix matrix)
    {
        if (double.IsFinite(a) && double.IsFinite(b) && double.IsFinite(c) &&
            double.IsFinite(d) && double.IsFinite(e) && double.IsFinite(f))
        {
            matrix = new PdfMatrix(a, b, c, d, e, f);
            return true;
        }

        matrix = PdfMatrix.Identity;
        return false;
    }

    /// <summary>
    ///     Gets the horizontal scaling Th as a factor (<c>Tz</c> / 100).
    /// </summary>
    /// <param name="state">The graphics state.</param>
    /// <returns>The factor.</returns>
    private static double HorizontalScale(PdfGraphicsState state) => state.HorizontalScaling / 100.0;

    /// <summary>
    ///     Computes [1 0 0 1 tx ty] × matrix without throwing.
    /// </summary>
    /// <param name="matrix">The matrix to translate.</param>
    /// <param name="tx">The horizontal offset.</param>
    /// <param name="ty">The vertical offset.</param>
    /// <param name="result">The translated matrix.</param>
    /// <returns><see langword="true"/> when every element is finite.</returns>
    private static bool TryTranslate(PdfMatrix matrix, double tx, double ty, out PdfMatrix result) =>
        TryCreate(
            matrix.A,
            matrix.B,
            matrix.C,
            matrix.D,
            (tx * matrix.A) + (ty * matrix.C) + matrix.E,
            (tx * matrix.B) + (ty * matrix.D) + matrix.F,
            out result);
}
