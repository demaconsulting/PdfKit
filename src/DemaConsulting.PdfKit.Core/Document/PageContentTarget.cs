using System.Runtime.CompilerServices;
using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The content target of a page: it gives the page its own resource dictionary before the first resource is
///     registered, and stores the finished content as the chosen placement requires.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="PdfContentPlacement.Replace"/> replaces the page's content. On a blank page,
///         <see cref="PdfContentPlacement.Append"/> simply adds the content. On a page that has content, it wraps the
///         existing content in <c>q</c> and <c>Q</c> (a new first part holds <c>q</c>) and adds a last part
///         <c>Q q</c> + content + <c>Q</c>, so the new content starts from the default graphics state (this assumes
///         the existing content is balanced, as valid content is) and leaves the default state behind.
///     </para>
///     <para>
///         The parts written that way are remembered: when the page's last part is still one of them, everything
///         before it already ends in the default state, so a further append only adds <c>q</c> + content +
///         <c>Q</c> without wrapping the existing content again. Repeated appends therefore add at most one level
///         of <c>q</c> nesting instead of one level each, which keeps pages well within the nesting limit of 28
///         that PDF 1.7 (ISO 32000-1) Annex C lists for readers. The parts are remembered by object identity,
///         weakly, for as long as the document holds them; a document opened again from a file wraps its existing
///         content once more on the first append, so each editing session adds at most one level.
///     </para>
///     <para>
///         Not thread-safe; one instance serves one builder. The shared record of remembered parts is thread-safe.
///     </para>
/// </remarks>
internal sealed class PageContentTarget : IContentTarget
{
    /// <summary>
    ///     The content parts that end their page in the default graphics state, because they were written by an
    ///     append after content that was already isolated in <c>q</c> and <c>Q</c>.
    /// </summary>
    /// <remarks>
    ///     A <see cref="ConditionalWeakTable{TKey, TValue}"/> keys the streams by identity without keeping them
    ///     alive, so the record needs no cleanup when a document is disposed; it is safe for concurrent use.
    /// </remarks>
    private static readonly ConditionalWeakTable<PdfStream, object> IsolatedEnds = [];

    /// <summary>
    ///     The value stored for each remembered part; only the presence of the key matters.
    /// </summary>
    private static readonly object Marker = new();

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
    public object Owner => _page;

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

        // A blank page simply gets the content
        var parts = _page.GetContentStreams();
        if (parts.Count == 0)
        {
            _page.AppendContent(content);
            return;
        }

        // Existing content that already ends in the default state needs no wrapping; other content is wrapped
        // in q … Q once, so the new content starts from the default graphics state
        var isolated = IsolatedEnds.TryGetValue(parts[^1], out _);
        if (!isolated)
        {
            _page.PrependContent("q\n"u8);
        }

        // Isolate the new content as well, and remember the part as one that ends in the default state
        var opening = isolated ? "q\n"u8 : "Q\nq\n"u8;
        var separator = content.Length > 0 && content[^1] != (byte)'\n' ? "\n"u8 : ""u8;
        byte[] part = [.. opening, .. content, .. separator, .. "Q\n"u8];
        IsolatedEnds.AddOrUpdate(_page.AddContentPart(part, atStart: false), Marker);
    }
}
