### ChangeTracker

![Document Structure](DocumentView.svg)

#### Purpose

The `ChangeTracker` unit records the objects a document adds or replaces, allocates the object numbers of new objects,
and finds the loaded objects that the caller edited in place, so that an incremental save writes exactly what changed
and nothing else. It lets applications edit the object model directly, without reporting their edits. New in PdfKit.

Source file: `src/DemaConsulting.PdfKit.Core/Document/ChangeTracker.cs`.

#### Data Model

An internal sealed class, one instance per document. It holds:

- the overlay: a dictionary from object number to the identity and value of each added or replaced object;
- `NextNumber`, the number the next added object receives, always past every number of the file and of the overlay;
- a closed flag, set when the document is disposed.

The modification state itself lives in the containers: `PdfArray` and `PdfDictionary` carry an internal `IsModified`
flag, set by every mutator and cleared by `MarkUnmodified()` (see the *Objects* subsystem). Streams have no flag of
their own: their data is immutable and their dictionary is a `PdfDictionary`.

#### Key Methods

**ChangeTracker(nextNumber)**: starts allocation at `nextNumber` (a `long`, at least 1), stored clamped to
`int.MaxValue`. The document passes 1 for a created document and, for an opened one, the larger of the trailer's
`/Size` and the highest table number plus one, computed as a `long` so that a file using object number `int.MaxValue`
passes a value past it instead of a wrapped negative one. `int.MaxValue` is reserved, so a stored `int.MaxValue` means
that no number is left.

**Add(value)**: stores the value under `NextNumber` with generation 0, increments `NextNumber`, and returns a
reference to it. Refused when closed, and with `InvalidOperationException` when `NextNumber` is `int.MaxValue`, so a
number below the highest one in use is never handed out.

**Set(id, value)**: stores the value under the identity's number, replacing any earlier overlay entry, and moves
`NextNumber` past the number. Object 0 (the free-list head) and `int.MaxValue` are refused.

**Discard(id)**: removes the overlay entry with exactly this identity, so that an object that was added and never became
part of the document is not saved again; an unknown identity and an entry another generation replaced are left alone,
`NextNumber` is not rewound (a reference that escaped would collide with the next object; the gap is harmless, because a
full save writes only reachable objects), and it never throws, also after `Close`, because a rollback may run while the
document is disposed. The document passes it to the resource cache, which discards the objects of a failed drawing
callback.

**TryGet(id, out value)**: when the number is in the overlay, returns the value for the same generation and the null
object for another generation, so a replacement hides every generation of the loaded object; otherwise reports that
the loaded file decides.

**MarkUnmodified(value)** and **IsModified(value)** (static): walk the direct value of an object with an explicit stack
and a reference-identity visited set: a stream leads to its dictionary, an array to its items, a dictionary to its
values; references are not followed. `MarkUnmodified` clears every container's flag; `IsModified` returns true at the
first flagged container. The visited set ends shared and cyclic in-memory values.

**CollectChanges(loaded)**: returns every overlay entry, plus every loaded object whose number is not in the overlay
and that `IsModified` reports, sorted by object number. These are exactly the objects an incremental update writes.

**Close()**: marks the tracker closed; `Add` and `Set` then throw `ObjectDisposedException`.

#### Error Handling

`ArgumentNullException` for null values, `ArgumentOutOfRangeException` for a first number below 1 and for object
number 0 or `int.MaxValue`, `ObjectDisposedException` after `Close`, and `InvalidOperationException` when no object
number below `int.MaxValue` is left. Nothing is caught. Not thread-safe, like the document that owns it.

#### Dependencies

- **PdfArray** and **PdfDictionary** — the modification flags it reads and clears.
- **PdfStream**, **PdfReference**, **PdfNull**, **PdfObject**, and **PdfObjectId** — the values it records and walks.

#### Callers

- **PdfDocument** — consults the overlay in `GetObject`, adds and replaces objects, discards the objects of a failed
  drawing callback (through the resource cache), and collects the changes of an
  incremental save.
- **ObjectStore** — clears the flags of each object as it is cached.
