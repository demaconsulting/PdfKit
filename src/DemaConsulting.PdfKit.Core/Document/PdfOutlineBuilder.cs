using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Builds the outline (bookmarks) of a document: a hierarchy of titled items, each leading to a destination, written
///     as the catalog's <c>/Outlines</c> tree (ISO 32000-2 §12.3.3). Obtain it from <see cref="PdfDocument.OutlineBuilder"/>.
/// </summary>
/// <remarks>
///     <para>
///         <b>Building.</b> <see cref="Add(string, PdfDestinationTarget, bool, PdfOutlineItemStyles)"/> adds a top-level
///         item and returns it; the item's own <c>Add</c> nests items under it. Each item has a title, a destination
///         (a page with a view, or a named destination, see <see cref="PdfDestinationTarget"/>), an open or closed
///         state, and optionally a color and bold or italic style. These are what <see cref="PdfDocument.Outline"/>
///         reads back as <see cref="PdfOutlineItem"/>.
///     </para>
///     <para>
///         <b>Writing.</b> Nothing is written until the document is saved or <see cref="PdfDocument.Outline"/> is read,
///         which writes what the builder holds: one indirect object per item with <c>/Title</c> (a text string,
///         PDFDocEncoding when every character fits and UTF-16BE otherwise), <c>/Parent</c>, <c>/Prev</c>,
///         <c>/Next</c>, <c>/First</c>, <c>/Last</c>, <c>/Dest</c>, and where used <c>/C</c> and <c>/F</c>, and
///         <c>/Count</c> for an item with children: the number of its visible descendants, positive when the item is
///         open and negative when it is closed (a closed item counts what would be visible if it were opened). The
///         <c>/Outlines</c> root gets <c>/First</c>, <c>/Last</c>, and the total of the visible items. The objects of an
///         earlier write are reused by a later one. It works the same for a new document and for a document opened for
///         an incremental update, where only the new and changed objects are appended.
///     </para>
///     <para>
///         <b>An existing outline.</b> By default the items are appended after the last top-level item of the outline
///         the document already has, which is left as it is (its last item gains a <c>/Next</c>, and the root's
///         <c>/Last</c> and <c>/Count</c> are updated). Calling <see cref="Replace"/>
///         before the document is first saved or read replaces the existing outline instead: the catalog then refers to
///         the new outline only, and the old items are dropped by a full save. A document without an outline gets one
///         either way, and no entry is written when the builder holds no items (unless an existing outline is being
///         replaced, which then removes it).
///     </para>
///     <para>
///         The outline reader limits the nesting to 64 levels and the items to 100000, so the builder refuses to go
///         beyond them. The builder is not thread-safe, like the document it belongs to.
///     </para>
/// </remarks>
public sealed class PdfOutlineBuilder
{
    /// <summary>
    ///     The catalog entry of the outline.
    /// </summary>
    private static readonly PdfName OutlinesKey = new("Outlines");

    /// <summary>
    ///     The <c>/Type</c> of the outline root.
    /// </summary>
    private static readonly PdfName OutlinesType = new("Outlines");

    /// <summary>
    ///     The entry of the last child.
    /// </summary>
    private static readonly PdfName LastKey = new("Last");

    /// <summary>
    ///     The entry of the next sibling.
    /// </summary>
    private static readonly PdfName NextKey = new("Next");

    /// <summary>
    ///     The entry of the title color.
    /// </summary>
    private static readonly PdfName ColorKey = new("C");

    /// <summary>
    ///     The entry of the title style.
    /// </summary>
    private static readonly PdfName StyleKey = new("F");

    /// <summary>
    ///     The document the outline is written to.
    /// </summary>
    private readonly PdfDocument _document;

    /// <summary>
    ///     Adds an indirect object to the document.
    /// </summary>
    private readonly Func<PdfObject, PdfReference> _add;

    /// <summary>
    ///     Replaces an indirect object of the document.
    /// </summary>
    private readonly Action<PdfObjectId, PdfObject> _set;

    /// <summary>
    ///     The top-level items.
    /// </summary>
    private readonly List<PdfOutlineItemBuilder> _items = [];

    /// <summary>
    ///     The number of items at every level.
    /// </summary>
    private int _itemCount;

    /// <summary>
    ///     Whether something changed since the outline was last written.
    /// </summary>
    private bool _changed;

    /// <summary>
    ///     The root object this builder created, reused by later writes.
    /// </summary>
    private PdfReference? _ownRoot;

    /// <summary>
    ///     The state of the outline the document had before this builder wrote, taken at the first write.
    /// </summary>
    private ExistingOutline? _existing;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfOutlineBuilder"/> class.
    /// </summary>
    /// <param name="document">The document the outline is written to.</param>
    /// <param name="add">Adds an indirect object to the document.</param>
    /// <param name="set">Replaces an indirect object of the document.</param>
    internal PdfOutlineBuilder(PdfDocument document, Func<PdfObject, PdfReference> add, Action<PdfObjectId, PdfObject> set)
    {
        _document = document;
        _add = add;
        _set = set;
    }

    /// <summary>
    ///     Gets the top-level items, in order.
    /// </summary>
    public IReadOnlyList<PdfOutlineItemBuilder> Items => _items;

    /// <summary>
    ///     Gets the number of items at every level.
    /// </summary>
    public int Count => _itemCount;

    /// <summary>
    ///     Gets a value indicating whether <see cref="Replace"/> was called, so that the outline the document already has
    ///     is replaced by the items of this builder instead of being kept with the items appended after it (the
    ///     default).
    /// </summary>
    public bool ReplacesExisting { get; private set; }

    /// <summary>
    ///     Makes the items of this builder replace the outline the document already has, instead of being appended after
    ///     it (the default).
    /// </summary>
    /// <remarks>
    ///     Call it before the document is first saved or its <see cref="PdfDocument.Outline"/> is first read after the
    ///     builder was obtained; later calls only affect how the builder's own outline is written. It cannot be undone
    ///     and may be called more than once. A builder that holds no items then removes the existing outline.
    /// </remarks>
    public void Replace()
    {
        ReplacesExisting = true;
        MarkChanged();
    }

    /// <summary>
    ///     Adds a top-level item after the existing top-level items of the builder.
    /// </summary>
    /// <param name="title">The title; must not be null and must not be longer than 4096 characters.</param>
    /// <param name="destination">The destination; must not be null.</param>
    /// <param name="isOpen"><see langword="true"/> to show the new item open (see <see cref="PdfOutlineItemBuilder.IsOpen"/>).</param>
    /// <param name="style">The text style of the title.</param>
    /// <returns>The new item, which can have items of its own.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="title"/> or <paramref name="destination"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="title"/> is too long or the destination's page is not a page of the document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="style"/> has a bit the standard does not define.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the outline would have more than 100000 items.</exception>
    public PdfOutlineItemBuilder Add(
        string title,
        PdfDestinationTarget destination,
        bool isOpen = false,
        PdfOutlineItemStyles style = PdfOutlineItemStyles.None)
    {
        var item = CreateItem(title, destination, isOpen, style, 0);
        _items.Add(item);
        return item;
    }

    /// <summary>
    ///     Records that something changed, so that the outline is written again when it is next needed.
    /// </summary>
    internal void MarkChanged() => _changed = true;

    /// <summary>
    ///     Creates an item after checking its values and the limits.
    /// </summary>
    /// <param name="title">The title.</param>
    /// <param name="destination">The destination.</param>
    /// <param name="isOpen">Whether the item is open.</param>
    /// <param name="style">The style.</param>
    /// <param name="level">The depth of the item.</param>
    /// <returns>The item, not yet attached to its parent.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the title or destination is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the title is too long or the destination's page is not a page of the document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the style has an undefined bit.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a limit would be exceeded.</exception>
    internal PdfOutlineItemBuilder CreateItem(string title, PdfDestinationTarget destination, bool isOpen, PdfOutlineItemStyles style, int level)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(destination);
        destination.Validate(_document);
        if (title.Length > PdfOutline.MaxTitleLength)
        {
            throw new ArgumentException($"The title must not be longer than {PdfOutline.MaxTitleLength} characters.", nameof(title));
        }

        if (level >= PdfOutline.MaxDepth)
        {
            throw new InvalidOperationException($"The outline cannot be nested deeper than {PdfOutline.MaxDepth} levels.");
        }

        if (_itemCount >= PdfOutline.MaxItems)
        {
            throw new InvalidOperationException($"The outline cannot have more than {PdfOutline.MaxItems} items.");
        }

        var item = new PdfOutlineItemBuilder(this, title, destination, level)
        {
            Style = style,
            IsOpen = isOpen,
        };
        _itemCount++;
        MarkChanged();
        return item;
    }

    /// <summary>
    ///     Writes the outline into the document when something changed since it was last written; called before every
    ///     save and before the document's outline is read.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when a destination's page is not a page of the document.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no object number is left for an item.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    internal void Complete()
    {
        if (!_changed)
        {
            return;
        }

        _existing ??= ReadExisting();
        if (ReplacesExisting || _existing.Root is null)
        {
            WriteFresh();
        }
        else
        {
            WriteAppended(_existing);
        }

        _changed = false;
        _document.InvalidateOutline();
    }

    /// <summary>
    ///     Writes a complete outline of the builder's items as the document's only outline, or removes the outline when
    ///     there are no items to write.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when a destination's page is not a page of the document.</exception>
    private void WriteFresh()
    {
        var catalog = _document.Catalog;
        if (_items.Count == 0)
        {
            // A replacement with nothing removes the outline; an append with nothing never wrote one
            if (ReplacesExisting || _ownRoot is not null)
            {
                catalog.Remove(OutlinesKey);
            }

            return;
        }

        _ownRoot ??= _add(new PdfDictionary());
        AssignReferences();
        var visible = WriteLevel(_items, _ownRoot, null);
        _set(_ownRoot.Id, new PdfDictionary
        {
            [PdfNames.Type] = OutlinesType,
            [PdfNames.First] = _items[0].Reference!,
            [LastKey] = _items[^1].Reference!,
            [PdfNames.Count] = new PdfInteger(visible),
        });
        catalog[OutlinesKey] = _ownRoot;
    }

    /// <summary>
    ///     Writes the items after the last top-level item of the outline the document already has.
    /// </summary>
    /// <param name="existing">The existing outline.</param>
    /// <exception cref="ArgumentException">Thrown when a destination's page is not a page of the document.</exception>
    private void WriteAppended(ExistingOutline existing)
    {
        var root = existing.Root!;
        if (_items.Count == 0)
        {
            // Undo an earlier append: the existing outline is as it was
            existing.LastItem?.Remove(NextKey);
            RestoreRoot(existing);
            return;
        }

        AssignReferences();
        var visible = WriteLevel(_items, existing.RootReference!, existing.LastReference);
        if (existing.LastItem is { } last)
        {
            last[NextKey] = _items[0].Reference!;
        }
        else
        {
            root[PdfNames.First] = _items[0].Reference!;
        }

        root[LastKey] = _items[^1].Reference!;
        root[PdfNames.Count] = new PdfInteger(existing.VisibleCount + visible);
    }

    /// <summary>
    ///     Puts the entries of an existing outline root back to what they were before an append.
    /// </summary>
    /// <param name="existing">The existing outline.</param>
    private static void RestoreRoot(ExistingOutline existing)
    {
        var root = existing.Root!;
        if (existing.LastReference is { } last)
        {
            root[LastKey] = last;
        }
        else
        {
            root.Remove(PdfNames.First);
            root.Remove(LastKey);
        }

        root[PdfNames.Count] = new PdfInteger(existing.VisibleCount);
    }

    /// <summary>
    ///     Gives every item an object of its own, reusing the objects of an earlier write.
    /// </summary>
    private void AssignReferences()
    {
        var stack = new Stack<PdfOutlineItemBuilder>(_items);
        while (stack.TryPop(out var item))
        {
            item.Reference ??= _add(new PdfDictionary());
            foreach (var child in item.Children)
            {
                stack.Push(child);
            }
        }
    }

    /// <summary>
    ///     Writes a list of siblings and everything nested under them.
    /// </summary>
    /// <param name="siblings">The siblings, in order.</param>
    /// <param name="parent">The reference of their parent.</param>
    /// <param name="before">The item that comes before the first sibling in the parent's list, or <see langword="null"/>.</param>
    /// <returns>The number of items the parent shows when it is open: the siblings and the visible items under them.</returns>
    /// <exception cref="ArgumentException">Thrown when a destination's page is not a page of the document.</exception>
    private int WriteLevel(IReadOnlyList<PdfOutlineItemBuilder> siblings, PdfReference parent, PdfReference? before)
    {
        var visible = 0;
        for (var index = 0; index < siblings.Count; index++)
        {
            var item = siblings[index];
            var dictionary = CreateDictionary(item, parent);
            if (index > 0)
            {
                dictionary[PdfNames.Prev] = siblings[index - 1].Reference!;
            }
            else if (before is not null)
            {
                dictionary[PdfNames.Prev] = before;
            }

            if (index < siblings.Count - 1)
            {
                dictionary[NextKey] = siblings[index + 1].Reference!;
            }

            var below = 0;
            if (item.Children.Count > 0)
            {
                below = WriteLevel(item.Children, item.Reference!, null);
                dictionary[PdfNames.First] = item.Children[0].Reference!;
                dictionary[LastKey] = item.Children[^1].Reference!;
                dictionary[PdfNames.Count] = new PdfInteger(item.IsOpen ? below : -below);
            }

            _set(item.Reference!.Id, dictionary);
            visible += 1 + (item.IsOpen ? below : 0);
        }

        return visible;
    }

    /// <summary>
    ///     Creates the dictionary of an item with the entries that do not depend on its neighbors.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="parent">The reference of its parent.</param>
    /// <returns>The dictionary.</returns>
    /// <exception cref="ArgumentException">Thrown when the destination's page is not a page of the document.</exception>
    private PdfDictionary CreateDictionary(PdfOutlineItemBuilder item, PdfReference parent)
    {
        var dictionary = new PdfDictionary
        {
            [PdfNames.Title] = PdfString.FromText(item.Title),
            [PdfNames.Parent] = parent,
            [PdfNames.Dest] = item.Destination.ToObject(_document),
        };
        if (item.Color is { } color)
        {
            dictionary[ColorKey] = new PdfArray(color.Components.Select(component => (PdfObject)new PdfReal(component)));
        }

        if (item.Style != PdfOutlineItemStyles.None)
        {
            dictionary[StyleKey] = new PdfInteger((int)item.Style);
        }

        return dictionary;
    }

    /// <summary>
    ///     Reads what the document's catalog says about an existing outline.
    /// </summary>
    /// <returns>The existing outline; without a root when the document has none.</returns>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    private ExistingOutline ReadExisting()
    {
        var catalog = _document.Catalog;
        var entry = catalog.Get(OutlinesKey);
        if (_document.Resolve(entry) is not PdfDictionary root)
        {
            return new ExistingOutline(null, null, null, null, 0);
        }

        // The standard wants an indirect root; give a direct one an object so that items can refer to it
        if (entry is not PdfReference rootReference)
        {
            rootReference = _add(root);
            catalog[OutlinesKey] = rootReference;
        }

        // Follow the top-level list to its end, which is also the number of items when /Count is not there
        var topLevel = 0;
        PdfReference? lastReference = null;
        PdfDictionary? lastItem = null;
        var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
        var current = root.Get(PdfNames.First);
        while (current is PdfReference reference &&
               _document.Resolve(reference) is PdfDictionary item &&
               visited.Add(item) &&
               topLevel < PdfOutline.MaxItems)
        {
            topLevel++;
            lastReference = reference;
            lastItem = item;
            current = item.Get(NextKey);
        }

        var visible = _document.Resolve(root.Get(PdfNames.Count)) is PdfInteger { Value: >= 0 and <= int.MaxValue } count
            ? (int)count.Value
            : topLevel;
        return new ExistingOutline(root, rootReference, lastReference, lastItem, visible);
    }

    /// <summary>
    ///     What the document's outline was before this builder wrote.
    /// </summary>
    /// <param name="Root">The existing root dictionary, or <see langword="null"/> when there was no outline.</param>
    /// <param name="RootReference">The reference of the root.</param>
    /// <param name="LastReference">The reference of the last top-level item, or <see langword="null"/> when there was none.</param>
    /// <param name="LastItem">The last top-level item, or <see langword="null"/> when there was none.</param>
    /// <param name="VisibleCount">The root's number of visible items.</param>
    private sealed record ExistingOutline(
        PdfDictionary? Root,
        PdfReference? RootReference,
        PdfReference? LastReference,
        PdfDictionary? LastItem,
        int VisibleCount);
}
