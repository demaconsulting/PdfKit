### CrossReferenceRepair

![Parsing Structure](ParsingView.svg)

#### Purpose

The `CrossReferenceRepair` unit rebuilds the cross-reference data of a damaged file by scanning it. It locates the
indirect objects, the trailers, and the object streams. It exists because files with missing or wrong cross-reference
data usually still contain intact objects, and mainstream readers recover them this way.

Source file: `src/DemaConsulting.PdfKit.Core/Parsing/CrossReferenceRepair.cs`.

#### Data Model

The unit is a static class. A private `ScanState`, owned by one scan, collects:

- the newest entry for each object number;
- the trailer and cross-reference stream dictionaries in file order;
- the object numbers whose newest definition is a catalog (exposed as `CrossReferenceTable.CatalogIds`);
- the object streams found.

The result is a `CrossReferenceTable` (see *CrossReferenceReader*) with `IsRepaired` set and no sections.

#### Key Methods

**Scan(data)**: scans the file once from start to end.

- *Algorithm*: the scan reads the bytes between parsed objects ("gaps") one token at a time:
  1. Skip whitespace; skip a `%` comment up to its line break; skip a name (`/` and the regular bytes after it);
     skip a literal string `( … )` (balanced, backslash escapes honored, line breaks allowed) or a hexadecimal string
     `< … >` only when it closes within 4,096 bytes and, for a literal string, holds no control byte other than
     whitespace (otherwise the opener is a plain byte, so stray binary noise cannot swallow the objects after it);
     the bytes read by a look-ahead that fails are charged to a budget of 1 MiB plus two bytes per byte of the
     file, and once it is spent an opening parenthesis is a plain byte at once, so a run of unclosed parentheses
     costs time linear in the file size (a string that closes costs nothing against the budget);
     other delimiters are single-byte tokens.
  2. A run of regular bytes equal to `trailer` parses the following dictionary and records it.
  3. A run of one to ten digits is a candidate object number. The header is read **forward**: whitespace or
     comments, one to 24 digits (`ObjectParser.MaxLenientGenerationDigits`), whitespace or comments, and the keyword
     `obj`. A comment may therefore separate
     the parts of the header. Because the number must start a token, `/3 0 obj` (a name followed by `0 obj`),
     `% 3 0 obj`, and `(3 0 obj)` are never candidates.
  4. For a header, parse the indirect object at the number with `ObjectParser`, without a resolver, so stream data
     is delimited by length or by `endstream`. The parse is lenient about the generation number: one above 65535 is
     read as 0.
  5. Record the object as in use at its header, replacing any earlier definition (and noting the replacement, see
     below). When the generation was read as 0 for being out of range, note the clamp (see below). Classify it: an
     object stream, a cross-reference stream (recorded as a trailer), or a catalog.
  6. Continue after the parsed object, so markers inside its strings and stream data are never visited. When the
     candidate is not an object, continue after the `obj` keyword (or after the number when no header follows).
- *Replaced objects*: when a definition replaces an earlier one, the scan records the note "Object *n* at offset *p* was
  defined again at offset *q*; the later definition replaces it." At most 100 notes are kept, followed by one summary
  note counting the rest. The notes are exposed as `CrossReferenceTable.RepairNotes` (and internally through
  `ObjectStore.RepairNotes`). The same replacements are recorded in structured form as `RepairReplacement` records (the
  identity of the replacing definition and the offsets of both definitions), with the same cap of 100, exposed as
  `CrossReferenceTable.RepairReplacements` and `UnrecordedReplacements` (the number beyond the cap);
  `PdfDocument.Issues` reports them as `ReplacedObject` issues. The strings stay unchanged.
- *Clamped generations*: an object whose header generation is out of range (above 65535, or too large for a number)
  is registered with generation 0, which is what a reference to it names (a reference with a generation out of range
  stays null, as `ObjectParser` reads it), so a page tree that names it keeps its page (the pdf.js file
  `poppler-85140-0.pdf` writes `3 18446744073709551616 obj` and `4 233245 obj`). The scan records each such object as a
  `CrossReferenceTable.ClampedGeneration` (the identity with generation 0, the offset of the header, and the generation
  as written), at most 100, with `UnrecordedClampedGenerations` counting the rest; both travel in the internal
  `RepairDetails` (trailing optional members, copied by `AddObjectStreams`). `PdfDocument.Issues` reports them as
  `FileStructureRepaired` issues with the code `format.generation-clamped`.
- *Page tree tops and the declared root*: the scan also records the object numbers whose newest definition is a page
  tree node without a `/Parent` (`/Type /Pages`; the top of a page tree), exposed as
  `CrossReferenceTable.PageRootIds` with their generations, and the `/Root` value of the newest trailer that names one,
  as written (`CrossReferenceTable.DeclaredRoot`; null when no trailer names a root). Both travel in the internal
  `RepairDetails` (trailing optional members, copied by `AddObjectStreams`). The object store uses them to search for a
  usable catalog when the root is none (see *ObjectStore*), and to tell when the root differs from the declared one.
- *Trailer*: the root is chosen in this order:
  1. the newest trailer whose `/Root` names a scanned catalog (number and generation);
  2. when object streams exist, the newest trailer whose `/Root` names an object not found directly;
  3. the last catalog found;
  4. the newest trailer with any `/Root`.

  The trailer that supplied the root is the *anchor trailer* (the newest trailer when the root came from step 3).
  `/Encrypt` is taken from the anchor trailer only, never from an older trailer: a plain newest revision must not be
  decrypted with the settings of an older one. `/ID` comes from the anchor trailer only (an `/ID` describes the
  revision whose trailer carries it, and a foreign `/ID` would derive a wrong key for an encrypted anchor; the
  repaired file reads the same with or without it, as `/ID` is needed only for decryption and signing, which use
  the anchor's own). `/Info` comes from the anchor, else from the newest trailer that has it. `/Size` is one more
  than the largest object number.
- *Conflicting trailers*: when another trailer that names the same root disagrees with the anchor trailer on
  `/Encrypt` (one has it and the other not, or they name different objects), the table records
  `CrossReferenceTable.HasConflictingEncrypt` (through the internal `RepairDetails`), which `PdfDocument.Issues`
  reports as a `ConflictingTrailers` issue.

**Scan(data, out failedLookaheadBytes)**: the internal overload of `Scan` that also reports the bytes read by string
look-ahead scans that found no string, which tests use to show that the scan work is linear in the file size.

**AddObjectStreams(table, openObjectStream)**: adds compressed objects.

- Each object stream is opened through the callback. A `PdfException` or a null result skips the stream.
- Each header entry becomes a compressed entry, unless it names the stream itself, or a direct definition appears
  later in the file than the stream. A later object stream replaces an earlier one.
- When the trailer's `/Root` is not a scanned direct catalog of the generation named (including a missing root, a
  missing object, an object that is not a catalog, or a wrong generation), the compressed objects are searched for
  catalogs (a compressed object counts only while it is the newest version of its number). A root naming one of them
  is kept; otherwise the last catalog found becomes the root of a copied trailer.
- Each decoded stream is released once its entries are registered. The catalog search, needed only without a verified
  catalog root, opens the streams again one at a time, so repair never holds more than one decoded object stream however
  many the file has.

The callback keeps the decryption seam in the object store. Opening an object stream may require decrypting it,
which is only possible once the trailer (with `/Encrypt`) is known.

#### Error Handling

`Scan` throws `PdfFormatException` only when the file holds no parseable object. Every other defect (a candidate or
trailer that cannot be parsed, garbage between objects, a stream without `endstream`) is skipped. `AddObjectStreams`
does not throw for damaged streams or objects.

The scan always moves forward, so it ends after a single pass plus the parsing of each object; the work between
objects is linear, and each comment is skipped a constant number of times. A header-like sequence inside a stream whose
data could not be delimited can still be taken for an object, and a text string or hexadecimal string between objects
is skipped (up to 4,096 bytes) even if it hides an object header, which is the correct reading of the syntax; a
string with binary control bytes is taken as noise instead. An unterminated opener costs at most one 4,096-byte
look-ahead, and the look-ahead scans that fail are bounded in total by a budget of 1 MiB plus two bytes per byte of the
file, so a long run of unclosed parentheses (`((((…` or `(a(a(a…`) cannot make the scan quadratic. A later definition of
an object number always replaces an earlier one;
that is a repair note, not an error.

#### Dependencies

- **Lexer** — byte classes (whitespace, delimiter, regular).
- **ObjectParser** — objects and trailers.
- **ObjectStreamReader** — compressed objects (through the callback).
- **PdfDictionary**, **PdfReference**, **PdfName**, **PdfStream**, **PdfObject** — trailers and classification.
- **PdfException** — `PdfFormatException`.

#### Callers

- **ObjectStore** (Document subsystem) — when reading the cross-reference data fails, and for per-object
  fallback when an entry does not point at the expected header.
