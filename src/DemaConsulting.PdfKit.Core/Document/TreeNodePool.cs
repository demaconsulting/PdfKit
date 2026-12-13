using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Hands out the node objects of a tree that is written more than once, so that a later write replaces the objects
///     of an earlier one instead of leaving them behind.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="TreeWriter"/> produces its nodes in a fixed order and stores each through a callback. This pool is
///         that callback: the first write adds an object per node, and a later write (after <see cref="Begin"/>) stores
///         its nodes in the objects already added, in the same order; <see cref="Retire"/> then empties the objects a
///         smaller tree no longer needs. A full save drops objects nothing refers to, and an incremental save writes
///         the replaced objects once. The pool is not thread-safe, like the document that owns it.
///     </para>
/// </remarks>
/// <param name="add">Adds an indirect object to the document and returns its reference; must not be null.</param>
/// <param name="set">Replaces an indirect object of the document; must not be null.</param>
internal sealed class TreeNodePool(Func<PdfObject, PdfReference> add, Action<PdfObjectId, PdfObject> set)
{
    /// <summary>
    ///     The objects added so far, in the order the nodes were first written.
    /// </summary>
    private readonly List<PdfObjectId> _ids = [];

    /// <summary>
    ///     The number of pooled objects used by the write in progress.
    /// </summary>
    private int _used;

    /// <summary>
    ///     Gets the objects the pool has added, in the order the nodes were first written.
    /// </summary>
    internal IReadOnlyList<PdfObjectId> Ids => _ids;

    /// <summary>
    ///     Gets the number of objects the pool has added.
    /// </summary>
    internal int Count => _ids.Count;

    /// <summary>
    ///     Starts a write: the next node is stored in the first pooled object.
    /// </summary>
    internal void Begin() => _used = 0;

    /// <summary>
    ///     Stores a node in the next pooled object, adding one when the pool has none left.
    /// </summary>
    /// <param name="node">The node dictionary.</param>
    /// <returns>The reference of the object that holds the node.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no object number is left for a new object.</exception>
    internal PdfReference Node(PdfDictionary node)
    {
        if (_used < _ids.Count)
        {
            var id = _ids[_used++];
            set(id, node);
            return new PdfReference(id);
        }

        var reference = add(node);
        _ids.Add(reference.Id);
        _used++;
        return reference;
    }

    /// <summary>
    ///     Ends a write: the pooled objects the write did not use become null objects.
    /// </summary>
    internal void Retire()
    {
        for (var index = _used; index < _ids.Count; index++)
        {
            set(_ids[index], PdfNull.Instance);
        }
    }
}
