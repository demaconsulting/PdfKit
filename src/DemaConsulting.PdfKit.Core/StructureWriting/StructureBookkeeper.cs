using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.StructureWriting;

/// <summary>
///     Keeps the numbers that tie tagged content to its structure elements: a parent tree key for every page, form
///     XObject, and annotation that has structure, the marked-content identifiers (MCIDs) handed out per page and form,
///     and the parent tree written from them.
/// </summary>
/// <remarks>
///     <para>
///         Marked-content identifiers are unique only within one content stream (ISO 32000-2 §14.7.4.4), so each page
///         and each form XObject counts from 0 on its own, and records for every MCID the element it belongs to. A page
///         or form gets its parent tree key (the <c>/StructParents</c> entry) when its first MCID is handed out; an
///         annotation gets one (its <c>/StructParent</c> entry) when it is added to an element. Keys come from one
///         counter that starts after the keys of a parent tree that already exists, so keys never collide.
///     </para>
///     <para>
///         The parent tree maps each key to the element of an annotation, or to the array of the elements of a page's
///         or form's MCIDs. <see cref="WriteParentTree"/> writes it with <see cref="TreeWriter"/> from the pairs of an
///         existing tree (kept as they were) and the entries recorded here. The nodes it writes are reused across
///         writes: the objects of the first write are replaced by later writes (the tree only grows, so none is left
///         over), so saving a document again does not leave the nodes of earlier saves behind. Part of the <see cref="PdfStructureBuilder"/> unit; not thread-safe.
///     </para>
/// </remarks>
internal sealed class StructureBookkeeper
{
    /// <summary>
    ///     The entries of annotations and of an existing parent tree, by key.
    /// </summary>
    private readonly SortedDictionary<long, PdfObject> _fixedEntries = [];

    /// <summary>
    ///     The owners (pages and forms) with structure, by identity of their key object.
    /// </summary>
    private readonly Dictionary<object, ContentOwnerEntry> _owners = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The owners in the order they got a key.
    /// </summary>
    private readonly List<ContentOwnerEntry> _ownerOrder = [];

    /// <summary>
    ///     The node objects written so far, reused by later writes.
    /// </summary>
    private readonly List<PdfObjectId> _pool = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="StructureBookkeeper"/> class.
    /// </summary>
    /// <param name="existingEntries">The pairs of the document's existing parent tree, or empty.</param>
    /// <param name="nextKey">The first key to hand out; past every key of <paramref name="existingEntries"/>.</param>
    internal StructureBookkeeper(IReadOnlyDictionary<long, PdfObject> existingEntries, long nextKey)
    {
        foreach (var pair in existingEntries)
        {
            _fixedEntries[pair.Key] = pair.Value;
        }

        NextKey = nextKey;
    }

    /// <summary>
    ///     Gets the next parent tree key that will be handed out (written as <c>/ParentTreeNextKey</c>).
    /// </summary>
    internal long NextKey { get; private set; }

    /// <summary>
    ///     Gets the owners that have structure, in the order they got their keys.
    /// </summary>
    internal IReadOnlyList<ContentOwnerEntry> Owners => _ownerOrder;

    /// <summary>
    ///     Finds the entry of a page or form.
    /// </summary>
    /// <param name="ownerKey">The page's dictionary, or the form.</param>
    /// <returns>The entry, or null when the owner has no structure yet.</returns>
    internal ContentOwnerEntry? Find(object ownerKey) => _owners.GetValueOrDefault(ownerKey);

    /// <summary>
    ///     Gets the entry of a page or form, giving it the next key the first time.
    /// </summary>
    /// <param name="ownerKey">The page's dictionary, or the form.</param>
    /// <param name="owner">The page or form.</param>
    /// <returns>The entry.</returns>
    internal ContentOwnerEntry GetOrAdd(object ownerKey, object owner)
    {
        if (!_owners.TryGetValue(ownerKey, out var entry))
        {
            entry = new ContentOwnerEntry(owner, AllocateKey());
            _owners[ownerKey] = entry;
            _ownerOrder.Add(entry);
        }

        return entry;
    }

    /// <summary>
    ///     Records the element of an annotation under a new key.
    /// </summary>
    /// <param name="element">The reference to the element.</param>
    /// <returns>The key, for the annotation's <c>/StructParent</c>.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no parent tree key is left to hand out.</exception>
    internal long AddAnnotation(PdfReference element)
    {
        var key = AllocateKey();
        _fixedEntries[key] = element;
        return key;
    }

    /// <summary>
    ///     Records the elements of the marked content of an imported page under a new key.
    /// </summary>
    /// <param name="elements">The element of each MCID of the page, null for an MCID no element uses.</param>
    /// <returns>The key, for the page's <c>/StructParents</c>.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no parent tree key is left to hand out.</exception>
    internal long AddPageEntry(IEnumerable<PdfObject> elements)
    {
        var key = AllocateKey();
        _fixedEntries[key] = new PdfArray(elements);
        return key;
    }

    /// <summary>
    ///     Removes the entry of a parent tree key, for example of a page or annotation that left the document.
    /// </summary>
    /// <param name="key">The key.</param>
    internal void RemoveKey(long key) => _fixedEntries.Remove(key);

    /// <summary>
    ///     Forgets a page or form this bookkeeper numbered, together with its parent tree entry.
    /// </summary>
    /// <param name="ownerKey">The page's dictionary, or the form.</param>
    internal void RemoveOwner(object ownerKey)
    {
        if (_owners.Remove(ownerKey, out var entry))
        {
            _ownerOrder.Remove(entry);
        }
    }

    /// <summary>
    ///     Hands out the next parent tree key, before anything is recorded under it.
    /// </summary>
    /// <remarks>
    ///     Keys are non-negative integers, so an existing tree that already uses keys up to <see cref="long.MaxValue"/>
    ///     leaves none: <see cref="NextKey"/> stops at <see cref="long.MaxValue"/> (the largest value a tree can declare
    ///     as its next key) and no key is handed out from there on, rather than wrapping to a negative or repeated key.
    /// </remarks>
    /// <returns>The key.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no parent tree key is left to hand out.</exception>
    private long AllocateKey()
    {
        if (NextKey >= long.MaxValue)
        {
            throw new InvalidOperationException("The parent tree has no key left for more structure.");
        }

        return NextKey++;
    }

    /// <summary>
    ///     Writes the parent tree: the existing and annotation entries, and for every owner the array of the elements
    ///     of its MCIDs.
    /// </summary>
    /// <param name="add">Adds a new indirect object to the document.</param>
    /// <param name="set">Replaces the object with an identity.</param>
    /// <returns>The reference to the root of the tree.</returns>
    internal PdfReference WriteParentTree(Func<PdfObject, PdfReference> add, Action<PdfObjectId, PdfObject> set)
    {
        var pairs = new SortedDictionary<long, PdfObject>(_fixedEntries);
        foreach (var owner in _ownerOrder)
        {
            pairs[owner.Key] = new PdfArray(owner.Elements.Select(element => (PdfObject)element));
        }

        // Reuse the objects of an earlier write in the same order; nodes are produced in a fixed order
        var used = 0;
        PdfReference Node(PdfDictionary node)
        {
            if (used < _pool.Count)
            {
                var id = _pool[used++];
                set(id, node);
                return new PdfReference(id);
            }

            var reference = add(node);
            _pool.Add(reference.Id);
            used++;
            return reference;
        }

        // The tree only grows (entries are never removed), so no object of an earlier write is left over
        return TreeWriter.WriteNumberTree([.. pairs], Node);
    }

    /// <summary>
    ///     The structure of one page or form XObject: its parent tree key and the elements of its MCIDs.
    /// </summary>
    /// <param name="Owner">The page or form.</param>
    /// <param name="Key">The parent tree key.</param>
    internal sealed record ContentOwnerEntry(object Owner, long Key)
    {
        /// <summary>
        ///     Gets the elements of the owner's MCIDs; the position is the MCID.
        /// </summary>
        internal List<PdfReference> Elements { get; } = [];

        /// <summary>
        ///     Gets the marked-content reference dictionaries of a form that still need the form's stream and its page.
        /// </summary>
        internal List<PdfDictionary> PendingReferences { get; } = [];

        /// <summary>
        ///     Gets or sets the page a form is painted on, or null for a page and for a form not yet painted.
        /// </summary>
        internal PdfPage? PaintedOn { get; set; }
    }
}
