### Ascii85Filter

![Filters Structure](FiltersView.svg)

#### Purpose

The `Ascii85Filter` unit handles `ASCII85Decode` data (ISO 32000-2 §7.4.3). Its single responsibility is the base-85
format: to turn groups of base-85 digits back into bytes, tolerating loosely marked data ends and bounding the output
size, and to encode bytes as base-85 digits for writing. The decoder is ported from CanvasNet (same owner, MIT).

Source file: `src/DemaConsulting.PdfKit.Core/Filters/Ascii85Filter.cs`.

#### Data Model

The unit is a static class with no shared state. Each call holds a five-digit group buffer and a `DecodeOutput` (a
pooled, chunked buffer that grows when `z` groups need more, never past the limit).

**GroupBytes** (4) and **GroupDigits** (5): `int` constants, the sizes of a group. **LineLength**: `int` constant,
75 — the number of characters per encoded line, well under the 255-character line length ISO 32000-2 §7.2.3
recommends.

#### Key Methods

**Decode(`ReadOnlySpan<byte>` data, long maxOutputBytes)**: decodes the data.

- *Algorithm*:
  1. Skip a leading `<~` (the PostScript start marker some producers copy into PDF files).
  2. Scan the input: `~` ends the data (whether or not `>` follows); white space is skipped; `z` between groups writes
     four zero bytes; the digits `!` to `u` (values 0 to 84) are collected in groups of five, each group written as
     four big-endian bytes.
  3. A final partial group of 2 to 4 digits is padded with `u` (84) and yields one byte fewer than its digits; a single
     trailing digit cannot encode a byte and is ignored.
- *Preconditions*: `maxOutputBytes` is not negative.
- *Postconditions*: Returns a new array of at most `maxOutputBytes` bytes.

**Encode(`ReadOnlySpan<byte>` data)**: encodes data as base-85 digits.

- *Algorithm*: Take the data four bytes at a time as a big-endian 32-bit value (a final partial group is padded with
  zero bytes). A full group of zero bytes is written as `z`; any other group is split into five base-85 digits, most
  significant first, of which a partial group of `n` bytes keeps the first `n + 1`. A line feed is written before a
  character that would make a line longer than 75 characters, and `~>` follows the last character.
- *Postconditions*: Returns a new array of ASCII bytes; empty data encodes to `~>`; a partial group of zero bytes is
  never abbreviated. `Decode` restores the data exactly.

**WriteGroup**: evaluates a group as a base-85 number and writes its leading bytes into room reserved in the output,
which checks the limit before the write.

#### Error Handling

`PdfFormatException` is thrown, with the offset in the data, for a character outside the alphabet, a `z` inside a
group, or a group whose value exceeds 2^32 - 1: such data is not ASCII base-85 at all. It is also thrown, before
writing, when the output would exceed `maxOutputBytes` (each `z` expands one character to four bytes).
`ArgumentOutOfRangeException` is thrown for a negative limit. A missing or incomplete end-of-data marker is tolerated
(CanvasNet rejected it) because nothing is lost by accepting it. `Encode` throws nothing for any input.

#### Dependencies

- **PdfException** — `PdfFormatException`.
- **DecodeOutput** — the bounded output buffer.

#### Callers

- **FilterPipeline** — for `ASCII85Decode` (`A85`), decoding and encoding.
