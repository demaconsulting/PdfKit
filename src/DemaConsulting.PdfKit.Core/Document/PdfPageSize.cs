namespace DemaConsulting.PdfKit;

/// <summary>
///     Common paper sizes as page media boxes, in default user space units (points, 1/72 inch), portrait.
/// </summary>
/// <remarks>
///     <para>
///         Each size is a rectangle with its lower-left corner at the origin, ready for
///         <see cref="PdfDocument.AddPage"/> and <see cref="PdfDocument.InsertPage"/>. The ISO 216 sizes are
///         defined in millimeters and are given here rounded to two decimal places, as most PDF writers do; the
///         North American sizes are whole points. For landscape, swap the width and height, for example
///         <c>new PdfRectangle(0, 0, PdfPageSize.A4.Height, PdfPageSize.A4.Width)</c>, or set
///         <see cref="PdfPage.Rotation"/>.
///     </para>
///     <para>
///         The class is static and its values are immutable, so it is thread-safe.
///     </para>
/// </remarks>
public static class PdfPageSize
{
    /// <summary>
    ///     Gets the US Letter size: 8.5 by 11 inches, 612 by 792 points.
    /// </summary>
    public static PdfRectangle Letter { get; } = new(0, 0, 612, 792);

    /// <summary>
    ///     Gets the US Legal size: 8.5 by 14 inches, 612 by 1008 points.
    /// </summary>
    public static PdfRectangle Legal { get; } = new(0, 0, 612, 1008);

    /// <summary>
    ///     Gets the ISO A3 size: 297 by 420 millimeters, 841.89 by 1190.55 points.
    /// </summary>
    public static PdfRectangle A3 { get; } = new(0, 0, 841.89, 1190.55);

    /// <summary>
    ///     Gets the ISO A4 size: 210 by 297 millimeters, 595.28 by 841.89 points.
    /// </summary>
    public static PdfRectangle A4 { get; } = new(0, 0, 595.28, 841.89);

    /// <summary>
    ///     Gets the ISO A5 size: 148 by 210 millimeters, 419.53 by 595.28 points.
    /// </summary>
    public static PdfRectangle A5 { get; } = new(0, 0, 419.53, 595.28);
}
