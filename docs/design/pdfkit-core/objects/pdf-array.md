### PdfArray

![Objects Structure](ObjectsView.svg)

#### Purpose

The `PdfArray` unit represents PDF array objects: ordered, heterogeneous sequences of PDF objects. Its single
responsibility is to hold the elements, offer the standard list operations for reading and editing, and provide a
typed accessor that tolerates malformed data.

Source file: `src/DemaConsulting.PdfKit.Core/Objects/PdfArray.cs`.

#### Data Model

**_items**: `List<PdfObject>` — the elements in order. Invariant: no element is `null`.

**Count**: `int` — the number of elements.

**IsReadOnly**: `bool` — always `false`.

**IsModified** (internal): `bool` — `true` when the elements changed since the array was created or last marked
unmodified. Set by every member that changes the elements: `Add`, `Insert`, the indexer setter (only when the value
is not the instance already held at the index), `RemoveAt`, `Remove` (only when an element was removed), and `Clear`
(only when the array was not empty); the explicit `ICollection<T>` members are the same public methods. Sameness is
reference identity: an equal but different instance is a change, because saves track values by instance. It covers
this array only, not the containers it holds.

The array implements `IList<PdfObject>` and `IReadOnlyList<PdfObject>`, so collection initializers and LINQ work.
It is mutable and not synchronized: concurrent reads are safe, modification needs exclusive access.

#### Key Methods

**PdfArray()** and **PdfArray(`IEnumerable<PdfObject>` items)**: create an empty array or copy a sequence.

**Add**, **Insert**, **this[int] (set)**: store an element after checking it is not null.

**Remove**, **RemoveAt**, **Clear**, **Contains**, **IndexOf**, **CopyTo**, **GetEnumerator**: delegate to the list;
element comparison uses `Equals`, so names and references compare by value.

**`Get<T>`(int index, IPdfObjectResolver? resolver = null)**: returns the element as `T`.

- *Algorithm*: Return `null` for an index out of range. Otherwise take the element, replace it with
  `resolver.Resolve(element)` when a resolver is given, and return it when it is a `T`, otherwise `null`.
- *Postconditions*: Never throws for a bad index or a type mismatch; with a resolver, `T` = `PdfReference` never
  matches.

**MarkUnmodified()** (internal): clears `IsModified`. The library calls it after loading an object, so that only later
edits count as changes when an incremental update is saved.

**ToString()**: returns the element count only (`[4 elements]`), because an array may contain itself.

#### Error Handling

- `Add`, `Insert`, the indexer setter, and the sequence constructor throw `ArgumentNullException` for a null element
  (or a null sequence).
- The indexer, `Insert`, and `RemoveAt` throw `ArgumentOutOfRangeException` for a bad index, as `List<T>` does.
- `Get<T>` reports absence as `null` and propagates only what the resolver throws.

#### Dependencies

- **PdfObject** — base class, element type, and `IPdfObjectResolver`.
- **.NET BCL** — `List<T>`.

#### Callers

- **Consumers** read and edit arrays such as `/Kids` and `/MediaBox`.
- **The library** reads and clears the modification flag to find the objects an incremental update must write.
