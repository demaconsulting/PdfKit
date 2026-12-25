### LzwFilter

![Filters Structure](FiltersView.svg)

#### Purpose

The `LzwFilter` unit decodes `LZWDecode` data (ISO 32000-2 §7.4.4). Its single responsibility is to expand the
variable-width LZW codes back into bytes, honoring the `/EarlyChange` timing, tolerating truncation and invalid codes,
and bounding the output size. Ported from the CanvasNet LZW decoder (same owner, MIT).

Source file: `src/DemaConsulting.PdfKit.Core/Filters/LzwFilter.cs`.

#### Data Model

The unit is a static class with no shared state. Each call holds a table of up to 4096 entries in three parallel
arrays: `prefixOf` (the entry it extends), `suffixOf` (its last byte), and `lengthOf` (its total length). Entries 0 to
255 are the literal bytes, 256 is the clear code, 257 the end-of-data code, and 258 the first assigned entry. The
output is collected in a `DecodeOutput`, which sizes itself at four times the input size and grows by renting pooled
arrays.

#### Key Methods

**Decode(`ReadOnlySpan<byte>` data, bool earlyChange, long maxOutputBytes)**: decodes the data.

- *Algorithm*:
  1. Read codes most significant bit first, starting at 9 bits.
  2. The clear code resets the table and the width; the end-of-data code ends decoding.
  3. Every other code is validated against the table state (`GetSequenceLength`): directly after a clear only a
     literal is valid; otherwise an existing entry, or the entry being defined right now (the "KwKwK" case: the
     previous sequence plus its own first byte).
  4. The sequence is written back to front, directly into room reserved in the output (`GetSpan`), by following the
     prefix links (`WriteSequence`).
  5. A new entry (previous sequence plus this sequence's first byte) is added while the table has room; when the next
     entry would no longer fit the width, the width grows, up to 12 bits. With `earlyChange` the width grows one entry
     earlier, as the PDF default and TIFF do.
- *Preconditions*: `maxOutputBytes` is between 0 and the maximum array length.
- *Postconditions*: Returns a new array of at most `maxOutputBytes` bytes: the complete data, or the bytes decoded
  before the data ended or held an invalid code.

#### Error Handling

Running out of data before the end-of-data code, and a code that is not valid for the table state (corruption, or the
wrong `/EarlyChange` setting), stop decoding and return the output so far; ported from CanvasNet, which threw in both
cases, to match the tolerance of `FlateFilter`.

`PdfFormatException` is thrown when a sequence would take the output past `maxOutputBytes`, before it is written.
`ArgumentOutOfRangeException` is thrown for an invalid limit.

#### Dependencies

- **PdfException** — `PdfFormatException`.
- **DecodeOutput** — the bounded output buffer.

#### Callers

- **FilterPipeline** — for `LZWDecode` (`LZW`), passing `/EarlyChange` from the decode parameters.
