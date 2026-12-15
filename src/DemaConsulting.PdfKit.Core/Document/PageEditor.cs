using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Inserts, removes, and moves pages in a document's page tree, keeping the tree's counts and each page's
///     effective attributes correct.
/// </summary>
/// <remarks>
///     <para>
///         The editor works on the page tree in place, without rebalancing it. A page is inserted into the parent
///         of the page currently at the target position, just before it, or after the last page in that page's
///         parent when appending, or into the root of an empty tree. A removed page leaves its parent, and parents
///         left without kids are removed from the tree up to (not including) the root. After every edit the tree is
///         walked again and <c>/Count</c> is rewritten on every node whose page count changed; unchanged counts are
///         left alone, so an incremental save writes only the nodes that really changed.
///     </para>
///     <para>
///         <c>/Resources</c>, <c>/MediaBox</c>, <c>/CropBox</c>, and <c>/Rotate</c> are inherited from ancestors
///         (ISO 32000-2 §7.7.3.4). A page that moves to another parent first receives the values it inherited from
///         its old ancestors as entries of its own (references stay references, direct values are copied), so its
///         appearance does not change. A page placed under a new parent then gets explicit defaults where it has no
///         value at all: US Letter for <c>/MediaBox</c> and an empty dictionary for <c>/Resources</c> always, and its
///         media box as <c>/CropBox</c> and 0 for <c>/Rotate</c> when its new ancestors define them.
///     </para>
///     <para>
///         Nodes that are edited and referred to by <c>/Parent</c> must be indirect objects; a direct node on the
///         path of an edit is reported as an unsupported feature. The class is stateless; it must not run
///         concurrently with other use of the document.
///     </para>
/// </remarks>
internal static class PageEditor
{
    /// <summary>
    ///     The inheritable page attributes, in the order they are materialized.
    /// </summary>
    private static readonly PdfName[] InheritableKeys = [PdfNames.Resources, PdfNames.MediaBox, PdfNames.CropBox, PdfNames.Rotate];

    /// <summary>
    ///     Finds where pages inserted at a position of the page list go in the page tree, without changing anything.
    /// </summary>
    /// <param name="catalog">The document catalog.</param>
    /// <param name="resolver">The resolver of the document's objects.</param>
    /// <param name="pages">The current page list.</param>
    /// <param name="index">The position the first inserted page will have, from 0 to the page count.</param>
    /// <returns>The insertion point.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is outside 0 to the page count.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the parent node is not an indirect object.</exception>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page list does not match the page tree.</exception>
    public static InsertionPoint FindInsertionPoint(
        PdfDictionary catalog,
        IPdfObjectResolver resolver,
        IReadOnlyList<PdfPage> pages,
        int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, pages.Count);

        // An empty tree takes pages at the end of its root
        if (pages.Count == 0)
        {
            var root = PageTree.FindRoot(catalog, resolver);
            var rootKids = GetOrCreateKids(root.Node, resolver);
            return CreatePoint([root], rootKids.Count);
        }

        // Otherwise next to the page now at the position, or after the last page
        var neighbor = index < pages.Count ? pages[index] : pages[^1];
        var ancestors = RequireAncestors(neighbor);
        var kids = GetOrCreateKids(ancestors[^1].Node, resolver);
        var position = IndexOfKid(kids, neighbor.Dictionary, resolver) + (index < pages.Count ? 0 : 1);
        return CreatePoint(ancestors, position);
    }

    /// <summary>
    ///     Inserts page objects at an insertion point, in order, setting their <c>/Parent</c> and the defaults their
    ///     new position requires.
    /// </summary>
    /// <param name="point">The insertion point from <see cref="FindInsertionPoint"/>.</param>
    /// <param name="newPages">The page objects: their references and dictionaries.</param>
    /// <param name="resolver">The resolver of the document's objects.</param>
    /// <param name="applyDefaults">
    ///     Whether the pages come from outside the parent (new, imported, or moved from another parent) and need the
    ///     defaults of their new position; <see langword="false"/> for a page that stays under the same parent.
    /// </param>
    public static void InsertAt(
        InsertionPoint point,
        IReadOnlyList<(PdfReference Reference, PdfDictionary Page)> newPages,
        IPdfObjectResolver resolver,
        bool applyDefaults = true)
    {
        var kids = GetOrCreateKids(point.Ancestors[^1].Node, resolver);
        var position = point.Position;
        foreach (var (reference, page) in newPages)
        {
            page[PdfNames.Parent] = new PdfReference(point.ParentId);
            if (applyDefaults)
            {
                ApplyDefaults(page, point.Ancestors, resolver);
            }

            kids.Insert(position++, reference);
        }
    }

    /// <summary>
    ///     Removes a page from the page tree, pruning parents left without kids.
    /// </summary>
    /// <param name="pages">The current page list.</param>
    /// <param name="index">The position of the page to remove.</param>
    /// <param name="resolver">The resolver of the document's objects.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is not a page position.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the page is the root of the page tree.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page list does not match the page tree.</exception>
    public static void Remove(IReadOnlyList<PdfPage> pages, int index, IPdfObjectResolver resolver)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, pages.Count);
        var page = pages[index];
        var ancestors = RequireAncestors(page);
        Detach(page.Dictionary, ancestors, resolver);
    }

    /// <summary>
    ///     Moves a page to another position of the page list, keeping its effective attributes.
    /// </summary>
    /// <param name="pages">The current page list.</param>
    /// <param name="fromIndex">The position of the page to move.</param>
    /// <param name="toIndex">The position the page has after the move.</param>
    /// <param name="resolver">The resolver of the document's objects.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an index is not a page position.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the page or its new parent is not an indirect object, or the page is the root of the tree.
    /// </exception>
    /// <exception cref="InvalidOperationException">Thrown when the page list does not match the page tree.</exception>
    public static void Move(IReadOnlyList<PdfPage> pages, int fromIndex, int toIndex, IPdfObjectResolver resolver)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(fromIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(fromIndex, pages.Count);
        ArgumentOutOfRangeException.ThrowIfNegative(toIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(toIndex, pages.Count);
        if (fromIndex == toIndex)
        {
            return;
        }

        // Only an indirect page can be referred to from its new parent's kids
        var page = pages[fromIndex];
        var pageId = page.ObjectId ?? throw new PdfUnsupportedFeatureException(
            "A page written directly inside its parent cannot be moved.")
        { Code = PdfErrorCodes.PageTreeUnsupported };
        var oldAncestors = RequireAncestors(page);

        // Choose the new parent among the remaining pages and check it before anything changes
        var remaining = pages.Where((_, index) => index != fromIndex).ToList();
        var neighbor = toIndex < remaining.Count ? remaining[toIndex] : remaining[^1];
        var newAncestors = RequireAncestors(neighbor);
        _ = CreatePoint(newAncestors, 0);

        // Detach the page, then find its place among the parent's kids, which are now current
        Detach(page.Dictionary, oldAncestors, resolver);
        var kids = GetOrCreateKids(newAncestors[^1].Node, resolver);
        var position = IndexOfKid(kids, neighbor.Dictionary, resolver) + (toIndex < remaining.Count ? 0 : 1);
        var point = CreatePoint(newAncestors, position);

        // A page that changes parent keeps what it inherited by owning it; under the same parent nothing changes
        var changesParent = !ReferenceEquals(oldAncestors[^1].Node, newAncestors[^1].Node);
        if (changesParent)
        {
            Materialize(page.Dictionary, oldAncestors, resolver);
        }

        InsertAt(point, [(new PdfReference(pageId), page.Dictionary)], resolver, changesParent);
    }

    /// <summary>
    ///     Walks the page tree again and rewrites <c>/Count</c> on every node whose page count changed.
    /// </summary>
    /// <param name="catalog">The document catalog.</param>
    /// <param name="resolver">The resolver of the document's objects.</param>
    /// <returns>The new page list.</returns>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read.</exception>
    public static IReadOnlyList<PdfPage> UpdateCounts(PdfDictionary catalog, IPdfObjectResolver resolver)
    {
        // Count the pages below every node; the root counts every page, even when there are none
        var pages = PageTree.Build(catalog, resolver);
        var counts = new Dictionary<PdfDictionary, int>(ReferenceEqualityComparer.Instance)
        {
            [PageTree.FindRoot(catalog, resolver).Node] = 0,
        };
        foreach (var node in pages.SelectMany(page => page.Ancestors).Select(ancestor => ancestor.Node))
        {
            counts[node] = counts.GetValueOrDefault(node) + 1;
        }

        // Write only the counts that differ, so unchanged nodes stay unchanged
        foreach (var (node, count) in counts)
        {
            if (node.Get(PdfNames.Count) is not PdfInteger { } existing || existing.Value != count)
            {
                node[PdfNames.Count] = new PdfInteger(count);
            }
        }

        return pages;
    }

    /// <summary>
    ///     Gives a page its own copies of the inheritable attributes it uses from its ancestors.
    /// </summary>
    /// <remarks>
    ///     For each inheritable key the page does not define, the value of the nearest ancestor with a valid value
    ///     is copied: a reference stays a reference, and a direct value is copied, so the page and the ancestor do
    ///     not share a mutable container. Nothing is written when no ancestor defines the key.
    /// </remarks>
    /// <param name="page">The page dictionary to complete.</param>
    /// <param name="ancestors">The page's ancestors, root first.</param>
    /// <param name="resolver">The resolver of the ancestors' objects.</param>
    /// <param name="copy">
    ///     The copier for values; <see langword="null"/> to copy direct containers within the same document.
    /// </param>
    /// <exception cref="InvalidOperationException">Thrown when a direct value is nested too deeply to copy.</exception>
    public static void Materialize(
        PdfDictionary page,
        IReadOnlyList<PageTreeNode> ancestors,
        IPdfObjectResolver resolver,
        Func<PdfObject, PdfObject>? copy = null)
    {
        copy ??= value => CloneDirect(value, 0);
        foreach (var key in InheritableKeys.Where(key => !page.ContainsKey(key)))
        {
            for (var depth = ancestors.Count - 1; depth >= 0; depth--)
            {
                if (ancestors[depth].Node.Get(key) is { } value && IsValid(key, value, resolver))
                {
                    page[key] = copy(value);
                    break;
                }
            }
        }
    }

    /// <summary>
    ///     Writes the defaults a page needs so that its new ancestors do not change its appearance.
    /// </summary>
    /// <param name="page">The page dictionary.</param>
    /// <param name="ancestors">The page's new ancestors, root first.</param>
    /// <param name="resolver">The resolver of the document's objects.</param>
    private static void ApplyDefaults(PdfDictionary page, IReadOnlyList<PageTreeNode> ancestors, IPdfObjectResolver resolver)
    {
        // The defaults a reader would apply, made explicit
        if (!page.ContainsKey(PdfNames.MediaBox))
        {
            page[PdfNames.MediaBox] = PageTree.DefaultMediaBox.ToPdfArray();
        }

        if (!page.ContainsKey(PdfNames.Resources))
        {
            page[PdfNames.Resources] = new PdfDictionary();
        }

        // Values the new ancestors would otherwise lend the page
        if (!page.ContainsKey(PdfNames.CropBox) && Defines(ancestors, PdfNames.CropBox, resolver))
        {
            page[PdfNames.CropBox] = CloneDirect(page[PdfNames.MediaBox], 0);
        }

        if (!page.ContainsKey(PdfNames.Rotate) && Defines(ancestors, PdfNames.Rotate, resolver))
        {
            page[PdfNames.Rotate] = new PdfInteger(0);
        }
    }

    /// <summary>
    ///     Determines whether any ancestor defines a valid value for an inheritable key.
    /// </summary>
    /// <param name="ancestors">The ancestors.</param>
    /// <param name="key">The inheritable key.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns><see langword="true"/> when an ancestor defines a valid value.</returns>
    private static bool Defines(IReadOnlyList<PageTreeNode> ancestors, PdfName key, IPdfObjectResolver resolver) =>
        ancestors.Any(node => node.Node.Get(key) is { } value && IsValid(key, value, resolver));

    /// <summary>
    ///     Determines whether an inheritable value is one the page tree walk would use.
    /// </summary>
    /// <param name="key">The inheritable key.</param>
    /// <param name="value">The raw value.</param>
    /// <param name="resolver">The resolver for indirect values.</param>
    /// <returns><see langword="true"/> for a resource dictionary, a rectangle, or a rotation number.</returns>
    private static bool IsValid(PdfName key, PdfObject value, IPdfObjectResolver resolver)
    {
        if (key == PdfNames.Resources)
        {
            return resolver.Resolve(value) is PdfDictionary;
        }

        return key == PdfNames.Rotate
            ? resolver.Resolve(value) is PdfNumber
            : PdfRectangle.TryRead(value, resolver, out _);
    }

    /// <summary>
    ///     Removes a page dictionary from its parent's kids and prunes ancestors left without kids, below the root.
    /// </summary>
    /// <param name="page">The page dictionary.</param>
    /// <param name="ancestors">The page's ancestors, root first.</param>
    /// <param name="resolver">The resolver.</param>
    /// <exception cref="InvalidOperationException">Thrown when a node is not among its parent's kids.</exception>
    private static void Detach(PdfDictionary page, IReadOnlyList<PageTreeNode> ancestors, IPdfObjectResolver resolver)
    {
        var child = page;
        for (var depth = ancestors.Count - 1; depth >= 0; depth--)
        {
            var kids = GetOrCreateKids(ancestors[depth].Node, resolver);
            kids.RemoveAt(IndexOfKid(kids, child, resolver));
            if (kids.Count > 0 || depth == 0)
            {
                return;
            }

            child = ancestors[depth].Node;
        }
    }

    /// <summary>
    ///     Creates an insertion point, checking that the parent can be referred to.
    /// </summary>
    /// <param name="ancestors">The ancestors of the inserted pages, root first; the last is the parent.</param>
    /// <param name="position">The position in the parent's kids.</param>
    /// <returns>The insertion point.</returns>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the parent is not an indirect object.</exception>
    private static InsertionPoint CreatePoint(IReadOnlyList<PageTreeNode> ancestors, int position)
    {
        var parentId = ancestors[^1].Id ?? throw new PdfUnsupportedFeatureException(
            "Pages cannot be inserted into a page tree node that is not an indirect object.")
        { Code = PdfErrorCodes.PageTreeUnsupported };
        return new InsertionPoint(ancestors, parentId, position);
    }

    /// <summary>
    ///     Returns the ancestors of a page, refusing a page that is the root of its tree.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The ancestors, root first; never empty.</returns>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the page has no parent.</exception>
    private static IReadOnlyList<PageTreeNode> RequireAncestors(PdfPage page) =>
        page.Ancestors.Count > 0
            ? page.Ancestors
            : throw new PdfUnsupportedFeatureException("The page tree root is a page; it cannot be edited.") { Code = PdfErrorCodes.PageTreeUnsupported };

    /// <summary>
    ///     Returns a node's kids array, creating an empty one when the node has none.
    /// </summary>
    /// <param name="node">The <c>/Pages</c> node.</param>
    /// <param name="resolver">The resolver for an indirect array.</param>
    /// <returns>The kids array, which may be an indirect object of its own.</returns>
    private static PdfArray GetOrCreateKids(PdfDictionary node, IPdfObjectResolver resolver)
    {
        if (resolver.Resolve(node.Get(PdfNames.Kids)) is PdfArray kids)
        {
            return kids;
        }

        kids = [];
        node[PdfNames.Kids] = kids;
        return kids;
    }

    /// <summary>
    ///     Finds the position of a node among a parent's kids, by identity.
    /// </summary>
    /// <param name="kids">The parent's kids.</param>
    /// <param name="node">The child node dictionary.</param>
    /// <param name="resolver">The resolver for references.</param>
    /// <returns>The position of the first kid that is the node.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the node is not among the kids.</exception>
    private static int IndexOfKid(PdfArray kids, PdfDictionary node, IPdfObjectResolver resolver)
    {
        for (var index = 0; index < kids.Count; index++)
        {
            if (ReferenceEquals(resolver.Resolve(kids[index]), node))
            {
                return index;
            }
        }

        throw new InvalidOperationException(
            "The page list no longer matches the page tree; read the document's pages again before editing.");
    }

    /// <summary>
    ///     Copies a direct value within one document: arrays and dictionaries are copied, references and other
    ///     values are shared.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="depth">The nesting depth of the value.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the value is nested deeper than the parser allows.</exception>
    private static PdfObject CloneDirect(PdfObject value, int depth)
    {
        if (depth > ObjectParser.MaxNestingDepth)
        {
            throw new InvalidOperationException("The value is nested too deeply, or contains itself, and cannot be copied.");
        }

        return value switch
        {
            PdfArray array => new PdfArray(array.Select(item => CloneDirect(item, depth + 1))),
            PdfDictionary dictionary => CopyEntries(dictionary, depth),
            _ => value,
        };
    }

    /// <summary>
    ///     Copies the entries of a direct dictionary.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="depth">The nesting depth of the dictionary.</param>
    /// <returns>The copy.</returns>
    private static PdfDictionary CopyEntries(PdfDictionary dictionary, int depth)
    {
        var copy = new PdfDictionary();
        foreach (var (key, item) in dictionary)
        {
            copy[key] = CloneDirect(item, depth + 1);
        }

        return copy;
    }

    /// <summary>
    ///     Where inserted pages go in the page tree.
    /// </summary>
    /// <param name="Ancestors">The ancestors of the inserted pages, root first; the last is their parent.</param>
    /// <param name="ParentId">The identifier of the parent, written as the pages' <c>/Parent</c>.</param>
    /// <param name="Position">The position in the parent's kids of the first inserted page.</param>
    public sealed record InsertionPoint(IReadOnlyList<PageTreeNode> Ancestors, PdfObjectId ParentId, int Position);
}
