## Images

### Verification Approach

The `Images` subsystem is verified with integration tests in `Images/ImagesSubsystemTests.cs`. Each test drives the
subsystem through its interface, the `PdfImage` factories and the image XObjects they add through the internal
`AddTo` hook, with the real units (JpegReader, PngDecoder, and RawImageEncoder); nothing is mocked. A collector
standing in for a document receives the added objects and assigns references; the object model is a documented
dependency used to inspect the image dictionaries.

The inputs are independent of the code under test: JPEG marker streams from `TestSupport/TestJpegBuilder.cs`, PNG
files from `TestSupport/TestPngWriter.cs` (its own bitwise CRC-32, Adam7 pass extraction, and row filters, with the
.NET zlib compressor), and hand-made pixel buffers. Image samples are inflated with the .NET zlib decompressor.

### Test Environment

N/A - standard test environment; every input is generated in memory by the test support classes.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- An Adobe CMYK progressive JPEG becomes a CMYK image with the inverting decode array over the unchanged JPEG bytes.
- Interlaced gray, RGB, and palette PNGs decode to the samples written, at their bit depth and color space.
- PNG alpha channels and palette alpha become soft masks and key colors become color key masks.
- RGBA pixel buffers become RGB images with their alpha as a soft mask.
- Adding an image adds its soft mask first, refers to it, and returns the image's reference.
- Damaged PNG data is malformed and unsupported JPEG variants are unsupported, when the image is created.

### Test Scenarios

**ImagesSubsystem_Jpeg_AdobeCmykProgressive_PassesThroughWithInvertedDecode**: a 120 × 80 progressive four-component
JPEG with an Adobe YCCK marker reports DeviceCMYK and its size, and its XObject has `/Filter /DCTDecode`, `/Decode [1 0
1 0 1 0 1 0]`, and the original bytes. This scenario is tested by
`ImagesSubsystem_Jpeg_AdobeCmykProgressive_PassesThroughWithInvertedDecode`.

**ImagesSubsystem_Png_InterlacedColorTypes_DecodeToMatchingSamples**: interlaced 11 × 9 PNGs (4-bit gray, 16-bit RGB,
and 8-bit palette) report their color space and bit depth, and their XObject samples equal the samples written. This
scenario is tested by `ImagesSubsystem_Png_InterlacedColorTypes_DecodeToMatchingSamples`.

**ImagesSubsystem_Transparency_AlphaKeyAndPalette_BecomeMasks**: a gray-and-alpha PNG gets a soft mask with alphas 0
and 255, an RGB PNG with a key color gets `/Mask [1 1 2 2 3 3]` and no soft mask, and a palette PNG with palette alpha
gets a soft mask with alphas 64 and 255. This scenario is tested by
`ImagesSubsystem_Transparency_AlphaKeyAndPalette_BecomeMasks`.

**ImagesSubsystem_Pixels_Rgba_SplitIntoImageAndSoftMask**: a 2 × 2 RGBA buffer becomes an RGB image with the four
colors and a soft mask with the four alphas. This scenario is tested by
`ImagesSubsystem_Pixels_Rgba_SplitIntoImageAndSoftMask`.

**ImagesSubsystem_ImageXObject_WithSoftMask_AddsMaskThenImage**: adding a gray-and-alpha PNG adds a DeviceGray soft
mask image as object 1 and the image XObject as object 2, whose `/SMask` refers to object 1, and returns the reference
to object 2. This scenario is tested by `ImagesSubsystem_ImageXObject_WithSoftMask_AddsMaskThenImage`.

**ImagesSubsystem_InvalidInput_CorruptAndUnsupported_Rejected** (error path): a PNG with a damaged CRC and a truncated
PNG throw `PdfFormatException`; an arithmetic-coded JPEG and a 12-bit JPEG throw `PdfUnsupportedFeatureException`. This
scenario is tested by `ImagesSubsystem_InvalidInput_CorruptAndUnsupported_Rejected`.
