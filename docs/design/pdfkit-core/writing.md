## Writing

![Writing Structure](WritingView.svg)

### Overview

The `Writing` subsystem turns the object model into PDF files. It writes every object type in PDF syntax
(ISO 32000-2 §7.3), writes the file structure around the objects — cross-reference tables or streams, object streams,
trailers, and the end-of-file lines (§7.5) — and derives the file identifier (§14.4). It performs the two save
operations: a full save, which writes a complete new file, and an incremental update (§7.5.6), which appends to the
original file. It is the output counterpart of the *Parsing* subsystem, and every byte it writes is readable by that
subsystem.

The subsystem lives in the `Writing/` source folder. Its internal units are in the `DemaConsulting.PdfKit.Writing`
namespace; the public option and result types are in the root namespace `DemaConsulting.PdfKit`, next to
`PdfDocument`, which exposes saving to applications. It contains these units:

- **ObjectSerializer** — writes every object type in PDF syntax to a `PdfOutput`, the positioned and optionally
  hashed byte sink; renumbers references, compresses streams on output, and records the positions of tracked values.
- **CrossReferenceWriter** — writes classic cross-reference tables with their trailer, cross-reference streams, and
  the `startxref` and `%%EOF` lines that end a revision.
- **ObjectStreamWriter** — packs serialized objects into object streams.
- **TrailerBuilder** — builds the trailers of full saves and incremental updates and the file identifier.
- **DocumentWriter** — the full save: reachability, dense renumbering, header, body, optional object streams,
  section, and trailer, from a `FullSaveInput`.
- **IncrementalWriter** — the incremental update: the original bytes, the changed objects, and a section of the same
  kind as the original's newest one, from an `IncrementalSaveInput`.
- **PdfSaveOptions** — the public save options (with the `PdfSaveMode` and `PdfCrossReferenceFormat` enumerations).
- **PdfSaveResult** — the public report of what a save wrote (with `PdfByteRange`).

The writers work over explicit inputs rather than a document, so they can be tested without one and the subsystem does
not depend on the *Document* subsystem; the document assembles the inputs and decides which objects changed. The
subsystem encrypts only in a full save, on request (`PdfSaveOptions.Encryption`): the serializer encrypts the strings
and stream data of every object except the encryption dictionary as it writes them, and an incremental update is refused
for an encrypted document.

### Interfaces

**ObjectSerializer and PdfOutput**: The byte-level writing interface.

- *Type*: In-process internal classes.
- *Role*: Provider, consumed by the other Writing units and the save operations.
- *Contract*: `PdfOutput(Stream)` wraps a writable stream (seeking is not needed) and reports `Position`, the number
  of bytes written so far, which is a file offset because every save starts the file at the first byte it writes
  (`PdfDocument.Save` refuses a seekable stream not at position 0, so for a seekable stream it is also the stream
  position); `StartHash`/`GetHash` give the SHA-256 digest of the bytes written in between.
  `ObjectSerializer(PdfOutput, SerializerSettings)` writes direct values (`WriteValue`) and indirect objects
  (`WriteIndirectObject`, returning the header offset); `ToBytes` serializes a value to an array.
  `SerializerSettings` selects compression on output, the reference remap, the tracked values, and the resolver used
  to follow a stream's indirect filter entries; `Positions` reports where tracked values were written.
  `TryGetWrittenFilterEntries` gives the `/Filter` and `/DecodeParms` a stream is written with.
- *Constraints*: Not thread-safe; one instance per save. Throws `InvalidOperationException` for objects that cannot
  be written (a self-containing container, nesting deeper than 64 levels, a stream that is not an indirect object, a
  name with a NUL byte), propagates `PdfFormatException` from the resolver for an indirect filter entry that cannot be
  followed, and propagates `IOException` from the stream.

**CrossReferenceWriter**: The file-structure interface.

- *Type*: In-process internal static methods.
- *Role*: Provider, consumed by the save operations.
- *Contract*: `WriteTable(serializer, entries, trailer, includeFreeListHead)` and `WriteStream(serializer,
  streamNumber, entries, trailer, offsetBase, compress, includeFreeListHead)` write a section and return its offset;
  `WriteEnd(output, offset)` ends the revision. Entries reuse the Parsing subsystem's `CrossReferenceEntry` type.
- *Constraints*: Throws `ArgumentException` for entries the section cannot hold.

**ObjectStreamWriter.Build** and **TrailerBuilder.BuildFull/BuildIncremental**: Value builders.

- *Type*: In-process internal static methods.
- *Role*: Provider, consumed by the save operations.
- *Contract*: `Build` returns a `PdfStream` holding at most 100 object bodies; the trailer builders return new
  dictionaries and never change the dictionaries passed in.
- *Constraints*: Stateless and thread-safe.

**DocumentWriter.Write** and **IncrementalWriter.Write**: The save operations.

- *Type*: In-process internal static methods, `Write(Stream output, FullSaveInput input, PdfSaveOptions options)` and
  `Write(Stream output, IncrementalSaveInput input, PdfSaveOptions options)`.
- *Role*: Provider, consumed by `PdfDocument` (see *Document*).
- *Contract*: `FullSaveInput` carries a resolver for the current objects, the in-memory trailer, the version, and
  whether the source is encrypted; the encryption to write comes from the options. `IncrementalSaveInput` carries the
  original bytes, the physical offset and kind of its newest section, its offset base, the newest trailer as held in
  memory, the previous size, the changed objects, and a resolver for the current objects. Both return a `PdfSaveResult`.
  The output stream must be writable, need not be seekable, and is left open.
- *Constraints*: Options are validated before any byte is written (`ArgumentException`). Encrypted documents are refused
  with `PdfUnsupportedFeatureException` (a full save allows a decrypted copy, or new encryption, on request; an
  incremental save never). A full save with `Encryption` writes an encryption dictionary and encrypts every string and
  stream except what the standard leaves in the clear. No save writes a stored `/Crypt` filter (the one crypt filter a
  save writes is the `/Identity` filter of metadata it leaves unencrypted): every stream of a full save or an
  incremental update, including the streams of a decrypted copy and of pages imported from an encrypted document, is
  written without crypt filters, including filters and decode parameters given as indirect references, which are
  followed through the input's resolver; a full save does not write an object that only a removed filter entry referred
  to. A missing catalog or an unreadable reachable object is reported as `PdfFormatException`; objects that cannot be
  written as `InvalidOperationException`.

**PdfSaveOptions**, **PdfSaveResult**, **PdfByteRange**: The public types.

- *Type*: In-process .NET public types in the root namespace.
- *Role*: Provider, used by applications through `PdfDocument`.
- *Contract*: `PdfSaveOptions` selects `Mode` (full or incremental), `CrossReferenceFormat`, `UseObjectStreams`,
  `CompressStreams`, `RemoveEncryption`, `Encryption`, and `TrackedObjects`. `PdfSaveResult` reports `Length`,
  `StartOffset`, `CrossReferenceOffset`, `HasNewRevision`, and `GetPositions(trackedObject)` as `PdfByteRange` values.
- *Constraints*: Immutable once created and thread-safe. `PdfSaveResult`, `PdfByteRange`, and
  `PdfSaveOptions.TrackedObjects` are public API for signing and other tools that patch the saved bytes.

**Consumed interfaces**: the object model (*Objects*), `FilterPipeline` and `FlateFilter` for compression and
`FilterPipeline.TryRemoveCryptFilters` for removing crypt filters (*Filters*), and from *Parsing* the
`CrossReferenceEntry` value type and the `ObjectParser.MaxNestingDepth` limit, so that the writer never produces
nesting the reader refuses.

### Design

A file is written front to back through one `PdfOutput`, so no stream needs to be seekable and every offset is simply
the output position at the moment a structure starts, counted from the first byte written, which is the start of the
file. Both save operations follow the same pattern: write the leading bytes, then each object through
`ObjectSerializer.WriteIndirectObject`, collecting the returned offsets as `CrossReferenceEntry` values; then ask
`TrailerBuilder` for the trailer (with a digest of the written content, from `PdfOutput.GetHash`), write the section
with `CrossReferenceWriter`, and end the revision with `WriteEnd`. Both validate the options and refuse encrypted
documents (that ask for nothing) before writing the first byte, and an incremental update whose `/Size` would exceed
`int.MaxValue` is refused at the same point, so these errors never leave a partial file behind.

`DocumentWriter` first plans the save: a breadth-first walk from `/Root`, then `/Info`, follows every reference in
serialization order (except a stream's `/Length`, which the serializer writes directly) and assigns new numbers 1..N in
the order objects are met. A stream's `/Filter` and `/DecodeParms` are walked as they will be written, without crypt
filters, so an object only a removed entry referred to is not written. An `/Info` dictionary held directly in the
trailer is written as an object of its own and the new trailer refers to it, so the information is never dropped with
the old trailer. The plan becomes the serializer's remap, so every reference in the file follows the new numbering. The
leading bytes are the header with the version (raised to 1.5 for a cross-reference stream) and a binary comment line.
With object streams, every object that is not a stream and holds no tracked value is packed, 100 per stream, after the
directly written objects; the cross-reference stream takes the next number.

`IncrementalWriter` writes the original bytes unchanged, a line feed when the original does not end with a line
break, the changed objects in ascending number order with their own identities, and a section of the same kind as the
original's newest section: a classic table for a classic or hybrid file (the hybrid stream link is not repeated), a
cross-reference stream numbered at the old `/Size` otherwise. Every offset it records is the physical offset minus
the original's offset base, so a file whose offsets count from a header preceded by other bytes stays consistent.
An update without changes writes nothing after the original.

The serializer is the single place that knows PDF syntax, so objects written directly, packed into object streams
(through `ToBytes`), or carried in a cross-reference stream dictionary all look the same. Its output is deterministic:
reals never use an exponent, names and strings are escaped by fixed rules, and dictionaries keep their insertion order.
It never changes the objects it writes: a stream's `/Length`, the `/Filter` of a stream compressed on output, and the
removal of crypt filters exist only in the written bytes. Crypt filters are removed from every stream of every save,
because PdfKit holds stream data decrypted, so a stored crypt filter would name one that the file does not define (the
one crypt filter a save writes is the `/Identity` filter that it adds to metadata it leaves unencrypted). A `/Filter` or
`/DecodeParms` given as an indirect reference is followed through the save's resolver (the document), and when it names
a crypt filter the remaining entries are written inline.

References are written through an optional remap. A full save renumbers objects densely and passes the map of old to
new identities; a reference whose target is not in the map — a free, missing, or unreachable object — is written as
`null`, so the file never points at an object it does not contain. An incremental update writes references
unchanged.

Signing needs to patch placeholders after the file is complete. The serializer therefore records, for values the
caller names by reference identity, the offset and length of every place they were written. Because the placeholder
syntax has a fixed length (a zero-filled hexadecimal string, an array of fixed-width integers), replacing those bytes
with a value of the same length leaves every offset in the file valid.

```mermaid
flowchart LR
    S[PdfSaveOptions] --> W[DocumentWriter / IncrementalWriter]
    I[Save input] --> W
    W --> B[ObjectSerializer]
    W --> D[ObjectStreamWriter]
    W --> E[TrailerBuilder]
    W --> F[CrossReferenceWriter]
    D --> B
    F --> B
    B --> C[PdfOutput]
    C --> G[PDF bytes]
    W --> R[PdfSaveResult]
```
