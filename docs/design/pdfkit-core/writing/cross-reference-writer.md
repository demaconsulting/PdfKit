### CrossReferenceWriter

![Writing Structure](WritingView.svg)

#### Purpose

The `CrossReferenceWriter` unit writes the cross-reference sections of a PDF file. Its single responsibility is the
byte form of a classic cross-reference table with its trailer (ISO 32000-2 §7.5.4, §7.5.5), of a cross-reference
stream (§7.5.8), and of the `startxref` and `%%EOF` lines that end a revision.

Source file: `src/DemaConsulting.PdfKit.Core/Writing/CrossReferenceWriter.cs`.

#### Data Model

The unit is a static class with no state. Entries are `(int Number, CrossReferenceEntry Entry)` pairs, reusing the
Parsing subsystem's `CrossReferenceEntry` value type (free, in use at an offset, or compressed in an object stream).
Offsets are taken as given: a caller updating a file whose offsets are counted from a later header subtracts that
base first.

**FreeListHeadGeneration** (65535): the generation of the free-list head, object 0. **MaxClassicOffset**
(9,999,999,999): the largest offset a ten-digit classic entry holds.

#### Key Methods

**WriteTable(serializer, entries, trailer, includeFreeListHead)**: writes a classic table.

- *Algorithm*:
  1. Sort the entries by number and reject numbers that are not positive or appear twice; insert the free-list head
     (`0 65535 f`) first when asked.
  2. Write `xref` and, for each run of consecutive numbers, a subsection header `first count` followed by one
     20-byte entry per object: a ten-digit offset, a space, a five-digit generation, a space, `n` or `f`, and CR LF.
  3. Write `trailer`, the trailer dictionary through the serializer (so references follow its remap), and a line feed.
- *Postconditions*: returns the offset of `xref`.

**WriteStream(serializer, streamNumber, entries, trailer, offsetBase, compress, includeFreeListHead)**: writes a
cross-reference stream as indirect object `streamNumber 0`.

- *Algorithm*:
  1. Add the stream's own entry, in use at the current position minus `offsetBase`; sort and validate; insert the
     free-list head when asked.
  2. Choose the widths `/W [1 w2 w3]`, where `w2` and `w3` are the fewest bytes (at least one) that hold the largest
     second field (offset or object stream number) and third field (generation or index).
  3. Write each entry as big-endian fields: type 0, 1, or 2; then offset, object stream number, or 0; then
     generation or index.
  4. Build the dictionary: `/Type /XRef`, the trailer entries, `/Index` with a `first count` pair per run, and
     `/W`. Create the stream with `PdfStream.Create`, Flate-encoded when `compress` is set, and write it through the
     serializer, which supplies `/Length`.
- *Postconditions*: returns the offset of the stream's object header; the trailer dictionary passed in is unchanged.

**WriteEnd(output, crossReferenceOffset)**: writes `startxref`, the offset, and `%%EOF`, each followed by a line feed.

#### Error Handling

`ArgumentException` for an entry with a number that is not positive or appears twice, a compressed entry in a
classic table, an offset beyond ten digits, a negative offset, or a generation outside 0 to 65535 (also for a free
entry; the stream form refuses the same, and a compressed entry with a non-positive stream number or negative index) —
such entries cannot be written correctly, so the caller's defect is
reported. `ArgumentOutOfRangeException` for a non-positive stream number or a negative end offset;
`ArgumentNullException` for null arguments. Serializer and stream exceptions propagate.

#### Dependencies

- **ObjectSerializer** — writes the trailer and the stream object; provides the output and its position.
- **CrossReferenceReader** — the `CrossReferenceEntry` value type (see *Parsing*).
- **PdfDictionary**, **PdfArray**, **PdfStream**, **PdfName** — the trailer and the stream.
- **FilterPipeline** — compression of the stream data, through `PdfStream.Create` (see *Filters*).

#### Callers

- **DocumentWriter** and **IncrementalWriter** — end every full save and incremental update with a section and
  `WriteEnd`.
