### PdfImage

#### Verification Approach

The `PdfImage` unit is verified with unit tests in `Images/PdfImageTests.cs`. The inputs are synthetic JPEG marker
streams, PNG files from the independent test PNG writer, and hand-made pixel buffers. The image XObjects are inspected
through the internal `AddTo` hook with a collector standing in for the document. The JPEG reader, PNG decoder, raw
image encoder, and object model are documented dependencies used as they are; nothing is mocked. Samples are inflated
with the .NET zlib decompressor, independent of the library's Flate code.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- JPEG data is embedded unchanged with its size, 8-bit depth, the color space of its component count, and the
  inverting decode array for Adobe CMYK only.
- PNG data keeps its bit depth and samples, palette images become indexed images with a hexadecimal palette.
- Alpha channels, palette alpha, and RGBA alpha become soft masks at the right depth; fully opaque alpha adds none.
- Key colors become color key masks; a key beyond the bit depth adds none.
- Inputs are copied, streams are read from their position, and invalid arguments are rejected.
- Each `AddTo` call adds new objects, soft mask first, and returns the image's reference.

#### Test Scenarios

**PdfImage_FromJpeg_Rgb_EmbedsDataUnchanged**: a 64 × 48 RGB JPEG reports its size, 8 bits, DeviceRGB, and no masks;
its XObject states `/Type /XObject /Subtype /Image`, the size, `/BitsPerComponent 8`, `/ColorSpace /DeviceRGB`, and
`/Filter /DCTDecode`, has no `/Decode`, and holds the JPEG bytes. This scenario is tested by
`PdfImage_FromJpeg_Rgb_EmbedsDataUnchanged`.

**PdfImage_FromJpeg_ComponentCounts_SelectColorSpaceAndDecode**: 1, 3 (with an Adobe marker), and 4 components map
to DeviceGray, DeviceRGB, and DeviceCMYK, and only four components with an Adobe marker get `/Decode [1 0 1 0 1 0 1
0]`. This scenario is tested by `PdfImage_FromJpeg_ComponentCounts_SelectColorSpaceAndDecode`.

**PdfImage_FromJpeg_ArrayChangedAfterwards_ImageUnchanged**: overwriting the caller's array after creation leaves the
image's data unchanged. This scenario is tested by `PdfImage_FromJpeg_ArrayChangedAfterwards_ImageUnchanged`.

**PdfImage_FromJpeg_Stream_ReadsFromPosition**: a JPEG after two leading bytes is read from position 2 and the stream
stays open. This scenario is tested by `PdfImage_FromJpeg_Stream_ReadsFromPosition`.

**PdfImage_FromPng_Stream_ReadsImage**: a PNG in a stream is read. This scenario is tested by
`PdfImage_FromPng_Stream_ReadsImage`.

**PdfImage_Factories_InvalidInputs_ThrowArgumentExceptions** (error path): null arrays and streams throw
`ArgumentNullException` and a closed stream `ArgumentException`. This scenario is tested by
`PdfImage_Factories_InvalidInputs_ThrowArgumentExceptions`.

**PdfImage_Factories_CorruptOrUnsupportedData_ThrowPdfExceptions** (error path): a truncated JPEG and a PNG with a
broken signature throw `PdfFormatException` and a lossless JPEG `PdfUnsupportedFeatureException`. This scenario is
tested by `PdfImage_Factories_CorruptOrUnsupportedData_ThrowPdfExceptions`.

**PdfImage_FromPng_GrayAndRgb_KeepDepthAndSamples**: 1-bit and 16-bit gray and 8-bit and 16-bit RGB PNGs keep their
bit depth and color space, add one object, and their samples equal those written. This scenario is tested by
`PdfImage_FromPng_GrayAndRgb_KeepDepthAndSamples`.

**PdfImage_FromPng_KeyColor_AddsColorKeyMask**: a gray key 9 gives `/Mask [9 9]` and an RGB key gives `/Mask [1 1 2 2
3 3]`, with no soft mask. This scenario is tested by `PdfImage_FromPng_KeyColor_AddsColorKeyMask`.

**PdfImage_FromPng_KeyBeyondBitDepth_AddsNoMask** (boundary): a key of 16 in a 4-bit gray PNG adds no mask. This
scenario is tested by `PdfImage_FromPng_KeyBeyondBitDepth_AddsNoMask`.

**PdfImage_FromPng_Palette_BecomesIndexedImage**: a 2-bit palette PNG with three entries becomes `[/Indexed /DeviceRGB
2 <palette>]` with a hexadecimal palette string, 2 bits per component, and the indices as samples. This scenario is
tested by `PdfImage_FromPng_Palette_BecomesIndexedImage`.

**PdfImage_FromPng_PaletteTransparency_AddsSoftMask**: a 1-bit palette PNG whose entry 0 is transparent gets an 8-bit
DeviceGray soft mask of 0 and 255 per pixel. This scenario is tested by
`PdfImage_FromPng_PaletteTransparency_AddsSoftMask`.

**PdfImage_FromPng_UnusedPaletteTransparency_AddsNoSoftMask** (boundary): a transparent entry no pixel uses adds no
soft mask. This scenario is tested by `PdfImage_FromPng_UnusedPaletteTransparency_AddsNoSoftMask`.

**PdfImage_FromPng_AlphaChannel_AddsSoftMask**: interlaced gray-and-alpha and RGBA PNGs at 8 and 16 bits get a soft
mask at their bit depth, added as object 1 and referenced by the image, with the separated color and alpha samples.
This scenario is tested by `PdfImage_FromPng_AlphaChannel_AddsSoftMask`.

**PdfImage_FromPng_OpaqueAlphaChannel_AddsNoSoftMask** (boundary): an RGBA PNG with alpha 255 everywhere becomes an
RGB image alone. This scenario is tested by `PdfImage_FromPng_OpaqueAlphaChannel_AddsNoSoftMask`.

**PdfImage_FromPixels_Formats_MapToColorSpacesAndSoftMask**: Gray8, Rgb24, and Rgba32 buffers map to DeviceGray,
DeviceRGB, and DeviceRGB with an 8-bit soft mask of the alphas. This scenario is tested by
`PdfImage_FromPixels_Formats_MapToColorSpacesAndSoftMask`.

**PdfImage_FromPixels_InvalidArguments_ThrowArgumentExceptions** (error path): a zero width and a short buffer are
rejected. This scenario is tested by `PdfImage_FromPixels_InvalidArguments_ThrowArgumentExceptions`.

**PdfImage_AddTo_CalledTwice_AddsNewObjectsEachTime**: adding an RGBA image twice adds four distinct objects and
returns references 2 and 4 with equal data. This scenario is tested by
`PdfImage_AddTo_CalledTwice_AddsNewObjectsEachTime`.

**PdfImage_AddTo_NullCallback_ThrowsArgumentNullException** (error path): a null callback is rejected. This scenario
is tested by `PdfImage_AddTo_NullCallback_ThrowsArgumentNullException`.
