### PdfImage

#### Verification Approach

The `PdfImage` unit is verified with unit tests in `Images/PdfImageTests.cs`. The inputs are synthetic JPEG marker
streams, PNG files from the independent test PNG writer, and hand-made pixel and alpha buffers. The image XObjects are
inspected through the internal `AddTo` hook with a collector standing in for the document. The JPEG reader, PNG
reader, raw image encoder, and object model are documented dependencies used as they are; nothing is mocked. The PNG
image data expected to be embedded comes from the writer's own chunk walk, and pixel samples are inflated with the
.NET zlib decompressor, independent of the library's Flate code.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- JPEG data is embedded unchanged with its size, 8-bit depth, the color space of its component count, the
  inverting decode array for Adobe CMYK only, and the color transform of an Adobe marker.
- JPEG 2000 data is embedded unchanged, without a bit depth, without a color space when the data states its own, and
  with `/SMaskInData` for a declared alpha channel.
- A single-page CCITT TIFF is embedded as a 1-bit DeviceGray image over the unchanged strips with the decode parameters
  of its tags, in both byte orders.
- PNG image data is embedded unchanged at its bit depth with the PNG predictor decode parameters; palette images
  become indexed images with a hexadecimal palette extended to every index.
- PNGs that would need their pixels decoded are rejected as unsupported with the code of the variant, naming the
  variant and `FromPixels`.
- RGBA alpha and separate alpha become 8-bit soft masks; fully opaque alpha adds none.
- Key colors and transparent palette entries become color key masks; a key beyond the bit depth and opaque palette
  transparency add none.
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

**PdfImage_FromJpeg_AdobeTransform_StatesColorTransform**: seven combinations of component count and Adobe transform
byte: three or four components with the marker get `/DecodeParms << /ColorTransform 0 or 1 >>` (1 for a non-zero
transform byte), and a JPEG without the marker or with one component gets no decode parameters. This scenario is tested
by `PdfImage_FromJpeg_AdobeTransform_StatesColorTransform`.

**PdfImage_FromJpeg2000_ColorSpecification_OmitsColorSpaceAndDepth**: a 12-bit JP2 file with an sRGB specification
reports its size, depth, and DeviceRGB, and its XObject has `/Filter /JPXDecode`, no `/ColorSpace`, no
`/BitsPerComponent`, no `/SMaskInData`, no decode parameters, and the file's bytes; a JP2 file without a color
specification and a raw codestream state `/ColorSpace` and no depth; a four-component file is DeviceCMYK. This scenario
is tested by `PdfImage_FromJpeg2000_ColorSpecification_OmitsColorSpaceAndDepth`.

**PdfImage_FromJpeg2000_AlphaChannel_StatesSMaskInData**: an opacity channel gives `/SMaskInData 1` and a premultiplied
opacity channel `/SMaskInData 2`, with `HasAlpha` true, DeviceRGB, and no `/SMask`. This scenario is tested by
`PdfImage_FromJpeg2000_AlphaChannel_StatesSMaskInData`.

**PdfImage_FromJpeg2000_StreamAndInvalidData_ReadOrThrow** (error path): a stream is read from its position; garbage
throws `PdfFormatException`; a two-component codestream throws `PdfUnsupportedFeatureException` with
`image.jpeg2000-unsupported`; a null stream throws `ArgumentNullException`. This scenario is tested by
`PdfImage_FromJpeg2000_StreamAndInvalidData_ReadOrThrow`.

**PdfImage_FromTiff_Ccitt_StatesDecodeParameters**: Group 4 files in both byte orders become 1-bit DeviceGray images
over the unchanged strip with `/DecodeParms << /K -1 /Columns /Rows /EndOfBlock false >>`, photometric interpretation 1
adds `/BlackIs1 true`, and a two-dimensional Group 3 file with fill bits has
`/K 4 /EndOfLine true /EncodedByteAlign true`. This scenario is tested by
`PdfImage_FromTiff_Ccitt_StatesDecodeParameters`.

**PdfImage_FromTiff_StreamAndInvalidData_ReadOrThrow** (error path): a stream is read from its position; garbage throws
`PdfFormatException`; PackBits compression throws `PdfUnsupportedFeatureException` with `image.tiff-unsupported`; a null
stream throws `ArgumentNullException`. This scenario is tested by `PdfImage_FromTiff_StreamAndInvalidData_ReadOrThrow`.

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
broken signature throw `PdfFormatException`, and a lossless JPEG and an RGBA PNG `PdfUnsupportedFeatureException`.
This scenario is tested by `PdfImage_Factories_CorruptOrUnsupportedData_ThrowPdfExceptions`.

**PdfImage_FromPng_GrayAndRgb_EmbedImageDataWithDecodeParms**: 1-bit and 16-bit gray and 8-bit and 16-bit RGB PNGs
keep their bit depth and color space, add one object, hold the PNG image data unchanged with `/FlateDecode`, and have
`/DecodeParms` with `/Predictor 15`, their samples per pixel, bit depth, and width. This scenario is tested by
`PdfImage_FromPng_GrayAndRgb_EmbedImageDataWithDecodeParms`.

**PdfImage_FromPng_KeyColor_AddsColorKeyMask**: a gray key 9 gives `/Mask [9 9]` and an RGB key gives `/Mask [1 1 2 2
3 3]`, with no soft mask. This scenario is tested by `PdfImage_FromPng_KeyColor_AddsColorKeyMask`.

**PdfImage_FromPng_KeyBeyondBitDepth_AddsNoMask** (boundary): a key of 16 in a 4-bit gray PNG adds no mask. This
scenario is tested by `PdfImage_FromPng_KeyBeyondBitDepth_AddsNoMask`.

**PdfImage_FromPng_Palette_BecomesIndexedImage**: a 2-bit palette PNG with three entries becomes `[/Indexed /DeviceRGB
3 <palette>]` with the hexadecimal palette extended by one black entry, 2 bits per component, the PNG image data, and
`/DecodeParms` with one color at 2 bits. This scenario is tested by `PdfImage_FromPng_Palette_BecomesIndexedImage`.

**PdfImage_FromPng_TransparentPaletteEntries_AddsIndexMask**: a 1-bit palette PNG whose entry 0 is transparent gets
`/Mask [0 0]` and no soft mask. This scenario is tested by `PdfImage_FromPng_TransparentPaletteEntries_AddsIndexMask`.

**PdfImage_FromPng_OpaquePaletteTransparency_AddsNoMask** (boundary): palette transparency whose entries are all
opaque adds no mask. This scenario is tested by `PdfImage_FromPng_OpaquePaletteTransparency_AddsNoMask`.

**PdfImage_FromPng_PixelDecodingRequired_ThrowsPdfUnsupportedFeatureException** (error path): an RGBA PNG, an
interlaced gray PNG, and a palette PNG with a half-transparent entry throw `PdfUnsupportedFeatureException` with the
codes `image.png-alpha`, `image.png-interlaced`, and `image.png-palette-transparency`, each message naming its variant
and `PdfImage.FromPixels` and not CanvasNet. This scenario is tested
by `PdfImage_FromPng_PixelDecodingRequired_ThrowsPdfUnsupportedFeatureException`.

**PdfImage_FromPng_AcceptedColorTypesAndDepths_Embedded**: PNGs of gray at 1, 2, 4, 8, and 16 bits, RGB at 8 and 16
bits, and palette at 1, 2, 4, and 8 bits are embedded with their size and bit depth. This scenario is tested by
`PdfImage_FromPng_AcceptedColorTypesAndDepths_Embedded`.

**PdfImage_FromPixels_Formats_MapToColorSpacesAndSoftMask**: Gray8, Rgb24, and Rgba32 buffers map to DeviceGray,
DeviceRGB, and DeviceRGB with an 8-bit soft mask of the alphas. This scenario is tested by
`PdfImage_FromPixels_Formats_MapToColorSpacesAndSoftMask`.

**PdfImage_FromPixels_SeparateAlpha_AddsSoftMask**: two RGB pixels with alphas 0 and 200 become an RGB image whose
8-bit DeviceGray soft mask, added as object 1 and referenced by the image, holds the alphas. This scenario is tested
by `PdfImage_FromPixels_SeparateAlpha_AddsSoftMask`.

**PdfImage_FromPixels_OpaqueSeparateAlpha_AddsNoSoftMask** (boundary): a gray buffer with all-255 alpha becomes a gray
image alone. This scenario is tested by `PdfImage_FromPixels_OpaqueSeparateAlpha_AddsNoSoftMask`.

**PdfImage_FromPixels_SeparateAlphaInvalid_ThrowArgumentExceptions** (error path): a short alpha buffer is rejected
naming `alpha`, and an RGBA buffer with a separate alpha buffer naming `format`. This scenario is tested by
`PdfImage_FromPixels_SeparateAlphaInvalid_ThrowArgumentExceptions`.

**PdfImage_FromPixels_InvalidArguments_ThrowArgumentExceptions** (error path): a zero, negative, or `int.MinValue` width
or height is rejected with `ArgumentOutOfRangeException`, and a short buffer with `ArgumentException`. This scenario is
tested by `PdfImage_FromPixels_InvalidArguments_ThrowArgumentExceptions`.

**PdfImage_AddTo_CalledTwice_AddsNewObjectsEachTime**: adding an RGBA image twice adds four distinct objects and
returns references 2 and 4 with equal data. This scenario is tested by
`PdfImage_AddTo_CalledTwice_AddsNewObjectsEachTime`.

**PdfImage_AddTo_NullCallback_ThrowsArgumentNullException** (error path): a null callback is rejected. This scenario
is tested by `PdfImage_AddTo_NullCallback_ThrowsArgumentNullException`.
