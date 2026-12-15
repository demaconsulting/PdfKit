using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     A PDF dictionary object: a mutable map from names to PDF objects that keeps insertion order.
/// </summary>
/// <remarks>
///     <para>
///         The dictionary implements <see cref="IDictionary{TKey, TValue}"/> with <see cref="PdfName"/> keys,
///         and adds overloads that take the key as text (for example <c>dictionary["Type"]</c>) because most
///         keys are ASCII names known at compile time. Entries enumerate in insertion order; replacing the
///         value of an existing key keeps its position. This preserves the order of a parsed file, which a
///         writer can reproduce.
///     </para>
///     <para>
///         Values are never <see langword="null"/>. An entry whose value is <see cref="PdfNull.Instance"/> is
///         stored as given; ISO 32000-2 §7.3.7 treats it as equivalent to an absent entry, so the typed
///         accessor <see cref="Get{T}(PdfName, IPdfObjectResolver?)"/> returns <see langword="null"/> for it
///         unless <c>T</c> is <see cref="PdfNull"/> or <see cref="PdfObject"/>.
///     </para>
///     <para>
///         The dictionary is mutable so that documents can be edited in place. It is not synchronized:
///         concurrent reads are safe, but any modification requires exclusive access. Every change sets an
///         internal modification flag, which the library clears after loading an object and reads when saving
///         an incremental update, so edits made through any member are never lost; assigning the value an
///         entry already holds changes nothing.
///     </para>
///     <para>
///         The dictionaries a document returns (<see cref="PdfDocument.Catalog"/>, the <c>Dictionary</c> property of a
///         page, an annotation, or a form, and anything reached through <see cref="PdfDocument.GetObject"/>) are the
///         live objects of that document: an edit is saved, and a typed read model that was built before the edit
///         does not change. A dictionary belongs to one document; do not store it in another.
///     </para>
/// </remarks>
public sealed class PdfDictionary : PdfObject, IDictionary<PdfName, PdfObject>
{
    /// <summary>
    ///     The entries, keyed by name.
    /// </summary>
    private readonly Dictionary<PdfName, PdfObject> _entries = [];

    /// <summary>
    ///     The keys of <see cref="_entries"/> in insertion order.
    /// </summary>
    private readonly List<PdfName> _order = [];

    /// <summary>
    ///     Gets the number of entries.
    /// </summary>
    public int Count => _order.Count;

    /// <summary>
    ///     Gets a value indicating whether the dictionary is read-only; always <see langword="false"/>.
    /// </summary>
    public bool IsReadOnly => false;

    /// <summary>
    ///     Gets a value indicating whether the entries changed since the dictionary was created or last marked
    ///     unmodified.
    /// </summary>
    /// <remarks>
    ///     Set by every member that changes the entries (the indexer setters, both <c>Add</c> and <c>Remove</c>
    ///     overloads, <see cref="Clear"/>, and the explicit collection members); a new dictionary that received
    ///     entries is therefore modified. Assigning the value an entry already holds (the same instance) changes
    ///     nothing and leaves the flag as it was; an equal but different instance is a change, because saves track
    ///     values by instance. The flag covers this dictionary only, not the containers it holds. It
    ///     is a plain field: reading it while another thread modifies the dictionary is not synchronized.
    /// </remarks>
    internal bool IsModified { get; private set; }

    /// <summary>
    ///     Gets or sets the action called just before each real change of the entries, or <see langword="null"/>.
    /// </summary>
    /// <remarks>
    ///     The library uses it to add a dictionary to its document on the first change, for example the document
    ///     information dictionary when a custom entry is set directly. It is called by the members that set the
    ///     modification flag, after their argument and duplicate checks and only when the entries actually
    ///     change, so reads and no-op changes never call it. An exception it throws propagates and leaves the
    ///     entries and the modification flag unchanged.
    /// </remarks>
    internal Action? Changing { get; set; }

    /// <summary>
    ///     Gets the keys in insertion order, as a read-only live view.
    /// </summary>
    public ICollection<PdfName> Keys => _order.AsReadOnly();

    /// <summary>
    ///     Gets the values in key insertion order, as a new read-only list.
    /// </summary>
    public ICollection<PdfObject> Values => _order.Select(key => _entries[key]).ToList().AsReadOnly();

    /// <summary>
    ///     Gets or sets the value of an entry.
    /// </summary>
    /// <param name="key">The entry name; must not be null.</param>
    /// <returns>The value, which may be a <see cref="PdfReference"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> or the value being set is null.</exception>
    /// <exception cref="KeyNotFoundException">Thrown on get when the entry is absent; use <see cref="Get(PdfName)"/> to avoid it.</exception>
    public PdfObject this[PdfName key]
    {
        get => _entries[key];
        set => Set(key, value);
    }

    /// <summary>
    ///     Gets or sets the value of an entry by name text.
    /// </summary>
    /// <param name="key">The entry name without the leading slash, for example <c>Type</c>; must not be null.</param>
    /// <returns>The value, which may be a <see cref="PdfReference"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> or the value being set is null.</exception>
    /// <exception cref="KeyNotFoundException">Thrown on get when the entry is absent; use <see cref="Get(string)"/> to avoid it.</exception>
    public PdfObject this[string key]
    {
        get => this[new PdfName(key)];
        set => this[new PdfName(key)] = value;
    }

    /// <summary>
    ///     Adds a new entry.
    /// </summary>
    /// <param name="key">The entry name; must not be null.</param>
    /// <param name="value">The value; must not be null (use <see cref="PdfNull.Instance"/>).</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> or <paramref name="value"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when an entry with the same name already exists.</exception>
    public void Add(PdfName key, PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        if (_entries.ContainsKey(key))
        {
            throw new ArgumentException($"An entry named {key} already exists.", nameof(key));
        }

        // Notify the owner before the change, so a refusal leaves the entries unchanged
        Changing?.Invoke();
        _entries.Add(key, value);
        _order.Add(key);
        IsModified = true;
    }

    /// <summary>
    ///     Adds a new entry by name text.
    /// </summary>
    /// <param name="key">The entry name without the leading slash; must not be null.</param>
    /// <param name="value">The value; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> or <paramref name="value"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when an entry with the same name already exists.</exception>
    public void Add(string key, PdfObject value) => Add(new PdfName(key), value);

    /// <summary>
    ///     Determines whether an entry exists.
    /// </summary>
    /// <param name="key">The entry name; must not be null.</param>
    /// <returns><see langword="true"/> when the entry exists, even if its value is the PDF null object.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> is null.</exception>
    public bool ContainsKey(PdfName key) => _entries.ContainsKey(key);

    /// <summary>
    ///     Determines whether an entry exists, by name text.
    /// </summary>
    /// <param name="key">The entry name without the leading slash; must not be null.</param>
    /// <returns><see langword="true"/> when the entry exists.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> is null.</exception>
    public bool ContainsKey(string key) => ContainsKey(new PdfName(key));

    /// <summary>
    ///     Removes an entry.
    /// </summary>
    /// <param name="key">The entry name; must not be null.</param>
    /// <returns><see langword="true"/> when an entry was removed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> is null.</exception>
    public bool Remove(PdfName key)
    {
        // Only an entry that exists is removed; notify the owner before the change
        ArgumentNullException.ThrowIfNull(key);
        if (!_entries.ContainsKey(key))
        {
            return false;
        }

        Changing?.Invoke();
        _entries.Remove(key);
        _order.Remove(key);
        IsModified = true;
        return true;
    }

    /// <summary>
    ///     Removes an entry by name text.
    /// </summary>
    /// <param name="key">The entry name without the leading slash; must not be null.</param>
    /// <returns><see langword="true"/> when an entry was removed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> is null.</exception>
    public bool Remove(string key) => Remove(new PdfName(key));

    /// <summary>
    ///     Gets the value of an entry if it exists.
    /// </summary>
    /// <param name="key">The entry name; must not be null.</param>
    /// <param name="value">The value when found; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the entry exists.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> is null.</exception>
    public bool TryGetValue(PdfName key, [MaybeNullWhen(false)] out PdfObject value) =>
        _entries.TryGetValue(key, out value);

    /// <summary>
    ///     Gets the value of an entry by name text if it exists.
    /// </summary>
    /// <param name="key">The entry name without the leading slash; must not be null.</param>
    /// <param name="value">The value when found; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the entry exists.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> is null.</exception>
    public bool TryGetValue(string key, [MaybeNullWhen(false)] out PdfObject value) =>
        TryGetValue(new PdfName(key), out value);

    /// <summary>
    ///     Returns the value of an entry, or <see langword="null"/> when it is absent.
    /// </summary>
    /// <param name="key">The entry name; must not be null.</param>
    /// <returns>The stored value (references are not followed), or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> is null.</exception>
    public PdfObject? Get(PdfName key) => _entries.GetValueOrDefault(key);

    /// <summary>
    ///     Returns the value of an entry by name text, or <see langword="null"/> when it is absent.
    /// </summary>
    /// <param name="key">The entry name without the leading slash; must not be null.</param>
    /// <returns>The stored value (references are not followed), or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> is null.</exception>
    public PdfObject? Get(string key) => Get(new PdfName(key));

    /// <summary>
    ///     Returns the value of an entry as a specific object type, optionally following references.
    /// </summary>
    /// <remarks>
    ///     Reading code usually needs "the entry as a dictionary, wherever it is stored"; this method combines
    ///     the lookup, the reference resolution, and the type test so that a malformed file yields
    ///     <see langword="null"/> instead of an exception. With a resolver, a <see cref="PdfReference"/> value is
    ///     replaced by its target before the type test, so <typeparamref name="T"/> =
    ///     <see cref="PdfReference"/> only matches when no resolver is given.
    /// </remarks>
    /// <typeparam name="T">The expected object type.</typeparam>
    /// <param name="key">The entry name; must not be null.</param>
    /// <param name="resolver">The resolver used to follow references; <see langword="null"/> to not follow them.</param>
    /// <returns>The value as <typeparamref name="T"/>, or <see langword="null"/> when absent or of another type.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> is null.</exception>
    /// <exception cref="PdfException">Thrown by the resolver when a referenced object cannot be read.</exception>
    public T? Get<T>(PdfName key, IPdfObjectResolver? resolver = null)
        where T : PdfObject
    {
        // An absent entry is never resolved, so the resolver is only consulted for stored values
        var value = Get(key);
        if (value is null)
        {
            return null;
        }

        return (resolver is null ? value : resolver.Resolve(value)) as T;
    }

    /// <summary>
    ///     Returns the value of an entry by name text as a specific object type, optionally following references.
    /// </summary>
    /// <typeparam name="T">The expected object type.</typeparam>
    /// <param name="key">The entry name without the leading slash; must not be null.</param>
    /// <param name="resolver">The resolver used to follow references; <see langword="null"/> to not follow them.</param>
    /// <returns>The value as <typeparamref name="T"/>, or <see langword="null"/> when absent or of another type.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> is null.</exception>
    /// <exception cref="PdfException">Thrown by the resolver when a referenced object cannot be read.</exception>
    public T? Get<T>(string key, IPdfObjectResolver? resolver = null)
        where T : PdfObject => Get<T>(new PdfName(key), resolver);

    /// <summary>
    ///     Removes all entries.
    /// </summary>
    public void Clear()
    {
        // Clearing an empty dictionary changes nothing, so it does not mark the dictionary modified
        if (_order.Count == 0)
        {
            return;
        }

        Changing?.Invoke();
        _entries.Clear();
        _order.Clear();
        IsModified = true;
    }

    /// <summary>
    ///     Returns an enumerator over the entries in insertion order.
    /// </summary>
    /// <returns>
    ///     The enumerator; it fails if entries are added or removed during enumeration (replacing a value is
    ///     allowed).
    /// </returns>
    public IEnumerator<KeyValuePair<PdfName, PdfObject>> GetEnumerator()
    {
        foreach (var key in _order)
        {
            yield return new KeyValuePair<PdfName, PdfObject>(key, _entries[key]);
        }
    }

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc />
    void ICollection<KeyValuePair<PdfName, PdfObject>>.Add(KeyValuePair<PdfName, PdfObject> item) =>
        Add(item.Key, item.Value);

    /// <inheritdoc />
    bool ICollection<KeyValuePair<PdfName, PdfObject>>.Contains(KeyValuePair<PdfName, PdfObject> item) =>
        item.Key is not null &&
        _entries.TryGetValue(item.Key, out var value) &&
        EqualityComparer<PdfObject>.Default.Equals(value, item.Value);

    /// <inheritdoc />
    void ICollection<KeyValuePair<PdfName, PdfObject>>.CopyTo(KeyValuePair<PdfName, PdfObject>[] array, int arrayIndex)
    {
        ArgumentNullException.ThrowIfNull(array);
        ArgumentOutOfRangeException.ThrowIfNegative(arrayIndex);
        if (array.Length - arrayIndex < Count)
        {
            throw new ArgumentException("The destination array is too small.", nameof(array));
        }

        // Copy in insertion order, the same order as enumeration
        foreach (var entry in this)
        {
            array[arrayIndex++] = entry;
        }
    }

    /// <inheritdoc />
    bool ICollection<KeyValuePair<PdfName, PdfObject>>.Remove(KeyValuePair<PdfName, PdfObject> item) =>
        ((ICollection<KeyValuePair<PdfName, PdfObject>>)this).Contains(item) && Remove(item.Key);

    /// <summary>
    ///     Clears the modification flag, recording the current entries as the unchanged baseline.
    /// </summary>
    /// <remarks>
    ///     Called by the library after an object has been loaded (and decrypted) so that only later edits count
    ///     as changes. Affects this dictionary only, not the containers it holds.
    /// </remarks>
    internal void MarkUnmodified() => IsModified = false;

    /// <summary>
    ///     Returns a short summary of the dictionary, for diagnostics.
    /// </summary>
    /// <remarks>
    ///     Values are not formatted, because dictionaries can contain themselves and a recursive format would
    ///     never end.
    /// </remarks>
    /// <returns>The entry count, for example <c>&lt;&lt;3 entries&gt;&gt;</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"<<{_order.Count} entries>>");

    /// <summary>
    ///     Sets the value of an entry, appending the key when it is new and keeping its position otherwise.
    /// </summary>
    /// <param name="key">The entry name; must not be null.</param>
    /// <param name="value">The value; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> or <paramref name="value"/> is null.</exception>
    private void Set(PdfName key, PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);

        // Assigning the value already held (the same instance) changes nothing
        var exists = _entries.TryGetValue(key, out var existing);
        if (exists && ReferenceEquals(existing, value))
        {
            return;
        }

        // Notify the owner before the change; only a new key changes the order, a replaced value keeps its position
        Changing?.Invoke();
        if (!exists)
        {
            _order.Add(key);
        }

        _entries[key] = value;
        IsModified = true;
    }
}
