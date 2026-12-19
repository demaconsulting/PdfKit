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
///         copied into each, and the same font drawn on a hundred pages is one font dictionary. A soft mask
///         (<see cref="PdfSoftMaskDefinition"/>) is cached by instance: its group form is drawn with the mask's
///         callback once per document, when a graphics state that uses it is first added. A shading
///         (<see cref="PdfShading"/>) is cached by instance, and a shading pattern by instance and matrix. A tiling
///         pattern (<see cref="PdfTilingPattern"/>) has its cell drawn once per document, on first use, and one
///         pattern stream per instance and matrix that shares the drawn cell.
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
    ///     The transparency group forms of soft masks added so far, by mask instance.
    /// </summary>
    private readonly Dictionary<PdfSoftMaskDefinition, PdfReference> _softMaskGroups = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The shading dictionaries added so far, by shading instance.
    /// </summary>
    private readonly Dictionary<PdfShading, PdfReference> _shadings = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The shading pattern dictionaries added so far, by shading instance and matrix.
    /// </summary>
    private readonly Dictionary<(PdfShading Shading, PdfMatrix Matrix), PdfReference> _shadingPatterns = [];

    /// <summary>
    ///     The drawn cells of tiling patterns (resources and content), by pattern instance, so that a cell is drawn
    ///     once per document however many matrices the pattern is used with.
    /// </summary>
    private readonly Dictionary<PdfTilingPattern, (PdfDictionary Resources, byte[] Content)> _tilingCells =
        new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The tiling pattern streams added so far, by pattern instance and matrix.
    /// </summary>
    private readonly Dictionary<(PdfTilingPattern Pattern, PdfMatrix Matrix), PdfReference> _tilingPatterns = [];

    /// <summary>
    ///     The soft masks whose group is being drawn, to refuse a group that uses its own mask.
    /// </summary>
    private readonly HashSet<PdfSoftMaskDefinition> _inProgress = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The tiling patterns whose cell is being drawn, to refuse a cell that uses its own pattern.
    /// </summary>
    private readonly HashSet<PdfTilingPattern> _patternsInProgress = new(ReferenceEqualityComparer.Instance);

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
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the soft mask of the state draws a group that uses the mask itself, or when its callback leaves
    ///     the builder in a state that cannot be finished.
    /// </exception>
    public PdfReference GetGraphicsState(PdfExtGState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!_states.TryGetValue(state, out var reference))
        {
            // A soft mask is a dictionary that refers to its group form, which the first use draws
            PdfObject? softMask = null;
            if (state.SoftMask is { } mask)
            {
                softMask = mask.CreateEntry(mask.IsNone ? null : GetSoftMaskGroup(mask));
            }

            reference = AddObject(state.ToDictionary(softMask));
            _states[state] = reference;
        }

        return reference;
    }

    /// <summary>
    ///     Gets the reference to the shading dictionary of a shading in the document, adding it on first use.
    /// </summary>
    /// <param name="shading">The shading; must not be null.</param>
    /// <returns>The reference, the same for every call with the same shading instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="shading"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and the shading is new to it.</exception>
    public PdfReference GetShading(PdfShading shading)
    {
        ArgumentNullException.ThrowIfNull(shading);
        if (!_shadings.TryGetValue(shading, out var reference))
        {
            reference = AddObject(shading.ToDictionary());
            _shadings[shading] = reference;
        }

        return reference;
    }

    /// <summary>
    ///     Gets the reference to the shading pattern dictionary for a shading and a matrix, adding it on first use.
    /// </summary>
    /// <remarks>
    ///     The pattern is <c>&lt;&lt;/Type /Pattern /PatternType 2 /Shading … [/Matrix …]&gt;&gt;</c>; the matrix is
    ///     left out when it is the identity. Patterns with different matrices share one shading object.
    /// </remarks>
    /// <param name="shading">The shading; must not be null.</param>
    /// <param name="matrix">The matrix from pattern space to the default coordinate system of the page or form.</param>
    /// <returns>The reference, the same for every call with the same shading instance and an equal matrix.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="shading"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and the pattern is new to it.</exception>
    public PdfReference GetShadingPattern(PdfShading shading, PdfMatrix matrix)
    {
        ArgumentNullException.ThrowIfNull(shading);
        if (!_shadingPatterns.TryGetValue((shading, matrix), out var reference))
        {
            var dictionary = new PdfDictionary
            {
                [PdfNames.Type] = new PdfName("Pattern"),
                [new PdfName("PatternType")] = new PdfInteger(2),
                [new PdfName("Shading")] = GetShading(shading),
            };
            if (matrix != PdfMatrix.Identity)
            {
                dictionary[new PdfName("Matrix")] = new PdfArray(
                [
                    new PdfReal(matrix.A), new PdfReal(matrix.B), new PdfReal(matrix.C),
                    new PdfReal(matrix.D), new PdfReal(matrix.E), new PdfReal(matrix.F),
                ]);
            }

            reference = AddObject(dictionary);
            _shadingPatterns[(shading, matrix)] = reference;
        }

        return reference;
    }

    /// <summary>
    ///     Gets the reference to the tiling pattern stream for a pattern and a matrix, drawing the cell and adding the
    ///     stream on first use.
    /// </summary>
    /// <remarks>
    ///     The cell's callback runs once per document, with a builder on a <see cref="StreamContentTarget"/> that has
    ///     resources of its own; the builder is finished here when the callback did not do it. Each matrix adds one
    ///     stream that shares the drawn content and resources, with <c>/Matrix</c> the pattern's own matrix followed by
    ///     <paramref name="matrix"/> (left out for the identity).
    /// </remarks>
    /// <param name="pattern">The tiling pattern; must not be null.</param>
    /// <param name="matrix">The matrix from the pattern's coordinates to the default coordinate system of the page or form.</param>
    /// <returns>The reference, the same for every call with the same pattern instance and an equal matrix.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pattern"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the callback (indirectly) uses the pattern it draws, or leaves the builder in a state that cannot
    ///     be finished.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and the pattern is new to it.</exception>
    public PdfReference GetTilingPattern(PdfTilingPattern pattern, PdfMatrix matrix)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        if (_tilingPatterns.TryGetValue((pattern, matrix), out var reference))
        {
            return reference;
        }

        // Draw the cell once, on its first use in the document
        if (!_tilingCells.TryGetValue(pattern, out var cell))
        {
            cell = DrawTilingCell(pattern);
            _tilingCells[pattern] = cell;
        }

        reference = AddObject(pattern.CreateStream(cell.Resources, cell.Content, matrix));
        _tilingPatterns[(pattern, matrix)] = reference;
        return reference;
    }

    /// <summary>
    ///     Draws the cell of a tiling pattern with its callback.
    /// </summary>
    /// <param name="pattern">The tiling pattern.</param>
    /// <returns>The resource dictionary and the content-stream bytes of the cell.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the callback (indirectly) uses the pattern it draws, or leaves the builder in a state that cannot
    ///     be finished.
    /// </exception>
    private (PdfDictionary Resources, byte[] Content) DrawTilingCell(PdfTilingPattern pattern)
    {
        // A callback that uses the pattern it is drawing would recurse forever
        if (!_patternsInProgress.Add(pattern))
        {
            throw new InvalidOperationException("A tiling pattern cannot use itself in its own cell.");
        }

        try
        {
            (PdfDictionary Resources, byte[] Content)? drawn = null;
            var target = new StreamContentTarget(this, (resources, content) => drawn = (resources, content));
            var builder = new PdfContentBuilder(target);
            pattern.Draw(builder);
            if (!builder.IsFinished)
            {
                builder.Finish();
            }

            return drawn ?? throw new InvalidOperationException("The tiling pattern cell was not stored.");
        }
        finally
        {
            _patternsInProgress.Remove(pattern);
        }
    }

    /// <summary>
    ///     Gets the reference to the transparency group form of a soft mask in the document, drawing and adding it on
    ///     first use.
    /// </summary>
    /// <remarks>
    ///     The mask's callback runs once per document, with a builder on a <see cref="StreamContentTarget"/> that has
    ///     resources of its own; the builder is finished here when the callback did not do it.
    /// </remarks>
    /// <param name="mask">The soft mask; must not be null and not <see cref="PdfSoftMaskDefinition.None"/>.</param>
    /// <returns>The reference, the same for every call with the same mask instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="mask"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="mask"/> is <see cref="PdfSoftMaskDefinition.None"/>.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the callback (indirectly) uses the mask it draws, or leaves the builder in a state that cannot
    ///     be finished.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and the mask is new to it.</exception>
    public PdfReference GetSoftMaskGroup(PdfSoftMaskDefinition mask)
    {
        ArgumentNullException.ThrowIfNull(mask);
        if (mask.IsNone)
        {
            throw new ArgumentException("The clearing soft mask has no group.", nameof(mask));
        }

        if (_softMaskGroups.TryGetValue(mask, out var reference))
        {
            return reference;
        }

        // A callback that uses the mask it is drawing would recurse forever
        if (!_inProgress.Add(mask))
        {
            throw new InvalidOperationException("A soft mask cannot use itself in its own group.");
        }

        try
        {
            // Draw the group on a stream target that adds the form when the builder finishes
            PdfReference? added = null;
            var target = new StreamContentTarget(this, (resources, content) => added = AddObject(mask.CreateGroupForm(resources, content)));
            var builder = new PdfContentBuilder(target);
            mask.Draw(builder);
            if (!builder.IsFinished)
            {
                builder.Finish();
            }

            reference = added ?? throw new InvalidOperationException("The soft mask group was not stored.");
            _softMaskGroups[mask] = reference;
            return reference;
        }
        finally
        {
            _inProgress.Remove(mask);
        }
    }
}
