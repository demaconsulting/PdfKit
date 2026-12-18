namespace DemaConsulting.PdfKit;

/// <summary>
///     What a viewer shows next to the pages when the document is opened, as the catalog's <c>/PageMode</c> entry
///     records it (ISO 32000-2 §7.7.2).
/// </summary>
/// <remarks>
///     <see cref="PdfDocument.PageMode"/> is never absent: a document without the entry reads as
///     <see cref="UseNone"/>, the default the specification gives.
/// </remarks>
public enum PdfPageMode
{
    /// <summary>Neither the outline nor the thumbnail images are shown (<c>/UseNone</c>); the default.</summary>
    UseNone,

    /// <summary>The document outline (the bookmarks) is shown (<c>/UseOutlines</c>).</summary>
    UseOutlines,

    /// <summary>The thumbnail images of the pages are shown (<c>/UseThumbs</c>).</summary>
    UseThumbs,

    /// <summary>The document opens in full-screen mode, with no menu bar, window controls, or other windows (<c>/FullScreen</c>).</summary>
    FullScreen,

    /// <summary>The optional content group panel (the layers) is shown (<c>/UseOC</c>, PDF 1.5).</summary>
    UseOptionalContent,

    /// <summary>The attachments panel is shown (<c>/UseAttachments</c>, PDF 1.6).</summary>
    UseAttachments,
}
