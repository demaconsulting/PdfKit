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

The array implements `IList<PdfObject>` and `IReadOnlyList<PdfObject>`, so collection initializers and LINQ work.
It is mutable and not synchronized: concurrent reads are safe, modification needs exclusive access.

#### Key Methods

**PdfArray()** and **PdfArray(IEnumerable<PdfObject> items)**: create an empty array or copy a sequence.

**Add**, **Insert**, **this[int] (set)**: store an element after checking it is not null.

**Remove**, **RemoveAt**, **Clear**, **Contains**, **IndexOf**, **CopyTo**, **GetEnumerator**: delegate to the list;
element comparison uses `Equals`, so names and references compare by value.

**Get<T>(int index, IPdfObjectResolver? resolver = null)**: returns the element as `T`.

- *Algorithm*: Return `null` for an index out of range. Otherwise take the element, replace it with
  `resolver.Resolve(element)` when a resolver is given, and return it when it is a `T`, otherwise `null`.
- *Postconditions*: Never throws for a bad index or a type mismatch; with a resolver, `T` = `PdfReference` never
  matches.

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
