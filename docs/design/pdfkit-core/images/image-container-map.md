### ImageContainerMap

![Images Structure](ImagesView.svg)

#### Purpose

The `ImageContainerMap` unit is the one mapping between image file containers (JPEG, JPEG 2000, PNG, and TIFF) and PDF
image dictionaries that the lossless export and import of images share, together with the writers of the PNG and TIFF
containers. Its single responsibility is to say, once, which PDF image corresponds to which file, and to write the
container around compressed data that is never touched. PdfKit embeds images; it does not decode pixels: only headers,
dictionaries, and container chunks are written, and the compressed image data passes through unchanged.

Source files: `src/DemaConsulting.PdfKit.Core/Images/ImageContainerMap.cs`,
`src/DemaConsulting.PdfKit.Core/Images/PngWriter.cs`, and `src/DemaConsulting.PdfKit.Core/Images/TiffWriter.cs`.

#### The Mapping Table

| PDF image | File | Rules |
| --- | --- | --- |
| `DCTDecode` | `.jpg` (`image/jpeg`) | Stream unchanged. Decode array default, or `[1 0 1 0 1 0 1 0]` for a four-component JPEG with an Adobe APP14 marker; `/ColorTransform` agrees with the data. |
| `JPXDecode` | `.jp2` (`image/jp2`) or `.j2k` (`image/x-jp2-codestream`) | Stream unchanged; `.jp2` when it starts with the JP2 signature box, `.j2k` when it starts with SOC and SIZ. `/SMaskInData` is the alpha channel inside the file. |
| `FlateDecode`, `/Predictor` 10–15 | `.png` (`image/png`) | `IHDR`, optional `iCCP`, `PLTE`, `tRNS`, the stream as `IDAT` chunks, `IEND`. DeviceGray 1, 2, 4, 8, 16 bits is color type 0; DeviceRGB 8, 16 bits is 2; Indexed over an 8-bit DeviceGray or DeviceRGB base at 1, 2, 4, 8 bits is 3; ICCBased N 1 or 3 is 0 or 2 with `iCCP`. `/Colors`, `/BitsPerComponent`, `/Columns` match; `/Decode` default; no soft mask, `/SMaskInData`, or stencil. |
| color key `/Mask` | `tRNS` | Gray or RGB key with minimum equal to maximum per component; Indexed: the index range as palette alpha (0 inside the range, 255 before it). |
| `CCITTFaxDecode` | `.tif` (`image/tiff`) | One strip. `/K` < 0 is Compression 4; otherwise Compression 3 with `T4Options` bit 0 for `/K` > 0 and bit 2 for `/EncodedByteAlign`. Photometric interpretation 0 (white is zero) when `/BlackIs1` equals the inversion of `/Decode`, 1 otherwise. Width `/Columns`, length `/Height` or `/Rows`. |

The import direction is the reverse of the same rows: `PdfImage.FromPng` (the subset of the PNG rows), and, where
noted in *Import* below, `FromJpeg`, `FromJpeg2000`, and `FromTiff`.

#### Data Model

- **CcittParameters** (internal readonly record struct): `K`, `EndOfLine`, `EncodedByteAlign`, `BlackIs1`, and
  `IsInverted` (the `/Decode` array is `[1 0]`).
- **TiffCcittTags** (internal readonly record struct): `Compression` (3 or 4), `T4Options`, and `Photometric`.
- **PngFile** (internal sealed record): `Width`, `Height`, `ColorType`, `BitDepth`, `ImageData` (unchanged),
  `Palette` (RGB triples), `Transparency` (`tRNS` data), and `CompressedProfile` (zlib data for `iCCP`).
- **TiffCcittFile** (internal sealed record): `Width`, `Height`, `Tags`, `Strip` (unchanged), `HorizontalDpi`, and
  `VerticalDpi`.
- All three classes are stateless and thread-safe.

#### Key Methods

**ImageContainerMap.IsPngBitDepth / GetPngColors / GetImageColorSpace**: the PNG color model of the table: gray at
1, 2, 4, 8, 16 bits, RGB at 8 and 16, palette at 1, 2, 4, and 8; the samples per pixel (1, 3, 1); and the image color
space.

**ImageContainerMap.TryCreatePngTransparency**: maps the integer ranges of a color key mask to `tRNS` data. Gray and RGB
need a minimum equal to the maximum per component, written as 16-bit values (a value beyond the bit depth matches no
pixel and gives no chunk); a palette image gets one byte per entry up to the end of the range, 255 before the range and
0 inside it (the range is clamped to the entries the depth can address; a range wholly beyond them gives no chunk). A
range of several values for gray or RGB, a range whose minimum exceeds its maximum, a negative value, or a mask of the
wrong length is refused.

**ImageContainerMap.TryToTiff / FromTiff**: map `CcittParameters` to `TiffCcittTags` and back. `TryToTiff` refuses Group
4 data with `EncodedByteAlign` (T.6 has no such option) and Group 3 data that neither declares `EndOfLine` nor starts
with an end-of-line code (`StartsWithEndOfLine`: at least 11 zero bits before the first one bit), because TIFF readers
expect end-of-line codes in Group 3 data. `FromTiff` yields `/K -1` for Compression 4, and for Compression 3 `/K 0` or
`/K 4` (any positive value says that rows are tagged one- or two-dimensional; 4 is fine-resolution fax), `EndOfLine`
true, `EncodedByteAlign` from `T4Options` bit 2, and `BlackIs1` from photometric interpretation 1.

**ImageContainerMap.IsJpeg / IsJp2 / IsCodestream**: recognize the start of the data (`FF D8`; the 12-byte JP2
signature box; `FF 4F FF 51`).

**PngWriter.Write**: writes the signature, `IHDR` (the three method bytes zero), `iCCP` (name `ICC`, compression method
0, the compressed profile), `PLTE` (at most 2^depth entries), `tRNS`, `IDAT` chunks of at most 65 536 bytes, and
`IEND`, each with its length and CRC-32 (`PngReader.ComputeCrc`).

**TiffWriter.Write**: writes the 8-byte little-endian header, one directory with 13 entries in ascending tag order (256,
257, 258, 259, 262, 273, 277, 278, 279, 282, 283, 292 or 293, 296), the two resolution fractions (denominator 100), and
the strip. `ResolutionUnit` is 2 (inches).

#### Error Handling

The unit throws nothing for data: refusals are `false` results (`TryCreatePngTransparency`, `TryToTiff`). The writers
take values that the exporter has already checked.

#### Dependencies

- **PngReader** — the CRC-32 (`ComputeCrc`) and the zlib header check (`HasZlibHeader`) shared with PNG reading, and the
  color type constants.
- **PdfImageColorSpace** — the image color space of a PNG color type.

#### Callers

- **ImageFileExporter** (Extraction subsystem) — the export direction of the table.
- **PdfImage** — the import direction: the PNG color model.
