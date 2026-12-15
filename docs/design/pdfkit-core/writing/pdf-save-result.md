### PdfSaveResult

![Writing Structure](WritingView.svg)

#### Purpose

The `PdfSaveResult` unit reports what a save wrote. Its single responsibility is to expose the layout of the output —
lengths, offsets, and the positions of tracked values — so that callers, in particular a signing library, can locate
and patch what was written.

Source files: `src/DemaConsulting.PdfKit.Core/Writing/PdfSaveResult.cs` and
`src/DemaConsulting.PdfKit.Core/Writing/PdfByteRange.cs` (namespace `DemaConsulting.PdfKit`). Both types, like
`PdfSaveOptions.TrackedObjects`, are ordinary public API with a written contract.

#### Data Model

**PdfByteRange** (readonly record struct): **Offset** and **Length**, both `long`, with value equality.

**PdfSaveResult** (sealed class, immutable):

- **Length**: `long` — total bytes written, including the original bytes of an update.
- **StartOffset**: `long` — the first new byte: 0 for a full save, the original length for an update.
- **CrossReferenceOffset**: `long` — the new section's offset, or 0 without a new revision.
- **HasNewRevision**: `bool` — `false` only for an update without changes.
- **ObjectOffsets** (internal): `IReadOnlyDictionary<PdfObjectId, long>` — the header offset of every object written
  directly, by written identity (objects inside object streams have none); for the tests of the writers.
- **ObjectIds** (internal): `IReadOnlyDictionary<PdfObjectId, PdfObjectId>` — the written identity of each in-memory
  object that was written; for the tests of the writers. A caller who needs the layout of a saved file opens it.
- **_positions**: a dictionary by reference identity from each tracked value to its ranges.

All offsets count from the first byte written to the output. The collections are copied when the result is created,
so later changes to the writer's data do not affect it.

#### Key Methods

**PdfSaveResult(...)** (internal constructor): copies the offsets and identities into read-only dictionaries and
converts the serializer's recorded `(Offset, Length)` lists into read-only lists of `PdfByteRange`, keyed by
reference identity.

**GetPositions(PdfObject trackedObject)**: returns the ranges recorded for exactly that instance, in file order, or
an empty list when it was not tracked or not written. Lookup by identity keeps a placeholder distinct from an equal
value elsewhere in the file.

#### Error Handling

`GetPositions` throws `ArgumentNullException` for a null value; the constructor throws `ArgumentNullException` for a
null collection (a writer defect).

#### Dependencies

- **PdfObject** — the tracked values and object identities.

#### Callers

- **DocumentWriter** and **IncrementalWriter** — create the result.
- **Applications** — read it after `PdfDocument` saves, for example to patch signature placeholders.
