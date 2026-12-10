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

- *Algorithm*:
  1. Find the next standalone `obj` and `trailer` keywords, searching again only when the scan has passed them.
  2. For `trailer`, parse the following dictionary and record it.
  3. For `obj`, walk backward over optional whitespace, one to five generation digits, whitespace, and one to ten
     object-number digits that start at a token boundary. Then parse the indirect object there with
     `ObjectParser`, without a resolver, so stream data is delimited by length or by `endstream`.
  4. Record the object as in use at its header, replacing any earlier definition. Classify it: an object stream, a
     cross-reference stream (recorded as a trailer), or a catalog.
  5. Continue after the parsed object, so markers inside its strings and stream data are never visited. When the
     candidate is not an object, continue after the keyword.
- *Trailer*: the root is chosen in this order:
  1. the newest trailer whose `/Root` names a scanned catalog (number and generation);
  2. when object streams exist, the newest trailer whose `/Root` names an object not found directly;
  3. the last catalog found;
  4. the newest trailer with any `/Root`.

  `/Info`, `/ID`, and `/Encrypt` come from the newest trailer that has them, and `/Size` is one more than the
  largest object number.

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

The scan always moves forward, at least past each keyword, so it ends after a single pass plus the parsing of each
object. A header-like sequence inside a comment, or inside a stream whose data could not be delimited, can still be
taken for an object. This is a documented limitation shared with other readers.

#### Dependencies

- **Lexer** — keyword search.
- **ObjectParser** — objects and trailers.
- **ObjectStreamReader** — compressed objects (through the callback).
- **PdfDictionary**, **PdfReference**, **PdfName**, **PdfStream**, **PdfObject** — trailers and classification.
- **PdfException** — `PdfFormatException`.

#### Callers

- **ObjectStore** (Document subsystem) — when reading the cross-reference data fails, and for per-object
  fallback when an entry does not point at the expected header.
