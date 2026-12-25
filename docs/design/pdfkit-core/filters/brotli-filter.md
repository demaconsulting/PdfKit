### BrotliFilter

![Filters Structure](FiltersView.svg)

#### Purpose

The `BrotliFilter` unit decodes `BrotliDecode` data: the filter of the PDF Association's Brotli extension, which
stores a plain Brotli stream (RFC 7932) with no wrapper. Its single responsibility is to expand the stream back into
bytes, tolerating damage and bounding the output size. The filter is decode-only; PdfKit reads Brotli streams and never
writes them.

Source file: `src/DemaConsulting.PdfKit.Core/Filters/BrotliFilter.cs`.

#### Data Model

The unit is a static class with no shared state. Each call holds a `BrotliDecoder` (the one of the .NET base class
library, so the unit adds no dependency) and a `DecodeOutput` (a pooled, chunked buffer that never grows past the
limit).

#### Key Methods

**Decode(`ReadOnlySpan<byte>` data, long maxOutputBytes)**: decodes the data.

- *Algorithm*: Call the decoder in a loop. Each call is given room for at most 64 KiB of output, reserved in the
  `DecodeOutput` first, and never more than the limit leaves. Stop when the decoder reports the end of the stream. When
  no room is left, decode into a one-byte scratch buffer: if a byte is produced the output would exceed the limit and
  the `DecodeOutput` refuses it, otherwise the stream ended exactly at the limit.
- *Preconditions*: `maxOutputBytes` is not negative.
- *Postconditions*: Returns a new array of at most `maxOutputBytes` bytes. Empty input gives empty output. Data after
  the end of the Brotli stream is ignored.

#### Error Handling

Damage is tolerated the way every expanding filter tolerates it: invalid data, data that ends early, and a decoder
that makes no progress end the loop, and the bytes decoded so far are returned. `PdfFormatException` with the code
`limit.decoded-size` is thrown, before writing, when the output would pass `maxOutputBytes`, so a decompression bomb
is refused exactly as for `FlateDecode`. `ArgumentOutOfRangeException` is thrown for a negative limit.

Large-window Brotli (windows above 16 MiB) is part of the extension, but the `BrotliDecoder` of the base class library
has no switch for it, so a stream that needs a large window decodes as far as the decoder can go, like damaged data.
This limit is documented in the user guide.

#### Dependencies

- **PdfException** — `PdfFormatException`.
- **DecodeOutput** — the bounded output buffer.

#### Callers

- **FilterPipeline** — for `BrotliDecode` (full name only: the extension defines no abbreviation), followed by the
  predictor when `/DecodeParms` names one.
