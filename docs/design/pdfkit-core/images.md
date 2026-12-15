## Images

![Images Structure](ImagesView.svg)

### Overview

The `Images` subsystem turns pictures into image XObjects (ISO 32000-2 §8.9.5) that page content can draw. PdfKit embeds
images; it does not decode pixels — decode with an imaging library (for example CanvasNet) and pass raw pixels. The
subsystem accepts JPEG data, which it embeds unchanged; JPEG 2000 files and codestreams, which it embeds unchanged;
single-page TIFF files with CCITT Group 3 or Group 4 compression, whose compressed strips it embeds unchanged; gray,
RGB, and palette PNG data that is not interlaced, whose compressed image data it embeds unchanged with the PNG predictor
parameters; and raw gray, RGB, and RGBA pixel buffers, or gray and RGB buffers with a separate alpha buffer. It maps a
PNG key color or a range of transparent palette entries to a color key mask and pixel alpha to a soft mask, checks all
input when the image is created, rejects PNGs and TIFF files that would need their pixels decoded, and adds the image
XObject (and its soft mask) to a document on request.

The subsystem lives in the `Images/` source folder. Its consumer-facing types (`PdfImage`, `PdfPixelFormat`, and
`PdfImageColorSpace`) are in the root namespace `DemaConsulting.PdfKit`; its internals are in
`DemaConsulting.PdfKit.Images`. It contains five units:

- **PdfImage** — the public image: the factories `FromJpeg`, `FromJpeg2000`, `FromTiff`, `FromPng`, and `FromPixels`,
  the reported size, depth, color space, and masks, and the internal hook that adds the image XObject to a document.
- **JpegReader** — reads the frame header and Adobe marker of JPEG data and rejects malformed or unsupported JPEG data.
- **PngReader** — reads the chunk structure of PNG data, joins the image data without inflating it, extends the
  palette, turns the transparency chunk into sample ranges, and rejects malformed, oversized, or unsupported PNG data,
  including every PNG that would need its pixels decoded.
- **RawImageEncoder** — checks raw pixel and alpha buffers, moves interleaved alpha into its own array, and
  compresses samples.
- **ImageContainerMap** — the one mapping between image file containers (JPEG, JPEG 2000, PNG, and TIFF) and PDF image
  dictionaries that the lossless export (`PdfPageImage.TryExportFile`, see the Extraction subsystem) and import share,
  with the writers of the PNG and TIFF containers and the readers of the JPEG 2000 and TIFF headers; compressed data
  passes through unchanged and only headers, dictionaries, and container chunks are read or written.

The subsystem contains no pixel codec: it never decodes JPEG data, never inflates PNG image data or reverses its row
filters, never de-interlaces, and never reads palette indices. Pixel decoding belongs to imaging libraries such as
CanvasNet, which depend on PdfKit and pass their decoded pixels to `FromPixels`. The subsystem does not draw images
either: the content building code registers the image XObject in page resources and writes the operators that draw
it. It applies no color management (gamma, ICC profiles) or EXIF orientation, and does not read images from
documents.

### Interfaces

**PdfImage**: The subsystem's public image.

- *Type*: Public sealed class with private constructor.
- *Role*: Provider, consumed by applications (to create images) and by the content building code (to draw them).
- *Contract*: `FromJpeg(ReadOnlySpan<byte> | Stream)`, `FromJpeg2000(ReadOnlySpan<byte> | Stream)`,
  `FromTiff(ReadOnlySpan<byte> | Stream)`, `FromPng(ReadOnlySpan<byte> | Stream)` (a `byte[]` converts
  implicitly), `FromPixels(ReadOnlySpan<byte> pixels, int width, int height, PdfPixelFormat format)`, and
  `FromPixels(ReadOnlySpan<byte> pixels, int width, int height, PdfPixelFormat format, ReadOnlySpan<byte> alpha)` create
  images; `Width`, `Height`, `BitsPerComponent` (1, 2, 4, 8, or 16; the first component's depth for JPEG 2000),
  `ColorSpace` (`PdfImageColorSpace`), `HasAlpha` (soft mask of pixel images, alpha channel of JPEG 2000), and
  `HasColorKeyMask` (PNG images only) describe them.
- *Constraints*: Immutable and thread-safe. Malformed data throws `PdfFormatException` with the position in the image
  data as `Offset`; unsupported variants, including PNGs that would need their pixels decoded, throw
  `PdfUnsupportedFeatureException` with a code specific to the variant (`image.png-alpha`, `image.png-interlaced`,
  `image.png-palette-transparency`, `image.tiff-unsupported`, or `image.jpeg2000-unsupported`) and a message that names
  the remedy; null inputs throw `ArgumentNullException`, an
  unreadable stream, a pixel or alpha buffer of the wrong length, or a separate alpha buffer with `Rgba32`
  `ArgumentException`, and a non-positive size or undefined format `ArgumentOutOfRangeException`.

**PdfImage.AddTo**: The internal contract between images and the content building code.

- *Type*: `internal PdfReference AddTo(Func<PdfObject, PdfReference> addObject)`.
- *Role*: Provider, consumed by the content building code, which caches the returned reference per image instance and
  document, so that every page and form of a document shares one image XObject.
- *Contract*: Each call adds, through the callback, the soft mask image first (when the image has one) and then the
  image XObject stream, whose `/SMask` refers to the soft mask; it returns the reference to the image XObject, which
  goes under `/XObject /ImN` in a resource dictionary. Each call creates new stream objects that share the image's
  immutable encoded data.
- *Constraints*: Whatever the callback throws (for example `ObjectDisposedException` from a disposed document)
  propagates; a null callback throws `ArgumentNullException`.

**Object model and filters** (consumed): `PdfStream`, `PdfDictionary`, `PdfArray`, `PdfName`, `PdfInteger`,
`PdfString`, `PdfReference`, and `PdfObject` to build image XObjects; `PdfStream.MaxDecodedBytes` to bound the size of
PNG images; `FlateFilter` only to compress pixel samples and alpha; `PdfFormatException` and
`PdfUnsupportedFeatureException` (see *PdfException*) to report invalid input. The subsystem uses no decoding filter.

### Design

Every factory checks its input completely and keeps only the final, encoded data, so errors surface at creation and
adding the image to a document is cheap and repeatable:

1. **JPEG**: `JpegReader` reads the frame header and the Adobe marker; `PdfImage` selects the color space from the
   component count, adds the decode array `[1 0 1 0 1 0 1 0]` for an Adobe CMYK JPEG, states the marker's color
   transform as `/ColorTransform` for three or four components with an Adobe marker, and keeps a copy of the data for
   the `DCTDecode` filter. JPEG data is never decoded, so its quality and size are unchanged.
2. **JPEG 2000**: `Jpeg2000Reader` reads the JP2 header boxes and the SIZ segment (or only SIZ for a raw codestream);
   `PdfImage` keeps a copy of the data for the `JPXDecode` filter, leaves out `/BitsPerComponent` (the data carries its
   own) and, when the JP2 file has a color specification, `/ColorSpace` (readers use the data's own; ISO 32000-2
   §8.9.5.1), and sets `/SMaskInData` when the channel definitions declare an opacity channel.
3. **TIFF**: `TiffReader` reads the first directory of a single-page file in either byte order and joins the strips
   unchanged (several strips only for one-dimensional Group 3 data, whose rows are independent); `PdfImage` maps the
   tags to the `CCITTFaxDecode` parameters with `ImageContainerMap.FromTiff` over a 1-bit DeviceGray image.
4. **PNG**: `PngReader` checks the signature, every chunk's length, type, and CRC-32, and the chunk order; rejects
   color types 4 and 6 (alpha channel) and Adam7 interlacing as soon as `IHDR` is read; joins the `IDAT` data
   unchanged and checks only its two-byte zlib header; extends a palette with black entries to 2^depth entries; and
   turns `tRNS` into sample ranges (a gray or RGB key within the bit depth, or one consecutive range of fully
   transparent palette entries), rejecting partially transparent palette entries and transparent entries in more
   than one range. `PdfImage` keeps the joined data as the image stream with `/Filter /FlateDecode` and
   `/DecodeParms <</Predictor 15 /Colors c /BitsPerComponent d /Columns w>>`, so readers reverse the PNG row filters
   themselves; gray and RGB images use DeviceGray or DeviceRGB at the PNG depth, palette images
   `[/Indexed /DeviceRGB 2^depth−1 <palette>]`, and the sample ranges become `/Mask` (on palette indices for an
   indexed image, ISO 32000-2 §8.9.6.4).
5. **Pixels**: `RawImageEncoder` checks the buffer, moves RGBA alpha into its own array or checks and copies the
   separate alpha buffer; `PdfImage` uses 8-bit DeviceGray or DeviceRGB with the alpha as an 8-bit `/SMask`. The
   samples and alpha are compressed with `FlateDecode` by `RawImageEncoder.Compress`; alpha in which every pixel is
   fully opaque produces no soft mask.

The readers return plain results (`JpegInfo`, `PngInfo`, `Jpeg2000Info`, `TiffCcittInfo`, `SeparatedSamples`) that know
nothing of the PDF object
model; only `PdfImage` builds PDF objects. Image streams carry their `/Filter` (and `/DecodeParms`) entry, so a save
writes them as they are, and JPEG, JPEG 2000, CCITT, and PNG image data stays byte for byte as given.

Nothing is inflated, so hostile PNG files cost no more than their own size: dimensions are limited to 2^31 − 1, and the
size of the filtered image data the header implies is computed in 128-bit arithmetic and rejected above 512 MiB
(`PdfStream.MaxDecodedBytes`) before any image data is collected, so every image PdfKit writes can also be read back
within its own decoding limit. Only the zlib header of the image data is checked: damage inside the compressed data is
not detected when the image is created, and readers show such an image damaged; the chunk CRCs still catch transport
damage. `FlateDecode` with predictors needs PDF 1.2, color key masks PDF 1.3, soft masks PDF 1.4, and 16-bit samples PDF
1.5; JPEG 2000 needs PDF 1.5; the document version is not raised automatically, consistent with `PdfDocument.Version`.

The following diagram shows the data flow from input to image XObject:

```mermaid
flowchart LR
    J[JPEG data] --> JR[JpegReader]
    P[PNG data] --> PR[PngReader]
    K[JPEG 2000 data] --> CM[ImageContainerMap readers]
    T[TIFF data] --> CM
    X[Pixel and alpha buffers] --> RE[RawImageEncoder]
    JR --> I[PdfImage]
    PR --> I
    CM --> I
    RE --> I
    I --> A[AddTo: soft mask and image XObject]
    A --> C[Content building code]
```
