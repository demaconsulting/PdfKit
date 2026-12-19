using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Content;

/// <summary>
///     The content target of a content stream that is not a page or a form XObject of the caller: the group of a soft
///     mask, and later the cell of a tiling pattern. It has its own resource dictionary and hands the finished
///     content and that dictionary to a delegate that builds the stream.
/// </summary>
/// <remarks>
///     The owner is a token of its own, so the builder neither numbers marked content for the stream
///     (<see cref="PdfContentBuilder.Tag"/> refuses to tag) nor reports untagged drawing in it: the stream is the
///     part of a graphics state or pattern, not of the page's content. The resource dictionary is always written
///     (empty when nothing is used), because a content stream must not inherit resource names. Not thread-safe.
/// </remarks>
internal sealed class StreamContentTarget : IContentTarget
{
    /// <summary>
    ///     The resource dictionary of the stream.
    /// </summary>
    private readonly PdfDictionary _resources = [];

    /// <summary>
    ///     The delegate that builds the stream from the resources and the content.
    /// </summary>
    private readonly Action<PdfDictionary, byte[]> _store;

    /// <summary>
    ///     The registry of the stream's resources, created on first use.
    /// </summary>
    private ResourceRegistry? _registry;

    /// <summary>
    ///     Initializes a new instance of the <see cref="StreamContentTarget"/> class.
    /// </summary>
    /// <param name="resourceCache">The resource cache of the document that the stream belongs to; must not be null.</param>
    /// <param name="store">
    ///     Called once with the resource dictionary and the content-stream bytes when the builder finishes; must not
    ///     be null. Whatever it throws propagates from <see cref="PdfContentBuilder.Finish"/>.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public StreamContentTarget(DocumentResourceCache resourceCache, Action<PdfDictionary, byte[]> store)
    {
        ArgumentNullException.ThrowIfNull(resourceCache);
        ArgumentNullException.ThrowIfNull(store);
        ResourceCache = resourceCache;
        _store = store;
    }

    /// <inheritdoc />
    public DocumentResourceCache ResourceCache { get; }

    /// <inheritdoc />
    public object Owner => this;

    /// <inheritdoc />
    public ResourceRegistry GetResources() => _registry ??= new ResourceRegistry(_resources, ResourceCache.Resolver);

    /// <inheritdoc />
    public void WriteContent(byte[] content) => _store(_resources, content);
}
