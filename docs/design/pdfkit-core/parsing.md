## Parsing

![Parsing Structure](ParsingView.svg)

### Overview

The `Parsing` subsystem turns the bytes of a PDF file into objects and finds where every object is. It reads the
object syntax of ISO 32000-2 §7.2 and §7.3, the cross-reference data of §7.5 (classic tables, cross-reference
streams, hybrid-reference files, and the chain of incremental updates), and the object streams of §7.5.7. When the
cross-reference data is missing or damaged, it rebuilds it by scanning the file.

The subsystem lives in the internal `DemaConsulting.PdfKit.Parsing` namespace and the `Parsing/` source folder. It
contains five units:

- **Lexer** — splits bytes into tokens (`Token`, `TokenKind`) and searches raw bytes for standalone keywords.
- **ObjectParser** — builds object-model values from tokens, parses indirect objects (`IndirectObject`), and
  delimits stream data.
- **CrossReferenceReader** — reads the cross-reference sections and merges them into a `CrossReferenceTable` of
  `CrossReferenceEntry` values, recording each `CrossReferenceSection` (revision).
- **ObjectStreamReader** — decodes an object stream and parses the objects inside it.
- **CrossReferenceRepair** — rebuilds a `CrossReferenceTable` by scanning the file for objects and trailers.

The subsystem does not cache objects, follow references between objects, or decrypt. Those belong to the object
store of the Document subsystem, which drives the units described here.

### Interfaces

**CrossReferenceReader.Read**: Reads the cross-reference data of a file.

- *Type*: In-process internal static method, `Read(ReadOnlyMemory<byte> data)`.
- *Role*: Provider, consumed by the object store when a document is opened.
- *Contract*: Returns a `CrossReferenceTable` with the merged entries (newest revision wins), the newest trailer,
  and the sections oldest first. Each section records its offset, kind, hybrid stream offset, previous offset, trailer,
  and the offset just past its `%%EOF` line (or -1). The table also reports `OffsetBase`, the correction applied to a
  file whose offsets count from a header preceded by other bytes, which an incremental update needs to write its
  offsets in the same convention.
- *Constraints*: Stateless and thread-safe. Throws `PdfFormatException` when the data cannot be trusted; the caller
  then uses `CrossReferenceRepair`.

**CrossReferenceRepair.Scan and AddObjectStreams**: Rebuilds the cross-reference data of a damaged file.

- *Type*: In-process internal static methods, `Scan(ReadOnlyMemory<byte> data)` and
  `AddObjectStreams(CrossReferenceTable table, Func<PdfObjectId, ObjectStreamReader?> openObjectStream)`.
- *Role*: Provider, consumed by the object store when reading fails, or when an object's entry does not point at its
  header.
- *Contract*: `Scan` returns a repaired table (`IsRepaired`, no sections) of the direct objects, a merged trailer
  (`/Encrypt` and `/ID` only from the trailer that supplied `/Root`), the object streams found, and repair notes for
  replaced definitions. `AddObjectStreams` returns a new table that also locates the compressed objects, opening
  each object stream through the callback.
- *Constraints*: Stateless and thread-safe. `Scan` throws `PdfFormatException` only when the file has no object.

**ObjectParser.ParseIndirectObject**: Parses the object at a cross-reference offset.

- *Type*: In-process internal instance method over a `Lexer` positioned at the offset, with an optional
  `IPdfObjectResolver` for indirect stream lengths.
- *Role*: Provider, consumed by the object store, the reader (cross-reference streams), and repair.
- *Contract*: Returns an `IndirectObject` with the identity, the value exactly as written (strings and stream data
  are not decrypted), the extent, and whether the stream length was repaired. Stream data is a slice of the file
  memory, not a copy.
- *Constraints*: Not thread-safe (it holds the lexer position). Throws `PdfFormatException` for malformed syntax.

**Lexer and ObjectParser.ParseObject for content**: Reads the tokens and the array and dictionary operands of
content streams.

- *Type*: In-process internal classes: `Lexer.NextToken` with the byte classes, `ObjectParser.ParseObject` with a
  `ValueBudget`, `ObjectParser.CostOf(token)`, and `ValueBudget.IsExceeded`.
- *Role*: Provider, consumed by the content parser (Content subsystem).
- *Contract*: The same tokens and objects as for file syntax; `IsExceeded` tells a budget refusal from a syntax error.
- *Constraints*: Not thread-safe. Throws `PdfFormatException` for malformed syntax, which the content parser recovers
  from.

**ObjectStreamReader**: Reads the objects of an object stream.

- *Type*: In-process internal class constructed from the stream identity, the already decrypted `PdfStream`, and a
  resolver; `ReadObject(index, expectedNumber)` parses one object, `ReadObjectFromChain` searches an `/Extends`
  chain.
- *Role*: Provider, consumed by the object store and by repair.
- *Constraints*: Immutable after construction; reads are independent. Throws `PdfFormatException` for malformed
  streams and entries.

**Consumed interfaces**: the object model (`PdfObject` and its subclasses, `PdfObjectId`, `IPdfObjectResolver`),
`FilterPipeline.Decode` from the Filters subsystem (cross-reference stream and object stream data), and
`PdfFormatException`.

### Design

The units form layers. The lexer knows only bytes. The object parser knows tokens and the object model. The
cross-reference reader, object stream reader, and repair know the file structure and use the parser to read objects.

The object store of the Document subsystem drives the subsystem in this order:

1. Read the cross-reference data with `CrossReferenceReader.Read`. If it throws `PdfFormatException`, call
   `CrossReferenceRepair.Scan` instead.
2. With the trailer known, set up decryption (`/Encrypt`), then call `CrossReferenceRepair.AddObjectStreams` if the
   table was repaired, opening each object stream through the normal object-loading path.
3. Load an object on demand. For an in-use entry, parse it with `ObjectParser.ParseIndirectObject(number)`, passing
   the store as the resolver for indirect lengths. For a compressed entry, load the containing stream (decrypted),
   construct an `ObjectStreamReader`, and call `ReadObject(index, number)`.
4. When an in-use entry does not hold the expected header, fall back to a lazily computed repair scan for that one
   object.

The decryption seam sits in the object store. The Parsing subsystem never decrypts. Values come back exactly as
written, together with the object identity that selects the per-object key (ISO 32000-2 §7.6.2), so the store can
decrypt strings and stream data before caching the object. The exemptions of the standard fall out of this structure:

- Cross-reference streams are consumed inside `CrossReferenceReader` and never reach the store.
- Objects inside object streams are parsed from a container stream that the store has already decrypted.
- The Encrypt dictionary and other exempt objects are recognized by the store by identity or type.

Robustness is part of the design, not an afterthought. Every loop over file data either consumes input or is bounded
by a visited set:

- The `/Prev` chain stops at a repeated offset.
- An `/Extends` chain throws at a repeated stream.
- Nesting is limited to 64 levels, and to what the stack space left on the calling thread allows.
- A section may declare at most 8,388,608 entries.
- Decoded cross-reference and object stream data is capped by the filter pipeline's output limit.
- Parsed values, and the header entries of object streams, are charged to a value budget (16 Mi units of about 50
  bytes by default, shared by all parsers of one document), so a small compressed object stream cannot expand into
  gigabytes of objects.
- The repair scan moves strictly forward.

Common writer mistakes are read the way mainstream readers read them; everything else is reported as
`PdfFormatException` with an offset where one is known.

The following diagram shows how the object store uses the units to load one object:

```mermaid
flowchart TD
    A[Open: CrossReferenceReader.Read] -->|PdfFormatException| B[CrossReferenceRepair.Scan]
    B --> C[Decryption set up by the object store]
    A --> C
    C -->|repaired| D[CrossReferenceRepair.AddObjectStreams]
    C --> E{Entry type}
    D --> E
    E -->|in use| F[ObjectParser.ParseIndirectObject]
    E -->|compressed| G[ObjectStreamReader.ReadObject]
    F --> H[Object store decrypts and caches]
    G --> H
```
