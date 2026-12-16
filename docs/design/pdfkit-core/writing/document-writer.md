### DocumentWriter

![Writing Structure](WritingView.svg)

#### Purpose

The `DocumentWriter` unit performs a full save. Its single responsibility is to write a document's reachable objects
as a complete new PDF file — renumbered densely, optionally with object streams, with a classic cross-reference table
or a cross-reference stream — and to report what it wrote.

Source files: `src/DemaConsulting.PdfKit.Core/Writing/DocumentWriter.cs` and
`src/DemaConsulting.PdfKit.Core/Writing/FullSaveInput.cs`.

#### Data Model

**FullSaveInput** (immutable record):

- **Resolver**: `IPdfObjectResolver` — returns the current value of each in-memory identity (new and replaced objects
  first, then the loaded file), or `PdfNull.Instance` for an identity without an object.
- **Trailer**: `PdfDictionary` — the in-memory trailer; `/Root` (required reference), `/Info` (optional reference
  or direct dictionary), and `/ID` (optional) are read.
- **Version**: `Version` — the document version for the header.
- **IsEncrypted**: `bool` — whether the source is encrypted (its objects are held decrypted).

**SavePlan** (private record): the reachable objects in breadth-first order with their written identities and
values, the remap from in-memory to written identity, the written identities of the objects that may be packed into
object streams, and the catalog and information references with their written identities.

**CrossReferenceStreamVersion** (1.5): the lowest version allowed with a cross-reference stream.

The unit is a static class; a call keeps its state in local variables.

#### Key Methods

**Write(Stream output, FullSaveInput input, PdfSaveOptions options)**: writes the full save.

- *Algorithm*:
  1. Validate the options; refuse an encrypted input unless `RemoveEncryption` or `Encryption` is set. Nothing is
     written yet.
  2. Plan the save (see `Plan`). When `Encryption` is set: make the permanent file identifier (the source's, or a new
     random pair, `EnsurePermanentId`); give the encryption dictionary the number after the plan's objects; create the
     dictionary (`StandardEncryptionWriter.CreateDictionary`, from the options and the permanent identifier); and create
     the handler with `StandardSecurityHandler.Create`, with the owner password (the user password when there is none),
     which derives the file key from the dictionary and so proves that it reads back.
  3. Create the serializer with the plan's remap, the compression choice, the tracked values, the input's resolver, and
     the handler. The serializer writes every stored stream without crypt filters, whether it belongs to a decrypted
     copy or was imported from an encrypted document, and whether the filter is named directly or through an indirect
     `/Filter` or `/DecodeParms` (followed through the resolver), because the objects are held decrypted; with a
     handler it encrypts as it writes.
  4. Start the digest and write the header `%PDF-x.y` and the binary comment line `%âãÏÓ`. The version is the greatest
     of the document's version, 1.5 when a cross-reference stream or object streams are written, and the minimum version
     of the encryption scheme (`ChooseHeaderVersion`, `GetMinimumVersion`; ISO 32000-2 §7.6.2, Tables 20 and 21): RC4
     with a 40-bit key (`/V` 1, `/R` 2) 1.1, RC4 with a 128-bit key (`/V` 2, `/R` 3) 1.4, AES-128 (`/V` 4, `/R` 4,
     `/AESV2`) 1.6, and AES-256 (`/V` 5, `/R` 6, `/AESV3`) 2.0. The writer changes only the header; a catalog `/Version`
     that is later than it is kept.
  5. Write the encryption dictionary first, when there is one (the serializer keeps it in the clear), then each planned
     object with its new identity, unless object streams are on and it is packable (under encryption a signature or
     document time-stamp dictionary is never packed, as its `/Contents` must stay in the clear); collect an in-use
     entry per object.
  6. Pack the remaining objects into object streams of at most 100 (`ObjectStreamWriter`), numbered after the body
     objects, with their bodies from `ObjectSerializer.ToBytes` (which never encrypts: an object stream is encrypted as
     a whole when it is written); collect a compressed entry per packed object.
  7. Build the trailer with `TrailerBuilder.BuildFull` from the written `/Root` reference, the written `/Info`
     reference when information was written, `/Size` (one past the highest number, counting a cross-reference
     stream), the identifier, and the digest of everything written so far; add `/Encrypt` when encrypting.
  8. Write a classic table or a cross-reference stream (numbered last) with the free-list head, then the end lines.
     The trailer already holds written identities, so it is written by a second serializer over the same output
     with the same settings but no remap and no handler: the identifier and the section stay in the clear.
- *Postconditions*: the output holds one complete revision; the document's objects are unchanged. The result reports
  the total length, a start offset of 0, the section offset, the header offset of every directly written object, the
  remap, and the tracked positions.

**Plan(input, tracked)**: walks the reachable objects.

- *Algorithm*: start from `/Root` (which must be a reference) and then `/Info`; a queue item is an in-memory
  identity or, for an `/Info` dictionary held directly in the trailer, that dictionary itself. Dequeue an item, read
  an identity's value through the resolver (a `PdfNull` value means no object: it is skipped and references to it
  become `null`), assign the next number, record the remap for an identity (a direct `/Info` has none; its new
  number becomes the trailer's `/Info`), and queue the references found by `CollectReferences` that were not seen
  before. An object is packable when it is not a stream and contains no tracked value.
- *Postconditions*: the catalog has number 1 and the information, when present, number 2 unless the catalog refers
  to it first; numbers are dense and in breadth-first order; every reference in the written file points at a
  written object or is `null`; a direct `/Info` is never dropped, because ISO 32000-2 §7.5.5 expects an indirect
  reference and the rebuilt trailer would otherwise lose it.

**CollectReferences(value, tracked, resolver, out containsTracked)**: an explicit-stack walk of an object's direct
value in serialization order (dictionary entries in insertion order, array elements in order), skipping a stream's
`/Length`, with a reference-identity visited set so that a cyclic direct value ends (the serializer reports it when
writing). A stream's entries are walked as they will be written (`WrittenStreamEntries`): when
`ObjectSerializer.TryGetWrittenFilterEntries` reports a removed crypt filter, the written `/Filter` and `/DecodeParms`
replace the stored ones in their positions, or are skipped when omitted. An object that only a removed entry referred
to (for example an indirect `[/Crypt /FlateDecode]` array) is therefore not reachable and not written, so the file
never names a crypt filter even in an unreferenced object.

#### Error Handling

- `ArgumentNullException` for null arguments; `ArgumentException` for invalid options or a stream that is not
  writable — before any byte is written.
- `PdfUnsupportedFeatureException` for an encrypted input with neither `RemoveEncryption` nor `Encryption` (code
  `encryption.unsupported-write`), before any byte is written. (`PdfDocument.Save` refuses `Encryption` for a PDF/A
  document with `encryption.pdfa-forbidden` before it calls the writer.)
- `PdfFormatException` when `/Root` is not a reference or the catalog does not exist, and propagated unchanged when
  the resolver cannot read a reachable object or a stream's indirect filter entry: a full save never drops content
  silently.
- `InvalidOperationException` from the serializer for an object that cannot be written; `IOException` from the
  stream. A failure after writing has started leaves a partial output, which the caller discards.

#### Dependencies

- **ObjectSerializer** — writes the header bytes, objects, and remapped references, and computes the digest;
  `TryGetWrittenFilterEntries` gives the written filter entries the walk follows.
- **CrossReferenceWriter** — writes the section and the end lines; **CrossReferenceReader** — the
  `CrossReferenceEntry` value type (see *Parsing*).
- **ObjectStreamWriter** — packs objects into object streams.
- **StandardEncryptionWriter** and **StandardSecurityHandler** (Security subsystem) — the encryption dictionary and the
  handler that derives the keys and encrypts (see *Security*).
- **TrailerBuilder** — builds the trailer and the file identifier.
- **PdfSaveOptions** and **PdfSaveResult** — the options and the report.
- **PdfObject**, **PdfName**, **PdfArray**, **PdfDictionary**, **PdfStream** — reading the objects to plan the save.
- **PdfException** — `PdfFormatException` and `PdfUnsupportedFeatureException`.

#### Callers

- **PdfDocument** — full saves (see *Document*).
