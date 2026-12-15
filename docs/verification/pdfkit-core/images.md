## Images

### Verification Approach

The `Images` subsystem is verified with integration tests in `Images/ImagesSubsystemTests.cs`. Each test drives the
subsystem through its interface, the `PdfImage` factories and the image XObjects they add through the internal
`AddTo` hook, with the real units (JpegReader, PngReader, and RawImageEncoder); nothing is mocked. A collector
standing in for a document receives the added objects and assigns references; the object model is a documented
dependency used to inspect the image dictionaries.

The inputs are independent of the code under test: JPEG marker streams from `TestSupport/TestJpegBuilder.cs`, PNG
files from `TestSupport/TestPngWriter.cs` (its own bitwise CRC-32, Adam7 pass extraction, and row filters, with the
.NET zlib compressor), and hand-made pixel and alpha buffers. The PNG image data expected to be embedded comes from
the writer's own chunk walk, and pixel samples are inflated with the .NET zlib decompressor.

PdfKit embeds images; it does not decode pixels — decode with an imaging library (for example CanvasNet) and pass raw
pixels. The tests verify this boundary in two ways:

- The image data embedded for a PNG is compared byte for byte with the PNG's concatenated `IDAT` data, read by the
  test writer's own chunk walk, so inflating, reversing the row filters, de-interlacing, or splitting alpha anywhere
  in the subsystem would make it differ. This is tested by
  `ImagesSubsystem_Png_ColorTypesAndDepths_EmbedImageDataWithPredictorParameters`.
- PNGs that need pixel access (an alpha channel, Adam7 interlacing, or partially transparent palette entries) are
  rejected with `PdfUnsupportedFeatureException` with the code of the variant and a message that names the variant and
  `FromPixels` but not CanvasNet. This is tested by
  `ImagesSubsystem_Png_PixelDecodingRequired_ThrowsUnsupportedWithGuidance`.

Only the tests inflate image data, to check samples; no Images unit does.

### Test Environment

N/A - standard test environment; every input is generated in memory by the test support classes.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- An Adobe CMYK progressive JPEG becomes a CMYK image with the inverting decode array over the unchanged JPEG bytes.
- Gray, RGB, and palette PNGs embed their joined image data unchanged with `/FlateDecode` and the PNG predictor decode
  parameters, at their bit depth and color space.
- PNGs with an alpha channel, interlacing, or partial palette alpha are rejected as unsupported with guidance to decode
  them and pass the pixels.
- No Images unit inflates, reverses the row filters of, de-interlaces, or splits alpha from PNG data; PNG image data
  is embedded byte for byte, identical to the PNG's concatenated `IDAT` data.
- PNG key colors and transparent palette ranges become color key masks; RGBA and separate alpha become soft masks.
- Adding an image adds its soft mask first, refers to it, and returns the image's reference.
- Damaged PNG data is malformed and unsupported JPEG variants are unsupported, when the image is created.
- An image created from a PNG or JPEG file and exported again has compressed data identical to the file's, with the same
  `IHDR`, `PLTE`, and `tRNS` values.
- An image created from JPEG 2000 data or a CCITT TIFF file and exported again has compressed data identical to the
  file's.

### Test Scenarios

**ImagesSubsystem_Jpeg_AdobeCmykProgressive_PassesThroughWithInvertedDecode**: a 120 × 80 progressive four-component
JPEG with an Adobe YCCK marker reports DeviceCMYK and its size, and its XObject has `/Filter /DCTDecode`, `/Decode [1 0
1 0 1 0 1 0]`, and the original bytes. This scenario is tested by
`ImagesSubsystem_Jpeg_AdobeCmykProgressive_PassesThroughWithInvertedDecode`.

**ImagesSubsystem_Png_ColorTypesAndDepths_EmbedImageDataWithPredictorParameters**: 11 × 9 PNGs (4-bit gray, 16-bit RGB,
and 8-bit palette) with their image data in two chunks report their color space and bit depth, and their XObject holds
the joined image data with `/FlateDecode` and
`/DecodeParms <</Predictor 15 /Colors c /BitsPerComponent d /Columns 11>>`. This scenario is tested by
`ImagesSubsystem_Png_ColorTypesAndDepths_EmbedImageDataWithPredictorParameters`.

**ImagesSubsystem_Png_PixelDecodingRequired_ThrowsUnsupportedWithGuidance** (error path): a gray-and-alpha PNG, an
interlaced RGB PNG, and a palette PNG with a half-transparent entry each throw `PdfUnsupportedFeatureException` with
the code `image.png-alpha`, `image.png-interlaced`, or `image.png-palette-transparency` respectively, whose message
names `FromPixels` and not CanvasNet. This scenario is tested by
`ImagesSubsystem_Png_PixelDecodingRequired_ThrowsUnsupportedWithGuidance`.

**ImagesSubsystem_Transparency_KeyPaletteAndAlpha_BecomeMasks**: an RGB PNG with a key color gets `/Mask [1 1 2 2 3
3]`, a palette PNG whose entry 1 is transparent gets `/Mask [1 1]`, neither gets a soft mask, and a gray pixel buffer
with a separate alpha buffer gets a soft mask with alphas 0 and 255. This scenario is tested by
`ImagesSubsystem_Transparency_KeyPaletteAndAlpha_BecomeMasks`.

**ImagesSubsystem_Pixels_Rgba_SplitIntoImageAndSoftMask**: a 2 × 2 RGBA buffer becomes an RGB image with the four
colors and a soft mask with the four alphas. This scenario is tested by
`ImagesSubsystem_Pixels_Rgba_SplitIntoImageAndSoftMask`.

**ImagesSubsystem_Pixels_SeparateAlpha_BecomesSoftMask**: a 2 × 2 RGB buffer with a separate alpha buffer becomes an
RGB image with the four colors and a soft mask with the four alphas. This scenario is tested by
`ImagesSubsystem_Pixels_SeparateAlpha_BecomesSoftMask`.

**ImagesSubsystem_ImageXObject_WithSoftMask_AddsMaskThenImage**: adding a translucent RGBA pixel image adds a
DeviceGray soft mask image as object 1 and the image XObject as object 2, whose `/SMask` refers to object 1, and
returns the reference to object 2. This scenario is tested by
`ImagesSubsystem_ImageXObject_WithSoftMask_AddsMaskThenImage`.

**ImagesSubsystem_InvalidInput_CorruptAndUnsupported_Rejected** (error path): a PNG with a damaged CRC, a truncated
PNG, and a PNG whose image data is not a zlib stream throw `PdfFormatException`; an arithmetic-coded JPEG and a 12-bit
JPEG throw `PdfUnsupportedFeatureException`. This scenario is tested by
`ImagesSubsystem_InvalidInput_CorruptAndUnsupported_Rejected`.

**ImagesSubsystem_ContainerMapping_PngAndJpeg_RoundTripThroughExport**: a PNG with a palette and a transparent index, a
16-bit RGB PNG, and a JPEG are created, drawn on a page, saved, opened, and extracted again, and exported. The exported
PNG files have the same `IHDR` and `PLTE` values and `tRNS` as the originals and an `IDAT` payload byte-identical to the
originals'; the JPEG is the original file. This scenario is tested by
`ImagesSubsystem_ContainerMapping_PngAndJpeg_RoundTripThroughExport`.

**ImagesSubsystem_ContainerMapping_Jpeg2000TiffAndCmykJpeg_RoundTripThroughExport**: a JP2 file with an alpha channel, a
raw codestream, a Group 4 TIFF (black is zero), a two-dimensional Group 3 TIFF with fill bits, a one-dimensional Group 3
TIFF with two strips, and an Adobe YCCK JPEG are created, drawn, saved, opened, extracted, and exported. The JPEG 2000
files and the JPEG are the original files; each TIFF has one strip identical to the original strip (the two strips
joined) and the original compression, options, and photometric interpretation, and a resolution from the drawn size.
This scenario is tested by `ImagesSubsystem_ContainerMapping_Jpeg2000TiffAndCmykJpeg_RoundTripThroughExport`.
