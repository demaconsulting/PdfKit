namespace DemaConsulting.PdfKit;

/// <summary>
///     The predominant reading order of the text, as the <c>/Direction</c> viewer preference records it (ISO 32000-2
///     §12.2, PDF 1.3); it affects how two-page layouts and side-by-side printing order the pages.
/// </summary>
/// <remarks>
///     <see cref="PdfViewerPreferences.Direction"/> is <see langword="null"/> when the document does not say; the
///     specification's default is <see cref="LeftToRight"/>.
/// </remarks>
public enum PdfReadingDirection
{
    /// <summary>Left to right (<c>/L2R</c>).</summary>
    LeftToRight,

    /// <summary>Right to left (<c>/R2L</c>), for example Arabic and Hebrew.</summary>
    RightToLeft,
}
