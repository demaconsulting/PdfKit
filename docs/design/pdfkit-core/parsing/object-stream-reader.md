### ObjectStreamReader

![Parsing Structure](ParsingView.svg)

#### Purpose

The `ObjectStreamReader` unit reads the objects stored compressed in an object stream (`/Type /ObjStm`, ISO 32000-2
§7.5.7). It decodes the stream once and parses objects by index, falling back to lookup by number. It can also
search an `/Extends` chain.

Source file: `src/DemaConsulting.PdfKit.Core/Parsing/ObjectStreamReader.cs`.

#### Data Model

An immutable instance per object stream holds:

- the stream identity (`Id`);
- the decoded data;
- the `/First` offset;
- the header entries (object number and relative offset) in order;
- a map from object number to its first index;
- the `/Extends` reference;
- the value budget the objects it parses are charged to, or none.

`Count` is the number of header entries (`/N`), and `DecodedLength` is the size of the decoded data the reader keeps,
which the object store counts against its cache budget.

#### Key Methods

**ObjectStreamReader(id, stream, resolver, maxDecodedBytes, budget)**: opens the stream. The stream must already be
decrypted, because objects inside an object stream are not encrypted individually.

1. Reject a `/Type` other than `/ObjStm`.
2. Read `/N` and `/First` as non-negative integers, directly or through the resolver. With a budget, reject a `/N`
   whose header entries (two units each) do not fit in what the budget has left, before any data is decoded. The
   header entries stay in memory for the life of the reader; the caller decides whether to charge them.
3. Decode the data with `FilterPipeline` under the output limit (512 MiB by default). The pipeline returns unfiltered
   data as given, so the decoded length is checked against the limit here too, before the reader keeps the data. The
   result must be complete and at least `/First` bytes long.
4. Read `/N` integer pairs from the header, which is the data before `/First`.

**ReadObject(index)** and **ReadObject(index, expectedNumber)**: parse the object at `/First` plus the entry's
relative offset with `ObjectParser.ParseObject`, charging the values to the reader's budget (or to a private budget
for each object when the reader has none). When the entry at the index names another number, the object is looked
up by number instead.

**ReadObjectFromChain(start, objectNumber, openStream)**: searches the stream and then each stream named by
`/Extends`, opened through the callback, stopping with an error at a stream already visited.

**GetObjectNumber(index)** and **TryFindIndex(objectNumber, out index)**: header queries used by repair.

#### Error Handling

`PdfFormatException` is thrown for:

- a wrong `/Type`;
- a missing, negative, or non-integer `/N` or `/First`, or a `/N` whose header entries exceed the budget;
- data that cannot be decoded completely, is larger than the output limit (filtered or not), or is shorter than
  `/First`;
- a header with fewer than `/N` valid pairs;
- an index out of range, or an entry offset outside the data;
- a malformed object, or one whose values exceed the budget;
- an object number not in the stream or its chain;
- a cyclic `/Extends` chain.

`PdfUnsupportedFeatureException` propagates for an unknown filter. Header parsing is bounded by the data and, with a
budget, by the budget, so a hostile `/N` cannot force large allocations; object parsing is bounded by the budget.

Instances are immutable, and reads without a budget are safe to run concurrently; a shared budget is not thread-safe.

#### Dependencies

- **ObjectParser** and **Lexer** — the header and the objects.
- **FilterPipeline** — decoding.
- **PdfStream**, **PdfDictionary**, **PdfName**, **PdfObject** — the stream and its values.
- **PdfException** — `PdfFormatException`.

#### Callers

- **CrossReferenceRepair** — registers compressed objects and finds a compressed catalog.
- **ObjectStore** (Document subsystem) — loads compressed objects.
