using DemaConsulting.PdfKit.Content;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The content target of a page: it gives the page its own resource dictionary before the first resource is
///     registered, and stores the finished content as the chosen placement requires.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="PdfContentPlacement.Replace"/> replaces the page's content. <see cref="PdfContentPlacement.Append"/>
///         on a page that has content wraps the existing content in <c>q</c> and <c>Q</c>: a new first part holds
///         <c>q</c>, and the new last part holds <c>Q</c> followed by the new content, so the new content starts from
///         the default graphics state (this assumes the existing content is balanced, as valid content is). On a
///         blank page the content is simply added.
///     </para>
///     <para>
///         Not thread-safe; one instance serves one builder.
///     </para>
/// </remarks>
internal sealed class PageContentTarget : IContentTarget
{
    /// <summary>
    ///     The page.
    /// </summary>
    private readonly PdfPage _page;

    /// <summary>
    ///     Where the new content goes.
    /// </summary>
    private readonly PdfContentPlacement _placement;

    /// <summary>
    ///     The registry of the page's own resources, created on first use.
    /// </summary>
    private ResourceRegistry? _registry;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PageContentTarget"/> class.
    /// </summary>
    /// <param name="page">The page; must belong to a document (have a tracker and a resource cache).</param>
    /// <param name="placement">Where the new content goes; must be defined.</param>
    /// <param name="resourceCache">The resource cache of the page's document; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public PageContentTarget(PdfPage page, PdfContentPlacement placement, DocumentResourceCache resourceCache)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(resourceCache);
        _page = page;
        _placement = placement;
        ResourceCache = resourceCache;
    }

    /// <inheritdoc />
    public DocumentResourceCache ResourceCache { get; }

    /// <inheritdoc />
    public ResourceRegistry GetResources() =>
        _registry ??= new ResourceRegistry(_page.EnsureOwnResources(), ResourceCache.Resolver);

    /// <inheritdoc />
    public void WriteContent(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (_placement == PdfContentPlacement.Replace)
        {
            _page.SetContent(content);
            return;
        }

        // Isolate existing content in q … Q, so the new content starts from the default graphics state
        if (_page.GetContentStreams().Count == 0)
        {
            _page.AppendContent(content);
            return;
        }

        _page.PrependContent("q\n"u8);
        byte[] closing = [.. "Q\n"u8, .. content];
        _page.AppendContent(closing);
    }
}
