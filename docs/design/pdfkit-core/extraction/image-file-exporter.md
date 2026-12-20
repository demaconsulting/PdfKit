### ImageFileExporter

![Extraction Structure](ExtractionView.svg)

#### Purpose

The `ImageFileExporter` unit implements `PdfPageImage.TryExportFile`: it makes a complete JPEG, JPEG 2000, PNG, or TIFF
file from an embedded image whose compressed data needs no decoding, or refuses with a stable `export.*` reason code.
Its single responsibility is the decision (from the image dictionary alone) and the assembly of the container through
the mapping of `ImageContainerMap`. PdfKit embeds images; it does not decode pixels: no pixel is decoded, no row filter
reversed, no sample converted. Only the container is written (headers, a palette lookup rewritten as `PLTE`, the `tRNS`
chunk, and an ICC profile recompressed for `iCCP`). The one exception to "the data is not touched" is a check: the Flate
data of a PNG is inflated once into a discarding sink to prove that it is a complete zlib stream of exactly the rows of
the image, so that a file that is returned is never one no decoder can read.

Source files: `src/DemaConsulting.PdfKit.Core/Extraction/ImageFileExporter.cs`,
`src/DemaConsulting.PdfKit.Core/Extraction/PngDataValidator.cs` (the validation of PNG data, with
`PngDataVerdict.cs`), `src/DemaConsulting.PdfKit.Core/Extraction/PdfExportedImage.cs`, and
`src/DemaConsulting.PdfKit.Core/Extraction/PdfPageImage.Export.cs` (the partial part of `PdfPageImage` that holds
`TryExportFile`).

#### Data Model

- **PdfExportedImage** (public sealed record): `Data` (`ReadOnlyMemory<byte>`, the complete file), `MediaType`, and
  `Extension` (with its dot).
- **Outcome** (private record struct): the file or the reason.
- **PngModel** (private record): the PNG color type, components, palette (RGB triples), decoded ICC profile, or the
  reason the color space has no PNG model.

The exporter is a stateless static class.

#### Key Methods

**TryExport(image, out file, out reason, cancellationToken = default)**: checks the token (a canceled token throws
before anything is read), then runs `Export`; a `PdfException` (a damaged filter entry, parameter, ASCII filter data, or
profile) is the reason `export.invalid-data`. `OperationCanceledException` is not a `PdfException` and propagates. A
disposed document is a caller mistake and throws `ObjectDisposedException`.

**Export**: in order: a stencil mask is `export.image-mask`; a soft mask image is `export.soft-mask`; an explicit mask
stream is `export.mask`. The filter names are made canonical (abbreviations expanded). Leading `ASCIIHexDecode` and
`ASCII85Decode` filters are counted; no other filter is `export.needs-decode`; more than one other filter is
`export.filter-chain`. `/SMaskInData` other than 0 on an image that is not JPEG 2000 is `export.soft-mask`. Then the
last filter selects the container: `FlateDecode` (PNG), `DCTDecode` (JPEG), `JPXDecode` (JPEG 2000), `CCITTFaxDecode`
(TIFF); LZW, run length, Brotli, and JBIG2 are `export.needs-decode`; anything else is `export.filter-chain`.

**GetPayload**: the stream data after the ASCII filters. The pipeline is given a dictionary that names only the leading
ASCII filters, so no other filter is applied.

**ExportPng**: reads the parameters of the filter (aligned with the filter by position; a single dictionary is shared).
A `/Predictor` outside 10 to 15 is `export.needs-decode`. `DescribeModel` maps the color space: DeviceGray (type 0),
DeviceRGB (2), ICCBased with N of 1 or 3 (0 or 2, with the profile decoded through `GetProfileBytes`, whose data color
space signature `GRAY` or `RGB ` must match, and a non-default `/Range` refused as `export.decode-array`), Indexed over
DeviceGray or DeviceRGB (3, the lookup rewritten as RGB triples, a gray entry as three equal bytes, missing entries
black), anything else `export.unsupported-color-space`. The bit depth must be valid for the type (`IsPngBitDepth`;
otherwise `export.unsupported-bit-depth`). A `/Decode` entry must be the default (`[0 1]` per component, `[0 2^depth−1]`
for indexed). A color key mask goes through `TryCreatePngTransparency` (`export.mask` when refused). `/Colors`,
`/BitsPerComponent`, and `/Columns` of the predictor must equal the color type's samples, the image's depth, and its
width (`export.parameter-mismatch`). The data must start with a zlib header (`export.invalid-data`). It is then
validated by `PngDataValidator`: the zlib stream is inflated once into a sink that keeps nothing
(`FlateFilter.Inspect`, within the 512 MiB decoded-size limit of the filter pipeline) while the sink accumulates the
Adler-32 and checks the first byte of every row of `1 + ceil(Columns × Colors × BitsPerComponent / 8)` bytes. The
verdict is `export.corrupt-data` when the deflate data is truncated or invalid, the checksum is missing, wrong, or
followed by other bytes, or a row's filter type is above 4; `export.length-mismatch` when the stream is intact but
inflated to a number of bytes other than `Height × (1 + ceil(...))` (or beyond the limit); the length is judged before
the filter types, which only have meaning for a stream of whole rows. A valid stream becomes the `IDAT` data unchanged.
No row filter is reversed and no sample is read: this is validation, not pixel processing. There is no option to skip
it. The token is checked before the export starts and by the sink for every chunk (1 MiB) of inflated output, so a
canceled export stops within one chunk and throws `OperationCanceledException`. The palette is
extended with black to 2^depth entries, as `PdfImage.FromPng` does, and the profile is compressed with the library's
zlib encoder (profile data, not pixel data).

**ExportJpeg**: a color key mask is `export.mask`. The data must start with `FF D8` and parse with `JpegReader`
(`export.invalid-data`). The color space must be DeviceGray, DeviceRGB, DeviceCMYK, or ICCBased with the JPEG's
component count (`export.unsupported-color-space`; an ICC profile is not added to the file). A `/Decode` entry must be
the default or, for four components with an Adobe APP14 marker, `[1 0 1 0 1 0 1 0]`: Adobe applications store CMYK
inverted and the file carries the same marker, so a viewer applies the same inversion (`export.decode-array` otherwise).
Without an Adobe marker, a `/ColorTransform` parameter must equal what a viewer infers (1 for three components, 0 for
four) (`export.parameter-mismatch`).

**ExportJpeg2000**: a color key mask is `export.mask`; the data must start with the JP2 signature box (`.jp2`) or with
SOC and SIZ (`.j2k`), otherwise `export.invalid-data`. PDF ignores `/Decode` for this filter, and so does the export.
The alpha channel of the data (`/SMaskInData`) stays in the file.

**ExportTiff**: a color key mask is `export.mask`; the color space must be DeviceGray (`export.unsupported-color-space`)
and the depth 1 or absent (`export.unsupported-bit-depth`); `/Decode` must be the default or `[1 0]`
(`export.decode-array`). `/K`, `/Columns`, `/Rows`, `/BlackIs1`, `/EncodedByteAlign`, and `/EndOfLine` are read with the
PDF defaults (0, 1728, 0, false, false, false); `/Columns` must equal the width and `/Rows` the height when both are
known (`export.parameter-mismatch`), and one of them must be known (`export.unknown-size`). `TryToTiff` may refuse
(`export.unsupported-ccitt`). The resolution is the number of pixels divided by the length in inches of the image's x
and y axes in `Placement` (the length of its matrix columns in points), and 72 for an image that is not drawn or an
implausible value (outside 1 to 100 000).

#### Error Handling

Never throws for data: every refusal is one of the `PdfErrorCodes.Export*` codes (the catalog is in the user guide).
`ObjectDisposedException` when the document is disposed and a reference must be resolved. `OperationCanceledException`
when the token is canceled, as with the other methods that take a token: cancellation is reported by throwing, never by
a refusal code. The Flate data of a PNG
export is validated (see `ExportPng`); the data of JPEG, JPEG 2000, and CCITT images is not decoded, so damage inside
it is not detected there and viewers show such an image damaged.

#### Dependencies

- **ImageContainerMap** (Images subsystem) — the mapping, `PngWriter`, and `TiffWriter`.
- **JpegReader** (Images subsystem) — the component count and Adobe marker of a JPEG.
- **PngReader** — `HasZlibHeader`.
- **RawImageEncoder** (Images subsystem) — compresses the ICC profile for `iCCP`.
- **FilterPipeline** (Filters subsystem) — removes the leading ASCII filters, and the decoded-size limit.
- **FlateFilter** and **DecodeOutput** (Filters subsystem) — `Inspect` inflates the PNG data into the validating sink.
- **PdfImageExtractor** (this subsystem) — `PdfPageImage`, with its typed color space, masks, `DecodeArray`, and
  `SMaskInData`.

#### Callers

- **PdfPageImage.TryExportFile** — the public entry point; consumers such as DocDown.
