using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The Type 3 part of <see cref="PdfDocumentFont"/>: the font matrix, glyph procedures, resources, and bounding
///     box of fonts whose glyphs are content streams.
/// </summary>
public sealed partial class PdfDocumentFont
{
    /// <summary>
    ///     Gets the <c>/CharProcs</c> dictionary of a Type 3 font (glyph name to glyph content stream), or null.
    /// </summary>
    public PdfDictionary? Type3CharProcs { get; private set; }

    /// <summary>
    ///     Gets the <c>/Resources</c> dictionary of a Type 3 font, which its glyph procedures use, or null when the
    ///     font has none (the glyphs then use the resources of the content that shows them).
    /// </summary>
    public PdfDictionary? Type3Resources { get; private set; }

    /// <summary>
    ///     Gets the <c>/FontBBox</c> of a Type 3 font in glyph space, or null when absent or malformed (or the font is
    ///     not a Type 3 font).
    /// </summary>
    public PdfRectangle? Type3BoundingBox { get; private set; }

    /// <summary>
    ///     Gets the glyph procedure a code of a Type 3 font selects.
    /// </summary>
    /// <remarks>
    ///     The code's glyph name in the font's encoding selects the stream in <c>/CharProcs</c>. An entry that cannot
    ///     be read is reported as missing rather than thrown, so one damaged glyph does not stop interpretation.
    /// </remarks>
    /// <param name="code">The code.</param>
    /// <returns>The glyph's content stream, or null when the font is not a Type 3 font or has no glyph for the code.</returns>
    public PdfStream? GetType3CharProc(int code)
    {
        if (Type3CharProcs is null || GetGlyphName(code) is not { } glyphName)
        {
            return null;
        }

        try
        {
            return Type3CharProcs.Get<PdfStream>(glyphName, _resolver);
        }
        catch (PdfException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Reads the font matrix, glyph procedures, resources, and bounding box of a Type 3 font.
    /// </summary>
    /// <remarks>
    ///     A <c>/FontMatrix</c> that is not six numbers, or that cannot map glyph space to text space (zero
    ///     determinant), is replaced by the default [0.001 0 0 0.001 0 0] with a warning.
    /// </remarks>
    private void LoadType3()
    {
        var matrix = Dictionary.Get<PdfArray>("FontMatrix", _resolver);
        if (TryReadMatrix(matrix, out var fontMatrix))
        {
            FontMatrix = fontMatrix;
        }
        else
        {
            AddWarning("The Type 3 /FontMatrix is missing or not an invertible matrix of six numbers; the default is used.");
        }

        Type3CharProcs = Dictionary.Get<PdfDictionary>("CharProcs", _resolver);
        if (Type3CharProcs is null)
        {
            AddWarning("The Type 3 font has no /CharProcs dictionary; its glyphs cannot be drawn.");
        }

        Type3Resources = Dictionary.Get<PdfDictionary>(PdfNames.Resources, _resolver);
        Type3BoundingBox = PdfRectangle.TryRead(Dictionary.Get("FontBBox"), _resolver, out var box) ? box : null;
    }

    /// <summary>
    ///     Reads an invertible matrix from an array of six numbers.
    /// </summary>
    /// <param name="array">The array, or null.</param>
    /// <param name="matrix">The matrix; identity when the array is not usable.</param>
    /// <returns><see langword="true"/> when the array holds six finite numbers forming an invertible matrix.</returns>
    private bool TryReadMatrix(PdfArray? array, out PdfMatrix matrix)
    {
        matrix = PdfMatrix.Identity;
        if (array is not { Count: 6 })
        {
            return false;
        }

        Span<double> values = stackalloc double[6];
        for (var index = 0; index < 6; index++)
        {
            if (_resolver.Resolve(array[index]) is not PdfNumber number || !double.IsFinite(number.ToDouble()))
            {
                return false;
            }

            values[index] = number.ToDouble();
        }

        return TryCreateMatrix(values, out matrix);
    }

    /// <summary>
    ///     Creates an invertible matrix from six numbers.
    /// </summary>
    /// <remarks>
    ///     Shared by the Type 3 <c>/FontMatrix</c> and the font matrices of embedded programs, which are only usable
    ///     when they can map glyph space to text space (a normal, non-zero determinant).
    /// </remarks>
    /// <param name="values">The six elements a, b, c, d, e, f.</param>
    /// <param name="matrix">The matrix; identity when the numbers are not usable.</param>
    /// <returns><see langword="true"/> when there are six finite numbers forming an invertible matrix.</returns>
    private static bool TryCreateMatrix(ReadOnlySpan<double> values, out PdfMatrix matrix)
    {
        matrix = PdfMatrix.Identity;
        if (values.Length != 6)
        {
            return false;
        }

        foreach (var value in values)
        {
            if (!double.IsFinite(value))
            {
                return false;
            }
        }

        var determinant = (values[0] * values[3]) - (values[1] * values[2]);
        if (!double.IsNormal(determinant))
        {
            return false;
        }

        matrix = new PdfMatrix(values[0], values[1], values[2], values[3], values[4], values[5]);
        return true;
    }
}
