using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Records the objects a document adds or replaces, allocates their object numbers, and finds the loaded
///     objects that were edited in place, so that a save can write exactly what changed.
/// </summary>
/// <remarks>
///     <para>
///         A document's objects come from two places. Loaded objects are parsed from the file by the object store
///         and edited in place by the caller; added and replaced objects exist only in memory. The tracker keeps
///         the second kind in an overlay keyed by object number, which the document consults before the store, so
///         that a replacement hides the loaded object. Numbers for new objects continue after the highest number
///         the file uses, so an incremental update never reuses a number.
///     </para>
///     <para>
///         Edits to loaded objects are found without parent pointers: every array and dictionary carries a
///         modification flag that each of its mutators sets. The store clears the flags of an object's direct
///         containers (<see cref="MarkUnmodified"/>) just before it caches the object, after decryption, so that
///         loading never counts as an edit; a save then asks <see cref="IsModified"/> of every loaded object.
///         A stream's data is immutable, so a stream is changed by replacing it, which the overlay records.
///     </para>
///     <para>
///         The walks follow direct values only, never references, and keep a reference-identity visited set,
///         so shared or cyclic in-memory values end the walk. Not thread-safe, like the document that owns it.
///     </para>
/// </remarks>
internal sealed class ChangeTracker
{
    /// <summary>
    ///     The added and replaced objects by object number, each with the identity it is written with.
    /// </summary>
    private readonly Dictionary<int, (PdfObjectId Id, PdfObject Value)> _overlay = [];

    /// <summary>
    ///     A value indicating whether the owning document has been disposed.
    /// </summary>
    private bool _closed;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ChangeTracker"/> class.
    /// </summary>
    /// <remarks>
    ///     The number is taken as a <see cref="long"/> so that a document whose highest number is
    ///     <see cref="int.MaxValue"/> can say so without wrapping. Numbers from <see cref="int.MaxValue"/> upward
    ///     are stored as <see cref="int.MaxValue"/>, which is reserved: no number is then left, and
    ///     <see cref="Add"/> throws <see cref="InvalidOperationException"/> rather than reuse a lower number.
    /// </remarks>
    /// <param name="nextNumber">
    ///     The first object number to allocate: one more than the highest number the document already uses, and
    ///     at least 1.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="nextNumber"/> is less than 1.</exception>
    public ChangeTracker(long nextNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(nextNumber, 1L);
        NextNumber = (int)Math.Min(nextNumber, int.MaxValue);
    }

    /// <summary>
    ///     Gets the object number the next added object receives.
    /// </summary>
    public int NextNumber { get; private set; }

    /// <summary>
    ///     Gets the number of added and replaced objects.
    /// </summary>
    public int Count => _overlay.Count;

    /// <summary>
    ///     Adds a new indirect object under the next free object number, with generation 0.
    /// </summary>
    /// <param name="value">The object; must not be null.</param>
    /// <returns>A reference to the new object.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the owning document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no number below <see cref="int.MaxValue"/> is left (<see cref="NextNumber"/> is
    ///     <see cref="int.MaxValue"/>).
    /// </exception>
    public PdfReference Add(PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ThrowIfClosed();
        if (NextNumber == int.MaxValue)
        {
            throw new InvalidOperationException("The document has no free object number left.");
        }

        var id = new PdfObjectId(NextNumber++, 0);
        _overlay[id.Number] = (id, value);
        return new PdfReference(id);
    }

    /// <summary>
    ///     Defines or replaces the object with a given identity.
    /// </summary>
    /// <remarks>
    ///     The overlay entry hides any loaded object with the same number, whatever its generation; references
    ///     with another generation then resolve to the null object. A number at or beyond
    ///     <see cref="NextNumber"/> moves the allocation past it.
    /// </remarks>
    /// <param name="id">The identity; its number must be positive.</param>
    /// <param name="value">The object; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the object number is 0 (the free-list head) or <see cref="int.MaxValue"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the owning document has been disposed.</exception>
    public void Set(PdfObjectId id, PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (id.Number < 1 || id.Number == int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(id), id, "The object number must be at least 1 and below the largest integer.");
        }

        ThrowIfClosed();

        _overlay[id.Number] = (id, value);
        NextNumber = Math.Max(NextNumber, id.Number + 1);
    }

    /// <summary>
    ///     Removes an object that was added and never became part of the document, so that a save no longer writes it.
    /// </summary>
    /// <remarks>
    ///     This is the undo of <see cref="Add"/> for the objects of a drawing callback that failed (see
    ///     <c>DocumentResourceCache</c>): the overlay entry with exactly this identity is removed. <see cref="NextNumber"/>
    ///     is not rewound, because a reference that escaped would then collide with the next object; the gap is
    ///     harmless, since a full save writes only reachable objects and an incremental save only the overlay. An
    ///     unknown identity, and an entry that <see cref="Set"/> has replaced with another generation, are left alone.
    ///     Unlike <see cref="Add"/> it never throws, not even after <see cref="Close"/>, because a rollback may run
    ///     while the document is disposed.
    /// </remarks>
    /// <param name="id">The identity of the object to remove.</param>
    public void Discard(PdfObjectId id)
    {
        if (_overlay.TryGetValue(id.Number, out var entry) && entry.Id == id)
        {
            _overlay.Remove(id.Number);
        }
    }

    /// <summary>
    ///     Looks up an added or replaced object.
    /// </summary>
    /// <param name="id">The identity requested.</param>
    /// <param name="value">
    ///     The object when its number is in the overlay: the object itself for the same generation, otherwise the
    ///     null object; <see langword="null"/> when the number is not in the overlay.
    /// </param>
    /// <returns><see langword="true"/> when the overlay decides the object, so the loaded file must not be consulted.</returns>
    public bool TryGet(PdfObjectId id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out PdfObject? value)
    {
        if (_overlay.TryGetValue(id.Number, out var entry))
        {
            value = entry.Id.Generation == id.Generation ? entry.Value : PdfNull.Instance;
            return true;
        }

        value = null;
        return false;
    }

    /// <summary>
    ///     Lists the objects an incremental update must write: every added and replaced object, and every loaded
    ///     object whose direct containers were edited.
    /// </summary>
    /// <param name="loaded">The loaded objects by identity; must not be null.</param>
    /// <returns>The changes in ascending object number order, each number once.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="loaded"/> is null.</exception>
    public IReadOnlyList<KeyValuePair<PdfObjectId, PdfObject>> CollectChanges(
        IEnumerable<KeyValuePair<PdfObjectId, PdfObject>> loaded)
    {
        ArgumentNullException.ThrowIfNull(loaded);

        // The overlay always wins; a loaded object counts only when it is not replaced and was edited
        var changes = _overlay.Values.Select(entry => KeyValuePair.Create(entry.Id, entry.Value)).ToList();
        changes.AddRange(loaded.Where(item => !_overlay.ContainsKey(item.Key.Number) && IsModified(item.Value)));
        return changes.OrderBy(change => change.Key.Number).ToList().AsReadOnly();
    }

    /// <summary>
    ///     Marks the tracker closed because its document was disposed; later additions are refused.
    /// </summary>
    public void Close() => _closed = true;

    /// <summary>
    ///     Clears the modification flags of every array and dictionary in an object's direct value, including the
    ///     dictionaries of streams.
    /// </summary>
    /// <param name="value">The object; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    public static void MarkUnmodified(PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(value);
        foreach (var container in DirectContainers(value))
        {
            switch (container)
            {
                case PdfArray array:
                    array.MarkUnmodified();
                    break;

                case PdfDictionary dictionary:
                    dictionary.MarkUnmodified();
                    break;

                default:
                    break;
            }
        }
    }

    /// <summary>
    ///     Determines whether any array or dictionary in an object's direct value, including the dictionaries of
    ///     streams, was changed since it was last marked unmodified.
    /// </summary>
    /// <param name="value">The object; must not be null.</param>
    /// <returns><see langword="true"/> when a direct container was changed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    public static bool IsModified(PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return DirectContainers(value).Any(container => container is PdfArray { IsModified: true } or PdfDictionary { IsModified: true });
    }

    /// <summary>
    ///     Enumerates the arrays and dictionaries of an object's direct value, each once, without following
    ///     references.
    /// </summary>
    /// <remarks>
    ///     An explicit stack keeps deep values off the call stack, and a reference-identity visited set ends
    ///     shared and cyclic values.
    /// </remarks>
    /// <param name="value">The object.</param>
    /// <returns>The containers, outermost first.</returns>
    private static IEnumerable<PdfObject> DirectContainers(PdfObject value)
    {
        var visited = new HashSet<PdfObject>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<PdfObject>();
        stack.Push(value);
        while (stack.TryPop(out var current))
        {
            switch (current)
            {
                case PdfStream stream:
                    stack.Push(stream.Dictionary);
                    break;

                case PdfArray array when visited.Add(array):
                    yield return array;
                    foreach (var item in array)
                    {
                        stack.Push(item);
                    }

                    break;

                case PdfDictionary dictionary when visited.Add(dictionary):
                    yield return dictionary;
                    foreach (var entry in dictionary)
                    {
                        stack.Push(entry.Value);
                    }

                    break;

                default:
                    break;
            }
        }
    }

    /// <summary>
    ///     Throws when the owning document has been disposed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when <see cref="Close"/> was called.</exception>
    private void ThrowIfClosed() => ObjectDisposedException.ThrowIf(_closed, typeof(PdfDocument));
}
