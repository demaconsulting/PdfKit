## Writing

![Writing Structure](WritingView.svg)

### Overview

The `Writing` subsystem turns the object model into PDF files. It writes every object type in PDF syntax
(ISO 32000-2 §7.3), writes the file structure around the objects — cross-reference tables or streams, object streams,
trailers, and the end-of-file lines (§7.5) — and derives the file identifier (§14.4). It is the output counterpart of
the *Parsing* subsystem, and every byte it writes is readable by that subsystem.

The subsystem lives in the internal `DemaConsulting.PdfKit.Writing` namespace and the `Writing/` source folder. It
contains these units:

- **ObjectSerializer** — writes every object type in PDF syntax to a `PdfOutput`, the positioned and optionally
  hashed byte sink; renumbers references, compresses streams on output, and records the positions of tracked values.
- **CrossReferenceWriter** — writes classic cross-reference tables with their trailer, cross-reference streams, and
  the `startxref` and `%%EOF` lines that end a revision.
- **ObjectStreamWriter** — packs serialized objects into object streams.
- **TrailerBuilder** — builds the trailers of full saves and incremental updates and the file identifier.

The units are pure writers over explicit inputs: they never open a document, follow references, or decide which
objects to write. That is the job of the save operations, which build on these units. The subsystem does not encrypt:
writing encryption is out of scope.

### Interfaces

**ObjectSerializer and PdfOutput**: The byte-level writing interface.

- *Type*: In-process internal classes.
- *Role*: Provider, consumed by the other Writing units and the save operations.
- *Contract*: `PdfOutput(Stream)` wraps a writable stream (seeking is not needed) and reports `Position`, the number
  of bytes written so far; `StartHash`/`GetHash` give the SHA-256 digest of the bytes written in between.
  `ObjectSerializer(PdfOutput, SerializerSettings)` writes direct values (`WriteValue`) and indirect objects
  (`WriteIndirectObject`, returning the header offset); `ToBytes` serializes a value to an array.
  `SerializerSettings` selects compression on output, the reference remap, and the tracked values; `Positions`
  reports where tracked values were written.
- *Constraints*: Not thread-safe; one instance per save. Throws `InvalidOperationException` for objects that cannot
  be written (a self-containing container, nesting deeper than 64 levels, a stream that is not an indirect object, a
  name with a NUL byte) and propagates `IOException` from the stream.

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

**Consumed interfaces**: the object model (*Objects*), `FilterPipeline` and `FlateFilter` for compression
(*Filters*), and from *Parsing* the `CrossReferenceEntry` value type and the `ObjectParser.MaxNestingDepth` limit, so
that the writer never produces nesting the reader refuses.

### Design

A file is written front to back through one `PdfOutput`, so no stream needs to be seekable and every offset is
simply the output position at the moment a structure starts. The save operation writes the header, then each object
through `ObjectSerializer.WriteIndirectObject`, collecting the returned offsets as `CrossReferenceEntry` values; it
then asks `TrailerBuilder` for the trailer (with the digest of the bytes written so far, from `PdfOutput.GetHash`),
writes the section with `CrossReferenceWriter`, and ends the revision with `WriteEnd`.

The serializer is the single place that knows PDF syntax, so objects written directly, packed into object streams
(through `ToBytes`), or carried in a cross-reference stream dictionary all look the same. Its output is deterministic:
reals never use an exponent, names and strings are escaped by fixed rules, and dictionaries keep their insertion
order. It never changes the objects it writes: a stream's `/Length`, and the `/Filter` of a stream compressed on
output, exist only in the written bytes.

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
    A[Objects] --> B[ObjectSerializer]
    B --> C[PdfOutput]
    B --> D[ObjectStreamWriter]
    D --> B
    E[TrailerBuilder] --> F[CrossReferenceWriter]
    F --> B
    C --> G[PDF bytes]
```
