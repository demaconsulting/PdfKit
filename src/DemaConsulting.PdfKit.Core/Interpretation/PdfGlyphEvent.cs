namespace DemaConsulting.PdfKit;

/// <summary>
///     The event of one glyph being shown by a text-showing operator, passed to
///     <see cref="PdfContentDevice.ShowGlyph"/>.
/// </summary>
/// <remarks>
///     <para>
///         The interpreter splits each shown string into character codes with the font's codespace and reports one
///         event per code, with everything a text extractor or renderer needs: the code and its bytes, the decoded
///         text, CID, glyph ID, and glyph name, the width, the text rendering matrix, and the glyph's origin, advance,
///         and box in page space.
///     </para>
///     <para>
///         <b>Glyph box.</b> Horizontally from the origin to the glyph's width; vertically from the descent to the
///         ascent of the font descriptor (else its font bounding box, else the standard 14 font's metrics, else
///         −0.2 to 0.8 em); for Type 3 fonts, vertically the <c>/FontBBox</c> mapped by the font matrix. For vertical
///         writing the box is moved by the glyph's position vector so that it hangs below the origin. The box is an
///         estimate: glyph outlines are not read.
///     </para>
///     <para>
///         An immutable value.
///     </para>
/// </remarks>
public readonly record struct PdfGlyphEvent
{
    /// <summary>
    ///     Gets the font the glyph is shown in.
    /// </summary>
    public required PdfDocumentFont Font { get; init; }

    /// <summary>
    ///     Gets the bytes of the character code in the shown string.
    /// </summary>
    public ReadOnlyMemory<byte> Bytes { get; init; }

    /// <summary>
    ///     Gets the character code.
    /// </summary>
    public int CharacterCode { get; init; }

    /// <summary>
    ///     Gets the number of bytes of the code (1 for simple fonts, 1 to 4 for composite fonts).
    /// </summary>
    public int CodeLength => Bytes.Length;

    /// <summary>
    ///     Gets the Unicode text the code shows (<see cref="PdfDocumentFont.GetUnicode"/>), or null when unknown.
    /// </summary>
    public string? Unicode { get; init; }

    /// <summary>
    ///     Gets the CID of the code for composite fonts, or null.
    /// </summary>
    public int? Cid { get; init; }

    /// <summary>
    ///     Gets the glyph ID in the embedded font program, or null when it cannot be determined.
    /// </summary>
    public int? GlyphId { get; init; }

    /// <summary>
    ///     Gets the glyph name, or null.
    /// </summary>
    public string? GlyphName { get; init; }

    /// <summary>
    ///     Gets the font size of the text state (<c>Tf</c>), in unscaled text space units.
    /// </summary>
    public double FontSize { get; init; }

    /// <summary>
    ///     Gets the glyph's horizontal width w0 in text space units at font size 1.
    /// </summary>
    public double Width { get; init; }

    /// <summary>
    ///     Gets the text rendering matrix [Tfs × Th 0 0 Tfs 0 Trise] × Tm × CTM (ISO 32000-2 §9.4.4), which maps text
    ///     space at font size 1 to page space at the glyph's origin; for a Type 3 glyph, the glyph procedure runs with
    ///     the font matrix × this matrix.
    /// </summary>
    public PdfMatrix TextRenderingMatrix { get; init; }

    /// <summary>
    ///     Gets the glyph's origin in page space: where the text matrix places it (for vertical writing, its vertical
    ///     origin).
    /// </summary>
    public (double X, double Y) Origin { get; init; }

    /// <summary>
    ///     Gets the displacement to the next glyph's origin in page space, including character spacing, word spacing,
    ///     and horizontal scaling (but not the <c>TJ</c> adjustments that may follow).
    /// </summary>
    public (double X, double Y) Advance { get; init; }

    /// <summary>
    ///     Gets the glyph box in page space (see the remarks).
    /// </summary>
    public PdfQuadrilateral Quad { get; init; }

    /// <summary>
    ///     Gets the axis-aligned bounds of <see cref="Quad"/> in page space.
    /// </summary>
    public PdfRectangle Bounds { get; init; }

    /// <summary>
    ///     Gets the text rendering mode the glyph is shown with.
    /// </summary>
    public PdfTextRenderingMode RenderingMode { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the glyph is invisible (rendering mode 3): searchable text such as the text
    ///     layer of a scanned page.
    /// </summary>
    public bool IsInvisible => RenderingMode == PdfTextRenderingMode.Invisible;

    /// <summary>
    ///     Gets a value indicating whether the font writes vertically.
    /// </summary>
    public bool IsVertical { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the font is a Type 3 font, whose glyph procedure is interpreted after this
    ///     event when the options ask for it.
    /// </summary>
    public bool IsType3 { get; init; }

    /// <summary>
    ///     Gets the zero-based index of the glyph among the glyphs of its operation (counting across the strings of a
    ///     <c>TJ</c> array).
    /// </summary>
    public int IndexInOperation { get; init; }

    /// <summary>
    ///     Gets where the text-showing operation is.
    /// </summary>
    public PdfContentLocation Location { get; init; }

    /// <summary>
    ///     Gets the graphics state in effect (font, size, colors, and text state).
    /// </summary>
    public required PdfGraphicsState State { get; init; }

    /// <summary>
    ///     Gets the innermost open marked-content sequence, or null.
    /// </summary>
    public PdfMarkedContent? MarkedContent { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the glyph is inside optional content that is off (a marked-content sequence
    ///     or form with an <c>/OC</c> entry that is hidden in <see cref="PdfInterpreterOptions.OptionalContent"/>).
    ///     False unless the document has optional content; the glyph is reported either way unless
    ///     <see cref="PdfInterpreterOptions.SkipHiddenOptionalContent"/> is set.
    /// </summary>
    public bool IsOptionalContentHidden { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the glyph box lies entirely outside the clip in effect
    ///     (<see cref="PdfGraphicsState.IsOutsideClip"/> of <see cref="State"/> applied to <see cref="Bounds"/>).
    /// </summary>
    /// <remarks>
    ///     Approximate in the conservative direction: the clip is its axis-aligned bounds and the glyph box is the
    ///     font-metric estimate, so a glyph partly or barely inside is not clipped out.
    /// </remarks>
    public bool IsClippedOut => State.IsOutsideClip(Bounds);
}
