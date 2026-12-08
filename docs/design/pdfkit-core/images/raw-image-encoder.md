### RawImageEncoder

![Images Structure](ImagesView.svg)

#### Purpose

The `RawImageEncoder` unit prepares uncompressed samples for an image XObject. Its single responsibility is to check
raw pixel buffers, to separate interleaved alpha from color (for raw RGBA buffers and PNG images with an alpha
channel), and to compress samples for the `FlateDecode` filter.

Source file: `src/DemaConsulting.PdfKit.Core/Images/RawImageEncoder.cs`.

#### Data Model

- **SeparatedSamples** (internal record struct): `Color` (the color components of every pixel) and `Alpha` (the alpha
  of every pixel, or null when every pixel is fully opaque or there is no alpha). Both arrays are new and owned by the
  receiver.

The encoder is a stateless static class.

#### Key Methods

**GetBytesPerPixel(PdfPixelFormat format)**: 1, 3, or 4.

**SplitPixels(ReadOnlySpan<byte> pixels, int width, int height, PdfPixelFormat format)**: checks that width and height
are positive and the buffer length equals width × height × bytes per pixel (computed in `Int128`), then returns a copy
of gray or RGB buffers, or splits an RGBA buffer with `SplitAlpha` (3 color channels, 1 byte each).

**SplitAlpha(ReadOnlySpan<byte> samples, long pixelCount, int colorChannels, int bytesPerComponent)**: requires the
sample length to be pixel count × (color channels + 1) × bytes per component; copies each pixel's color bytes and alpha
bytes into separate arrays; returns null alpha when `IsOpaque` holds.

**IsOpaque(ReadOnlySpan<byte> alpha)**: true when every byte is `0xFF`, which is full opacity for both 8-bit (255) and
16-bit (65535) alpha.

**Compress(ReadOnlySpan<byte> samples)**: `FlateFilter.Encode`, a zlib stream.

#### Error Handling

`SplitPixels` throws `ArgumentOutOfRangeException` for a non-positive width or height or an undefined format, and
`ArgumentException` (parameter `pixels`) for a wrong buffer length. `SplitAlpha` throws `ArgumentException` for a
sample length that does not match; `PdfImage` always passes matching lengths.

#### Dependencies

- **FlateFilter** (Filters subsystem) — compresses samples.
- **PdfImage** — the `PdfPixelFormat` type of the buffers it checks.

#### Callers

- **PdfImage** — checks and splits pixel buffers, splits PNG alpha channels, detects opaque palette alpha, and
  compresses every image and soft mask.
