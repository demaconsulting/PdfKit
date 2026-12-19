using System.Text;
using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     A content target test double that stands in for a page: it records the finished content and keeps its
///     resources in an in-memory dictionary, with a resource cache whose added objects go to a
///     <see cref="TestImageCollector"/>.
/// </summary>
/// <remarks>
///     The content builder tests use it instead of a real page, so that they exercise the builder (with its
///     documented dependencies: the resource registry, the resource cache, fonts, and images) without the Document
///     subsystem. Not thread-safe; each test creates its own instance.
/// </remarks>
internal sealed class RecordingContentTarget : IContentTarget
{
    /// <summary>
    ///     The registry of <see cref="Resources"/>, created on first use.
    /// </summary>
    private ResourceRegistry? _registry;

    /// <summary>
    ///     Initializes a new instance of the <see cref="RecordingContentTarget"/> class.
    /// </summary>
    /// <param name="cache">The resource cache to use, or <see langword="null"/> for a new one backed by <see cref="Objects"/>.</param>
    public RecordingContentTarget(DocumentResourceCache? cache = null)
    {
        ResourceCache = cache ?? new DocumentResourceCache(Objects.Add, new TestObjectResolver(), Objects.Discard);
    }

    /// <summary>
    ///     Gets the collector of the objects the resource cache adds.
    /// </summary>
    public TestImageCollector Objects { get; } = new();

    /// <summary>
    ///     Gets the target's resource dictionary.
    /// </summary>
    public PdfDictionary Resources { get; } = [];

    /// <summary>
    ///     Gets the content written by each <see cref="WriteContent"/> call, in order.
    /// </summary>
    public List<byte[]> Writes { get; } = [];

    /// <summary>
    ///     Gets the number of <see cref="GetResources"/> calls, so tests can prove that drawing without resources
    ///     does not touch them.
    /// </summary>
    public int ResourceRequests { get; private set; }

    /// <summary>
    ///     Gets the content of the single <see cref="WriteContent"/> call as text, one character per byte (Latin-1), so font codes above 127 stay visible.
    /// </summary>
    public string Text => Encoding.Latin1.GetString(Assert.Single(Writes));

    /// <inheritdoc />
    public DocumentResourceCache ResourceCache { get; }

    /// <inheritdoc />
    public object Owner => this;

    /// <inheritdoc />
    public ResourceRegistry GetResources()
    {
        ResourceRequests++;
        return _registry ??= new ResourceRegistry(Resources, ResourceCache.Resolver);
    }

    /// <inheritdoc />
    public void WriteContent(byte[] content) => Writes.Add(content);

    /// <summary>
    ///     Gets the entries of a category subdictionary of the resources.
    /// </summary>
    /// <param name="category">The category, for example <c>Font</c>.</param>
    /// <returns>The category subdictionary.</returns>
    public PdfDictionary Category(string category) => Assert.IsType<PdfDictionary>(Resources[category]);
}
