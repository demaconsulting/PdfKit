namespace DemaConsulting.PdfKit;

/// <summary>
///     The source of a clipping path reported by <see cref="PdfContentDevice.Clip"/>.
/// </summary>
public enum PdfClipKind
{
    /// <summary>
    ///     The current path, marked by <c>W</c> or <c>W*</c> and applied at the next painting operator.
    /// </summary>
    Path,

    /// <summary>
    ///     The bounding box (<c>/BBox</c>) of a form XObject being drawn.
    /// </summary>
    FormBoundingBox,

    /// <summary>
    ///     The text shown in a clipping rendering mode (<c>Tr</c> 4 to 7), applied at <c>ET</c>; reported as the
    ///     union of the glyph boxes, since glyph outlines are not read.
    /// </summary>
    Text,
}
