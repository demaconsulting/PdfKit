### RawImageEncoder

#### Verification Approach

The `RawImageEncoder` unit is verified with unit tests in `Images/RawImageEncoderTests.cs`. The inputs are small
hand-made pixel and alpha buffers whose expected color and alpha samples are written out in each test. Compressed
output is checked with the .NET zlib decompressor, independent of the library's Flate code. The Flate encoder is a
documented dependency used as it is; nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Gray and RGB buffers are copied with no alpha; RGBA buffers are split; separate alpha buffers are copied; fully
  opaque alpha is dropped.
- Invalid dimensions, formats, pixel and alpha lengths, and a separate alpha buffer with RGBA are rejected with the
  documented argument exceptions naming the wrong argument.
- Compressed samples are a zlib stream of the input.

#### Test Scenarios

**RawImageEncoder_SplitPixels_GrayAndRgb_ReturnsCopyWithoutAlpha**: 2 × 2 Gray8 and Rgb24 buffers are returned as
equal but separate arrays with no alpha. This scenario is tested by
`RawImageEncoder_SplitPixels_GrayAndRgb_ReturnsCopyWithoutAlpha`.

**RawImageEncoder_SplitPixels_Rgba_SplitsColorAndAlpha**: two RGBA pixels with alphas 255 and 128 split into six color
bytes and two alphas. This scenario is tested by `RawImageEncoder_SplitPixels_Rgba_SplitsColorAndAlpha`.

**RawImageEncoder_SplitPixels_OpaqueRgba_ReturnsNoAlpha** (boundary): two opaque RGBA pixels give no alpha. This
scenario is tested by `RawImageEncoder_SplitPixels_OpaqueRgba_ReturnsNoAlpha`.

**RawImageEncoder_SplitPixels_InvalidArguments_ThrowsArgumentOutOfRangeException** (error path): a zero width, a
negative height, and an undefined format are rejected. This scenario is tested by
`RawImageEncoder_SplitPixels_InvalidArguments_ThrowsArgumentOutOfRangeException`.

**RawImageEncoder_SplitPixels_WrongLength_ThrowsArgumentException** (error path): 17 bytes for 3 × 2 RGB pixels are
rejected naming the `pixels` parameter. This scenario is tested by
`RawImageEncoder_SplitPixels_WrongLength_ThrowsArgumentException`.

**RawImageEncoder_SplitPixels_SeparateAlpha_ReturnsColorAndAlphaCopies**: two RGB pixels with alphas 0 and 128 are
returned as equal but separate color and alpha arrays. This scenario is tested by
`RawImageEncoder_SplitPixels_SeparateAlpha_ReturnsColorAndAlphaCopies`.

**RawImageEncoder_SplitPixels_SeparateOpaqueAlpha_ReturnsNoAlpha** (boundary): two gray pixels with all-255 alpha
give no alpha. This scenario is tested by `RawImageEncoder_SplitPixels_SeparateOpaqueAlpha_ReturnsNoAlpha`.

**RawImageEncoder_SplitPixels_SeparateAlphaWrongLength_ThrowsArgumentException** (error path): 5 alpha bytes for 3 × 2
pixels are rejected naming the `alpha` parameter. This scenario is tested by
`RawImageEncoder_SplitPixels_SeparateAlphaWrongLength_ThrowsArgumentException`.

**RawImageEncoder_SplitPixels_SeparateAlphaWithRgba_ThrowsArgumentException** (error path): a separate alpha buffer
with an RGBA buffer is rejected naming the `format` parameter. This scenario is tested by
`RawImageEncoder_SplitPixels_SeparateAlphaWithRgba_ThrowsArgumentException`.

**RawImageEncoder_IsOpaque_Values_DetectsTransparency** (boundary): no alpha and all-255 alpha are opaque; a single
254 is not. This scenario is tested by `RawImageEncoder_IsOpaque_Values_DetectsTransparency`.

**RawImageEncoder_Compress_Samples_ProducesZlibStream**: 1000 repetitive bytes compress to a smaller zlib stream that
the .NET decompressor restores. This scenario is tested by `RawImageEncoder_Compress_Samples_ProducesZlibStream`.

**RawImageEncoder_GetBytesPerPixel_EachFormat_ReturnsSize**: the formats have 1, 3, and 4 bytes per pixel. This
scenario is tested by `RawImageEncoder_GetBytesPerPixel_EachFormat_ReturnsSize`.
