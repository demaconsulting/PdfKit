using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Walks a document's page tree and produces its pages in order, with their inherited attributes.
/// </summary>
/// <remarks>
///     <para>
///         The page tree (ISO 32000-2 §7.7.3) is a tree of <c>/Pages</c> nodes whose leaves are <c>/Page</c>
///         objects. The walk visits the kids of each node in order, so the pages come out in document order.
///         <c>/Resources</c>, <c>/MediaBox</c>, <c>/CropBox</c>, and <c>/Rotate</c> are inheritable: a node that
///         does not define one uses its parent's effective value.
///     </para>
///     <para>
///         Damaged trees are read as far as they make sense. A node without <c>/Type</c> is a <c>/Pages</c> node
///         when it has a <c>/Kids</c> array and a page otherwise; kids that are not dictionaries are skipped; a
///         node reached a second time (a cycle, or a node listed twice) is skipped, so the walk ends and no page
///         appears twice; <c>/Count</c> is not trusted. Invalid inheritable values are ignored in favor of the
///         inherited ones. Only a tree deeper than <see cref="MaxDepth"/>, or deeper than the stack space left on the
///         calling thread allows, is reported, because it cannot be walked safely.
///     </para>
///     <para>
///         Each page records its ancestry, the nodes from the root to its parent (<see cref="PageTreeNode"/>), so
///         that pages can be inserted next to it, removed from its parent, and moved with their inherited
///         attributes, and the node's raw crop box, so that the effective crop box can be recomputed when the media
///         box changes.
///     </para>
///     <para>
///         The class is stateless; each call keeps its state in locals and is as thread-safe as the resolver it is
///         given.
///     </para>
/// </remarks>
internal static class PageTree
{
    /// <summary>
    ///     The deepest nesting of page tree nodes that is walked.
    /// </summary>
    /// <remarks>
    ///     Balanced trees of millions of pages are a few levels deep; 64 levels leaves ample room while keeping the
    ///     work of a hostile chain of distinct nodes small; the stack check at each level keeps the recursion
    ///     safe on threads with small stacks.
    /// </remarks>
    public const int MaxDepth = 64;

    /// <summary>
    ///     The media box used when no node defines one: US Letter, 612 by 792 points.
    /// </summary>
    public static readonly PdfRectangle DefaultMediaBox = new(0, 0, 612, 792);

    /// <summary>
    ///     Builds the page list of a document.
    /// </summary>
    /// <param name="catalog">The document catalog; must not be null.</param>
    /// <param name="resolver">The resolver that loads objects, normally the document; must not be null.</param>
    /// <returns>The pages in document order; empty when the tree has no pages.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the catalog has no <c>/Pages</c> dictionary, the tree is deeper than <see cref="MaxDepth"/>
    ///     or than the stack space left on the calling thread allows, or loading a node fails.
    /// </exception>
    public static IReadOnlyList<PdfPage> Build(PdfDictionary catalog, IPdfObjectResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(resolver);

        // The root must exist; everything below it is read tolerantly
        var rootEntry = catalog.Get(PdfName.Pages);
        if (resolver.Resolve(rootEntry) is not PdfDictionary root)
        {
            throw new PdfFormatException("The document catalog has no /Pages dictionary.");
        }

        var walk = new Walk(resolver);
        var inherited = new Inherited(null, null, null, 0);
        walk.Visit(root, (rootEntry as PdfReference)?.Id, inherited, depth: 0);
        return walk.Pages.AsReadOnly();
    }

    /// <summary>
    ///     Finds the root node of a document's page tree.
    /// </summary>
    /// <param name="catalog">The document catalog; must not be null.</param>
    /// <param name="resolver">The resolver that loads objects; must not be null.</param>
    /// <returns>The root node, with its identifier when it is an indirect object.</returns>
    /// <exception cref="PdfFormatException">Thrown when the catalog has no <c>/Pages</c> dictionary.</exception>
    public static PageTreeNode FindRoot(PdfDictionary catalog, IPdfObjectResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(resolver);
        var rootEntry = catalog.Get(PdfName.Pages);
        return resolver.Resolve(rootEntry) is PdfDictionary root
            ? new PageTreeNode(root, (rootEntry as PdfReference)?.Id)
            : throw new PdfFormatException("The document catalog has no /Pages dictionary.");
    }

    /// <summary>
    ///     The inheritable attributes in effect at a node.
    /// </summary>
    /// <param name="Resources">The effective resources, or <see langword="null"/> when none is defined.</param>
    /// <param name="MediaBox">The effective media box, or <see langword="null"/> when none is defined.</param>
    /// <param name="CropBox">The effective crop box, or <see langword="null"/> when none is defined.</param>
    /// <param name="Rotation">The effective rotation, normalized to 0, 90, 180, or 270.</param>
    private sealed record Inherited(PdfDictionary? Resources, PdfRectangle? MediaBox, PdfRectangle? CropBox, int Rotation);

    /// <summary>
    ///     The state of one walk: the resolver, the nodes visited, the path to the current node, and the pages
    ///     found.
    /// </summary>
    /// <param name="resolver">The resolver that loads objects.</param>
    private sealed class Walk(IPdfObjectResolver resolver)
    {
        /// <summary>
        ///     The node dictionaries visited so far, by identity; the document returns the same instance for the
        ///     same object, so this also catches cycles through references.
        /// </summary>
        private readonly HashSet<PdfDictionary> _visited = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        ///     The <c>/Pages</c> nodes from the root to the node being visited.
        /// </summary>
        private readonly List<PageTreeNode> _path = [];

        /// <summary>
        ///     Gets the pages found so far, in document order.
        /// </summary>
        public List<PdfPage> Pages { get; } = [];

        /// <summary>
        ///     Visits a node: records a page, or visits the kids of a <c>/Pages</c> node.
        /// </summary>
        /// <param name="node">The node dictionary.</param>
        /// <param name="id">The node's object identifier, or <see langword="null"/> when it is direct.</param>
        /// <param name="parent">The attributes inherited from the parent.</param>
        /// <param name="depth">The depth of the node; the root is 0.</param>
        /// <exception cref="PdfFormatException">
        ///     Thrown when the depth exceeds <see cref="MaxDepth"/>, or (as a refusal) when the stack space left
        ///     on the calling thread is running out.
        /// </exception>
        public void Visit(PdfDictionary node, PdfObjectId? id, Inherited parent, int depth)
        {
            // A node seen before ends this branch; a chain deeper than the limit, or than the stack allows, is
            // reported
            if (!_visited.Add(node))
            {
                return;
            }

            if (depth > MaxDepth)
            {
                throw new PdfFormatException($"The page tree is nested deeper than {MaxDepth} levels.");
            }

            PdfFormatException.EnsureSufficientStack();

            // Apply the node's own inheritable attributes over the inherited ones
            var current = ApplyAttributes(node, parent);

            // A /Pages node (or an untyped node with /Kids) has kids; anything else is a page
            var type = resolver.Resolve(node.Get(PdfName.Type)) as PdfName;
            var kids = resolver.Resolve(node.Get(PdfName.Kids)) as PdfArray;
            var isNode = type == PdfName.Pages || (type != PdfName.Page && kids is not null);
            if (!isNode)
            {
                AddPage(node, id, current);
                return;
            }

            // A /Pages node without a /Kids array has no pages
            if (kids is null)
            {
                return;
            }

            _path.Add(new PageTreeNode(node, id));
            foreach (var kid in kids)
            {
                if (resolver.Resolve(kid) is PdfDictionary child)
                {
                    Visit(child, (kid as PdfReference)?.Id, current, depth + 1);
                }
            }

            _path.RemoveAt(_path.Count - 1);
        }

        /// <summary>
        ///     Combines a node's inheritable attributes with those of its parent.
        /// </summary>
        /// <param name="node">The node dictionary.</param>
        /// <param name="parent">The attributes inherited from the parent.</param>
        /// <returns>The attributes in effect at the node.</returns>
        private Inherited ApplyAttributes(PdfDictionary node, Inherited parent)
        {
            var resources = resolver.Resolve(node.Get(PdfName.Resources)) as PdfDictionary ?? parent.Resources;
            var mediaBox = PdfRectangle.TryRead(node.Get(PdfName.MediaBox), resolver, out var media)
                ? media
                : parent.MediaBox;
            var cropBox = PdfRectangle.TryRead(node.Get(PdfName.CropBox), resolver, out var crop)
                ? crop
                : parent.CropBox;
            var rotation = ReadRotation(node.Get(PdfName.Rotate), parent.Rotation);
            return new Inherited(resources, mediaBox, cropBox, rotation);
        }

        /// <summary>
        ///     Reads a <c>/Rotate</c> value, normalized to 0, 90, 180, or 270.
        /// </summary>
        /// <param name="value">The node's own <c>/Rotate</c> entry, or <see langword="null"/>.</param>
        /// <param name="inherited">The rotation inherited from the parent.</param>
        /// <returns>
        ///     The inherited rotation when the node defines none or a non-number; 0 when the value is not a multiple
        ///     of 90; otherwise the value modulo 360.
        /// </returns>
        private int ReadRotation(PdfObject? value, int inherited)
        {
            if (resolver.Resolve(value) is not PdfNumber number)
            {
                return inherited;
            }

            var degrees = number.ToDouble();
            if (!double.IsInteger(degrees) || Math.Abs(degrees) > int.MaxValue)
            {
                return 0;
            }

            var whole = (int)degrees;
            return whole % 90 == 0 ? ((whole % 360) + 360) % 360 : 0;
        }

        /// <summary>
        ///     Records a page with its effective attributes.
        /// </summary>
        /// <param name="node">The page dictionary.</param>
        /// <param name="id">The page's object identifier, or <see langword="null"/> when it is direct.</param>
        /// <param name="attributes">The attributes in effect at the page.</param>
        private void AddPage(PdfDictionary node, PdfObjectId? id, Inherited attributes)
        {
            // Default the media box, then limit the crop box to it (falling back to the media box)
            var mediaBox = attributes.MediaBox ?? DefaultMediaBox;
            var cropBox = attributes.CropBox?.Intersect(mediaBox) ?? mediaBox;
            var resources = attributes.Resources ?? new PdfDictionary();
            Pages.Add(new PdfPage(
                resolver,
                Pages.Count,
                id,
                node,
                mediaBox,
                cropBox,
                attributes.Rotation,
                resources,
                _path.ToList().AsReadOnly(),
                attributes.CropBox));
        }
    }
}

/// <summary>
///     One <c>/Pages</c> node on the path from the root of a page tree to a page.
/// </summary>
/// <remarks>
///     Recorded by <see cref="PageTree"/> for every page, so that page editing can reach the page's parent and the
///     ancestors whose inheritable attributes the page uses. Immutable, except that <paramref name="Node"/> is the
///     document's mutable dictionary.
/// </remarks>
/// <param name="Node">The node dictionary.</param>
/// <param name="Id">The node's object identifier, or <see langword="null"/> when it is written directly in its parent.</param>
internal sealed record PageTreeNode(PdfDictionary Node, PdfObjectId? Id);
