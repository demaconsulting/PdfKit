using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.StructureWriting;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The removal part of <see cref="PageFeatureEditor"/>: what a removed page leaves behind in the document's outline,
///     form, and structure tree is taken out again.
/// </summary>
internal sealed partial class PageFeatureEditor
{
    /// <summary>
    ///     Removes the outline destinations, form fields, and structure content of a page that has left the page tree.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Outline items whose destination (direct, GoTo action, or named) leads to the page are dropped, unless
    ///         they have kept descendants: then they stay as plain items without a destination, the same rule as for
    ///         an import. The links and counts of the outline are fixed. The widgets of the page leave their fields; a
    ///         field with no widget left, and a parent field with no kid left, leave the form.
    ///     </para>
    ///     <para>
    ///         The structure content that refers to the page (marked-content references and object references) is
    ///         removed from the elements, the elements left empty by that are removed too, and the parent tree entries
    ///         of the page and its annotations are dropped. A structure tree that cannot be opened for editing is left
    ///         as it is. Moving a page needs none of this: the logical order of the structure does not depend on the
    ///         order of the pages.
    ///     </para>
    /// </remarks>
    /// <param name="document">The document.</param>
    /// <param name="page">The dictionary of the removed page.</param>
    /// <param name="pageId">The identity of the removed page, or <see langword="null"/> when it was a direct object.</param>
    /// <exception cref="PdfFormatException">Thrown when an object cannot be read.</exception>
    public static void RemovePage(PdfDocument document, PdfDictionary page, PdfObjectId? pageId)
    {
        RemoveOutlineItems(document, page);
        RemoveFormFields(document, page);
        RemoveStructure(document, page, pageId);
    }

    /// <summary>
    ///     Drops the outline items that lead to a page.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="removed">The dictionary of the removed page.</param>
    private static void RemoveOutlineItems(PdfDocument document, PdfDictionary removed)
    {
        var entry = document.Catalog.Get(OutlinesKey);
        if (document.Resolve(entry) is PdfDictionary root)
        {
            var budget = MaxItems;
            PruneOutline(document, root, entry as PdfReference, removed, 1, ref budget);
        }
    }

    /// <summary>
    ///     Prunes the descendants of an outline parent that lead to a page.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="parent">The outline root or item.</param>
    /// <param name="parentReference">The reference to the parent, or <see langword="null"/>.</param>
    /// <param name="removed">The dictionary of the removed page.</param>
    /// <param name="depth">The depth of the parent's children.</param>
    /// <param name="budget">The number of items that may still be read.</param>
    /// <returns><see langword="true"/> when the parent's children or their descendants changed.</returns>
    private static bool PruneOutline(
        PdfDocument document,
        PdfDictionary parent,
        PdfReference? parentReference,
        PdfDictionary removed,
        int depth,
        ref int budget)
    {
        var kept = new List<(PdfReference Reference, PdfDictionary Dictionary)>();
        var changed = false;
        foreach (var (reference, item) in ReadSiblings(parent.Get(PdfNames.First), document, ref budget))
        {
            var childrenChanged = depth < MaxDepth && PruneOutline(document, item, reference, removed, depth + 1, ref budget);
            var hasKids = item.Get(PdfNames.First) is PdfReference;
            var dead = LeadsTo(document, item, removed);
            if (dead && !hasKids)
            {
                changed = true;
                continue;
            }

            // An item that only holds kept items stays as a plain item
            if (dead)
            {
                item.Remove(PdfNames.Dest);
                item.Remove(PdfNames.A);
                changed = true;
            }

            kept.Add((reference, item));
            changed |= childrenChanged;
        }

        if (changed)
        {
            LinkItems(parentReference, parent, kept, closed: parent.Get(PdfNames.Count) is PdfInteger { Value: < 0 });
        }

        return changed;
    }

    /// <summary>
    ///     Determines whether an outline item's destination leads to a page.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="item">The item.</param>
    /// <param name="page">The dictionary of the page.</param>
    /// <returns><see langword="true"/> when the item's destination resolves to the page.</returns>
    private static bool LeadsTo(PdfDocument document, PdfDictionary item, PdfDictionary page) =>
        DestinationValue(document, item, out _) is { } value &&
        ExplicitDestination(document, value) is { Count: > 0 } array &&
        ReferenceEquals(document.Resolve(array[0]), page);

    /// <summary>
    ///     Takes the widgets of a page out of their fields, and the fields left empty out of the form.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The dictionary of the removed page.</param>
    private static void RemoveFormFields(PdfDocument document, PdfDictionary page)
    {
        if (document.Resolve(document.Catalog.Get(AcroFormKey)) is not PdfDictionary form ||
            document.Resolve(form.Get(FieldsKey)) is not PdfArray fields ||
            document.Resolve(page.Get(PdfNames.Annots)) is not PdfArray annotations)
        {
            return;
        }

        foreach (var annotation in annotations.OfType<PdfReference>())
        {
            if (document.Resolve(annotation) is not PdfDictionary widget ||
                document.Resolve(widget.Get(PdfNames.Subtype)) is not PdfName subtype || subtype != WidgetSubtype)
            {
                continue;
            }

            DetachWidget(document, fields, annotation.Id, widget);
        }
    }

    /// <summary>
    ///     Takes one widget out of its field, then each parent field that has no kid left out of its own parent.
    /// </summary>
    /// <remarks>
    ///     Walking upward from the widget lets a field that held only the removed page's widgets disappear from the
    ///     form, while a field that still has kids on other pages is kept. The walk is bounded by
    ///     <c>MaxDepth</c> so a malformed, cyclic field hierarchy cannot loop forever.
    /// </remarks>
    /// <param name="document">The document.</param>
    /// <param name="fields">The root <c>Fields</c> array of the form.</param>
    /// <param name="widgetId">The identity of the widget annotation.</param>
    /// <param name="widget">The widget annotation dictionary.</param>
    private static void DetachWidget(PdfDocument document, PdfArray fields, PdfObjectId widgetId, PdfDictionary widget)
    {
        var id = widgetId;
        var current = widget;
        for (var depth = 0; depth < MaxDepth; depth++)
        {
            var parentReference = current.Get(PdfNames.Parent) as PdfReference;
            var parent = parentReference is null ? null : document.Resolve(parentReference) as PdfDictionary;
            var list = parent is null ? fields : document.Resolve(parent.Get(PdfNames.Kids)) as PdfArray;
            if (list is null)
            {
                return;
            }

            RemoveReferencesTo(list, id);

            // Stop at the form root, or at a parent field that still has kids
            if (parent is null || list.Count > 0)
            {
                return;
            }

            id = parentReference!.Id;
            current = parent;
        }
    }

    /// <summary>
    ///     Removes every reference to an object from an array.
    /// </summary>
    /// <param name="list">The array to edit in place.</param>
    /// <param name="id">The identity of the referenced object to remove.</param>
    private static void RemoveReferencesTo(PdfArray list, PdfObjectId id)
    {
        for (var index = list.Count - 1; index >= 0; index--)
        {
            if (list[index] is PdfReference listed && listed.Id == id)
            {
                list.RemoveAt(index);
            }
        }
    }

    /// <summary>
    ///     Removes the structure content of a page, the elements it leaves empty, and the page's parent tree entries.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The dictionary of the removed page.</param>
    /// <param name="pageId">The identity of the removed page, or <see langword="null"/>.</param>
    private static void RemoveStructure(PdfDocument document, PdfDictionary page, PdfObjectId? pageId)
    {
        if (pageId is not { } removed ||
            document.Resolve(document.Catalog.Get(StructTreeRootKey)) is not PdfDictionary root)
        {
            return;
        }

        // The builder keeps the parent tree entries, which are written again when the document is saved
        StructureBookkeeper bookkeeper;
        try
        {
            bookkeeper = document.StructureBuilder.OpenForEditing().Bookkeeper;
        }
        catch (InvalidOperationException)
        {
            return;
        }

        var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
        PruneElement(document, root, null, removed, 1, visited, isRoot: true);

        // The page's key, and the keys of its annotations, no longer lead anywhere
        if (page.Get(PdfNames.StructParents) is PdfInteger pageKey)
        {
            bookkeeper.RemoveKey(pageKey.Value);
        }

        bookkeeper.RemoveOwner(page);
        if (document.Resolve(page.Get(PdfNames.Annots)) is PdfArray annotations)
        {
            var structParentKeys = annotations
                .Select(annotation => document.Resolve(annotation))
                .OfType<PdfDictionary>()
                .Select(dictionary => dictionary.Get(PdfNames.StructParent))
                .OfType<PdfInteger>();
            foreach (var key in structParentKeys)
            {
                bookkeeper.RemoveKey(key.Value);
            }
        }
    }

    /// <summary>
    ///     Removes the content references to a page from an element and its descendants.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="element">The structure root or element.</param>
    /// <param name="inheritedPage">The page of the parent element.</param>
    /// <param name="removed">The identity of the removed page.</param>
    /// <param name="depth">The depth of the element.</param>
    /// <param name="visited">The elements visited, so an element reached twice is read once.</param>
    /// <param name="isRoot">Whether the element is the structure tree root, which is never removed.</param>
    /// <returns><see langword="true"/> when the element lost content and has none left, so its parent drops it.</returns>
    private static bool PruneElement(
        PdfDocument document,
        PdfDictionary element,
        PdfObjectId? inheritedPage,
        PdfObjectId removed,
        int depth,
        HashSet<PdfDictionary> visited,
        bool isRoot)
    {
        if (depth > MaxStructureDepth || !visited.Add(element))
        {
            return false;
        }

        var page = IdOf(element.Get(PageKey)) ?? inheritedPage;
        var kept = new List<PdfObject>();
        var changed = false;
        foreach (var kid in KidsOf(document, element))
        {
            if (DropsKid(document, kid, page, removed, depth, visited))
            {
                changed = true;
            }
            else
            {
                kept.Add(kid);
            }
        }

        if (changed)
        {
            StoreKids(document, element, kept);
        }

        return changed && kept.Count == 0 && !isRoot;
    }

    /// <summary>
    ///     Decides whether a kid of a structure element is dropped because it only referred to the removed page.
    /// </summary>
    /// <remarks>
    ///     A marked-content identifier belongs to the element's page, a content or object reference names its own
    ///     page, and a child element is pruned recursively and dropped once it has no content left.
    /// </remarks>
    /// <param name="document">The document.</param>
    /// <param name="kid">The kid of the element.</param>
    /// <param name="page">The page of the element.</param>
    /// <param name="removed">The identity of the removed page.</param>
    /// <param name="depth">The depth of the element that owns the kid.</param>
    /// <param name="visited">The elements visited, so an element reached twice is read once.</param>
    /// <returns><see langword="true"/> when the kid is dropped from its element.</returns>
    private static bool DropsKid(
        PdfDocument document,
        PdfObject kid,
        PdfObjectId? page,
        PdfObjectId removed,
        int depth,
        HashSet<PdfDictionary> visited)
    {
        var resolved = document.Resolve(kid);
        if (resolved is PdfInteger)
        {
            return page == removed;
        }

        if (resolved is not PdfDictionary dictionary)
        {
            return false;
        }

        var type = (document.Resolve(dictionary.Get(PdfNames.Type)) as PdfName)?.Value;
        return type is "MCR" or "OBJR"
            ? (IdOf(dictionary.Get(PageKey)) ?? page) == removed
            : PruneElement(document, dictionary, page, removed, depth + 1, visited, isRoot: false);
    }

    /// <summary>
    ///     Writes the kids an element keeps back to the element.
    /// </summary>
    /// <remarks>
    ///     An array is edited in place, so that the structure builder's view of the root's kids stays current.
    /// </remarks>
    /// <param name="document">The document.</param>
    /// <param name="element">The structure root or element.</param>
    /// <param name="kept">The kids the element keeps.</param>
    private static void StoreKids(PdfDocument document, PdfDictionary element, List<PdfObject> kept)
    {
        if (document.Resolve(element.Get(KidsKey)) is PdfArray array)
        {
            array.Clear();
            foreach (var kid in kept)
            {
                array.Add(kid);
            }
        }
        else if (kept.Count == 0)
        {
            element.Remove(KidsKey);
        }
    }
}
