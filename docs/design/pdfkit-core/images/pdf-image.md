### PdfImage

![Images Structure](ImagesView.svg)

#### Purpose

The `PdfImage` unit is the public image of the library. Its single responsibility is to create an immutable,
document-independent image from JPEG data, PNG data, or a pixel buffer, mapping the source to a PDF color space and
masks, and to add that image as an image XObject to any document on request.

Source files: `src/DemaConsulting.PdfKit.Core/Images/PdfImage.cs`, `PdfPixelFormat.cs`, and `PdfImageColorSpace.cs`.

#### Data Model

- **PdfPixelFormat** (public enum): `Gray8`, `Rgb24`, and `Rgba32` (straight alpha), all tightly packed.
- **PdfImageColorSpace** (public enum): `DeviceGray`, `DeviceRgb`, `DeviceCmyk`, and `Indexed` (over DeviceRGB).
- **PdfImage** (public sealed class, private constructor):
  - Public: `Width`, `Height` (positive), `BitsPerComponent` (1, 2, 4, 8, or 16), `ColorSpace`, `HasAlpha` (a soft
    mask exists), and `HasColorKeyMask` (a color key mask exists).
  - Private: `Filter` (`DCTDecode` or `FlateDecode`), `Data` (the encoded samples or the JPEG copy), `Palette` (RGB
    triples, indexed images only), `DecodeValues` (`[1 0 1 0 1 0 1 0]` for Adobe CMYK JPEGs only), `ColorKeyMask`
    (minimum and maximum per component), `SoftMask` (Flate-encoded alpha), and `SoftMaskBits` (8 or 16).
- *Invariants*: every array is owned by the instance and never modified, so instances are immutable and thread-safe
  and the stream objects of every document share them.

#### Key Methods

**FromJpeg(ReadOnlySpan<byte> data)** (the array and stream overloads delegate to it): reads the frame with
`JpegReader.Read`, maps 1, 3, and 4 components to DeviceGray, DeviceRGB, and DeviceCMYK, sets the decode array when four
components come with an Adobe marker, and copies the data.

**FromPng(ReadOnlySpan<byte> data)** (the array and stream overloads delegate to it): decodes with `PngDecoder.Decode`
and maps the color type:

- 0 and 2: DeviceGray or DeviceRGB at the PNG depth, Flate-compressed samples; a `tRNS` key becomes the color key mask
  `[v v]` or `[r r g g b b]`, unless a component exceeds 2^depth − 1, in which case it matches no pixel and is dropped.
- 3: Indexed at the PNG depth with the palette; with `tRNS`, each pixel's alpha is its entry's alpha (255 beyond the
  chunk), read with `PngDecoder.ReadSample`; the alpha becomes an 8-bit soft mask unless every pixel is opaque.
- 4 and 6: `RawImageEncoder.SplitAlpha` separates color and alpha at the PNG depth (1 or 2 bytes per component);
  DeviceGray or DeviceRGB plus a soft mask of the same depth, unless every pixel is opaque.

**FromPixels(ReadOnlySpan<byte> pixels, int width, int height, PdfPixelFormat format)**: checks and splits with
`RawImageEncoder.SplitPixels`; 8-bit DeviceGray for `Gray8`, DeviceRGB otherwise, with the RGBA alpha as an 8-bit soft
mask.

**AddTo(Func<PdfObject, PdfReference> addObject)** (internal): builds the image dictionary
`<</Type /XObject /Subtype /Image /Width /Height /ColorSpace /BitsPerComponent /Filter>>` plus `/Decode` and `/Mask`
when present; when there is a soft mask, adds a DeviceGray image stream of the same size first and sets `/SMask` to its
reference; then adds the image stream and returns its reference. Each call creates new dictionaries and streams over
the shared data.

#### Error Handling

All checks run in the factories. Malformed image data propagates `PdfFormatException` and unsupported variants
`PdfUnsupportedFeatureException` from the readers. `ArgumentNullException` is thrown for a null array, stream, or
callback, `ArgumentException` for an unreadable stream (and from `RawImageEncoder` for a wrong buffer length), and
`ArgumentOutOfRangeException` from `RawImageEncoder` for a non-positive size or undefined format. Stream read errors
(`IOException`) propagate. `AddTo` propagates whatever the callback throws.

#### Dependencies

- **JpegReader**, **PngDecoder**, **RawImageEncoder** — reading, decoding, splitting, and compressing.
- **PdfStream**, **PdfDictionary**, **PdfArray**, **PdfName**, **PdfString**, **PdfObject** (Objects subsystem) — the
  image XObjects.
- **PdfException** — the exception types it documents.

#### Callers

- **Applications** — create images and read their properties.
- **The content building code** — calls `AddTo` once per document and image and draws the image by its reference.
