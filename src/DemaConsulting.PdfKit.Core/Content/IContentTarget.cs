namespace DemaConsulting.PdfKit.Content;

/// <summary>
///     The place a <see cref="PdfContentBuilder"/> writes to: a page or a form XObject.
/// </summary>
/// <remarks>
///     The builder knows nothing of pages or forms; it asks its target for the document's resource cache and the
///     target's resource registry while it builds, and hands the finished content to the target exactly once. This
///     keeps the Content subsystem independent of the Document subsystem and lets tests use a recording double.
///     Implementations are not thread-safe.
/// </remarks>
internal interface IContentTarget
{
    /// <summary>
    ///     Gets the resource cache of the document that the content belongs to.
    /// </summary>
    DocumentResourceCache ResourceCache { get; }

    /// <summary>
    ///     Gets the page or form XObject that the content is for: a <see cref="PdfPage"/> or a
    ///     <see cref="PdfFormXObject"/>; test doubles return themselves.
    /// </summary>
    /// <remarks>
    ///     Tagging needs it to number marked content per page or form, and to tell pages (whose content structure may
    ///     guard) from forms.
    /// </remarks>
    object Owner { get; }

    /// <summary>
    ///     Gets the registry of the target's resource dictionary, preparing the dictionary on first use.
    /// </summary>
    /// <remarks>
    ///     A page target makes sure the page has a resource dictionary of its own before the first resource is
    ///     registered, so that registering never changes resources that other pages inherit.
    /// </remarks>
    /// <returns>The registry; the same instance for every call.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    ResourceRegistry GetResources();

    /// <summary>
    ///     Stores the finished content in the target.
    /// </summary>
    /// <param name="content">The content-stream bytes; never null.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the target's existing content cannot be read.</exception>
    void WriteContent(byte[] content);
}
