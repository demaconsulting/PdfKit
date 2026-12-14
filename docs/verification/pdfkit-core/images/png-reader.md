### PngReader

#### Verification Approach

The `PngReader` unit is verified with unit tests in `Images/PngReaderTests.cs`. The inputs are PNG files from
`TestSupport/TestPngWriter.cs`, an independent writer with its own bitwise CRC-32, its own Adam7 pass extraction, the
test PNG predictor encoder, and the .NET zlib compressor. The image data the reader is expected to return comes from
the writer's own chunk walk (or directly from the .NET compressor), so it is compared byte for byte. Interlaced files
and files with an alpha channel are real fixtures for the rejected cases, and malformed files are built chunk by
chunk. The reader decodes nothing and has no dependencies to mock.

PdfKit embeds images; it does not decode pixels — decode with an imaging library (for example CanvasNet) and pass raw
pixels. The tests verify this boundary for the reader in two ways:

- The image data the reader returns is compared byte for byte with the PNG's concatenated `IDAT` data, so inflating,
  reversing the row filters, de-interlacing, or splitting alpha would make it differ. This is tested by
  `PngReader_Read_EmbeddableColorTypeAndDepth_ReturnsHeaderAndImageData` and
  `PngReader_Read_SeveralImageDataChunks_JoinsThemUnchanged`.
- PNGs that need pixel access (an alpha channel, Adam7 interlacing, or palette alpha that is partial or in several
  ranges) are rejected with `PdfUnsupportedFeatureException` with the code of the variant and a message that names the
  variant and `FromPixels`, but no imaging library. This is tested by
  `PngReader_Read_PixelDecodingRequired_ThrowsPdfUnsupportedFeatureException`.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- All 11 embeddable combinations of color type and bit depth return their header values and their image data
  unchanged; several `IDAT` chunks are joined in order.
- The reader never inflates, reverses the row filters of, de-interlaces, or splits alpha from PNG data; the image
  data it returns is byte-identical to the PNG's concatenated `IDAT` data.
- Key colors and consecutive transparent palette entries become sample ranges; keys beyond the bit depth and opaque
  palette transparency give none; short palettes are extended with black.
- Alpha channels, interlacing, partial palette alpha, and transparent palette entries in several ranges throw
  `PdfUnsupportedFeatureException` with the code of the variant (`image.png-alpha`, `image.png-interlaced`, or
  `image.png-palette-transparency`) and a message that names the variant and `FromPixels` but not CanvasNet.
- Ancillary chunks, suggested palettes, and data after `IEND` are ignored; an unknown critical chunk is unsupported
  with the code `image.unsupported`.
- Every malformed variant, a CRC mismatch, an invalid zlib header, and an oversized image throw `PdfFormatException`.

#### Test Scenarios

**PngReader_Read_EmbeddableColorTypeAndDepth_ReturnsHeaderAndImageData**: 13 × 11 images of gray at 1, 2, 4, 8, and
16 bits, RGB at 8 and 16 bits, and palette at 1, 2, 4, and 8 bits (full palette), with all five filter types cycled
over the rows, return their header values, samples per pixel, image data exactly as written, and palette (type 3
only). This scenario is tested by `PngReader_Read_EmbeddableColorTypeAndDepth_ReturnsHeaderAndImageData`.

**PngReader_Read_SeveralImageDataChunks_JoinsThemUnchanged**: image data split over three `IDAT` chunks is returned as
the zlib stream that was split. This scenario is tested by `PngReader_Read_SeveralImageDataChunks_JoinsThemUnchanged`.

**PngReader_Read_PixelDecodingRequired_ThrowsPdfUnsupportedFeatureException** (error path): gray-and-alpha and RGBA
images at 8 and 16 bits, interlaced gray, RGB, and palette images, a palette with a half-transparent entry, and a
palette with transparent entries 0 and 2 around an opaque entry 1 each throw `PdfUnsupportedFeatureException` with the
code `image.png-alpha`, `image.png-interlaced`, or `image.png-palette-transparency` according to the variant, and a
message that contains the variant's name and `FromPixels` and does not contain CanvasNet. This scenario is tested by
`PngReader_Read_PixelDecodingRequired_ThrowsPdfUnsupportedFeatureException`.

**PngReader_Read_KeyColor_ReturnsKeyRanges**: a 1-bit and a 16-bit gray key and an 8-bit and a 16-bit RGB key become
the key value as minimum and maximum of each component. This scenario is tested by
`PngReader_Read_KeyColor_ReturnsKeyRanges`.

**PngReader_Read_KeyBeyondBitDepth_ReturnsNoRanges** (boundary): a key of 16 in a 4-bit gray image gives no ranges.
This scenario is tested by `PngReader_Read_KeyBeyondBitDepth_ReturnsNoRanges`.

**PngReader_Read_TransparentPaletteRange_ReturnsIndexRange**: transparent palette entries 1 to 3 between opaque entries
give the index range `[1 3]`. This scenario is tested by `PngReader_Read_TransparentPaletteRange_ReturnsIndexRange`.

**PngReader_Read_OpaquePaletteTransparency_ReturnsNoRanges** (boundary): a transparency chunk whose entries are all
255 gives no ranges. This scenario is tested by `PngReader_Read_OpaquePaletteTransparency_ReturnsNoRanges`.

**PngReader_Read_ShortPalette_ExtendedWithBlack** (boundary): a 4-bit palette image with three entries returns 16
entries, the three written followed by black. This scenario is tested by
`PngReader_Read_ShortPalette_ExtendedWithBlack`.

**PngReader_Read_AncillaryChunksAndSuggestedPalette_Ignored**: `gAMA` and `tEXt` chunks, a suggested palette in an
RGB image, and bytes after `IEND` do not change the image data, and no palette is reported. This scenario is tested
by `PngReader_Read_AncillaryChunksAndSuggestedPalette_Ignored`.

**PngReader_Read_UnknownCriticalChunk_ThrowsPdfUnsupportedFeatureException** (error path): a `ZZZZ` chunk is rejected
naming it. This scenario is tested by `PngReader_Read_UnknownCriticalChunk_ThrowsPdfUnsupportedFeatureException`.

**PngReader_Read_CorruptCrc_ThrowsPdfFormatExceptionAtChunk** (error path): one flipped bit in the image data is
reported as a CRC failure at the offset of the `IDAT` chunk. This scenario is tested by
`PngReader_Read_CorruptCrc_ThrowsPdfFormatExceptionAtChunk`.

**PngReader_Read_InvalidZlibHeader_ThrowsPdfFormatException** (error path): image data with compression method 9, a
64 KiB window, a wrong check value, a preset dictionary, or only one byte is rejected at the offset of the `IDAT`
chunk. This scenario is tested by `PngReader_Read_InvalidZlibHeader_ThrowsPdfFormatException`.

**PngReader_Read_OversizedImage_ThrowsPdfFormatException** (boundary): a 100000 × 100000 16-bit RGB header with three
bytes of image data is rejected for its size. This scenario is tested by
`PngReader_Read_OversizedImage_ThrowsPdfFormatException`.

**PngReader_Read_MalformedData_ThrowsPdfFormatException** (error path): twenty-seven damaged variants (signature,
truncation, chunk length, missing `IEND`, `IHDR` order, repetition, length, zero or oversized width, invalid color
type and depth, undefined compression or interlace, chunk type, `PLTE` in a gray image, of a bad length, too long for
the depth, repeated, or after `IDAT`, palette image without `PLTE`, `tRNS` of a bad length, longer than the palette,
repeated, before `PLTE`, or after `IDAT`, non-consecutive `IDAT`, no `IDAT`, and a non-empty `IEND`) are each
rejected, and the exception's offset is the position of the offending chunk (the start of the data for a bad
signature, and the end of the data when `IEND` is missing). This scenario is tested by
`PngReader_Read_MalformedData_ThrowsPdfFormatException`.

**PngReader_ComputeCrc_EndChunk_MatchesKnownValue**: the CRC-32 of `IEND` is `AE426082`. This scenario is tested by
`PngReader_ComputeCrc_EndChunk_MatchesKnownValue`.
