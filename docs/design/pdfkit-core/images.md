## Images

![Images Structure](ImagesView.svg)

### Overview

The `Images` subsystem turns pictures into image XObjects (ISO 32000-2 §8.9.5) that page content can draw. It accepts
JPEG data, which it embeds unchanged, PNG data of every color type, bit depth, and interlace method, which it decodes,
and raw gray, RGB, and RGBA pixel buffers. It maps PNG and RGBA transparency to soft masks and color key masks, checks
all input when the image is created, and adds the image XObject (and its soft mask) to a document on request.

The subsystem lives in the `Images/` source folder. Its consumer-facing types (`PdfImage`, `PdfPixelFormat`, and
`PdfImageColorSpace`) are in the root namespace `DemaConsulting.PdfKit`; its internals are in
`DemaConsulting.PdfKit.Images`. It contains four units:

- **PdfImage** — the public image: the factories `FromJpeg`, `FromPng`, and `FromPixels`, the reported size, depth,
  color space, and masks, and the internal hook that adds the image XObject to a document.
- **JpegReader** — reads the frame header and Adobe marker of JPEG data and rejects malformed or unsupported JPEG data.
- **PngDecoder** — decodes PNG files into their samples, palette, and transparency, with CRC checks, Adam7
  de-interlacing, and a size limit.
- **RawImageEncoder** — checks raw pixel buffers, splits interleaved alpha into a separate channel, and compresses
  samples.

The subsystem does not draw images: the content building code registers the image XObject in page resources and
writes the operators that draw it. It decodes no JPEG data, applies no color management (gamma, ICC profiles) or EXIF
orientation, and does not read images from documents.

### Interfaces

**PdfImage**: The subsystem's public image.

- *Type*: Public sealed class with private constructor.
- *Role*: Provider, consumed by applications (to create images) and by the content building code (to draw them).
- *Contract*: `FromJpeg(byte[] | ReadOnlySpan<byte> | Stream)`, `FromPng(byte[] | ReadOnlySpan<byte> | Stream)`, and
  `FromPixels(ReadOnlySpan<byte> pixels, int width, int height, PdfPixelFormat format)` create images; `Width`,
  `Height`, `BitsPerComponent` (1, 2, 4, 8, or 16), `ColorSpace` (`PdfImageColorSpace`), `HasAlpha` (soft mask), and
  `HasColorKeyMask` describe them.
- *Constraints*: Immutable and thread-safe. Malformed data throws `PdfFormatException` with the position in the image
  data as `Offset`; unsupported variants throw `PdfUnsupportedFeatureException`; null inputs throw
  `ArgumentNullException`, an unreadable stream or a pixel buffer of the wrong length `ArgumentException`, and a
  non-positive size or undefined format `ArgumentOutOfRangeException`.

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
`PdfString`, `PdfReference`, and `PdfObject` to build image XObjects; `FlateFilter` to inflate PNG image data and to
compress samples; `Predictor` to reverse the PNG row filters; `PdfFormatException` and `PdfUnsupportedFeatureException`
(see *PdfException*) to report invalid input.

### Design

Every factory decodes and checks its input completely and keeps only the final, encoded data, so errors surface at
creation and adding the image to a document is cheap and repeatable:

1. **JPEG**: `JpegReader` reads the frame header and the Adobe marker; `PdfImage` selects the color space from the
   component count, adds the decode array `[1 0 1 0 1 0 1 0]` for an Adobe CMYK JPEG, and keeps a copy of the data for
   the `DCTDecode` filter. JPEG data is never decoded, so its quality and size are unchanged.
2. **PNG**: `PngDecoder` checks the chunks, inflates the image data to exactly the size the header implies, reverses
   the row filters with the library's PNG predictor code (one pass at a time for interlaced images), and returns the
   samples at their own bit depth with the palette and transparency. `PdfImage` maps the color type: gray and RGB to
   the device color spaces with a transparent key color as `/Mask`; palette to `[/Indexed /DeviceRGB n <palette>]`
   (n the highest palette index) with palette alpha as an 8-bit `/SMask`; gray and RGB with alpha through
   `RawImageEncoder.SplitAlpha` to the device color space plus a `/SMask` of the same depth.
3. **Pixels**: `RawImageEncoder` checks the buffer and splits RGBA alpha; `PdfImage` uses 8-bit DeviceGray or
   DeviceRGB with the alpha as `/SMask`.
4. Samples and alpha are compressed with `FlateDecode` by `RawImageEncoder.Compress`. An alpha channel in which every
   pixel is fully opaque produces no soft mask.

The decoders return plain results (`JpegInfo`, `PngImage`, `SeparatedSamples`) that know nothing of the PDF object
model; only `PdfImage` builds PDF objects. Image streams carry their `/Filter` entry, so a save writes them as they
are, and JPEG data stays byte for byte as given.

Hostile PNG files are bounded: dimensions are limited to 2^31 − 1, the size of the filtered image data is computed in
128-bit arithmetic and rejected above 512 MiB (`PdfStream.MaxDecodedBytes`) before anything is inflated, and the
inflater is capped at exactly that size. Soft masks need PDF 1.4 and 16-bit samples PDF 1.5; the document version is
not raised automatically, consistent with `PdfDocument.Version`.

The following diagram shows the data flow from input to image XObject:

```mermaid
flowchart LR
    J[JPEG data] --> JR[JpegReader]
    P[PNG data] --> PD[PngDecoder]
    X[Pixel buffer] --> RE[RawImageEncoder]
    PD --> RE
    JR --> I[PdfImage]
    PD --> I
    RE --> I
    I --> A[AddTo: soft mask and image XObject]
    A --> C[Content building code]
```
