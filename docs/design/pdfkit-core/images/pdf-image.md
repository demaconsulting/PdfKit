### PdfImage

![Images Structure](ImagesView.svg)

#### Purpose

The `PdfImage` unit is the public image of the library. Its single responsibility is to create an immutable,
document-independent image from JPEG data, JPEG 2000 data, PNG data, a CCITT-compressed TIFF file, or a pixel buffer
with optional separate alpha, mapping the source to a PDF color space and masks, and to add that image as an image
XObject to any document on request. PdfKit embeds images; it does not decode pixels: JPEG, JPEG 2000, PNG, and CCITT
data are embedded in a form readers decode themselves, and pictures that need decoding are decoded by the caller with an
imaging library (for example CanvasNet) and passed as raw pixels.

Source files: `src/DemaConsulting.PdfKit.Core/Images/PdfImage.cs`, `PdfPixelFormat.cs`, and `PdfImageColorSpace.cs`.

#### Data Model

- **PdfPixelFormat** (public enum): `Gray8`, `Rgb24`, and `Rgba32` (straight alpha), all tightly packed; `Gray8` and
  `Rgb24` can be paired with a separate alpha buffer.
- **PdfImageColorSpace** (public enum): `DeviceGray`, `DeviceRgb`, `DeviceCmyk`, and `Indexed` (over DeviceRGB).
- **PdfImage** (public sealed class, private constructor):
  - Public: `Width`, `Height` (positive), `BitsPerComponent` (1, 2, 4, 8, or 16; for JPEG 2000 the depth of its first
    component), `ColorSpace` (for JPEG 2000 the color space its color channels imply), `HasAlpha` (a soft mask exists,
    or JPEG 2000 data declares an alpha channel), and `HasColorKeyMask` (a color key mask exists).
  - Private: `Filter` (`DCTDecode`, `FlateDecode`, `JPXDecode`, or `CCITTFaxDecode`), `Data` (the encoded samples, the
    JPEG, JPEG 2000, or CCITT data copy, or the PNG image data), `Palette` (RGB triples with 2^depth entries, indexed
    images only), `DecodeValues` (`[1 0 1 0 1 0 1 0]` for Adobe CMYK JPEGs only), `ColorKeyMask` (minimum and maximum
    per component, PNG images only), `SoftMask` (Flate-encoded 8-bit alpha, pixel images only), `FilterParameters` (the
    decode parameters as keys and immutable values: the PNG predictor, the CCITT parameters, or the JPEG color
    transform; null for none), `SMaskInData` (JPEG 2000 alpha, 0 for none), and `UsesColorSpaceOfData` (the dictionary
    leaves out the color space because the JPEG 2000 file states it).
- *Invariants*: every array is owned by the instance and never modified, so instances are immutable and thread-safe
  and the stream objects of every document share them.

#### Key Methods

**FromJpeg(`ReadOnlySpan<byte>` data)** (the stream overload delegates to it; a `byte[]` converts implicitly): reads the
frame with `JpegReader.Read`, maps 1, 3, and 4 components to DeviceGray, DeviceRGB, and DeviceCMYK, sets the decode
array when four components come with an Adobe marker, sets `/DecodeParms << /ColorTransform t >>` (1 for a non-zero
Adobe transform byte, 0 for zero) for three or four components with an Adobe marker, and copies the data.

**FromJpeg2000(`ReadOnlySpan<byte>` data)** (the stream overload delegates to it): reads the headers with
`Jpeg2000Reader.Read`, maps the 1, 3, or 4 color channels to DeviceGray, DeviceRGB, or DeviceCMYK, sets `SMaskInData`
from the alpha mode, sets `UsesColorSpaceOfData` for a JP2 file with a color specification box, and copies the data. The
image dictionary has no `/BitsPerComponent`, and no `/ColorSpace` when the data states its own (ISO 32000-2 §8.9.5.1).

**FromTiff(`ReadOnlySpan<byte>` data)** (the stream overload delegates to it): reads the tags with `TiffReader.Read`,
maps them to CCITT parameters with `ImageContainerMap.FromTiff`, and creates a 1-bit DeviceGray image over the joined
strips with `FilterParameters` `K`, `Columns`, `Rows`, `BlackIs1`, `EncodedByteAlign`, and `EndOfLine` (the flags only
when true) and `EndOfBlock false`.

**FromPng(`ReadOnlySpan<byte>` data)** (the stream overload delegates to it; a `byte[]` converts implicitly): reads the
container with `PngReader.Read`, which rejects every PNG that would need its pixels decoded, and maps the result without
decoding:

- The joined image data becomes `Data` with the `FlateDecode` filter, and `FilterParameters` holds the predictor
  parameters (`Predictor 15`, the PNG's samples per pixel as `Colors`, `BitsPerComponent`, and `Columns`), so the image
  dictionary gets `/DecodeParms`.
- Color type 0 and 2: DeviceGray or DeviceRGB at the PNG depth; color type 3: Indexed at the PNG depth with the
  extended palette.
- The transparent ranges become the color key mask: `[v v]` or `[r r g g b b]` for a key, `[a b]` (palette indices)
  for a range of transparent palette entries.

| PNG | Color space | `/Colors` | Mask | PDF version |
| --- | --- | --- | --- | --- |
| Gray, 1 to 8 bits | DeviceGray | 1 | `[v v]` | 1.2, 1.3 with a mask |
| Gray, 16 bits | DeviceGray | 1 | `[v v]` | 1.5 |
| RGB, 8 bits | DeviceRGB | 3 | `[r r g g b b]` | 1.2, 1.3 with a mask |
| RGB, 16 bits | DeviceRGB | 3 | `[r r g g b b]` | 1.5 |
| Palette, 1 to 8 bits | Indexed over DeviceRGB | 1 | `[a b]` (indices) | 1.2, 1.3 with a mask |

The indexed color space is `[/Indexed /DeviceRGB n <palette>]` with n = 2^depth − 1, and each mask is present only
when the PNG has a usable `tRNS` chunk.

**FromPixels(`ReadOnlySpan<byte>` pixels, int width, int height, PdfPixelFormat format)** and
**FromPixels(..., `ReadOnlySpan<byte>` alpha)**: check and arrange with the matching `RawImageEncoder.SplitPixels`
overload; 8-bit DeviceGray for `Gray8`, DeviceRGB otherwise, with the RGBA alpha or the separate alpha as an 8-bit
soft mask (PDF 1.4) unless every pixel is fully opaque.

**AddTo(Func<PdfObject, PdfReference> addObject)** (internal): builds the image dictionary
`<</Type /XObject /Subtype /Image /Width /Height /ColorSpace /BitsPerComponent /Filter>>` (without `/ColorSpace` when
`UsesColorSpaceOfData`, and without `/BitsPerComponent` for `JPXDecode`) plus `/Decode`, `/Mask`, and `/SMaskInData`
when present and `/DecodeParms` from `FilterParameters` (a new dictionary each call over the immutable values); when
there is a soft mask, adds an 8-bit DeviceGray image stream of the same size first and sets `/SMask` to its reference;
then adds the image stream and returns its reference. Each call creates new dictionaries and streams over the shared
data.

#### Error Handling

All checks run in the factories. Malformed image data propagates `PdfFormatException` and unsupported variants
`PdfUnsupportedFeatureException` from the readers, including PNGs that would need their pixels decoded, whose code is
`image.png-alpha`, `image.png-interlaced`, or `image.png-palette-transparency`, TIFF files that would need their pixels
processed (`image.tiff-unsupported`), and JPEG 2000 layouts that cannot be described (`image.jpeg2000-unsupported`); the
messages name the variant and tell the caller to decode it and use `FromPixels`. `ArgumentNullException` is thrown for a
null array, stream, or callback, `ArgumentException` for an unreadable stream (and from `RawImageEncoder` for a wrong
pixel or alpha buffer length or a separate alpha buffer with `Rgba32`), and `ArgumentOutOfRangeException` from
`RawImageEncoder` for a non-positive size or undefined format. Stream read errors (`IOException`) propagate. `AddTo`
propagates whatever the callback throws.

#### Dependencies

- **JpegReader**, **PngReader**, **RawImageEncoder**, **ImageContainerMap** (with its JPEG 2000 and TIFF readers) —
  reading JPEG, PNG, JPEG 2000, and TIFF containers, the container mapping, and arranging and compressing pixel samples.
- **PdfStream**, **PdfDictionary**, **PdfArray**, **PdfName**, **PdfString**, **PdfObject** (Objects subsystem) — the
  image XObjects.
- **PdfException** — the exception types it documents.

#### Callers

- **Applications** — create images and read their properties.
- **The content building code** — calls `AddTo` once per document and image and draws the image by its reference.
