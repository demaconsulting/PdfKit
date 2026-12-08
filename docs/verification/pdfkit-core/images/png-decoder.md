### PngDecoder

#### Verification Approach

The `PngDecoder` unit is verified with unit tests in `Images/PngDecoderTests.cs`. The inputs are PNG files from
`TestSupport/TestPngWriter.cs`, an independent writer with its own bitwise CRC-32, its own Adam7 pass extraction,
the test PNG predictor encoder, and the .NET zlib compressor, so the decoded samples are compared byte for byte with
the samples written. Malformed files are built chunk by chunk. The Flate decoder and the PNG predictor code are
documented dependencies used as they are; nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- All 15 valid combinations of color type and bit depth decode to the samples written, interlaced and not.
- Each of the five row filter types is reversed.
- Interlaced images smaller than the Adam7 block decode.
- Palettes and transparency chunks are returned; several `IDAT` chunks are joined; ancillary chunks, suggested
  palettes, and data after `IEND` are ignored.
- An unknown critical chunk throws `PdfUnsupportedFeatureException`; every malformed variant, a CRC mismatch, and an
  oversized image throw `PdfFormatException`.

#### Test Scenarios

**PngDecoder_Decode_EveryColorTypeAndDepth_ReturnsWrittenSamples**: 13 × 11 images of gray at 1, 2, 4, 8, and 16
bits, RGB, gray with alpha, and RGB with alpha at 8 and 16 bits, and palette at 1, 2, 4, and 8 bits (full palette),
each interlaced and not (30 cases, all five filter types cycled over the rows), decode to the header values and the
exact samples. This scenario is tested by `PngDecoder_Decode_EveryColorTypeAndDepth_ReturnsWrittenSamples`.

**PngDecoder_Decode_EachFilterType_ReturnsWrittenSamples**: a 9 × 7 RGB image whose rows all use one filter type
decodes for each of None, Sub, Up, Average, and Paeth. This scenario is tested by
`PngDecoder_Decode_EachFilterType_ReturnsWrittenSamples`.

**PngDecoder_Decode_TinyInterlacedImage_ReturnsWrittenSamples** (boundary): interlaced 2-bit gray images of 1 × 1,
2 × 2, 3 × 1, 1 × 5, and 5 × 3 pixels, with empty passes, decode. This scenario is tested by
`PngDecoder_Decode_TinyInterlacedImage_ReturnsWrittenSamples`.

**PngDecoder_Decode_PaletteWithTransparency_ReturnsPaletteAndAlpha**: a 4-bit palette image with five entries and
alpha for three returns its samples, palette, and transparency. This scenario is tested by
`PngDecoder_Decode_PaletteWithTransparency_ReturnsPaletteAndAlpha`.

**PngDecoder_Decode_KeyColor_ReturnsTransparency**: gray and RGB key color chunks are returned as written. This
scenario is tested by `PngDecoder_Decode_KeyColor_ReturnsTransparency`.

**PngDecoder_Decode_SeveralImageDataChunks_JoinsThem**: image data split over five `IDAT` chunks decodes. This
scenario is tested by `PngDecoder_Decode_SeveralImageDataChunks_JoinsThem`.

**PngDecoder_Decode_AncillaryChunksAndSuggestedPalette_Ignored**: `gAMA` and `tEXt` chunks, a suggested palette in an
RGB image, and bytes after `IEND` do not change the samples, and no palette is reported. This scenario is tested by
`PngDecoder_Decode_AncillaryChunksAndSuggestedPalette_Ignored`.

**PngDecoder_Decode_UnknownCriticalChunk_ThrowsPdfUnsupportedFeatureException** (error path): a `ZZZZ` chunk is
rejected naming it. This scenario is tested by
`PngDecoder_Decode_UnknownCriticalChunk_ThrowsPdfUnsupportedFeatureException`.

**PngDecoder_Decode_CorruptCrc_ThrowsPdfFormatExceptionAtChunk** (error path): one flipped bit in the image data is
reported as a CRC failure at the offset of the `IDAT` chunk. This scenario is tested by
`PngDecoder_Decode_CorruptCrc_ThrowsPdfFormatExceptionAtChunk`.

**PngDecoder_Decode_OversizedImage_ThrowsPdfFormatException** (boundary): a 100000 × 100000 16-bit RGBA header with
three bytes of image data is rejected for its size. This scenario is tested by
`PngDecoder_Decode_OversizedImage_ThrowsPdfFormatException`.

**PngDecoder_Decode_MalformedData_ThrowsPdfFormatException** (error path): twenty-nine damaged variants (signature,
truncation, chunk length, missing `IEND`, `IHDR` order, repetition, length, zero or oversized width, invalid color
type and depth, undefined compression or interlace, chunk type, `PLTE` in a gray image, of a bad length, too long for
the depth, repeated, or after `IDAT`, palette image without `PLTE`, `tRNS` of a bad length, with an alpha channel,
before `PLTE`, or after `IDAT`, non-consecutive `IDAT`, no `IDAT`, short or long image data, an unknown row filter,
and a palette index beyond the palette) are each rejected. This scenario is tested by
`PngDecoder_Decode_MalformedData_ThrowsPdfFormatException`.

**PngDecoder_ComputeCrc_EndChunk_MatchesKnownValue**: the CRC-32 of `IEND` is `AE426082`. This scenario is tested by
`PngDecoder_ComputeCrc_EndChunk_MatchesKnownValue`.
