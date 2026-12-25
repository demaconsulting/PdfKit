### PngReader

![Images Structure](ImagesView.svg)

#### Purpose

The `PngReader` unit reads the container of PNG files (ISO/IEC 15948) so that their compressed image data can be
embedded unchanged. Its single responsibility is to check a PNG file's chunk structure, to return the header values,
the joined image data, the extended palette, and the transparency as sample ranges of a gray, RGB, or palette image
that is not interlaced, and to reject PNG data that is malformed, too large, or would need its pixels decoded. PdfKit
embeds images; it does not decode pixels, so the unit never inflates image data, reverses its row filters, or
de-interlaces it, and never reads a sample or palette index.

Source file: `src/DemaConsulting.PdfKit.Core/Images/PngReader.cs`.

#### Data Model

- **PngInfo** (internal sealed record, required init properties): `Width` and `Height` (1 to 2^31 − 1), `ColorType`
  (0 gray, 2 RGB, or 3 palette), `BitDepth`, `Colors` (1, 3, or 1 by color type), `ImageData` (the `IDAT` data joined
  in file order, unchanged), `Palette` (RGB triples extended with black to 2^depth entries, type 3 only), and
  `TransparentRanges` (a minimum and maximum per component, in sample values for gray and RGB and in palette indices
  for palette images, or null).
- **PngHeader** (private record): the `IHDR` values of an image that can be embedded.
- **ChunkSet** (private class): collects the header, palette, transparent ranges, and the joined `IDAT` data
  (`ArrayBufferWriter<byte>`), with the flags that enforce chunk order.
- **CrcTable**: the 256-entry CRC-32 table of the reversed polynomial `0xEDB88320`, built once.
- *Invariants*: a returned `PngInfo` describes only an embeddable image; its arrays are new and never modified.

#### Key Methods

**Read(`ReadOnlySpan<byte>` data)**: reads a file.

- *Algorithm*:
  1. Require the 8-byte PNG signature.
  2. Read chunks until `IEND`: each needs its 12 bytes of overhead and data within the file and a length of at most
     2^31 − 1; its CRC over type and data must match; its type must be four ASCII letters. `ChunkSet.Accept`
     enforces:
     - `IHDR` first and once: 13 bytes, positive dimensions up to 2^31 − 1, a valid color type and bit depth,
       compression and filter method 0, and interlace 0 or 1. Then, before any other chunk is examined, color types 4
       and 6 (alpha channel) and interlace method 1 (Adam7) are rejected as unsupported.
     - `PLTE` once, before `tRNS` and `IDAT`, never for gray images, length a positive multiple of 3 with at most 256
       entries and at most 2^depth for palette images; the suggested palette of an RGB image is ignored.
     - `tRNS` once, before `IDAT`: 2 bytes for gray, 6 for RGB, or after `PLTE` at most one byte per palette entry for
       palette images. It is converted at once (see the transparency rules below).
     - `IDAT` consecutive and, for palette images, after `PLTE`; at the first one the size limit is checked.
     - `IEND` only after `IDAT`, and empty. Unknown ancillary chunks are skipped; an unknown critical chunk (bit 5 of
       its first type byte clear) is unsupported. Data after `IEND` is ignored.
  3. Check the two-byte zlib header (RFC 1950) of the joined image data: at least 2 bytes, `CMF & 0x0F == 8`
     (deflate), `CMF >> 4 <= 7` (window at most 32 KiB), `(CMF × 256 + FLG) mod 31 == 0`, and `FLG & 0x20 == 0` (no
     preset dictionary, which ISO/IEC 15948 §10.1 forbids). The deflate data and its Adler-32 checksum are not
     verified, because that would mean inflating.
  4. Extend the palette with black entries to 2^depth entries, so that any index a pixel holds has a defined color.
- *Transparency rules*:
  - Gray (`v`, 16 bits) and RGB (`r`, `g`, `b`, 16 bits each): each value must be at most 2^depth − 1, giving
    `[v v]` or `[r r g g b b]`; a component beyond that matches no pixel and gives no ranges.
  - Palette (one alpha byte per leading entry; entries beyond the chunk, including the black ones added, are opaque):
    every alpha must be 0 or 255, otherwise unsupported (partially transparent entries); no alpha of 0 gives no
    ranges; otherwise the first and last alpha-0 index `a` and `b` must enclose no alpha of 255, giving `[a b]`,
    otherwise unsupported (a color key mask holds a single range per component).
- *Size limit*: the filtered size the header implies, `height × (1 + ceil(width × colors × depth / 8))`, is
  computed in `Int128` and must not exceed `PdfStream.MaxDecodedBytes` (512 MiB), so every image written can be
  decoded again within the library's own limit. The copy of the image data is bounded by the input length.
- *Postconditions*: the returned data is exactly the bytes of the `IDAT` chunks.

**ComputeCrc(`ReadOnlySpan<byte>` data)** (internal): the PNG CRC-32 with the lookup table.

#### Error Handling

| Condition | Exception |
| --- | --- |
| Wrong signature, truncated chunk, CRC mismatch, chunk type not letters | `PdfFormatException` |
| `IHDR` missing, not first, repeated, of a wrong length, or invalid | `PdfFormatException` |
| `PLTE` or `tRNS` repeated, misplaced, of a wrong length, or not allowed | `PdfFormatException` |
| No `PLTE` in a palette image, `IDAT` missing or apart, `IEND` missing or not empty | `PdfFormatException` |
| Image data without a valid zlib header | `PdfFormatException` |
| Header implies more than 512 MiB of filtered image data | `PdfFormatException` |
| Color type 4 or 6 | `PdfUnsupportedFeatureException` (`image.png-alpha`) |
| Adam7 interlacing | `PdfUnsupportedFeatureException` (`image.png-interlaced`) |
| Partial palette alpha, or transparent entries in several ranges | `PdfUnsupportedFeatureException` (palette code) |
| Unknown critical chunk | `PdfUnsupportedFeatureException` (`image.unsupported`) |

The palette code is `image.png-palette-transparency`.

`PdfFormatException.Offset` is the position of the offending chunk, or of the first `IDAT` for errors in the image
data. Every `PdfUnsupportedFeatureException` for a PNG that would need its pixels decoded has the code of its variant,
names the variant, and gives the remedy: decode the image with an imaging library and create it with
`PdfImage.FromPixels`, which supports alpha. The message names no imaging library, because a consumer of PdfKit is not
part of its runtime text. Nothing is tolerated: a damaged file is never embedded in part.

#### Dependencies

- **PdfStream** (Objects subsystem) — the `MaxDecodedBytes` limit.
- **PdfException** — `PdfFormatException` and `PdfUnsupportedFeatureException`.

#### Callers

- **PdfImage** — reads PNG data in `FromPng`.
