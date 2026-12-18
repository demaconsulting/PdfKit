namespace DemaConsulting.PdfKit;

/// <summary>
///     What a viewer shows next to the pages when it leaves full-screen mode, as the <c>/NonFullScreenPageMode</c>
///     viewer preference records it (ISO 32000-2 §12.2); it applies only when
///     <see cref="PdfDocument.PageMode"/> is <see cref="PdfPageMode.FullScreen"/>.
/// </summary>
/// <remarks>
///     <see cref="PdfViewerPreferences.NonFullScreenPageMode"/> is <see langword="null"/> when the document does not
///     say; the specification's default is <see cref="UseNone"/>.
/// </remarks>
public enum PdfNonFullScreenPageMode
{
    /// <summary>Neither the outline nor the thumbnail images are shown (<c>/UseNone</c>).</summary>
    UseNone,

    /// <summary>The document outline (the bookmarks) is shown (<c>/UseOutlines</c>).</summary>
    UseOutlines,

    /// <summary>The thumbnail images of the pages are shown (<c>/UseThumbs</c>).</summary>
    UseThumbs,

    /// <summary>The optional content group panel (the layers) is shown (<c>/UseOC</c>, PDF 1.5).</summary>
    UseOptionalContent,
}
