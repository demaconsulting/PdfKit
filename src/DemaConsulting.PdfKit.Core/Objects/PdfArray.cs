using System.Collections;
using System.Globalization;

namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     A PDF array object: an ordered, mutable sequence of PDF objects.
/// </summary>
/// <remarks>
///     <para>
///         The array implements <see cref="IList{T}"/> so it can be built and edited with ordinary .NET
///         collection code. Elements are never <see langword="null"/>; the PDF <c>null</c> object is
///         <see cref="PdfNull.Instance"/>. Elements that are <see cref="PdfReference"/> objects stay references;
///         <see cref="Get{T}(int, IPdfObjectResolver?)"/> follows them on request.
///     </para>
///     <para>
///         The array is mutable so that documents can be edited in place. It is not synchronized: concurrent
///         reads are safe, but any modification requires exclusive access. Every change sets an internal
///         modification flag, which the library clears after loading an object and reads when saving an
///         incremental update, so edits made through any member are never lost; assigning the element already
///         held at an index changes nothing. An array a document returns is the document's live object, like a
///         dictionary (see <see cref="PdfDictionary"/>).
///     </para>
/// </remarks>
public sealed class PdfArray : PdfObject, IList<PdfObject>, IReadOnlyList<PdfObject>
{
    /// <summary>
    ///     The elements, in order.
    /// </summary>
    private readonly List<PdfObject> _items;

    /// <summary>
    ///     Initializes a new, empty instance of the <see cref="PdfArray"/> class.
    /// </summary>
    public PdfArray()
    {
        _items = [];
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfArray"/> class that contains the given elements.
    /// </summary>
    /// <param name="items">The elements, in order; the sequence is copied.</param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="items"/> is null or contains a null element.
    /// </exception>
    public PdfArray(IEnumerable<PdfObject> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        // Copy the elements, rejecting nulls so the array invariant holds from the start
        _items = [];
        foreach (var item in items)
        {
            Add(item);
        }
    }

    /// <summary>
    ///     Gets the number of elements.
    /// </summary>
    public int Count => _items.Count;

    /// <summary>
    ///     Gets a value indicating whether the array is read-only; always <see langword="false"/>.
    /// </summary>
    public bool IsReadOnly => false;

    /// <summary>
    ///     Gets a value indicating whether the elements changed since the array was created or last marked
    ///     unmodified.
    /// </summary>
    /// <remarks>
    ///     Set by every member that changes the elements (including the indexer setter and the explicit
    ///     collection members); a new array that received elements is therefore modified. Assigning the element
    ///     already held at an index (the same instance) changes nothing and leaves the flag as it was; an equal
    ///     but different instance is a change, because saves track values by instance. The flag covers this
    ///     array only, not the containers it holds. It is a plain field: reading it while another thread
    ///     modifies the array is not synchronized.
    /// </remarks>
    internal bool IsModified { get; private set; }

    /// <summary>
    ///     Gets or sets the element at an index.
    /// </summary>
    /// <param name="index">The zero-based index; must be less than <see cref="Count"/>.</param>
    /// <returns>The element, which may be a <see cref="PdfReference"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is out of range.</exception>
    /// <exception cref="ArgumentNullException">Thrown when the value being set is null.</exception>
    public PdfObject this[int index]
    {
        get => _items[index];
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            // Assigning the element already held changes nothing; reading it first keeps the range check
            if (ReferenceEquals(_items[index], value))
            {
                return;
            }

            _items[index] = value;
            IsModified = true;
        }
    }

    /// <summary>
    ///     Appends an element.
    /// </summary>
    /// <param name="item">The element; must not be null (use <see cref="PdfNull.Instance"/>).</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="item"/> is null.</exception>
    public void Add(PdfObject item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _items.Add(item);
        IsModified = true;
    }

    /// <summary>
    ///     Inserts an element at an index.
    /// </summary>
    /// <param name="index">The zero-based index; may equal <see cref="Count"/> to append.</param>
    /// <param name="item">The element; must not be null.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is out of range.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="item"/> is null.</exception>
    public void Insert(int index, PdfObject item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _items.Insert(index, item);
        IsModified = true;
    }

    /// <summary>
    ///     Removes the first occurrence of an element, compared with <see cref="object.Equals(object)"/>.
    /// </summary>
    /// <param name="item">The element to remove.</param>
    /// <returns><see langword="true"/> when an element was removed.</returns>
    public bool Remove(PdfObject item)
    {
        // Only a real removal changes the array, so only then is it marked modified
        if (!_items.Remove(item))
        {
            return false;
        }

        IsModified = true;
        return true;
    }

    /// <summary>
    ///     Removes the element at an index.
    /// </summary>
    /// <param name="index">The zero-based index; must be less than <see cref="Count"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is out of range.</exception>
    public void RemoveAt(int index)
    {
        _items.RemoveAt(index);
        IsModified = true;
    }

    /// <summary>
    ///     Removes all elements.
    /// </summary>
    public void Clear()
    {
        // Clearing an empty array changes nothing, so it does not mark the array modified
        if (_items.Count == 0)
        {
            return;
        }

        _items.Clear();
        IsModified = true;
    }

    /// <summary>
    ///     Determines whether the array contains an element, compared with <see cref="object.Equals(object)"/>.
    /// </summary>
    /// <param name="item">The element to find.</param>
    /// <returns><see langword="true"/> when the element is present.</returns>
    public bool Contains(PdfObject item) => _items.Contains(item);

    /// <summary>
    ///     Returns the index of the first occurrence of an element, compared with
    ///     <see cref="object.Equals(object)"/>.
    /// </summary>
    /// <param name="item">The element to find.</param>
    /// <returns>The zero-based index, or -1 when the element is absent.</returns>
    public int IndexOf(PdfObject item) => _items.IndexOf(item);

    /// <summary>
    ///     Copies the elements to an array.
    /// </summary>
    /// <param name="array">The destination array.</param>
    /// <param name="arrayIndex">The index in <paramref name="array"/> at which copying starts.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="array"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the destination is too small.</exception>
    public void CopyTo(PdfObject[] array, int arrayIndex) => _items.CopyTo(array, arrayIndex);

    /// <summary>
    ///     Returns the element at an index as a specific object type, optionally following references.
    /// </summary>
    /// <remarks>
    ///     Reading code usually needs "the element as a dictionary, wherever it is stored"; this method
    ///     combines the bounds check, the reference resolution, and the type test so that a malformed file
    ///     yields <see langword="null"/> instead of an exception. With a resolver, a
    ///     <see cref="PdfReference"/> element is replaced by its target before the type test, so
    ///     <typeparamref name="T"/> = <see cref="PdfReference"/> only matches when no resolver is given.
    /// </remarks>
    /// <typeparam name="T">The expected object type.</typeparam>
    /// <param name="index">The zero-based index; an out-of-range index returns <see langword="null"/>.</param>
    /// <param name="resolver">The resolver used to follow references; <see langword="null"/> to not follow them.</param>
    /// <returns>The element as <typeparamref name="T"/>, or <see langword="null"/> when absent or of another type.</returns>
    /// <exception cref="PdfException">Thrown by the resolver when a referenced object cannot be read.</exception>
    public T? Get<T>(int index, IPdfObjectResolver? resolver = null)
        where T : PdfObject
    {
        // Out-of-range indexes are treated as absent elements, as malformed files often have short arrays
        if (index < 0 || index >= _items.Count)
        {
            return null;
        }

        var value = _items[index];
        return (resolver is null ? value : resolver.Resolve(value)) as T;
    }

    /// <summary>
    ///     Returns an enumerator over the elements, in order.
    /// </summary>
    /// <returns>The enumerator; it fails if the array is modified during enumeration.</returns>
    public IEnumerator<PdfObject> GetEnumerator() => _items.GetEnumerator();

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>
    ///     Clears the modification flag, recording the current elements as the unchanged baseline.
    /// </summary>
    /// <remarks>
    ///     Called by the library after an object has been loaded (and decrypted) so that only later edits count
    ///     as changes. Affects this array only, not the containers it holds.
    /// </remarks>
    internal void MarkUnmodified() => IsModified = false;

    /// <summary>
    ///     Returns a short summary of the array, for diagnostics.
    /// </summary>
    /// <remarks>
    ///     Elements are not formatted, because arrays can contain themselves and a recursive format would
    ///     never end.
    /// </remarks>
    /// <returns>The element count, for example <c>[4 elements]</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"[{_items.Count} elements]");
}
