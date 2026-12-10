using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Carries the document-level features that belong to pages when pages are imported into a document, and removes
///     them again when a page is removed: outline items, form fields, the logical structure of tagged content, and the
///     document information.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="ObjectImporter"/> copies the pages and every object they draw. The features here are not objects
///         a page reaches (a page refers to its widgets and structure only by back references that the importer leaves
///         out), so this class finds them from the source's catalog, keeps what leads to the imported pages, and joins
///         it to the target's own outline, form, and structure tree. It works on the copies the importer made: the
///         mappings from source pages and annotations to their target copies, and the importer's copying of the values
///         the features carry, so that fonts, resources, and actions are shared with the copied pages.
///     </para>
///     <para>
///         The rules, per feature, are documented on <see cref="PdfImportOptions"/>; the implementation is split by
///         feature over the partial files of this class: outlines here, form fields in <c>PageFeatureEditor.Forms.cs</c>,
///         structure in <c>PageFeatureEditor.Structure.cs</c>, and the clean-up of a removed page in
///         <c>PageFeatureEditor.Removal.cs</c>. Every walk over source or target data is bounded (item counts, depths,
///         cycles), so damaged documents cannot loop or exhaust memory. An import uses one instance once; it is not
///         thread-safe.
///     </para>
/// </remarks>
internal sealed partial class PageFeatureEditor
{
    /// <summary>
    ///     The most outline items or structure elements read from one document in one operation.
    /// </summary>
    private const int MaxItems = 1_000_000;

    /// <summary>
    ///     The deepest outline or structure hierarchy read; deeper items are dropped.
    /// </summary>
    private const int MaxDepth = 64;

    /// <summary>
    ///     The deepest structure hierarchy read; deeper elements are dropped.
    /// </summary>
    private const int MaxStructureDepth = 256;

    /// <summary>
    ///     The <c>/Outlines</c> entry of the catalog.
    /// </summary>
    private static readonly PdfName OutlinesKey = new("Outlines");

    /// <summary>
    ///     The <c>/Next</c> key of an outline item.
    /// </summary>
    private static readonly PdfName NextKey = new("Next");

    /// <summary>
    ///     The <c>/Last</c> key of an outline item or the outline root.
    /// </summary>
    private static readonly PdfName LastKey = new("Last");

    /// <summary>
    ///     The <c>/S</c> key of an action.
    /// </summary>
    private static readonly PdfName ActionTypeKey = new("S");

    /// <summary>
    ///     The <c>/GoTo</c> action type.
    /// </summary>
    private static readonly PdfName GoToType = new("GoTo");

    /// <summary>
    ///     The source document.
    /// </summary>
    private readonly PdfDocument _source;

    /// <summary>
    ///     The target document.
    /// </summary>
    private readonly PdfDocument _target;

    /// <summary>
    ///     The importer that copied the pages; it maps the source pages and annotations to their copies.
    /// </summary>
    private readonly ObjectImporter _importer;

    /// <summary>
    ///     The pages of the target after the import.
    /// </summary>
    private readonly IReadOnlyList<PdfPage> _targetPages;

    /// <summary>
    ///     The options of the import.
    /// </summary>
    private readonly PdfImportOptions _options;

    /// <summary>
    ///     The number of items still allowed to be read from the source outline.
    /// </summary>
    private int _outlineBudget = MaxItems;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PageFeatureEditor"/> class.
    /// </summary>
    /// <param name="source">The source document.</param>
    /// <param name="target">The target document.</param>
    /// <param name="importer">The importer that has copied the pages.</param>
    /// <param name="targetPages">The pages of the target after the import.</param>
    /// <param name="options">The options of the import.</param>
    private PageFeatureEditor(
        PdfDocument source,
        PdfDocument target,
        ObjectImporter importer,
        IReadOnlyList<PdfPage> targetPages,
        PdfImportOptions options)
    {
        _source = source;
        _target = target;
        _importer = importer;
        _targetPages = targetPages;
        _options = options;
    }

    /// <summary>
    ///     Imports the features of the imported pages that the options ask for.
    /// </summary>
    /// <param name="source">The source document.</param>
    /// <param name="target">The target document.</param>
    /// <param name="importer">The importer that has copied the pages.</param>
    /// <param name="targetPages">The pages of the target after the import.</param>
    /// <param name="options">The options of the import.</param>
    /// <exception cref="PdfFormatException">Thrown when a source or target object cannot be read.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the target's structure tree cannot be appended to, or a value is nested too deeply to copy.
    /// </exception>
    public static void Import(
        PdfDocument source,
        PdfDocument target,
        ObjectImporter importer,
        IReadOnlyList<PdfPage> targetPages,
        PdfImportOptions options)
    {
        var editor = new PageFeatureEditor(source, target, importer, targetPages, options);
        if (options.CopyDocumentInfo)
        {
            editor.ImportInfo();
        }

        if (options.ImportOutlines)
        {
            editor.ImportOutlines();
        }

        if (options.ImportFormFields)
        {
            editor.ImportForms();
        }

        if (options.ImportStructure)
        {
            editor.ImportStructure();
        }
    }

    /// <summary>
    ///     Gets the source pages that were imported, in source order.
    /// </summary>
    /// <returns>The pages.</returns>
    private IEnumerable<PdfPage> ImportedSourcePages() =>
        _source.Pages.Where(page => page.ObjectId is { } id && _importer.ImportedPages.ContainsKey(id));

    /// <summary>
    ///     Copies the document information and XMP metadata the target does not have.
    /// </summary>
    private void ImportInfo()
    {
        // The target keeps the information it has: a target with none of the descriptive entries (a new document has
        // only its producer and dates) takes the source's descriptive entries, never the producer or modification date
        var targetInfo = _target.Info;
        if (targetInfo.Title is null && targetInfo.Author is null && targetInfo.Subject is null && targetInfo.Keywords is null)
        {
            var sourceInfo = _source.Info;
            targetInfo.Title = sourceInfo.Title;
            targetInfo.Author = sourceInfo.Author;
            targetInfo.Subject = sourceInfo.Subject;
            targetInfo.Keywords = sourceInfo.Keywords;
            targetInfo.Creator = sourceInfo.Creator;
            targetInfo.CreationDate = sourceInfo.CreationDate ?? targetInfo.CreationDate;
        }
        // Likewise the XMP packet, which a merge would otherwise lose
        try
        {
            if (_target.GetXmpMetadata() is null && _source.GetXmpMetadata() is { } xmp)
            {
                _target.SetXmpMetadata(xmp);
            }
        }
        catch (Exception exception) when (exception is ArgumentException or System.Xml.XmlException or PdfException)
        {
            // A packet that cannot be read or written again is not carried
        }
    }

    // ------------------------------------------------------------------------------------------------------------
    // Outlines
    // ------------------------------------------------------------------------------------------------------------

    /// <summary>
    ///     How an outline item leads to a page.
    /// </summary>
    private enum Disposition
    {
        /// <summary>
        ///     The item has no destination and no action.
        /// </summary>
        None,

        /// <summary>
        ///     The item has an action other than GoTo, which does not depend on a page.
        /// </summary>
        Action,

        /// <summary>
        ///     The item leads to a page.
        /// </summary>
        Page,

        /// <summary>
        ///     The item has a destination that leads to no imported page, or to none at all.
        /// </summary>
        Dead,
    }

    /// <summary>
    ///     Appends the source's outline items that lead to imported pages to the target's outline.
    /// </summary>
    private void ImportOutlines()
    {
        if (_source.Resolve(_source.Catalog.Get(OutlinesKey)) is not PdfDictionary sourceRoot)
        {
            return;
        }

        // Build the kept items bottom-up, so an item is created only when it stays
        var built = new List<(PdfReference Reference, PdfDictionary Dictionary)>();
        foreach (var item in ReadSiblings(sourceRoot.Get(PdfName.First), _source, ref _outlineBudget))
        {
            if (BuildOutlineItem(item.Dictionary, 1) is { } kept)
            {
                built.Add(kept);
            }
        }

        if (built.Count == 0)
        {
            return;
        }

        // One new item can group everything this source brings
        if (_options.OutlineTitle is { } title)
        {
            var group = new PdfDictionary { [PdfName.Title] = PdfString.FromText(title) };
            var groupReference = _target.AddObject(group);
            LinkItems(groupReference, group, built, closed: false);
            built = [(groupReference, group)];
        }

        // The target's own items stay first; the imported ones follow
        var catalog = _target.Catalog;
        var root = _target.Resolve(catalog.Get(OutlinesKey)) as PdfDictionary;
        PdfReference rootReference;
        if (root is null)
        {
            root = new PdfDictionary { [PdfName.Type] = new PdfName("Outlines") };
            rootReference = _target.AddObject(root);
            catalog[OutlinesKey] = rootReference;
        }
        else if (catalog.Get(OutlinesKey) is PdfReference existingReference)
        {
            rootReference = existingReference;
        }
        else
        {
            rootReference = _target.AddObject(root);
            catalog[OutlinesKey] = rootReference;
        }

        var budget = MaxItems;
        var items = ReadSiblings(root.Get(PdfName.First), _target, ref budget);
        items.AddRange(built);
        LinkItems(rootReference, root, items, closed: false);
    }

    /// <summary>
    ///     Creates the target item for a source item, with its kept descendants.
    /// </summary>
    /// <param name="source">The source item.</param>
    /// <param name="depth">The depth of the item, from 1.</param>
    /// <returns>The new item, or <see langword="null"/> when the item and its descendants are dropped.</returns>
    private (PdfReference Reference, PdfDictionary Dictionary)? BuildOutlineItem(PdfDictionary source, int depth)
    {
        if (depth > MaxDepth)
        {
            return null;
        }

        var kids = new List<(PdfReference Reference, PdfDictionary Dictionary)>();
        foreach (var child in ReadSiblings(source.Get(PdfName.First), _source, ref _outlineBudget))
        {
            if (BuildOutlineItem(child.Dictionary, depth + 1) is { } kept)
            {
                kids.Add(kept);
            }
        }

        var (disposition, destination) = Classify(source);
        if (disposition == Disposition.Dead && kids.Count == 0)
        {
            return null;
        }

        // Title, color, and style flags are copied; a plain item (dead destination with kept kids) has no destination
        var item = new PdfDictionary
        {
            [PdfName.Title] = _source.Resolve(source.Get(PdfName.Title)) as PdfString ?? PdfString.FromText(string.Empty),
        };
        foreach (var key in new[] { new PdfName("C"), new PdfName("F") })
        {
            if (source.Get(key) is { } value && _source.Resolve(value) is not PdfNull)
            {
                item[key] = _importer.CopyValue(value);
            }
        }

        if (disposition == Disposition.Page)
        {
            item[PdfName.Dest] = destination!;
        }
        else if (disposition == Disposition.Action && source.Get(PdfName.A) is { } action)
        {
            item[PdfName.A] = _importer.CopyValue(action);
        }

        var reference = _target.AddObject(item);
        var closed = _source.Resolve(source.Get(PdfName.Count)) is PdfInteger { Value: < 0 };
        LinkItems(reference, item, kids, closed);
        return (reference, item);
    }

    /// <summary>
    ///     Decides how a source item leads to the imported pages.
    /// </summary>
    /// <param name="item">The source item.</param>
    /// <returns>The disposition and, for a page, the explicit destination for the copy of the page.</returns>
    private (Disposition Disposition, PdfArray? Destination) Classify(PdfDictionary item)
    {
        var value = DestinationValue(_source, item, out var hasOtherAction);
        if (value is null)
        {
            return (hasOtherAction ? Disposition.Action : Disposition.None, null);
        }

        // The destination must lead to a page that was imported
        var array = ExplicitDestination(_source, value);
        if (array is null || array.Count == 0 || _source.Resolve(array[0]) is not PdfDictionary pageDictionary)
        {
            return (Disposition.Dead, null);
        }

        PdfPage? page;
        try
        {
            page = _source.FindPageIndex(pageDictionary) is { } index ? _source.Pages[index] : null;
        }
        catch (PdfException)
        {
            page = null;
        }

        if (page?.ObjectId is not { } id || !_importer.ImportedPages.TryGetValue(id, out var copy))
        {
            return (Disposition.Dead, null);
        }

        // The view parameters (kind and numbers) are copied after the reference to the page copy
        var destination = new PdfArray([copy]);
        for (var index = 1; index < array.Count; index++)
        {
            destination.Add(_importer.CopyValue(array[index]));
        }

        return (Disposition.Page, destination);
    }

    // ------------------------------------------------------------------------------------------------------------
    // Outline helpers shared with the removal of a page
    // ------------------------------------------------------------------------------------------------------------

    /// <summary>
    ///     Reads the items of a sibling list, following <c>/Next</c> from the first item.
    /// </summary>
    /// <param name="first">The <c>/First</c> value of the parent.</param>
    /// <param name="resolver">The resolver of the document.</param>
    /// <param name="budget">The number of items that may still be read; decreased by the items read.</param>
    /// <returns>The items that are indirect dictionaries, in order; a cycle or a missing link ends the list.</returns>
    private static List<(PdfReference Reference, PdfDictionary Dictionary)> ReadSiblings(
        PdfObject? first,
        IPdfObjectResolver resolver,
        ref int budget)
    {
        var items = new List<(PdfReference, PdfDictionary)>();
        var seen = new HashSet<PdfObjectId>();
        var current = first;
        while (budget > 0 &&
               current is PdfReference reference &&
               seen.Add(reference.Id) &&
               resolver.Resolve(reference) is PdfDictionary dictionary)
        {
            items.Add((reference, dictionary));
            budget--;
            current = dictionary.Get(NextKey);
        }

        return items;
    }

    /// <summary>
    ///     Links items as the children of a parent: their <c>/Parent</c>, <c>/Prev</c>, and <c>/Next</c>, the parent's
    ///     <c>/First</c>, <c>/Last</c>, and <c>/Count</c>.
    /// </summary>
    /// <param name="parentReference">The reference to the parent item or outline root; may be null to leave <c>/Parent</c> alone.</param>
    /// <param name="parent">The parent.</param>
    /// <param name="items">The children, in order.</param>
    /// <param name="closed">Whether the parent shows its children closed (a negative count).</param>
    private static void LinkItems(
        PdfReference? parentReference,
        PdfDictionary parent,
        IReadOnlyList<(PdfReference Reference, PdfDictionary Dictionary)> items,
        bool closed)
    {
        long total = 0;
        for (var index = 0; index < items.Count; index++)
        {
            var (_, dictionary) = items[index];
            if (parentReference is not null)
            {
                dictionary[PdfName.Parent] = parentReference;
            }

            SetOrRemove(dictionary, PdfName.Prev, index > 0 ? items[index - 1].Reference : null);
            SetOrRemove(dictionary, NextKey, index < items.Count - 1 ? items[index + 1].Reference : null);

            // The child counts itself and, when it is open, its visible descendants
            total += 1 + (dictionary.Get(PdfName.Count) is PdfInteger { Value: > 0 } open ? open.Value : 0);
        }

        SetOrRemove(parent, PdfName.First, items.Count > 0 ? items[0].Reference : null);
        SetOrRemove(parent, LastKey, items.Count > 0 ? items[^1].Reference : null);
        var signed = closed ? -total : total;
        SetOrRemove(parent, PdfName.Count, total == 0 ? null : new PdfInteger(signed));
    }

    /// <summary>
    ///     Sets a dictionary entry, or removes it when there is no value.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The key.</param>
    /// <param name="value">The value, or <see langword="null"/>.</param>
    private static void SetOrRemove(PdfDictionary dictionary, PdfName key, PdfObject? value)
    {
        if (value is null)
        {
            dictionary.Remove(key);
        }
        else
        {
            dictionary[key] = value;
        }
    }

    /// <summary>
    ///     Finds the value that holds an outline item's destination: its <c>/Dest</c>, or the <c>/D</c> of a GoTo action.
    /// </summary>
    /// <param name="document">The document the item belongs to.</param>
    /// <param name="item">The item.</param>
    /// <param name="hasOtherAction">Whether the item has an action that is not a GoTo action.</param>
    /// <returns>The destination value, or <see langword="null"/> when the item has none.</returns>
    private static PdfObject? DestinationValue(PdfDocument document, PdfDictionary item, out bool hasOtherAction)
    {
        hasOtherAction = false;
        if (item.Get(PdfName.Dest) is { } dest && document.Resolve(dest) is not PdfNull)
        {
            return dest;
        }

        if (document.Resolve(item.Get(PdfName.A)) is not PdfDictionary action)
        {
            return null;
        }

        if (document.Resolve(action.Get(ActionTypeKey)) is PdfName type && type == GoToType)
        {
            return action.Get(PdfName.D) ?? PdfNull.Instance;
        }

        hasOtherAction = true;
        return null;
    }

    /// <summary>
    ///     Resolves a destination value to its explicit array, looking named destinations up in the document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="value">The destination value: an array, a name or string, or a dictionary with <c>/D</c>.</param>
    /// <returns>The explicit destination, or <see langword="null"/> when it cannot be resolved.</returns>
    private static PdfArray? ExplicitDestination(PdfDocument document, PdfObject value)
    {
        var resolved = document.Resolve(value);
        if (resolved is PdfName or PdfString)
        {
            try
            {
                resolved = document.Resolve(document.FindNamedDestination(resolved));
            }
            catch (PdfException)
            {
                return null;
            }
        }

        if (resolved is PdfDictionary dictionary)
        {
            resolved = document.Resolve(dictionary.Get(PdfName.D));
        }

        return resolved as PdfArray;
    }
}
