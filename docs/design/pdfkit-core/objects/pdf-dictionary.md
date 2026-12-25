### PdfDictionary

![Objects Structure](ObjectsView.svg)

#### Purpose

The `PdfDictionary` unit represents PDF dictionary objects: maps from names to PDF objects, which carry almost all of
the structure of a PDF file. Its single responsibility is to hold the entries in insertion order, offer the standard
dictionary operations for reading and editing, and provide typed accessors that tolerate malformed data.

Source file: `src/DemaConsulting.PdfKit.Core/Objects/PdfDictionary.cs`.

#### Data Model

**_entries**: `Dictionary<PdfName, PdfObject>` — the values by key. Invariant: no key or value is `null`.

**_order**: `List<PdfName>` — the keys in insertion order. Invariant: contains exactly the keys of `_entries`, each
once.

**Count**, **IsReadOnly** (always `false`), **Keys** (read-only live view of `_order`), and **Values** (a new
read-only list in key order).

**IsModified** (internal): `bool` — `true` when the entries changed since the dictionary was created or last marked
unmodified. Set by every member that changes the entries: `Add` (both overloads), the indexer setters (both
overloads, including replacing a value, but not when the value is the instance the entry already holds), `Remove`
(both overloads, only when an entry was removed), `Clear` (only when the dictionary was not empty), and the explicit
`ICollection<KeyValuePair<…>>.Add` and `Remove`, which delegate to the public members. Sameness is reference
identity: an equal but different instance is a change, because saves track values by instance. It covers this
dictionary only, not the containers it holds.

**Changing** (internal): `Action?` — called by the same members just before each real change, after their argument
and duplicate checks, and never for reads or no-op changes. An exception it throws propagates before anything
changes, so the entries and `IsModified` stay as they were. `PdfDocumentInfo` uses it to add a document information
dictionary that does not belong to the document yet on its first change, however the change is made.

The dictionary implements `IDictionary<PdfName, PdfObject>`. It is mutable and not synchronized: concurrent reads are
safe, modification needs exclusive access.

#### Key Methods

Every key-taking member has a `PdfName` overload and a `string` overload; the string overload builds the name from
the text (UTF-8) and delegates.

**Add(key, value)**: adds a new entry; a duplicate key is rejected with `ArgumentException` before the change
handler is called or either collection is touched, so the two collections stay in step.

**this[key] (get)**: returns the value or throws `KeyNotFoundException`, as `IDictionary` requires.

**this[key] (set)**: does nothing when the key already holds the same instance; otherwise calls the change handler,
then replaces the value of an existing key in place, or appends a new key to the order.

**Get(key)**: returns the stored value or `null` when absent; references are not followed.

**`Get<T>`(key, IPdfObjectResolver? resolver = null)**: returns the value as `T`.

- *Algorithm*: Return `null` for an absent key without consulting the resolver. Otherwise take the value, replace it
  with `resolver.Resolve(value)` when a resolver is given, and return it when it is a `T`, otherwise `null`.
- *Postconditions*: An entry whose value is `PdfNull.Instance` is stored as given but yields `null` for every `T`
  other than `PdfNull` or `PdfObject`, matching ISO 32000-2 §7.3.7, which treats a null value as an absent entry.

**ContainsKey**, **TryGetValue**, **Remove**, **Clear**: standard semantics; `Remove` updates both collections.
`Remove` of a present key and `Clear` of a non-empty dictionary call the change handler first.

**GetEnumerator()**: yields entries in insertion order; adding or removing an entry during enumeration fails, while
replacing a value does not.

The explicit `ICollection<KeyValuePair<…>>` members compare pairs by key and by value equality, and copy in
insertion order.

**MarkUnmodified()** (internal): clears `IsModified`. The library calls it after loading an object (and after
decrypting it, which replaces string values in place), so that only later edits count as changes when an incremental
update is saved.

**ToString()**: returns the entry count only (`<<3 entries>>`), because a dictionary may contain itself.

#### Error Handling

- Every write path throws `ArgumentNullException` for a null key or value.
- `Add` throws `ArgumentException` for a duplicate key; the dictionary is unchanged.
- The indexer getter throws `KeyNotFoundException` for an absent key; `Get`, `Get<T>`, and `TryGetValue` report
  absence without throwing.
- `CopyTo` throws `ArgumentNullException`, `ArgumentOutOfRangeException`, or `ArgumentException` for a null, negative,
  or too-small destination.
- `Get<T>` propagates only what the resolver throws.

#### Dependencies

- **PdfObject** — base class, value type, and `IPdfObjectResolver`.
- **PdfName** — key type.
- **.NET BCL** — `Dictionary<TKey, TValue>` and `List<T>`.

#### Callers

- **PdfStream** holds a dictionary for each stream.
- **Consumers** read and edit dictionaries such as the catalog and page objects.
- **The library** reads and clears the modification flag to find the objects an incremental update must write.
