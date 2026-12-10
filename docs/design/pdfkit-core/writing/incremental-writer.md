### IncrementalWriter

![Writing Structure](WritingView.svg)

#### Purpose

The `IncrementalWriter` unit performs an incremental update (ISO 32000-2 §7.5.6). Its single responsibility is to
write the original file bytes unchanged, followed by the new and changed objects and a new cross-reference section
linked to the previous one, and to report what it wrote.

Source files: `src/DemaConsulting.PdfKit.Core/Writing/IncrementalWriter.cs` and
`src/DemaConsulting.PdfKit.Core/Writing/IncrementalSaveInput.cs`.

#### Data Model

**IncrementalSaveInput** (immutable record):

- **Original**: `ReadOnlyMemory<byte>` — the complete original file.
- **PreviousSectionOffset**: `long` — the physical offset of the original's newest section.
- **PreviousIsStream**: `bool` — whether that section is a cross-reference stream (a hybrid file's newest section is
  a classic table).
- **OffsetBase**: `long` — the number of bytes the original's recorded offsets are counted after (the bytes before a
  `%PDF-` header when the original counts from the header); 0 for a normal file.
- **Trailer**: `PdfDictionary` — the newest trailer as held in memory, including edits such as a new `/Info`.
- **PreviousSize**: `long` — one more than the highest object number in use in the original; a `long` so that an
  original using object number `int.MaxValue` is described without wrapping.
- **Changes**: `IReadOnlyList<KeyValuePair<PdfObjectId, PdfObject>>` — the new and changed objects.
- **Resolver**: `IPdfObjectResolver` — resolves every in-memory identity to its current value (new and replaced
  objects first, then the loaded file), so a changed stream's indirect `/Filter` or `/DecodeParms` can be followed.

The unit is a static class; a call keeps its state in local variables.

#### Key Methods

**Write(Stream output, IncrementalSaveInput input, PdfSaveOptions options)**: writes the update.

- *Algorithm*:
  1. Validate the options and the input (`Validate`); refuse a trailer with `/Encrypt`. Nothing is written yet.
  2. When there are changes, compute the section numbers in `long` arithmetic: for a cross-reference stream, its
     number is the larger of `PreviousSize` and one past the highest changed number, and `/Size` is one past it; for
     a classic table `/Size` is the larger of the two. Refuse with `InvalidOperationException` when `/Size` would
     exceed `int.MaxValue`, the largest `/Size` readers (including PdfKit's) accept; nothing is written yet.
  3. Write the original bytes. Without changes, stop: the result reports no new revision.
  4. Start the digest; write a line feed when the original does not end with CR or LF.
  5. Write the changes in ascending number order with their own identities (references are not remapped), each
     entry recording the header offset minus `OffsetBase`. The serializer, given the input's resolver, writes every
     new and changed stream without crypt filters, such as those of a page imported from an encrypted document,
     including filters named through an indirect `/Filter` or `/DecodeParms` (written inline without the crypt
     filter), because the updated file has no `/Encrypt` that could define them. An unchanged object that only a
     removed entry referred to stays in the original bytes, which are never changed; a new object in `Changes` is
     written even when only a removed entry referred to it, which happens only for objects a caller adds itself,
     because the importer never copies such objects, and it is not a stream filter.
  6. Build the trailer with `TrailerBuilder.BuildIncremental` from the in-memory trailer, the size, `/Prev` =
     `PreviousSectionOffset - OffsetBase`, and a digest that combines the SHA-256 of the appended bytes with the
     permanent identifier part (`CombineDigest`), so the new identifier depends on both.
  7. Write a section of the original's kind without a free-list head (a cross-reference stream records its own entry
     relative to `OffsetBase`), then `startxref` with the section offset minus `OffsetBase` and `%%EOF`.
- *Postconditions*: the output starts with the exact original bytes; the update reads back with the changes and the
  previous revisions intact. The result's offsets are physical positions in the complete file: `StartOffset` is the
  original length, and the written identity of every change is its own identity.

**Validate(input)**: checks that the trailer, changes, and resolver are present, that `0 <= OffsetBase <=
PreviousSectionOffset <= Original.Length` and `PreviousSize >= 0` (so the new section's offsets and `/Prev` point into
the preserved original), and that every change has a positive number, a value, and a number
not used by another change; returns the changes sorted by number.

#### Error Handling

- `ArgumentNullException` for null arguments; `ArgumentException` for invalid options (including full-save choices),
  a stream that is not writable, inconsistent offsets, or an object changed twice — before any byte is written.
- `PdfUnsupportedFeatureException` when the trailer has `/Encrypt`, before any byte is written: new objects would
  have to be encrypted, which is not supported.
- `InvalidOperationException`, before any byte is written, when the cross-reference stream number or `/Size` would
  exceed `int.MaxValue` (an original that uses object number `int.MaxValue`); the caller can save in full instead,
  which renumbers the objects.
- `InvalidOperationException` from the serializer for an object that cannot be written; `PdfFormatException` from
  the resolver when a changed stream's indirect filter entry cannot be followed; `IOException` from the stream. A
  failure after writing has started leaves a partial output, which the caller discards.

Object streams are never used in an update, and no object is deleted: an object that is no longer referenced simply
stays in the earlier revision.

#### Dependencies

- **ObjectSerializer** — writes the original bytes, the changed objects, and computes the digest.
- **CrossReferenceWriter** — writes the section and the end lines; **CrossReferenceReader** — the
  `CrossReferenceEntry` value type (see *Parsing*).
- **TrailerBuilder** — builds the update trailer and the file identifier.
- **PdfSaveOptions** and **PdfSaveResult** — the options and the report.
- **PdfObject**, **PdfName**, **PdfArray**, **PdfDictionary**, **PdfString** — reading the trailer;
  `IPdfObjectResolver` (part of *PdfObject*) — the resolver passed to the serializer.
- **PdfException** — `PdfUnsupportedFeatureException`.
- **.NET BCL** — `SHA256` to combine the digest.

#### Callers

- **PdfDocument** — incremental saves (see *Document*); a future signing library through `PdfDocument`.
