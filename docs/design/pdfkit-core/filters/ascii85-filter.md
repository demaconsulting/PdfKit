### Ascii85Filter

![Filters Structure](FiltersView.svg)

#### Purpose

The `Ascii85Filter` unit decodes `ASCII85Decode` data (ISO 32000-2 §7.4.3). Its single responsibility is to turn
groups of base-85 digits back into bytes, tolerating loosely marked data ends and bounding the output size. Ported
from CanvasNet (same owner, MIT).

Source file: `src/DemaConsulting.PdfKit.Core/Filters/Ascii85Filter.cs`.

#### Data Model

The unit is a static class with no shared state. Each call holds a five-digit group buffer and an output array that
starts at the input length (five digits make four bytes) and doubles when `z` groups need more, capped at the limit.

#### Key Methods

**Decode(ReadOnlySpan<byte> data, long maxOutputBytes)**: decodes the data.

- *Algorithm*:
  1. Skip a leading `<~` (the PostScript start marker some producers copy into PDF files).
  2. Scan the input: `~` ends the data (whether or not `>` follows); white space is skipped; `z` between groups writes
     four zero bytes; the digits `!` to `u` (values 0 to 84) are collected in groups of five, each group written as
     four big-endian bytes.
  3. A final partial group of 2 to 4 digits is padded with `u` (84) and yields one byte fewer than its digits; a single
     trailing digit cannot encode a byte and is ignored.
- *Preconditions*: `maxOutputBytes` is not negative.
- *Postconditions*: Returns a new array of at most `maxOutputBytes` bytes.

**WriteGroup**: evaluates a group as a base-85 number and writes its leading bytes. **EnsureRoom**: checks the limit
before writing and grows the buffer.

#### Error Handling

`PdfFormatException` is thrown, with the offset in the data, for a character outside the alphabet, a `z` inside a
group, or a group whose value exceeds 2^32 - 1: such data is not ASCII base-85 at all. It is also thrown, before
writing, when the output would exceed `maxOutputBytes` (each `z` expands one character to four bytes).
`ArgumentOutOfRangeException` is thrown for a negative limit. A missing or incomplete end-of-data marker is tolerated
(CanvasNet rejected it) because nothing is lost by accepting it.

#### Dependencies

- **PdfException** — `PdfFormatException`.

#### Callers

- **FilterPipeline** — for `ASCII85Decode` (`A85`).
