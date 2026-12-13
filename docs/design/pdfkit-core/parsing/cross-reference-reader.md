### CrossReferenceReader

![Parsing Structure](ParsingView.svg)

#### Purpose

The `CrossReferenceReader` unit reads where every object of a file is stored. It reads classic cross-reference
tables, cross-reference streams, and hybrid-reference files, and follows the `/Prev` chain of incremental updates
(ISO 32000-2 §7.5.4 to §7.5.8). It also records each section as a revision for the later incremental-update and
signature steps.

Source files: `src/DemaConsulting.PdfKit.Core/Parsing/CrossReferenceReader.cs`,
`src/DemaConsulting.PdfKit.Core/Parsing/CrossReferenceEntry.cs`,
`src/DemaConsulting.PdfKit.Core/Parsing/CrossReferenceSection.cs`, and
`src/DemaConsulting.PdfKit.Core/Parsing/CrossReferenceTable.cs`.

#### Data Model

- **CrossReferenceEntryType** and **CrossReferenceEntry** — an immutable record struct for one entry:
  - free (with a generation);
  - in use (physical byte offset and generation);
  - compressed (object stream number and index).
- **CrossReferenceSection** — one section, that is, one revision:
  - `Offset` — the physical offset of `xref` or of the stream object;
  - `IsStream`;
  - `HybridStreamOffset` — the `/XRefStm` offset;
  - `PreviousOffset` — the `/Prev` offset;
  - `EndOffset` — the offset just past the `%%EOF` line of a `startxref` naming this section, or -1;
  - `Trailer`;
  - the section's own `Entries`.
- **CrossReferenceTable** — the result:
  - `Entries` — merged, keyed by object number;
  - `Trailer` — the newest trailer;
  - `Sections` — oldest first;
  - `IsRepaired`;
  - `ObjectStreamIds` — filled only by repair;
  - `OffsetBase` — the correction added to every offset recorded in the file (the header position when the file's
    offsets count from the header, otherwise 0; always 0 for a repaired table).
- **Constants** — `MaxEntriesPerSection` (8,388,608, the default of the entry limit) and `HeaderSearchLength` (1024).

All offsets in the data model are physical offsets in the file data, already corrected for junk before the header;
`OffsetBase` records the correction so that an incremental update can write its own offsets in the file's convention.

#### Key Methods

**Read(data, maxEntriesPerSection)**: reads the cross-reference data; the limit on the entries of one section is the
optional second parameter, `MaxEntriesPerSection` by default, and the object store passes the document's limit (see
*PdfOpenOptions*).

- *Algorithm*:
  1. Find the last standalone `startxref` and its integer.
  2. If that offset does not hold `xref` or `n g obj` but the offset plus the header position does, use the header
     position as the offset base for every offset in the file, and report it as the table's `OffsetBase`.
  3. Read sections from the newest one, following `/Prev` until there is none or an offset repeats. Merge entries
     with `TryAdd`, so the newest wins.
  4. Return the sections reversed (oldest first) and the newest trailer.

**ReadClassicSection**: reads the subsections and the trailer.

- Subsection headers are read until `trailer`. Entries are offset, generation, and `n` or `f` tokens, so every
  end-of-line form works.
- A subsection that ends early at `trailer` is accepted.
- A first subsection numbered from 1 whose first entry is the free-list head `0 65535 f` is renumbered from 0.
- An in-use entry at offset 0 is free.
- The `/XRefStm` stream's entries replace omitted or free classic entries of the same section.

**ReadStreamSection**: parses the stream object without a resolver, so an indirect or wrong `/Length` is replaced by
the `endstream` search.

- The stream must have `/Type /XRef` or no `/Type`.
- The data is decoded through `FilterPipeline`, with a resolver that refuses references, and must be complete.
- `/W` must hold three widths from 0 to 8 with a positive sum.
- The ranges come from `/Index` pairs, or from 0 to `/Size`. Every object number of a range must lie between 0 and
  `int.MaxValue`, checked by comparison without adding the start and count so that huge values cannot wrap around. Their
  total must not exceed the entry limit (`MaxEntriesPerSection` unless the caller passed another), and the data must
  hold them all. A classic table is held to the same limit as its rows are read: the rows of all subsections are
  counted, not the unique object numbers, so repeated rows cannot evade it.
- Rows are big-endian fields; a missing type field means type 1. Type 0 is free and type 1 is in use (offset 0 is
  free). Type 2 is compressed, and any other type is free, as the standard requires.

**FindHeaderOffset(data)** and **FindStartXref(data)**: helpers exposed for the document layer.

The revision end is found after the section: the next `startxref` must repeat the section offset as written, and
`%%EOF` must follow after whitespace. The end is after `%%EOF` and one CR LF, LF, or CR.

#### Error Handling

`PdfFormatException` is thrown for:

- a missing `startxref` or one without an offset;
- an offset outside the file, or one that holds neither a table nor a stream;
- a malformed subsection header or entry;
- a trailer that is not a dictionary, or a non-integer `/Prev` or `/XRefStm`;
- a stream of another type, or invalid `/W`, `/Index`, or `/Size`;
- an unknown or image filter, or a reference in the filter entries;
- truncated data, field values out of range, or too many entries.

The object store responds to any of these by repairing the table. A cyclic `/Prev` chain is not an error: reading
stops at the repeated offset.

#### Dependencies

- **Lexer** — tokens and keyword search.
- **ObjectParser** — trailers and stream objects.
- **FilterPipeline** — cross-reference stream data.
- **PdfStream**, **PdfDictionary**, **PdfArray**, **PdfName**, **PdfObject** — the stream and trailer values.
- **PdfException** — `PdfFormatException`.

#### Callers

- **ObjectStore** (Document subsystem) — when a document is opened.
