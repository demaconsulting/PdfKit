### TrailerBuilder

![Writing Structure](WritingView.svg)

#### Purpose

The `TrailerBuilder` unit builds trailer dictionaries. Its single responsibility is deciding which entries the trailer
of a full save or of an incremental update holds (ISO 32000-2 §7.5.5, §7.5.6) and building the file identifier
(§14.4).

Source file: `src/DemaConsulting.PdfKit.Core/Writing/TrailerBuilder.cs`.

#### Data Model

The unit is a static class with no mutable state.

**IdentifierLength** (16): the number of digest bytes in each part of a file identifier.

**StructuralKeys**: the keys that describe one cross-reference section rather than the document — `/Prev`,
`/XRefStm`, `/Size`, `/ID`, `/Type`, `/W`, `/Index`, `/Length`, `/Filter`, `/DecodeParms`, and `/DL` — and are
therefore not carried into an update trailer. The newest trailer of a file whose newest section is a
cross-reference stream is that stream's dictionary, which is why the stream keys are listed.

#### Key Methods

**BuildFull(root, info, size, existingId, digest)**: builds a full-save trailer.

- *Algorithm*: a new dictionary with `/Size`, `/Root`, `/Info` (only when given), and `/ID` from
  `BuildIdentifier(existingId, digest)`, in that order.
- *Postconditions*: no other entry is present; a full save rebuilds every structure the source trailer described.

**BuildIncremental(newest, size, previousOffset, digest)**: builds an update trailer.

- *Algorithm*: a new dictionary with `/Size` and `/Prev`, then every entry of `newest` whose key is not structural
  (for example `/Root`, `/Info`, `/Encrypt`, and private keys), in its order, then `/ID` from
  `BuildIdentifier(newest /ID, digest)`.
- *Preconditions*: `newest` is the newest trailer as held in memory, including edits such as a new `/Info`.
- *Postconditions*: `newest` is unchanged.

**BuildIdentifier(existingId, digest)** (private): the changing part is a hexadecimal string of the first 16 digest
bytes. The permanent part is the first string of `existingId` (rewritten in hexadecimal form) when `existingId` is an
array of exactly two strings, and otherwise the same new value. A new document therefore gets two equal parts, as is
customary.

#### Error Handling

`ArgumentNullException` for a null root or newest trailer; `ArgumentOutOfRangeException` for a size that is not
positive or a negative previous offset; `ArgumentException` for a digest shorter than 16 bytes. A malformed existing
identifier is not an error: a new permanent part is generated.

#### Dependencies

- **PdfDictionary**, **PdfArray**, **PdfString**, **PdfName**, **PdfObject** — the trailer values.

#### Callers

- **DocumentWriter** and **IncrementalWriter** — build the trailer from the digest of the written content, then hand it
  to **CrossReferenceWriter**.
