### PngDecoder

![Images Structure](ImagesView.svg)

#### Purpose

The `PngDecoder` unit decodes PNG files (ISO/IEC 15948). Its single responsibility is to turn a PNG file into its
samples at their own bit depth, in the row layout of a PDF image, together with its palette and transparency, and to
reject PNG data that is malformed, unsupported, or too large.

Source files: `src/DemaConsulting.PdfKit.Core/Images/PngDecoder.cs` and `PngDecoder.Interlace.cs`.

#### Data Model

- **PngImage** (internal sealed record, required init properties): `Width`, `Height`, `ColorType` (0, 2, 3, 4, 6),
  `BitDepth`, `Channels` (1, 3, 1, 2, 4 by color type), `Samples` (rows top to bottom, each starting on a byte
  boundary, samples most significant bit first and 16-bit samples most significant byte first), `Palette` (RGB
  triples, type 3 only), and `Transparency` (the checked `tRNS` data).
- **PngHeader** (private record): the `IHDR` values and the interlace flag.
- **ChunkSet** (private class): collects the header, palette, transparency, and the joined `IDAT` data
  (`ArrayBufferWriter<byte>`), with the flags that enforce chunk order.
- **CrcTable**: the 256-entry CRC-32 table of the reversed polynomial `0xEDB88320`, built once.
- **Adam7Passes**: the seven passes as first column, first row, column step, and row step.

#### Key Methods

**Decode(ReadOnlySpan<byte> data)**: decodes a file.

- *Algorithm*:
  1. Require the 8-byte PNG signature.
  2. Read chunks until `IEND`: each needs its 12 bytes of overhead and data within the file and a length of at most
     2^31 − 1; its CRC over type and data must match; its type must be four ASCII letters. `ChunkSet.Accept` enforces:
     `IHDR` first and once (13 bytes, positive dimensions up to 2^31 − 1, a valid color type and bit depth, compression
     and filter method 0, interlace 0 or 1); `PLTE` once, before `tRNS` and `IDAT`, never for gray images, length a
     positive multiple of 3 with at most 256 entries and at most 2^depth for palette images (a suggested palette of
     an RGB image is ignored); `tRNS` once, before `IDAT`, 2 bytes for gray, 6 for RGB, at most one per palette entry
     after `PLTE` for palette images, never with alpha; `IDAT` consecutive, after `PLTE` for palette images, the size
     limit checked at the first one; `IEND` only after `IDAT`. Unknown ancillary chunks are skipped; an unknown
     critical chunk (bit 5 of its first type byte clear) is unsupported. Data after `IEND` is ignored.
  3. Compute the filtered size: rows × (1 + row bytes), summed over the non-empty passes when interlaced, in
     `Int128`.
  4. Inflate the joined `IDAT` data with `FlateFilter.Decode`, capped at that size, and require exactly that size.
  5. Reverse the row filters with `Predictor.Decode(data, 15, channels, depth, width)`; for interlaced images do so per
     pass and scatter each pass pixel to `(x0 + column × dx, y0 + row × dy)`: whole bytes are copied when a pixel has 8
     bits or more, single samples are moved bit by bit below that (only gray and palette images, one sample per pixel).
  6. For palette images whose palette has fewer than 2^depth entries, require every index to be below the entry
     count.
- *Postconditions*: `Samples` has exactly height × row bytes; padding bits of each row are those of the file
  (non-interlaced) or zero (interlaced).

**ReadSample(ReadOnlySpan<byte> row, int index, int bitDepth)**, **GetRowBytes(long width, int channels, int
bitDepth)**: shared helpers for sample access and row sizes, also used by `PdfImage`.

**ComputeCrc(ReadOnlySpan<byte> data)**: the PNG CRC-32 with the lookup table.

#### Error Handling

`PdfFormatException`, with the position of the offending chunk (or of the first `IDAT` for image data errors) as
`Offset`, for every rule above, for image data that inflates to another size, and for a filtered size above 512 MiB
(`PdfStream.MaxDecodedBytes`), which is checked before anything is inflated. `Predictor.Decode` reports an unknown row
filter type, and `FlateFilter.Decode` data that inflates beyond the cap, with `PdfFormatException`.
`PdfUnsupportedFeatureException` for an unknown critical chunk. Nothing is tolerated: a damaged file is never turned
into a partial image.

#### Dependencies

- **FlateFilter** (Filters subsystem) — inflates the image data with a hard output cap.
- **Predictor** (Filters subsystem) — reverses the PNG row filters.
- **PdfStream** (Objects subsystem) — the `MaxDecodedBytes` limit.
- **PdfException** — `PdfFormatException` and `PdfUnsupportedFeatureException`.

#### Callers

- **PdfImage** — decodes PNG data in `FromPng` and reads palette indices for palette alpha.
