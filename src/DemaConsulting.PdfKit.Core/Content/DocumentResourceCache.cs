using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Content;

/// <summary>
///     The indirect objects that fonts, images, and graphics states have in one document, so that each is added
///     once and shared by every page and form that uses it.
/// </summary>
/// <remarks>
///     <para>
///         Fonts, images, and <see cref="PdfExtGState"/> values are document-independent, but content refers to
///         indirect objects of its own document. The cache adds each one through the document's "add object"
///         callback on first use and returns the same reference afterwards: fonts and images by instance (reference
///         identity), graphics states by value (record equality). The same image used in two documents is therefore
///         copied into each, and the same font drawn on a hundred pages is one font dictionary.
///     </para>
///     <para>
///         A document opened from a file starts with an empty cache: fonts and images its pages already contain are
///         not recognized, so drawing with a standard font adds a new font dictionary even if the file has one.
///         Form XObjects are not cached here, because each form already is one object of its document; the cache
///         identifies the document for them instead (<see cref="PdfFormXObject"/> keeps the cache of the document
///         that created it). Not thread-safe, like the document it belongs to.
///     </para>
/// </remarks>
internal sealed class DocumentResourceCache
{
    /// <summary>
    ///     The font resources added so far, by font instance.
    /// </summary>
    private readonly Dictionary<PdfFont, PdfFontResource> _fonts = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The font resources in the order they were added, the order in which they are completed.
    /// </summary>
    private readonly List<PdfFontResource> _fontOrder = [];

    /// <summary>
    ///     The image XObjects added so far, by image instance.
    /// </summary>
    private readonly Dictionary<PdfImage, PdfReference> _images = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The graphics state parameter dictionaries added so far, by value.
    /// </summary>
    private readonly Dictionary<PdfExtGState, PdfReference> _states = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="DocumentResourceCache"/> class.
    /// </summary>
    /// <param name="addObject">
    ///     Adds an indirect object to the document and returns its reference; must not be null. Whatever it throws
    ///     (for example <see cref="ObjectDisposedException"/> for a disposed document) propagates to the caller.
    /// </param>
    /// <param name="resolver">The document, used to follow indirect resource dictionaries; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public DocumentResourceCache(Func<PdfObject, PdfReference> addObject, IPdfObjectResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(addObject);
        ArgumentNullException.ThrowIfNull(resolver);
        AddObject = addObject;
        Resolver = resolver;
    }

    /// <summary>
    ///     Gets the callback that adds an indirect object to the document.
    /// </summary>
    public Func<PdfObject, PdfReference> AddObject { get; }

    /// <summary>
    ///     Gets the document, as the resolver of its objects.
    /// </summary>
    public IPdfObjectResolver Resolver { get; }

    /// <summary>
    ///     Gets or sets the structure builder of the document, once it has been created; <see langword="null"/>
    ///     before. Content builders use it to tag content, to guard against untagged content, and to find the page a
    ///     tagged form is drawn on.
    /// </summary>
    public PdfStructureBuilder? Structure { get; set; }

    /// <summary>
    ///     Gets the resource of a font in the document, creating its font dictionary on first use.
    /// </summary>
    /// <param name="font">The font; must not be null.</param>
    /// <returns>The font resource, the same instance for every call with the same font.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="font"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and the font is new to it.</exception>
    public PdfFontResource GetFont(PdfFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        if (!_fonts.TryGetValue(font, out var resource))
        {
            resource = font.CreateResource(AddObject);
            _fonts[font] = resource;
            _fontOrder.Add(resource);
        }

        return resource;
    }

    /// <summary>
    ///     Completes the objects of every font added to the document, so that they reflect every glyph shown so far.
    /// </summary>
    /// <remarks>
    ///     The document calls this before every save and before its pages are imported into another document,
    ///     because embedded fonts write their font program, widths, and ToUnicode map only then (see
    ///     <see cref="PdfFontResource.Complete"/>). Fonts are completed in the order they were added, so the result
    ///     is deterministic. Fonts that embed nothing are unaffected.
    /// </remarks>
    /// <param name="setObject">Replaces an indirect object of the document by identity; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="setObject"/> is null.</exception>
    public void CompleteFonts(Action<PdfObjectId, PdfObject> setObject)
    {
        ArgumentNullException.ThrowIfNull(setObject);
        foreach (var resource in _fontOrder)
        {
            resource.Complete(setObject);
        }
    }

    /// <summary>
    ///     Gets the reference to the image XObject of an image in the document, adding it (and its soft mask) on
    ///     first use.
    /// </summary>
    /// <param name="image">The image; must not be null.</param>
    /// <returns>The reference, the same for every call with the same image.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and the image is new to it.</exception>
    public PdfReference GetImage(PdfImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (!_images.TryGetValue(image, out var reference))
        {
            reference = image.AddTo(AddObject);
            _images[image] = reference;
        }

        return reference;
    }

    /// <summary>
    ///     Gets the reference to the graphics state parameter dictionary of a state in the document, adding it on
    ///     first use.
    /// </summary>
    /// <param name="state">The state; must not be null. Equal states share one dictionary.</param>
    /// <returns>The reference, the same for every call with an equal state.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="state"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and the state is new to it.</exception>
    public PdfReference GetGraphicsState(PdfExtGState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!_states.TryGetValue(state, out var reference))
        {
            reference = AddObject(state.ToDictionary());
            _states[state] = reference;
        }

        return reference;
    }
}
