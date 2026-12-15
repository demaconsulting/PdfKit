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
///         annotations of each imported page are copied for every copy of the page (also when one import lists a page twice); the objects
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
///             dropped here; <see cref="PageFeatureEditor"/> links the widget to the field hierarchy it builds in the
///             target's form.
///         </description></item>
///         <item><description>
///             <c>/StructParents</c>, <c>/StructParent</c>, and a page's <c>/B</c> (article beads) are dropped: the
///             keys belong to the source's parent tree, so <see cref="PageFeatureEditor"/> gives the pages and
///             annotations new keys in the target's, and the article threads are not merged.
///         </description></item>
///         <item><description>
///             A signature field that holds a signature (a <c>/Sig</c> field with a value, directly or inherited) is
///             copied without its <c>/V</c> and <c>/AP</c>: a signature cannot survive a merge, so the copy is an empty
///             signature field.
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
///             as an indirect reference is followed in the source, and an object only a removed entry referred to
///             is not copied.
///         </description></item>
///     </list>
///     <para>
///         The importer keeps the mappings from the source pages and annotations to their copies after the import
///         (<see cref="ImportedPages"/>, <see cref="ImportedAnnotations"/>), and copies the values of document-level
///         features with the same mapping (<see cref="CopyValue"/>, <see cref="CopyFieldNode"/>), so
///         <see cref="PageFeatureEditor"/> shares fonts and resources with the copied pages.
///     </para>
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
    ///     The <c>/FT</c> key of a form field.
    /// </summary>
    private static readonly PdfName FieldType = new("FT");

    /// <summary>
    ///     The <c>/V</c> key of a form field.
    /// </summary>
    private static readonly PdfName ValueKey = new("V");

    /// <summary>
    ///     The <c>/Sig</c> field type.
    /// </summary>
    private static readonly PdfName Signature = new("Sig");

    /// <summary>
    ///     The keys a signed signature field loses: the signature value and the appearance that displays it.
    /// </summary>
    private static readonly HashSet<PdfName> DroppedSignatureKeys = [ValueKey, new("AP")];

    /// <summary>
    ///     The longest chain of parent fields followed.
    /// </summary>
    private const int MaxFieldDepth = 64;

    /// <summary>
    ///     The keys never copied from any dictionary.
    /// </summary>
    private static readonly HashSet<PdfName> ExcludedKeys = [PdfNames.Parent, PdfNames.StructParent, PdfNames.StructParents];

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
    ///     The mapping of the objects copied fresh for the page copy being made (its annotations); every copy of a page
    ///     has annotations of its own, also when a page is imported more than once.
    /// </summary>
    private Dictionary<PdfObjectId, PdfReference> _local = [];

    /// <summary>
    ///     The annotation copies of the first copy of each imported page, by source identity.
    /// </summary>
    private readonly Dictionary<PdfObjectId, PdfReference> _firstAnnotations = [];

    /// <summary>
    ///     The page copies in the order they were made, with the annotation copies each has.
    /// </summary>
    private readonly List<ImportedPage> _occurrences = [];

    /// <summary>
    ///     The source page and the copy that is being made, so that references to the page itself lead to this copy.
    /// </summary>
    private (PdfObjectId Source, PdfReference Copy)? _own;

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
    ///     Creates an importer whose state (the mappings of the imported pages and annotations) stays available after
    ///     <see cref="Run"/>, so that the document-level features of the pages can be imported with the same copies.
    /// </summary>
    /// <param name="source">The resolver of the source document; must not be the target.</param>
    /// <param name="sourcePages">Every page of the source document, with its ancestry.</param>
    /// <param name="target">The resolver of the target document.</param>
    /// <param name="tracker">The tracker of the target document.</param>
    /// <param name="shared">The mapping from source objects to target copies kept for this source document.</param>
    /// <returns>The importer; call <see cref="Run"/> once.</returns>
    public static ObjectImporter Create(
        IPdfObjectResolver source,
        IReadOnlyList<PdfPage> sourcePages,
        IPdfObjectResolver target,
        ChangeTracker tracker,
        Dictionary<PdfObjectId, PdfReference> shared) =>
        new(source, sourcePages, target, tracker, shared);

    /// <summary>
    ///     Gets the copies of the imported pages by source identity; a page imported more than once maps to its first
    ///     copy.
    /// </summary>
    public IReadOnlyDictionary<PdfObjectId, PdfReference> ImportedPages => _pages;

    /// <summary>
    ///     Gets the copies of the annotations of the imported pages by source identity.
    /// </summary>
    public IReadOnlyDictionary<PdfObjectId, PdfReference> ImportedAnnotations => _firstAnnotations;

    /// <summary>
    ///     Gets every page copy in the order it was made, also the repeated copies of a page, each with the copies of the
    ///     annotations it owns.
    /// </summary>
    public IReadOnlyList<ImportedPage> ImportedOccurrences => _occurrences;

    /// <summary>
    ///     A copy of an imported page and the copies of its annotations.
    /// </summary>
    /// <param name="Source">The identity of the source page.</param>
    /// <param name="Copy">The reference to the page copy.</param>
    /// <param name="Annotations">The copies of the annotations of the page, by source identity.</param>
    public sealed record ImportedPage(
        PdfObjectId Source,
        PdfReference Copy,
        IReadOnlyDictionary<PdfObjectId, PdfReference> Annotations);

    /// <summary>
    ///     Copies a source value that belongs to a document-level feature (an action, a resource, an attribute) into
    ///     the target, with every object it reaches.
    /// </summary>
    /// <param name="value">The source value.</param>
    /// <returns>The copy: references lead to target copies shared with the imported pages.</returns>
    /// <exception cref="PdfFormatException">Thrown when a source object cannot be read.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the value is nested too deeply to copy.</exception>
    public PdfObject CopyValue(PdfObject value)
    {
        var copy = Copy(value, 1);
        Drain();
        return copy;
    }

    /// <summary>
    ///     Copies a form field node that is not a widget annotation (a non-terminal field, or a terminal field whose
    ///     widgets are separate annotations) without its <c>/Kids</c> and <c>/Parent</c>.
    /// </summary>
    /// <remarks>
    ///     The caller links the copy to the kids it imports. A signature field loses its value (and appearance) as
    ///     any signature does on import.
    /// </remarks>
    /// <param name="node">The source field dictionary.</param>
    /// <returns>The copy, without kids and parent.</returns>
    /// <exception cref="PdfFormatException">Thrown when a source object cannot be read.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a value is nested too deeply to copy.</exception>
    public PdfDictionary CopyFieldNode(PdfDictionary node)
    {
        var copy = new PdfDictionary();
        var signed = IsSignedSignatureField(node);
        foreach (var (key, value) in node)
        {
            if (key == PdfNames.Kids || ExcludedKeys.Contains(key) || (signed && DroppedSignatureKeys.Contains(key)))
            {
                continue;
            }

            copy[key] = Copy(value, 1);
        }

        Drain();
        return copy;
    }

    /// <summary>
    ///     Performs the import.
    /// </summary>
    /// <param name="pages">The pages to import.</param>
    /// <returns>The copied pages.</returns>
    public List<(PdfReference Reference, PdfDictionary Page)> Run(IReadOnlyList<PdfPage> pages)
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
            // Each copy of a page gets annotations of its own, which refer to that copy
            _local = [];
            _own = pages[index].ObjectId is { } ownId ? (ownId, references[index]) : null;
            var copy = CopyPage(pages[index]);
            _tracker.Set(references[index].Id, copy);
            copies.Add((references[index], copy));
            Drain();
            if (pages[index].ObjectId is { } sourceId)
            {
                _occurrences.Add(new ImportedPage(sourceId, references[index], _local));
                foreach (var (annotation, annotationCopy) in _local)
                {
                    _firstAnnotations.TryAdd(annotation, annotationCopy);
                }
            }
        }

        _own = null;
        _local = [];

        // Links to pages that were not imported have nowhere to go
        foreach (var (_, page) in copies)
        {
            RemoveBrokenLinks(page);
        }

        return copies;
    }

    /// <summary>
    ///     Copies every source object that has a target number but is not copied yet.
    /// </summary>
    private void Drain()
    {
        while (_pending.TryDequeue(out var item))
        {
            _tracker.Set(item.TargetId, Copy(item.Value, 0));
        }
    }

    /// <summary>
    ///     Determines whether a source field dictionary is a signature field that holds a signature value, directly
    ///     or by inheritance from its parent fields.
    /// </summary>
    /// <param name="node">The source dictionary.</param>
    /// <returns><see langword="true"/> for a signature field with a value.</returns>
    private bool IsSignedSignatureField(PdfDictionary node)
    {
        if (!node.ContainsKey(FieldType) && !node.ContainsKey(PdfNames.Parent))
        {
            return false;
        }

        PdfName? type = null;
        var hasValue = false;
        var current = node;
        for (var depth = 0; current is not null && depth < MaxFieldDepth; depth++)
        {
            type ??= _source.Resolve(current.Get(FieldType)) as PdfName;
            hasValue |= _source.Resolve(current.Get(ValueKey)) is not (null or PdfNull);
            current = _source.Resolve(current.Get(PdfNames.Parent)) as PdfDictionary;
        }

        return type == Signature && hasValue;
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
            if (ExcludedKeys.Contains(key) || key == PdfNames.B)
            {
                continue;
            }

            copy[key] = key == PdfNames.Annots ? CopyAnnotations(value) : Copy(value, 1);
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
                return CopyStream(stream, depth);

            case PdfDictionary dictionary:
                return CopyDictionary(dictionary, depth);

            default:
                return value;
        }
    }

    /// <summary>
    ///     Copies a dictionary without the excluded keys.
    /// </summary>
    /// <param name="dictionary">The source dictionary.</param>
    /// <param name="depth">The nesting depth of the dictionary.</param>
    /// <returns>The copy.</returns>
    private PdfDictionary CopyDictionary(PdfDictionary dictionary, int depth)
    {
        var copy = new PdfDictionary();
        var signed = IsSignedSignatureField(dictionary);
        foreach (var (key, value) in dictionary)
        {
            if (!ExcludedKeys.Contains(key) && !(signed && DroppedSignatureKeys.Contains(key)))
            {
                copy[key] = Copy(value, depth + 1);
            }
        }

        return copy;
    }

    /// <summary>
    ///     Copies a stream without its <c>/Length</c> and without its <c>/Crypt</c> filters, sharing its encoded
    ///     data.
    /// </summary>
    /// <remarks>
    ///     The source holds the stream data already decrypted, and the target has no <c>/Encrypt</c> that could
    ///     define the crypt filter the source named, so the copy must not name it either. The removal works on the
    ///     source's entries, following a <c>/Filter</c> or <c>/DecodeParms</c> given as an indirect reference
    ///     through the source resolver, before anything is copied: the changed entries are copied in their stored
    ///     key positions as direct values, and a removed entry is never copied, so no target object is reserved
    ///     for an object only the removed entry referred to. Entries without a crypt filter are copied as they
    ///     are, references mapped like any other. The data itself and the source are not changed.
    /// </remarks>
    /// <param name="stream">The source stream.</param>
    /// <param name="depth">The nesting depth of the stream in its object.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="PdfFormatException">Thrown when an indirect filter entry or a referenced object cannot be read.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a value is nested deeper than the parser allows.</exception>
    private PdfStream CopyStream(PdfStream stream, int depth)
    {
        // Decide the written filter entries on the source values, before any reference is mapped
        var source = stream.Dictionary;
        var removed = FilterPipeline.TryRemoveCryptFilters(
            source.Get(PdfNames.Filter),
            source.Get(PdfNames.DecodeParms),
            _source,
            out var filter,
            out var parameters);

        // Copy the entries in order, substituting the changed filter entries and leaving out the omitted ones
        var copy = new PdfDictionary();
        foreach (var (key, value) in source)
        {
            if (ExcludedKeys.Contains(key) || key == PdfNames.Length)
            {
                continue;
            }

            var kept = value;
            if (removed && key == PdfNames.Filter)
            {
                kept = filter;
            }
            else if (removed && key == PdfNames.DecodeParms)
            {
                kept = parameters;
            }

            if (kept is not null)
            {
                copy[key] = Copy(kept, depth + 1);
            }
        }

        return new PdfStream(copy, stream.EncodedData);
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
        // A page refers to its own copy; other imported pages lead to their first copies; the rest of the source page
        // tree is not copied
        if (_own is { } own && own.Source == reference.Id)
        {
            return own.Copy;
        }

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
        _source.Resolve(dictionary.Get(PdfNames.Type)) is PdfName type &&
        (type == PdfNames.Page || type == PdfNames.Pages);

    /// <summary>
    ///     Removes the link annotations of a copied page whose explicit destination leads to no page.
    /// </summary>
    /// <param name="page">The copied page.</param>
    private void RemoveBrokenLinks(PdfDictionary page)
    {
        if (_target.Resolve(page.Get(PdfNames.Annots)) is not PdfArray annotations)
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
        if (_target.Resolve(annotation.Get(PdfNames.Subtype)) is not PdfName subtype || subtype != Link)
        {
            return false;
        }

        // The destination is either the link's own /Dest or the /D of a GoTo action
        var destination = annotation.Get(PdfNames.Dest);
        if (destination is null &&
            _target.Resolve(annotation.Get(PdfNames.A)) is PdfDictionary action &&
            _target.Resolve(action.Get(ActionType)) is PdfName actionType &&
            actionType == GoTo)
        {
            destination = action.Get(PdfNames.D);
        }

        return _target.Resolve(destination) is PdfArray { Count: > 0 } explicitDestination &&
               explicitDestination[0] is PdfNull;
    }
}
