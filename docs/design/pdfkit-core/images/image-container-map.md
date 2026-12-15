### ImageContainerMap

![Images Structure](ImagesView.svg)

#### Purpose

The `ImageContainerMap` unit is the one mapping between image file containers (JPEG, JPEG 2000, PNG, and TIFF) and PDF
image dictionaries that the lossless export and import of images share, together with the writers of the PNG and TIFF
containers and the readers of the JPEG 2000 and TIFF headers. Its single responsibility is to say, once, which PDF image
corresponds to which file, and to read or write the container around compressed data that is never touched. PdfKit
embeds images; it does not decode pixels: only headers, dictionaries, and container chunks are read or written, and the
compressed image data passes through unchanged.

Source files: `src/DemaConsulting.PdfKit.Core/Images/ImageContainerMap.cs`,
`src/DemaConsulting.PdfKit.Core/Images/PngWriter.cs`, `src/DemaConsulting.PdfKit.Core/Images/TiffWriter.cs`,
`src/DemaConsulting.PdfKit.Core/Images/Jpeg2000Reader.cs`, and `src/DemaConsulting.PdfKit.Core/Images/TiffReader.cs`.

#### The Mapping Table

Export (PDF image to file), one entry per row of the table:

- **`DCTDecode` to `.jpg` (`image/jpeg`)**: stream unchanged. The decode array is the default, or
  `[1 0 1 0 1 0 1 0]` for a four-component JPEG with an Adobe APP14 marker; `/ColorTransform` agrees with the data.
- **`JPXDecode` to `.jp2` (`image/jp2`) or `.j2k` (`image/x-jp2-codestream`)**: stream unchanged; `.jp2` when it starts
  with the JP2 signature box, `.j2k` when it starts with SOC and SIZ. `/SMaskInData` is the alpha channel inside the
  file.
- **`FlateDecode` with `/Predictor` 10 to 15 to `.png` (`image/png`)**: `IHDR`, optional `iCCP`, `PLTE`, `tRNS`, the
  stream as `IDAT` chunks, `IEND`. DeviceGray at 1, 2, 4, 8, or 16 bits is color type 0; DeviceRGB at 8 or 16 bits is
  2; Indexed over an 8-bit DeviceGray or DeviceRGB base at 1, 2, 4, or 8 bits is 3; ICCBased N 1 or 3 is 0 or 2 with
  `iCCP`. `/Colors`, `/BitsPerComponent`, and `/Columns` match; `/Decode` is the default; no soft mask,
  `/SMaskInData`, or stencil.
- **Color key `/Mask` to `tRNS`**: a gray or RGB key with minimum equal to maximum per component; for Indexed, the
  index range as palette alpha (0 inside the range, 255 before it).
- **`CCITTFaxDecode` to `.tif` (`image/tiff`)**: one strip. `/K` below 0 is Compression 4; otherwise Compression 3 with
  `T4Options` bit 0 for `/K` above 0 and bit 2 for `/EncodedByteAlign`. Photometric interpretation 0 (white is zero)
  when `/BlackIs1` equals the inversion of `/Decode`, 1 otherwise. Width `/Columns`, length `/Height` or `/Rows`.

Import (file to PDF image dictionary), the reverse of the same rows:

- **JPEG (`PdfImage.FromJpeg`)**: `/Filter /DCTDecode`, `/ColorSpace` from the component count,
  `/Decode [1 0 1 0 1 0 1 0]` for four components with an Adobe marker, and `/DecodeParms << /ColorTransform t >>`
  from the marker's transform byte (t is 1 unless the byte is 0).
- **JP2 file or codestream (`FromJpeg2000`)**: `/Filter /JPXDecode`; `/BitsPerComponent` left out; `/ColorSpace`
  left out when the JP2 file has a color specification box (ISO 32000-2 §8.9.5.1: not required for `JPXDecode`, and
  when present it overrides the data's own), otherwise `DeviceGray`, `DeviceRGB`, or `DeviceCMYK` by the color
  channels; `/SMaskInData 1` (2 when premultiplied) for an opacity channel declared by `cdef`.
- **PNG (`FromPng`)**: the PNG rows above: `/Filter /FlateDecode`,
  `/DecodeParms << /Predictor 15 /Colors c /BitsPerComponent d /Columns w >>`, `DeviceGray`, `DeviceRGB`, or
  `[/Indexed /DeviceRGB n <palette>]`, and `tRNS` as `/Mask`.
- **CCITT TIFF (`FromTiff`)**: `/Filter /CCITTFaxDecode`,
  `/DecodeParms << /K k /Columns w /Rows h /BlackIs1 b /EncodedByteAlign a /EndOfLine e /EndOfBlock false >>` (the
  flags only when true), `DeviceGray`, 1 bit; the strips joined unchanged.

The import of a CCITT TIFF is restricted where joining the strips would change their meaning (see `TiffReader.Read`).

#### Data Model

- **CcittParameters** (internal readonly record struct): `K`, `EndOfLine`, `EncodedByteAlign`, `BlackIs1`, and
  `IsInverted` (the `/Decode` array is `[1 0]`).
- **TiffCcittTags** (internal readonly record struct): `Compression` (3 or 4), `T4Options`, and `Photometric`.
- **PngFile** (internal sealed record): `Width`, `Height`, `ColorType`, `BitDepth`, `ImageData` (unchanged),
  `Palette` (RGB triples), `Transparency` (`tRNS` data), and `CompressedProfile` (zlib data for `iCCP`).
- **TiffCcittFile** (internal sealed record): `Width`, `Height`, `Tags`, `Strip` (unchanged), `HorizontalDpi`, and
  `VerticalDpi`.
- **Jpeg2000Info** (internal sealed record): `Width`, `Height`, `Components`, `BitsPerComponent` (of the first
  component), `ColorChannels` (1, 3, or 4), `AlphaMode` (0 none, 1 opacity, 2 premultiplied opacity), `IsJp2`, and
  `HasColorSpecification`.
- **TiffCcittInfo** (internal sealed record): `Width`, `Height`, `Tags`, and `Data` (the strips joined unchanged).
- All classes are stateless and thread-safe.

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

**Jpeg2000Reader.Read**: recognizes a JP2 file (signature box) or a raw codestream (SOC and SIZ markers); anything else
is malformed. For a JP2 file it walks the top-level boxes (a 32-bit length, a 64-bit length when the length field is 1,
or a last box that extends to the end of the data when it is 0; every length is checked against the data) up to the
first `jp2c` box. The `jp2h` superbox must come first and holds: `ihdr` (14 bytes: height, width, component count, bit
depth, compression type; the depth must be defined (1 to 38 bits) or 255 for components that differ, and the compression
type must be 7, JPEG 2000), `colr` (noted; the enumerated color space 16 sRGB, 17 gray, 18 sYCC, or 12 CMYK of method
1), `pclr` (the palette columns are the output channels), and `cdef` (the channel types: 0 color, 1 opacity, 2
premultiplied opacity). The SIZ segment of the codestream (length 38 + 3 × components, the sizes `Xsiz − XOsiz` and
`Ysiz − YOsiz`, the depth of the first component, and every component's precision field within the defined 1 to 38 bits)
must agree with `ihdr`, including the depth when `ihdr` does not say 255. Color channels: the channel definition's color
channels when there is one (more than one alpha channel, or both kinds, is unsupported); otherwise the enumerated color
space's channels when the data has at least that many (extra channels without a definition are not taken for alpha),
otherwise the output channels. The result must be 1, 3, or 4 channels (`image.jpeg2000-unsupported`). A raw codestream
has no color information, so its 1, 3, or 4 components are gray, RGB, or CMYK without alpha (a four-component codestream
is CMYK, never RGB with alpha); other counts are unsupported. The codestream is not read beyond SIZ.

**TiffReader.Read**: reads the header (`II` or `MM`, magic 42; 43 is BigTIFF and unsupported) and the first directory
(entries are 12 bytes; SHORT and LONG values, stored in the entry or at an offset, are bounds-checked; a next directory
is a second page and unsupported). Required: width, length, compression, and photometric interpretation. Compression
must be 3 or 4, photometric 0 or 1, bits per sample 1 and samples per pixel 1 (defaults), fill order 1, and `T4Options`
or `T6Options` bit 1 (uncompressed mode) clear; anything else is `image.tiff-unsupported` with a message that points to
`FromPixels`. The strip offsets and byte counts must be equal in number, the strip count must equal ceil(length / rows
per strip), and each strip must lie within the data. Strips must not overlap, so that the combined size of the strips
can never exceed the data (checked before anything is allocated). Several strips are joined in strip order unchanged
only for one-dimensional Group 3 data (`T4Options` bit 0 clear) in which every strip starts with an end-of-line code:
every strip of a TIFF is coded independently, so a Group 4 strip's first row is coded against a white line and its end
is byte-padded, which joining would corrupt; the zero fill bits that pad a one-dimensional Group 3 strip are valid fill
before the next end-of-line code. Other multi-strip files are unsupported.

**TiffWriter.Write**: writes the 8-byte little-endian header, one directory with 13 entries in ascending tag order (256,
257, 258, 259, 262, 273, 277, 278, 279, 282, 283, 292 or 293, 296), the two resolution fractions (denominator 100), and
the strip. `ResolutionUnit` is 2 (inches).

#### Error Handling

The mapping functions throw nothing for data: refusals are `false` results (`TryCreatePngTransparency`, `TryToTiff`).
The writers take values that the exporter has already checked. The readers throw `PdfFormatException` (code
`format.image-invalid`, with the position as `Offset`) for malformed data and `PdfUnsupportedFeatureException` (codes
`image.jpeg2000-unsupported` and `image.tiff-unsupported`) for variants that would need pixel processing.

#### Dependencies

- **PngReader** — the CRC-32 (`ComputeCrc`) and the zlib header check (`HasZlibHeader`) shared with PNG reading, and the
  color type constants.
- **PdfImageColorSpace** — the image color space of a PNG color type.

#### Callers

- **ImageFileExporter** (Extraction subsystem) — the export direction of the table.
- **PdfImage** — the import direction: the PNG color model, `Jpeg2000Reader.Read`, `TiffReader.Read`, and the TIFF to
  CCITT parameter mapping.
