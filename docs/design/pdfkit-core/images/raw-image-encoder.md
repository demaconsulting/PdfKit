### RawImageEncoder

![Images Structure](ImagesView.svg)

#### Purpose

The `RawImageEncoder` unit prepares raw 8-bit pixel buffers for an image XObject. Its single responsibility is to
check pixel and alpha buffers, to arrange color and alpha into separate arrays (moving the alpha of an RGBA buffer out
of the interleaved pixels, or copying a separate alpha buffer), and to compress samples for the `FlateDecode` filter.
It only arranges bytes: the pixels were decoded or rendered by the caller, for example with an imaging library such as
CanvasNet.

Source file: `src/DemaConsulting.PdfKit.Core/Images/RawImageEncoder.cs`.

#### Data Model

- **SeparatedSamples** (internal record struct): `Color` (the 8-bit color components of every pixel) and `Alpha` (the
  8-bit alpha of every pixel, or null when every pixel is fully opaque or there is no alpha). Both arrays are new and
  owned by the receiver.

The encoder is a stateless static class.

#### Key Methods

**GetBytesPerPixel(PdfPixelFormat format)**: 1, 3, or 4.

**SplitPixels(`ReadOnlySpan<byte>` pixels, int width, int height, PdfPixelFormat format)**: checks that width and height
are positive and the buffer length equals width × height × bytes per pixel (computed in `Int128`), then returns a copy
of gray or RGB buffers, or splits an RGBA buffer with the private `SplitAlpha`, which copies each pixel's three color
bytes and its alpha byte into separate arrays and returns null alpha when `IsOpaque` holds.

**SplitPixels(`ReadOnlySpan<byte>` pixels, int width, int height, PdfPixelFormat format, `ReadOnlySpan<byte>` alpha)**:
performs the same checks on the pixels, then rejects `Rgba32` (which already carries alpha) and an alpha length other
than width × height, and returns copies of the pixels and the alpha (null alpha when `IsOpaque` holds).

**IsOpaque(`ReadOnlySpan<byte>` alpha)**: true when every byte is 255.

**Compress(`ReadOnlySpan<byte>` samples)**: `FlateFilter.Encode`, a zlib stream.

#### Error Handling

`SplitPixels` throws `ArgumentOutOfRangeException` for a non-positive width or height or an undefined format, and
`ArgumentException` for a wrong pixel buffer length (parameter `pixels`), a separate alpha buffer with `Rgba32`
(parameter `format`), or a wrong alpha buffer length (parameter `alpha`). The checks run before any data is copied.

#### Dependencies

- **FlateFilter** (Filters subsystem) — compresses samples.
- **PdfImage** — the `PdfPixelFormat` type of the buffers it checks.

#### Callers

- **PdfImage** — checks and splits pixel and alpha buffers, and compresses the samples of every pixel image and soft
  mask.
