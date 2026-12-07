### AsciiHexFilter

![Filters Structure](FiltersView.svg)

#### Purpose

The `AsciiHexFilter` unit decodes `ASCIIHexDecode` data (ISO 32000-2 §7.4.2). Its single responsibility is to turn
pairs of hexadecimal digits back into bytes. Ported from CanvasNet (same owner, MIT).

Source file: `src/DemaConsulting.PdfKit.Core/Filters/AsciiHexFilter.cs`.

#### Data Model

The unit is a static class with no state. Each call allocates an output array of half the input length (rounded up),
which is the most the data can decode to, and trims it at the end.

#### Key Methods

**Decode(ReadOnlySpan<byte> data)**: decodes the data.

- *Algorithm*: Scan the input. `>` ends the data; the six PDF white-space characters are skipped; every other
  character must be a hexadecimal digit of either case. Digits are combined in pairs, high nibble first. A final odd
  digit becomes the high nibble of a last byte whose low nibble is zero, as the standard requires.
- *Postconditions*: Returns a new array holding the decoded bytes. Data after the marker is ignored; data without the
  marker is decoded to its end.

**IsWhiteSpace(byte)** and **HexDigitValue(byte)**: private character classification helpers.

#### Error Handling

`PdfFormatException` is thrown for a character that is not a hexadecimal digit, white space, or `>`, with the
character's offset in the data: such a character means the data is not hexadecimal at all. A missing end-of-data
marker is tolerated (CanvasNet rejected it) because nothing is lost by accepting it. No output limit is needed because
the output is never larger than the input.

#### Dependencies

- **PdfException** — `PdfFormatException`.

#### Callers

- **FilterPipeline** — for `ASCIIHexDecode` (`AHx`).
