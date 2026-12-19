using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A colored tiling pattern: a cell drawn with a content callback that repeats to fill a shape or an outline,
///     used as a fill or stroke color with <see cref="PdfContentBuilder.SetFillPattern(PdfTilingPattern, PdfMatrix?)"/>.
/// </summary>
/// <remarks>
///     <para>
///         <strong>Use case.</strong> Hatching, dots, and textures: the <c>pattern</c> element of SVG. The cell is the
///         rectangle <see cref="BoundingBox"/> in pattern space; it is drawn once and repeated by
///         <see cref="XStep"/> and <see cref="YStep"/> (ISO 32000-2 §8.7.3). A colored pattern (<c>/PaintType 1</c>)
///         paints with its own colors; the pattern with constant spacing (<c>/TilingType 1</c>) is the only kind
///         written. Uncolored patterns (<c>/PaintType 2</c>), which take the color from the paint operator, are not
///         supported. What the cell paints outside <see cref="BoundingBox"/> is clipped.
///     </para>
///     <para>
///         <strong>The callback.</strong> The cell is drawn with a <see cref="PdfContentBuilder"/> that PdfKit passes
///         to the callback. PdfKit guarantees that the callback is called at most once per document unless it throws
///         (the next use calls it again), on the calling
///         thread, when the pattern is first used by <see cref="PdfContentBuilder.SetFillPattern(PdfTilingPattern, PdfMatrix?)"/>
///         or <see cref="PdfContentBuilder.SetStrokePattern(PdfTilingPattern, PdfMatrix?)"/> and before anything is
///         written to the content; that the cell is a separate content stream with its own resources (it can use
///         paths, text, images, forms, gradients, soft masks, and other patterns); and that PdfKit finishes the
///         builder if the callback did not. Using the pattern with several matrices writes one pattern stream for
///         each matrix and draws the cell once. A pattern that is used in two documents is drawn into each. The caller
///         owns what the callback does: it must not use objects of another document, must not tag content
///         (<see cref="PdfContentBuilder.Tag"/> throws), and must not use the pattern it draws
///         (<see cref="InvalidOperationException"/>); an exception of the callback, or a builder it leaves
///         unfinished, propagates from the method that first used the pattern, nothing is written to the content, and
///         every object and cache entry that the callback added through its builder (nested patterns and masks that
///         succeeded included) is discarded, so the document is as before the call. Not undone: the object numbers
///         that the failed attempt used (they are not reused, which is harmless), glyphs that the callback showed with
///         a font that was already in the document (they stay in the subset of that font), and objects that the
///         callback added to the document itself.
///     </para>
///     <para>
///         <strong>PDF/A and PDF/UA.</strong> Tiling patterns are allowed in every PDF/A part. The colors the cell
///         paints are subject to the output intent like any other color. The cell is part of the pattern, not of the
///         page content, so it needs no tag or artifact; the shape that is painted with the pattern does, in a tagged
///         document.
///     </para>
///     <para>
///         Thread safety: immutable and thread-safe, as long as the callback is.
///     </para>
/// </remarks>
/// <example>
///     Fill a rectangle with a diagonal hatch and outline it with the same pattern. The pattern matrix maps pattern
///     space to the default coordinate system of the page, so the hatch does not move with transformations:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Create();
///     var content = document.AddPage(PdfPageSize.Letter).BeginContent();
///
///     var hatch = PdfTilingPattern.Colored(
///         PdfRectangle.FromSize(0, 0, 8, 8),
///         cell => cell.SetStrokeColor(PdfColor.FromRgb(0.1, 0.3, 0.6))
///             .SetLineWidth(1)
///             .MoveTo(0, 0)
///             .LineTo(8, 8)
///             .Stroke());
///
///     content.SaveState()
///         .SetFillPattern(hatch)
///         .Rectangle(72, 600, 200, 100)
///         .Fill()
///         .RestoreState();
///     content.Finish();
///     </code>
/// </example>
public sealed class PdfTilingPattern
{
    /// <summary>
    ///     The <c>/Type</c> value of a pattern dictionary.
    /// </summary>
    private static readonly PdfName PatternType = new("Pattern");

    /// <summary>
    ///     The callback that draws the cell.
    /// </summary>
    private readonly Action<PdfContentBuilder> _draw;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfTilingPattern"/> class.
    /// </summary>
    /// <param name="boundingBox">The bounding box of the cell.</param>
    /// <param name="draw">The callback that draws the cell.</param>
    /// <param name="options">The options.</param>
    private PdfTilingPattern(PdfRectangle boundingBox, Action<PdfContentBuilder> draw, PdfTilingPatternOptions options)
    {
        BoundingBox = boundingBox;
        _draw = draw;
        XStep = options.XStep ?? boundingBox.Width;
        YStep = options.YStep ?? boundingBox.Height;
        Matrix = options.Matrix;
    }

    /// <summary>
    ///     Gets the cell in pattern space, written as <c>/BBox</c>: what the cell paints is clipped to it.
    /// </summary>
    public PdfRectangle BoundingBox { get; }

    /// <summary>
    ///     Gets the horizontal distance between the origins of neighboring cells in pattern space: the value of
    ///     <see cref="PdfTilingPatternOptions.XStep"/>, or the width of the cell.
    /// </summary>
    public double XStep { get; }

    /// <summary>
    ///     Gets the vertical distance between the origins of neighboring cells in pattern space: the value of
    ///     <see cref="PdfTilingPatternOptions.YStep"/>, or the height of the cell.
    /// </summary>
    public double YStep { get; }

    /// <summary>
    ///     Gets the matrix from pattern space to the coordinate system the pattern is used in, from
    ///     <see cref="PdfTilingPatternOptions.Matrix"/>.
    /// </summary>
    public PdfMatrix Matrix { get; }

    /// <summary>
    ///     Creates a colored tiling pattern whose cell is drawn by a callback.
    /// </summary>
    /// <remarks>
    ///     The callback contract is described in the remarks of the type. The cell is drawn lazily: nothing is called
    ///     until the pattern is used.
    /// </remarks>
    /// <param name="boundingBox">The cell in pattern space, which must not be empty.</param>
    /// <param name="draw">The callback that draws the cell; must not be null.</param>
    /// <param name="options">The steps and the matrix; <see langword="null"/> for the defaults.</param>
    /// <returns>The pattern.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="draw"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="boundingBox"/> is empty.</exception>
    public static PdfTilingPattern Colored(
        PdfRectangle boundingBox,
        Action<PdfContentBuilder> draw,
        PdfTilingPatternOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(draw);
        if (boundingBox.Width <= 0 || boundingBox.Height <= 0)
        {
            throw new ArgumentException("The bounding box of a tiling pattern must not be empty.", nameof(boundingBox));
        }

        return new PdfTilingPattern(boundingBox, draw, options ?? PdfTilingPatternOptions.Default);
    }

    /// <summary>
    ///     Draws the cell with a builder.
    /// </summary>
    /// <param name="builder">The builder of the cell's content stream; must not be null.</param>
    internal void Draw(PdfContentBuilder builder) => _draw(builder);

    /// <summary>
    ///     Builds the pattern stream from the drawn cell.
    /// </summary>
    /// <param name="resources">The resource dictionary of the cell, always written (possibly empty).</param>
    /// <param name="content">The content-stream bytes of the cell.</param>
    /// <param name="matrix">The matrix from the pattern's own coordinates to the default coordinate system.</param>
    /// <returns>
    ///     The stream <c>&lt;&lt;/Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox … /XStep … /YStep …
    ///     /Resources … [/Matrix …]&gt;&gt;</c>; <see cref="Matrix"/> is applied first and then
    ///     <paramref name="matrix"/>, and the entry is left out for the identity.
    /// </returns>
    internal PdfStream CreateStream(PdfDictionary resources, byte[] content, PdfMatrix matrix)
    {
        var dictionary = new PdfDictionary
        {
            [PdfNames.Type] = PatternType,
            [new PdfName("PatternType")] = new PdfInteger(1),
            [new PdfName("PaintType")] = new PdfInteger(1),
            [new PdfName("TilingType")] = new PdfInteger(1),
            [new PdfName("BBox")] = BoundingBox.ToPdfArray(),
            [new PdfName("XStep")] = new PdfReal(XStep),
            [new PdfName("YStep")] = new PdfReal(YStep),
            [PdfNames.Resources] = resources,
        };

        var combined = Matrix.Multiply(matrix);
        if (combined != PdfMatrix.Identity)
        {
            dictionary[new PdfName("Matrix")] = new PdfArray(
            [
                new PdfReal(combined.A), new PdfReal(combined.B), new PdfReal(combined.C),
                new PdfReal(combined.D), new PdfReal(combined.E), new PdfReal(combined.F),
            ]);
        }

        return PdfStream.Create(content, null, dictionary);
    }
}
