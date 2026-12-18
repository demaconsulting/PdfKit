namespace DemaConsulting.PdfKit;

/// <summary>
///     Which page boundary a viewer uses as the area to view, the clip to view, the area to print, or the clip to
///     print, as the <c>/ViewArea</c>, <c>/ViewClip</c>, <c>/PrintArea</c>, and <c>/PrintClip</c> viewer preferences
///     record it (ISO 32000-2 §12.2, PDF 1.4).
/// </summary>
/// <remarks>
///     The values name the page boundaries (ISO 32000-2 §14.11.2). The viewer preference entries are null on
///     <see cref="PdfViewerPreferences"/> when the document does not say; the specification's default is
///     <see cref="CropBox"/>.
/// </remarks>
public enum PdfPageBox
{
    /// <summary>The media box, the full physical page (<c>/MediaBox</c>).</summary>
    MediaBox,

    /// <summary>The crop box, the visible region of the page (<c>/CropBox</c>).</summary>
    CropBox,

    /// <summary>The bleed box, the region the output is clipped to in a production environment (<c>/BleedBox</c>).</summary>
    BleedBox,

    /// <summary>The trim box, the intended dimensions of the finished page (<c>/TrimBox</c>).</summary>
    TrimBox,

    /// <summary>The art box, the extent of the meaningful content (<c>/ArtBox</c>).</summary>
    ArtBox,
}
