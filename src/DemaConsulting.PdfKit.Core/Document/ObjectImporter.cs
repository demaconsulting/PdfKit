using DemaConsulting.PdfKit.Filters;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Copies pages, and every object they use, from one document into another.
/// </summary>
/// <remarks>
///     <para>
///         Importing deep-copies each page dictionary and follows its references through a work list: every source
///         object reached is given a new number in the target before it is copied, so shared objects are copied
///         once and reference cycles end. The mapping from source to target numbers is kept by the target per
///         source document and reused by later imports from the same source instance, so fonts and images shared
///         by pages imported in separate calls are copied once. Annotations belong to one page, so the
///         annotations of each imported page are copied for every import (within one import, once); the objects
///         they use are shared like any other.
///     </para>
///     <para>
///         The copy is limited to what the pages need (ISO 32000-2 §7.7.3, §12.5):
///     </para>
///     <list type="bullet">
///         <item><description>
///             A reference to an imported page leads to its copy; a reference to any other page or page tree node
///             of the source becomes null, so the source's page tree is never copied.
///         </description></item>
///         <item><description>
///             <c>/Parent</c> is never copied: the page editor sets the page's, and a widget's form field parent is
///             dropped, because form fields are not merged into the target's form.
///         </description></item>
///         <item><description>
///             <c>/StructParents</c>, <c>/StructParent</c>, and a page's <c>/B</c> (article beads) are dropped,
///             because the structure tree and article threads are not merged.
///         </description></item>
///         <item><description>
///             Link annotations whose explicit destination (a <c>/Dest</c> array or a GoTo action's <c>/D</c> array)
///             leads to a page that was not imported are removed from the page; named destinations are kept as they
///             are.
///         </description></item>
///         <item><description>
///             The attributes a page inherits in the source are copied into the page itself.
///         </description></item>
///         <item><description>
///             Streams keep their encoded data, which shares the source's memory, so the source may be disposed
///             afterwards; their <c>/Length</c> is dropped because a save writes it.
///         </description></item>
///         <item><description>
///             Streams lose their <c>/Crypt</c> filters and the decode parameters that belong to them, keeping the
///             other filters and parameters aligned: the data is held decrypted, and the target cannot define a
///             crypt filter because PdfKit never writes encryption. A <c>/Filter</c> or <c>/DecodeParms</c> given
///             as an indirect reference is kept as it is.
///         </description></item>
///     </list>
///     <para>
///         The source document is read but never changed. The importer is used for one call and is not
///         thread-safe.
///     </para>
/// </remarks>
internal sealed class ObjectImporter
{
    /// <summary>
    ///     The <c>/S</c> key of an action dictionary.
    /// </summary>
    private static readonly PdfName ActionType = new("S");

    /// <summary>
    ///     The <c>/GoTo</c> action type.
    /// </summary>
    private static readonly PdfName GoTo = new("GoTo");

    /// <summary>
    ///     The <c>/Link</c> annotation subtype.
    /// </summary>
    private static readonly PdfName Link = new("Link");

    /// <summary>
    ///     The keys never copied from any dictionary.
    /// </summary>
    private static readonly HashSet<PdfName> ExcludedKeys = [PdfName.Parent, PdfName.StructParent, PdfName.StructParents];

    /// <summary>
    ///     The resolver of the source document.
    /// </summary>
    private readonly IPdfObjectResolver _source;

    /// <summary>
    ///     The resolver of the target document, which sees the copies through the tracker.
    /// </summary>
    private readonly IPdfObjectResolver _target;

    /// <summary>
    ///     The tracker of the target document, which receives the copies.
    /// </summary>
    private readonly ChangeTracker _tracker;

    /// <summary>
    ///     The persistent mapping from source objects to their copies, kept by the target per source document.
    /// </summary>
    private readonly Dictionary<PdfObjectId, PdfReference> _shared;

    /// <summary>
    ///     The mapping of the objects copied fresh for this import (the annotations of the imported pages).
    /// </summary>
    private readonly Dictionary<PdfObjectId, PdfReference> _local = [];

    /// <summary>
    ///     The copies of the imported pages, by source identity.
    /// </summary>
    private readonly Dictionary<PdfObjectId, PdfReference> _pages = [];

    /// <summary>
    ///     The identities of every page and page tree node of the source.
    /// </summary>
    private readonly HashSet<PdfObjectId> _pageTree = [];

    /// <summary>
    ///     The source objects that have a target number but are not copied yet.
    /// </summary>
    private readonly Queue<(PdfObject Value, PdfObjectId TargetId)> _pending = new();

    /// <summary>
    ///     Initializes a new instance of the <see cref="ObjectImporter"/> class.
    /// </summary>
    /// <param name="source">The resolver of the source document.</param>
    /// <param name="sourcePages">Every page of the source document, with its ancestry.</param>
    /// <param name="target">The resolver of the target document.</param>
    /// <param name="tracker">The tracker of the target document.</param>
    /// <param name="shared">The persistent mapping for this source document, updated by the import.</param>
    private ObjectImporter(
        IPdfObjectResolver source,
        IReadOnlyList<PdfPage> sourcePages,
        IPdfObjectResolver target,
        ChangeTracker tracker,
        Dictionary<PdfObjectId, PdfReference> shared)
    {
        _source = source;
        _target = target;
        _tracker = tracker;
        _shared = shared;
        foreach (var page in sourcePages)
        {
            if (page.ObjectId is { } id)
            {
                _pageTree.Add(id);
            }

            _pageTree.UnionWith(page.Ancestors.Where(node => node.Id is not null).Select(node => node.Id!.Value));
        }
    }

    /// <summary>
    ///     Copies pages and the objects they use into the target document.
    /// </summary>
    /// <param name="source">The resolver of the source document; must not be the target.</param>
    /// <param name="sourcePages">Every page of the source document, with its ancestry.</param>
    /// <param name="pages">The pages to import, in order; a page may appear more than once.</param>
    /// <param name="target">The resolver of the target document.</param>
    /// <param name="tracker">The tracker of the target document.</param>
    /// <param name="shared">
    ///     The mapping from source objects to target copies kept for this source document; updated with every
    ///     shared object copied.
    /// </param>
    /// <returns>The copied pages in order: their references and dictionaries, without <c>/Parent</c>.</returns>
    /// <exception cref="PdfFormatException">Thrown when a source object cannot be read.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a direct value is nested too deeply to copy.</exception>
    public static IReadOnlyList<(PdfReference Reference, PdfDictionary Page)> Import(
        IPdfObjectResolver source,
        IReadOnlyList<PdfPage> sourcePages,
        IReadOnlyList<PdfPage> pages,
        IPdfObjectResolver target,
        ChangeTracker tracker,
        Dictionary<PdfObjectId, PdfReference> shared)
    {
        var importer = new ObjectImporter(source, sourcePages, target, tracker, shared);
        return importer.Run(pages);
    }

    /// <summary>
    ///     Performs the import.
    /// </summary>
    /// <param name="pages">The pages to import.</param>
    /// <returns>The copied pages.</returns>
    private List<(PdfReference Reference, PdfDictionary Page)> Run(IReadOnlyList<PdfPage> pages)
    {
        // Give every imported page its target number first, so references between the pages map to the copies
        var references = new List<PdfReference>(pages.Count);
        foreach (var page in pages)
        {
            var reference = _tracker.Add(PdfNull.Instance);
            references.Add(reference);
            if (page.ObjectId is { } id)
            {
                _pages.TryAdd(id, reference);
            }
        }

        // Copy each page dictionary with what it inherits, then everything reached from the pages
        var copies = new List<(PdfReference Reference, PdfDictionary Page)>(pages.Count);
        for (var index = 0; index < pages.Count; index++)
        {
            var copy = CopyPage(pages[index]);
            _tracker.Set(references[index].Id, copy);
            copies.Add((references[index], copy));
        }

        while (_pending.TryDequeue(out var item))
        {
            _tracker.Set(item.TargetId, Copy(item.Value, 0));
        }

        // Links to pages that were not imported have nowhere to go
        foreach (var (_, page) in copies)
        {
            RemoveBrokenLinks(page);
        }

        return copies;
    }

    /// <summary>
    ///     Copies a page dictionary without its parent, structure, and bead entries, with its annotations copied
    ///     fresh and its inherited attributes made its own.
    /// </summary>
    /// <param name="page">The source page.</param>
    /// <returns>The copy.</returns>
    private PdfDictionary CopyPage(PdfPage page)
    {
        var copy = new PdfDictionary();
        foreach (var (key, value) in page.Dictionary)
        {
            if (ExcludedKeys.Contains(key) || key == PdfName.B)
            {
                continue;
            }

            copy[key] = key == PdfName.Annots ? CopyAnnotations(value) : Copy(value, 1);
        }

        PageEditor.Materialize(copy, page.Ancestors, _source, value => Copy(value, 1));
        return copy;
    }

    /// <summary>
    ///     Copies a page's <c>/Annots</c> value, copying each referenced annotation fresh for this import.
    /// </summary>
    /// <param name="value">The <c>/Annots</c> value: an array or a reference to one.</param>
    /// <returns>The copied array.</returns>
    private PdfObject CopyAnnotations(PdfObject value)
    {
        if (_source.Resolve(value) is not PdfArray annotations)
        {
            return Copy(value, 1);
        }

        var copy = new PdfArray();
        foreach (var annotation in annotations)
        {
            copy.Add(annotation is PdfReference reference ? MapReference(reference, fresh: true) : Copy(annotation, 2));
        }

        return copy;
    }

    /// <summary>
    ///     Copies a value: containers are copied, references are mapped to target references, and other values
    ///     are shared because they are immutable.
    /// </summary>
    /// <param name="value">The source value.</param>
    /// <param name="depth">The nesting depth of the value in its object.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the value is nested deeper than the parser allows.</exception>
    private PdfObject Copy(PdfObject value, int depth)
    {
        if (depth > ObjectParser.MaxNestingDepth)
        {
            throw new InvalidOperationException("A value is nested too deeply, or contains itself, and cannot be imported.");
        }

        switch (value)
        {
            case PdfReference reference:
                return MapReference(reference, fresh: false);

            case PdfArray array:
                return new PdfArray(array.Select(item => Copy(item, depth + 1)));

            case PdfStream stream:
                var streamDictionary = CopyDictionary(stream.Dictionary, depth, [PdfName.Length]);
                RemoveCryptFilters(streamDictionary);
                return new PdfStream(streamDictionary, stream.EncodedData);

            case PdfDictionary dictionary:
                return CopyDictionary(dictionary, depth, []);

            default:
                return value;
        }
    }

    /// <summary>
    ///     Copies a dictionary without the excluded keys.
    /// </summary>
    /// <param name="dictionary">The source dictionary.</param>
    /// <param name="depth">The nesting depth of the dictionary.</param>
    /// <param name="alsoExcluded">Further keys to leave out.</param>
    /// <returns>The copy.</returns>
    private PdfDictionary CopyDictionary(PdfDictionary dictionary, int depth, PdfName[] alsoExcluded)
    {
        var copy = new PdfDictionary();
        foreach (var (key, value) in dictionary)
        {
            if (!ExcludedKeys.Contains(key) && !alsoExcluded.Contains(key))
            {
                copy[key] = Copy(value, depth + 1);
            }
        }

        return copy;
    }

    /// <summary>
    ///     Removes the <c>/Crypt</c> filters, and the decode parameters that belong to them, from a copied stream
    ///     dictionary.
    /// </summary>
    /// <remarks>
    ///     The source holds the stream data already decrypted, and the target has no <c>/Encrypt</c> that could
    ///     define the crypt filter the source named, so the copy must not name it either. The data itself is not
    ///     changed. An entry that becomes empty is removed.
    /// </remarks>
    /// <param name="dictionary">The copied stream dictionary, changed in place.</param>
    private static void RemoveCryptFilters(PdfDictionary dictionary)
    {
        if (!FilterPipeline.TryRemoveCryptFilters(
                dictionary.Get(PdfName.Filter),
                dictionary.Get(PdfName.DecodeParms),
                out var filter,
                out var parameters))
        {
            return;
        }

        SetOrRemove(dictionary, PdfName.Filter, filter);
        SetOrRemove(dictionary, PdfName.DecodeParms, parameters);
    }

    /// <summary>
    ///     Sets a dictionary entry, or removes it when the value is <see langword="null"/>.
    /// </summary>
    /// <param name="dictionary">The dictionary, changed in place.</param>
    /// <param name="key">The key.</param>
    /// <param name="value">The value, or <see langword="null"/> to remove the entry.</param>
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
    ///     Maps a source reference to a target value, scheduling the referenced object for copying when it has no
    ///     copy yet.
    /// </summary>
    /// <param name="reference">The source reference.</param>
    /// <param name="fresh">Whether the object is copied for this import only (an annotation) rather than shared.</param>
    /// <returns>A reference to the copy, or the null object for a page or node that is not imported or a missing object.</returns>
    /// <exception cref="PdfFormatException">Thrown when the source object cannot be read.</exception>
    private PdfObject MapReference(PdfReference reference, bool fresh)
    {
        // Imported pages lead to their copies; the rest of the source page tree is not copied
        if (_pages.TryGetValue(reference.Id, out var page))
        {
            return page;
        }

        if (_pageTree.Contains(reference.Id))
        {
            return PdfNull.Instance;
        }

        // An object copied fresh for this import is used by every reference of this import
        if (_local.TryGetValue(reference.Id, out var local))
        {
            return local;
        }

        var mapping = fresh ? _local : _shared;
        if (mapping.TryGetValue(reference.Id, out var mapped))
        {
            return mapped;
        }

        // A missing object, or a page tree node not reachable through the tree, is not copied either
        var value = _source.GetObject(reference.Id);
        if (value is PdfNull || IsPageTreeNode(value))
        {
            return PdfNull.Instance;
        }

        // Number the copy before copying, so cycles and shared objects end at the mapping
        var target = _tracker.Add(PdfNull.Instance);
        mapping[reference.Id] = target;
        _pending.Enqueue((value, target.Id));
        return target;
    }

    /// <summary>
    ///     Determines whether a value is a page or a page tree node.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> for a dictionary of type <c>/Page</c> or <c>/Pages</c>.</returns>
    private bool IsPageTreeNode(PdfObject value) =>
        value is PdfDictionary dictionary &&
        _source.Resolve(dictionary.Get(PdfName.Type)) is PdfName type &&
        (type == PdfName.Page || type == PdfName.Pages);

    /// <summary>
    ///     Removes the link annotations of a copied page whose explicit destination leads to no page.
    /// </summary>
    /// <param name="page">The copied page.</param>
    private void RemoveBrokenLinks(PdfDictionary page)
    {
        if (_target.Resolve(page.Get(PdfName.Annots)) is not PdfArray annotations)
        {
            return;
        }

        for (var index = annotations.Count - 1; index >= 0; index--)
        {
            if (_target.Resolve(annotations[index]) is PdfDictionary annotation && IsBrokenLink(annotation))
            {
                annotations.RemoveAt(index);
            }
        }
    }

    /// <summary>
    ///     Determines whether an annotation is a link whose explicit destination page became null.
    /// </summary>
    /// <param name="annotation">The copied annotation.</param>
    /// <returns><see langword="true"/> for a link to a page that was not imported.</returns>
    private bool IsBrokenLink(PdfDictionary annotation)
    {
        if (_target.Resolve(annotation.Get(PdfName.Subtype)) is not PdfName subtype || subtype != Link)
        {
            return false;
        }

        // The destination is either the link's own /Dest or the /D of a GoTo action
        var destination = annotation.Get(PdfName.Dest);
        if (destination is null &&
            _target.Resolve(annotation.Get(PdfName.A)) is PdfDictionary action &&
            _target.Resolve(action.Get(ActionType)) is PdfName actionType &&
            actionType == GoTo)
        {
            destination = action.Get(PdfName.D);
        }

        return _target.Resolve(destination) is PdfArray { Count: > 0 } explicitDestination &&
               explicitDestination[0] is PdfNull;
    }
}
