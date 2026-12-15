### ImageContainerMap

#### Verification Approach

The `ImageContainerMap` unit is verified with unit tests in `Images/ImageContainerMapTests.cs`,
`Images/PngWriterTests.cs`, and `Images/TiffWriterTests.cs`. The mapping functions are pure and are checked with the
values of the mapping table of the design document written out in each test. The files the writers produce are read
back with independent code: `PngReader` (which checks the signature, every CRC-32, and the chunk order), the chunk walk
and CRC-32 of `TestSupport/TestPngWriter.cs`, and the minimal TIFF directory reader `TestSupport/TestTiffReader.cs`. The
compressed data in the files is compared byte for byte with the input, so a writer that touched the data would fail.
Nothing is mocked; `PngReader` is a documented dependency used as it is.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Only the PNG color types and depths of the subset are accepted; the samples per pixel and image color space are right.
- A color key becomes `tRNS` data as specified, a key beyond the bit depth needs no chunk, and ranges PNG cannot express
  are refused.
- A written PNG has its chunks in the order IHDR, iCCP, PLTE, tRNS, IDAT, IEND with correct CRCs, at most 2^depth
  palette entries, and the image data unchanged in chunks of at most 64 KiB.
- A written TIFF is little-endian with one directory in ascending tag order and one strip holding the data unchanged.
- The CCITT mapping gives the compression, `T4Options`, and photometric interpretation of the table, in both directions,
  and refuses Group 4 data with byte-aligned rows and Group 3 data without end-of-line codes.

#### Test Scenarios

**ImageContainerMap_IsPngBitDepth_ColorTypeAndDepth_OnlyTheSubset**: the combinations of color type and depth of the
subset are accepted; others, including color types 4 and 6, are not. This scenario is tested by
`ImageContainerMap_IsPngBitDepth_ColorTypeAndDepth_OnlyTheSubset`.

**ImageContainerMap_PngColorTypes_ColorsAndColorSpace**: gray, RGB, and palette have 1, 3, and 1 samples per pixel and
the device gray, device RGB, and indexed color spaces. This scenario is tested by
`ImageContainerMap_PngColorTypes_ColorsAndColorSpace`.

**ImageContainerMap_TryCreatePngTransparency_Masks_ChunkOrRefusal**: a gray key, an RGB key, a palette range (clamped to
the entries of the depth), and keys beyond the depth give the expected `tRNS` data or none; ranges of several values,
a wrong length, an empty range, and negative values are refused (error paths). This scenario is tested by
`ImageContainerMap_TryCreatePngTransparency_Masks_ChunkOrRefusal`.

**ImageContainerMap_TiffMapping_ParametersToTags**: eight combinations of `/K`, `/EncodedByteAlign`, `/BlackIs1`, and
the inverted decode array map to the compression, `T4Options`, and photometric interpretation of the table. This
scenario is tested by `ImageContainerMap_TiffMapping_ParametersToTags`.

**ImageContainerMap_TiffMapping_TagsToParametersAndBack**: six TIFF tag combinations map to the CCITT parameters (`/K`
-1, 0, or 4, byte alignment, `/BlackIs1`) and back to the same tags. This scenario is tested by
`ImageContainerMap_TiffMapping_TagsToParametersAndBack`.

**ImageContainerMap_TryToTiff_UnexpressibleParameters_Refused** (error path): Group 4 with byte-aligned rows and Group 3
without end-of-line codes are refused, and Group 3 with the `/EndOfLine` flag is accepted. This scenario is tested by
`ImageContainerMap_TryToTiff_UnexpressibleParameters_Refused`.

**ImageContainerMap_StartsWithEndOfLine_ZeroBitsBeforeFirstOne** (boundary): 11 zero bits before the first one bit are
an end-of-line code, 10 and all-zero data are not. This scenario is tested by
`ImageContainerMap_StartsWithEndOfLine_ZeroBitsBeforeFirstOne`.

**ImageContainerMap_Signatures_TellFormatsApart**: JPEG, JP2, and codestream starts are recognized and truncated starts
are not; the media types and file extensions are those of the table. This scenario is tested by
`ImageContainerMap_Signatures_TellFormatsApart`.

**PngWriter_Write_GrayImage_HeaderAndImageData**: a gray image is written and read back by `PngReader` with the same
header values and image data, byte for byte. This scenario is tested by `PngWriter_Write_GrayImage_HeaderAndImageData`.

**PngWriter_Write_PaletteAndTransparency_ChunksInOrder**: a palette of 300 entries at 2 bits is truncated to 4 entries;
`tRNS` is read back as a transparent range; the chunk order is IHDR, PLTE, tRNS, IDAT, IEND. This scenario is tested by
`PngWriter_Write_PaletteAndTransparency_ChunksInOrder`.

**PngWriter_Write_Profile_ChunkBeforeImageData**: the profile is written as `iCCP` named `ICC` with compression method
0 before the image data. This scenario is tested by `PngWriter_Write_Profile_ChunkBeforeImageData`.

**PngWriter_Write_LargeImageData_SplitIntoChunks** (boundary): 150 000 bytes of image data become three `IDAT` chunks
that join to the input. This scenario is tested by `PngWriter_Write_LargeImageData_SplitIntoChunks`.

**TiffWriter_Write_Group4_BaselineStructure**: header, ascending tags, tag values, resolution fractions, and the strip
and its byte count of a Group 4 file. This scenario is tested by `TiffWriter_Write_Group4_BaselineStructure`.

**TiffWriter_Write_Group3_T4OptionsAndDefaultResolution**: a Group 3 file has `T4Options` and no `T6Options`, and 72
pixels per inch by default. This scenario is tested by `TiffWriter_Write_Group3_T4OptionsAndDefaultResolution`.
