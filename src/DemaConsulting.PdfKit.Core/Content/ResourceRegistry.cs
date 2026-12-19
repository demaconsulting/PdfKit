using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Content;

/// <summary>
///     Assigns the names under which content refers to its resources, in the resource dictionary of one page or
///     form XObject.
/// </summary>
/// <remarks>
///     <para>
///         Content names a font, image, form, graphics state, pattern, or shading by a key of a category
///         subdictionary of its <c>/Resources</c> (ISO 32000-2 §7.8.3). The registry hands out names of the form
///         <c>{prefix}{n}</c> (<c>/F1</c>, <c>/Im1</c>, <c>/Fm1</c>, <c>/GS1</c>, <c>/P1</c>, <c>/Sh1</c>), taking the first free number so that names that the
///         dictionary already holds, for example from the producer of an opened file, are never overwritten. A
///         resource that the category already holds under some name (compared by reference, so by object number) gets
///         that name again, so a page uses one name per resource even across several builders.
///     </para>
///     <para>
///         The category subdictionaries are found on first use: an indirect one is followed and edited in place (the
///         owner hands over private dictionaries; a page copies any that may be shared, see
///         <c>PdfPage.EnsureOwnResources</c>), a missing one is created as a direct dictionary, and a value that is
///         not a dictionary (damage) is replaced by a new direct dictionary. Not thread-safe; one instance serves one
///         content target.
///     </para>
/// </remarks>
internal sealed class ResourceRegistry
{
    /// <summary>
    ///     The resolver used to follow an indirect category subdictionary.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     The state of each category used so far, by category name.
    /// </summary>
    private readonly Dictionary<PdfName, Category> _categories = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="ResourceRegistry"/> class.
    /// </summary>
    /// <param name="resources">The resource dictionary to register in; must not be null. It is edited in place.</param>
    /// <param name="resolver">The resolver that follows indirect subdictionaries; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public ResourceRegistry(PdfDictionary resources, IPdfObjectResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(resolver);
        Resources = resources;
        _resolver = resolver;
    }

    /// <summary>
    ///     Gets the category name of fonts.
    /// </summary>
    public static PdfName FontCategory { get; } = new("Font");

    /// <summary>
    ///     Gets the category name of images and form XObjects.
    /// </summary>
    public static PdfName XObjectCategory { get; } = new("XObject");

    /// <summary>
    ///     Gets the category name of graphics state parameter dictionaries.
    /// </summary>
    public static PdfName ExtGStateCategory { get; } = new("ExtGState");

    /// <summary>
    ///     Gets the category name of patterns, tiling and shading (name prefix <c>P</c>).
    /// </summary>
    public static PdfName PatternCategory { get; } = new("Pattern");

    /// <summary>
    ///     Gets the category name of shading dictionaries, painted with the <c>sh</c> operator (name prefix
    ///     <c>Sh</c>).
    /// </summary>
    public static PdfName ShadingCategory { get; } = new("Shading");

    /// <summary>
    ///     Gets the resource dictionary the registry writes to.
    /// </summary>
    public PdfDictionary Resources { get; }

    /// <summary>
    ///     Gets the name under which content refers to a resource, registering it on first use.
    /// </summary>
    /// <param name="category">The category, for example <see cref="FontCategory"/>; must not be null.</param>
    /// <param name="prefix">The name prefix for new names, for example <c>F</c>; must not be null or empty.</param>
    /// <param name="reference">The reference to the resource object; must not be null.</param>
    /// <returns>
    ///     The name the category already holds for <paramref name="reference"/>, or a new name
    ///     <c>{prefix}{n}</c> with the smallest n ≥ 1 that the category does not use, now added to it.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="prefix"/> is empty.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document that owns the resources has been disposed.</exception>
    public PdfName GetName(PdfName category, string prefix, PdfReference reference)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentException.ThrowIfNullOrEmpty(prefix);
        ArgumentNullException.ThrowIfNull(reference);

        // Reuse the name the resource already has in this category
        var state = GetCategory(category);
        if (state.Names.TryGetValue(reference, out var existing))
        {
            return existing;
        }

        // Take the first numbered name the category does not hold, checking the live dictionary
        var number = 1;
        PdfName name;
        do
        {
            name = new PdfName(prefix + number.ToString(System.Globalization.CultureInfo.InvariantCulture));
            number++;
        }
        while (state.Dictionary.ContainsKey(name));

        state.Dictionary[name] = reference;
        state.Names[reference] = name;
        return name;
    }

    /// <summary>
    ///     Finds or creates the subdictionary of a category and indexes the references it already holds.
    /// </summary>
    /// <param name="category">The category name.</param>
    /// <returns>The category state.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document that owns the resources has been disposed.</exception>
    private Category GetCategory(PdfName category)
    {
        if (_categories.TryGetValue(category, out var state))
        {
            return state;
        }

        // Follow an indirect subdictionary, create a missing one, and replace a damaged value
        if (_resolver.Resolve(Resources.Get(category)) is not PdfDictionary dictionary)
        {
            dictionary = [];
            Resources[category] = dictionary;
        }

        // Index the existing references so a resource registered before keeps its name (the first name wins)
        state = new Category(dictionary);
        foreach (var (key, value) in dictionary)
        {
            if (value is PdfReference reference)
            {
                state.Names.TryAdd(reference, key);
            }
        }

        _categories[category] = state;
        return state;
    }

    /// <summary>
    ///     The subdictionary of one category and the names of the references it holds.
    /// </summary>
    /// <param name="Dictionary">The category subdictionary, edited in place.</param>
    private sealed record Category(PdfDictionary Dictionary)
    {
        /// <summary>
        ///     Gets the name of every reference the subdictionary holds, by reference (compared by object identity).
        /// </summary>
        public Dictionary<PdfReference, PdfName> Names { get; } = [];
    }
}
