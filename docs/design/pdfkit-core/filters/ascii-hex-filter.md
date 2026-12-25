### AsciiHexFilter

![Filters Structure](FiltersView.svg)

#### Purpose

The `AsciiHexFilter` unit handles `ASCIIHexDecode` data (ISO 32000-2 §7.4.2). Its single responsibility is the
hexadecimal format: to turn pairs of hexadecimal digits back into bytes, and bytes into digit pairs for writing. The
decoder is ported from CanvasNet (same owner, MIT).

Source file: `src/DemaConsulting.PdfKit.Core/Filters/AsciiHexFilter.cs`.

#### Data Model

The unit is a static class with no state. Each decode call allocates an output array of half the input length
(rounded up), which is the most the data can decode to, capped at the caller's output limit, and trims it at the end.

**LineLength**: `int` constant, 64 — the number of digits per encoded line, well under the 255-character line length
ISO 32000-2 §7.2.3 recommends.

#### Key Methods

**Decode(`ReadOnlySpan<byte>` data, long maxOutputBytes)**: decodes the data, producing at most `maxOutputBytes` bytes.

- *Preconditions*: `maxOutputBytes` is not negative.
- *Algorithm*: Scan the input. `>` ends the data; the six PDF white-space characters are skipped; every other
  character must be a hexadecimal digit of either case. Digits are combined in pairs, high nibble first. A final odd
  digit becomes the high nibble of a last byte whose low nibble is zero, as the standard requires. Before each byte is
  written, the output limit is checked.
- *Postconditions*: Returns a new array holding the decoded bytes, at most `maxOutputBytes` long. Data after the
  marker is ignored; data without the marker is decoded to its end.

**Encode(`ReadOnlySpan<byte>` data)**: encodes data as hexadecimal digits.

- *Algorithm*: size the output exactly (two digits per byte, a line feed before every digit that would start a new
  line of more than 64 digits, and the marker), write each byte as two uppercase digits, high nibble first, and end
  with `>`.
- *Postconditions*: Returns a new array of ASCII bytes; the output never ends with a line feed before the marker;
  empty data encodes to `>`. `Decode` restores the data exactly.

**EnsureRoom(byte[] output, int count, long maxOutputBytes)**: private helper that refuses one more byte when the
output buffer, which is never larger than the limit, is full.

**IsWhiteSpace(byte)** and **HexDigitValue(byte)**: private character classification helpers.

#### Error Handling

`PdfFormatException` is thrown for a character that is not a hexadecimal digit, white space, or `>`, with the
character's offset in the data: such a character means the data is not hexadecimal at all. A missing end-of-data
marker is tolerated (CanvasNet rejected it) because nothing is lost by accepting it. `PdfFormatException` is also
thrown when the output would exceed `maxOutputBytes`, before the byte is written. Although the output is never larger
than half the input, the limit is honored so that a caller bounding the decoded size (such as the page content
reader) never sees a larger buffer allocated before its own check. `ArgumentOutOfRangeException` is thrown for a
negative limit. `Encode` throws nothing for any input.

#### Dependencies

- **PdfException** — `PdfFormatException`.

#### Callers

- **FilterPipeline** — for `ASCIIHexDecode` (`AHx`), decoding and encoding.
