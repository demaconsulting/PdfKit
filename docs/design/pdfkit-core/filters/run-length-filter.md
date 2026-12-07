### RunLengthFilter

![Filters Structure](FiltersView.svg)

#### Purpose

The `RunLengthFilter` unit decodes `RunLengthDecode` data (ISO 32000-2 §7.4.5, the "PackBits" scheme). Its single
responsibility is to expand literal and repeat runs back into bytes, tolerating truncation and bounding the output
size. Ported from CanvasNet (same owner, MIT).

Source file: `src/DemaConsulting.PdfKit.Core/Filters/RunLengthFilter.cs`.

#### Data Model

The unit is a static class with no shared state. Each call holds an output array that starts at the input length and
doubles when repeat runs need more, capped at the limit.

#### Key Methods

**Decode(ReadOnlySpan<byte> data, long maxOutputBytes)**: decodes the data.

- *Algorithm*: Read a length byte. 128 ends the data. 0 to 127 copies the next `length + 1` bytes (or as many as
  remain). 129 to 255 repeats the next byte `257 - length` times (nothing when no byte remains). Repeat until the end
  of the input.
- *Preconditions*: `maxOutputBytes` is not negative.
- *Postconditions*: Returns a new array of at most `maxOutputBytes` bytes. Data after the end-of-data byte is ignored.

**EnsureRoom**: checks the limit before a run is written and grows the buffer.

#### Error Handling

A missing end-of-data byte and a final run cut short are tolerated (CanvasNet rejected both): the bytes present are
returned. `PdfFormatException` is thrown, before writing, when a run would take the output past `maxOutputBytes`, since
one repeat run turns two bytes into up to 128. `ArgumentOutOfRangeException` is thrown for a negative limit.

#### Dependencies

- **PdfException** — `PdfFormatException`.

#### Callers

- **FilterPipeline** — for `RunLengthDecode` (`RL`).
