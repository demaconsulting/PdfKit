### ImageContainerMap

#### Verification Approach

The `ImageContainerMap` unit is verified with unit tests in `Images/ImageContainerMapTests.cs`,
`Images/PngWriterTests.cs`, `Images/TiffWriterTests.cs`, `Images/Jpeg2000ReaderTests.cs`, and
`Images/TiffReaderTests.cs`. The mapping functions are pure and are checked with the values of the mapping table of the
design document written out in each test. The files the writers produce are read back with independent code: `PngReader`
(which checks the signature, every CRC-32, and the chunk order), the chunk walk and CRC-32 of
`TestSupport/TestPngWriter.cs`, and the minimal TIFF directory reader `TestSupport/TestTiffReader.cs`. The readers are
fed JP2 files and codestreams from `TestSupport/TestJpeg2000Builder.cs` and TIFF files in both byte orders from
`TestSupport/TestTiffBuilder.cs`, independent builders of the boxes, the SIZ segment, and the directory, and malformed
variants made from them. The compressed data in the files is compared byte for byte with the input, so a writer or
reader that touched the data would fail. Nothing is mocked; `PngReader` is a documented dependency used as it is.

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
- JP2 files and raw codestreams give their size, depth, color channels, and alpha as the channel definitions declare it;
  malformed data is `PdfFormatException`, and undescribable channel layouts are unsupported with
  `image.jpeg2000-unsupported`.
- TIFF files give their tags and strips in either byte order; several strips are joined only for one-dimensional Group 3
  data with end-of-line codes; other variants are unsupported with `image.tiff-unsupported`, and malformed files are
  `PdfFormatException`.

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

**ImageContainerMap_TryToTiff_ParametersATiffCannotDescribe_Refused** (error path): Group 4 with byte-aligned rows and
Group 3
without end-of-line codes are refused, and Group 3 with the `/EndOfLine` flag is accepted. This scenario is tested by
`ImageContainerMap_TryToTiff_ParametersATiffCannotDescribe_Refused`.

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

**Jpeg2000Reader_Read_Jp2WithColorSpecification_ReadsSizeAndChannels**: a 12-bit JP2 file reports its size, depth, three
color channels, no alpha, and its color specification. This scenario is tested by
`Jpeg2000Reader_Read_Jp2WithColorSpecification_ReadsSizeAndChannels`.

**Jpeg2000Reader_Read_EnumeratedColorSpaces_ColorChannels**: gray, sYCC, and CMYK give 1, 3, and 4 channels, and extra
components without a channel definition (an sRGB file with four components, a gray file with two) are not alpha. This
scenario is tested by `Jpeg2000Reader_Read_EnumeratedColorSpaces_ColorChannels`.

**Jpeg2000Reader_Read_ChannelDefinitionWithAlpha_ReportsAlpha**: a fourth channel of type 1 or 2 is straight or
premultiplied alpha beside three color channels. This scenario is tested by
`Jpeg2000Reader_Read_ChannelDefinitionWithAlpha_ReportsAlpha`.

**Jpeg2000Reader_Read_PaletteAndNoColorBox_ColumnsAreChannels**: a palette with three columns over one component gives
three channels, and a file without a `colr` box reports none. This scenario is tested by
`Jpeg2000Reader_Read_PaletteAndNoColorBox_ColumnsAreChannels`.

**Jpeg2000Reader_Read_Codestream_ComponentsAreColorChannels**: raw codestreams of 1, 3, and 4 components are gray, RGB,
and CMYK without alpha, with the depth of the first component. This scenario is tested by
`Jpeg2000Reader_Read_Codestream_ComponentsAreColorChannels`.

**Jpeg2000Reader_Read_ExtendedAndOpenBoxLengths_Read** (boundary): a box with a 64-bit length and a last box with length
0 are read. This scenario is tested by `Jpeg2000Reader_Read_ExtendedAndOpenBoxLengths_Read`.

**Jpeg2000Reader_Read_UnsupportedLayouts_ThrowsPdfUnsupportedFeatureException** (error path): two alpha channels, two
color channels, mixed alpha kinds, and raw codestreams of two and five components throw with
`image.jpeg2000-unsupported`. This scenario is tested by
`Jpeg2000Reader_Read_UnsupportedLayouts_ThrowsPdfUnsupportedFeatureException`.

**Jpeg2000Reader_Read_MalformedData_ThrowsPdfFormatException** (error path): nineteen malformed inputs (garbage, cut-off
and overlong boxes, a missing header or codestream box, a missing image header box, a size that disagrees with the
codestream, a short image header, a zero size, a channel definition and palette of the wrong length, invalid SIZ
segments, a reserved component precision, and an image header box with a reserved bit depth, a compression type other
than JPEG 2000, or a bit depth that disagrees with the codestream) throw `PdfFormatException` with
`format.image-invalid`. This scenario is tested by
`Jpeg2000Reader_Read_MalformedData_ThrowsPdfFormatException`.

**TiffReader_Read_Group4SingleStrip_ReadsTagsAndStrip**: a Group 4 file in each byte order reports its size, tags, and
the strip unchanged. This scenario is tested by `TiffReader_Read_Group4SingleStrip_ReadsTagsAndStrip`.

**TiffReader_Read_Group3_ReadsOptions**: a big-endian Group 3 file reports its `T4Options` of 5. This scenario is tested
by `TiffReader_Read_Group3_ReadsOptions`.

**TiffReader_Read_Group3OneDimensionalStrips_JoinedUnchanged**: three strips of one-dimensional Group 3 data, each
starting with an end-of-line code, are joined unchanged in strip order. This scenario is tested by
`TiffReader_Read_Group3OneDimensionalStrips_JoinedUnchanged`.

**TiffReader_Read_StripsThatCannotBeJoined_ThrowsPdfUnsupportedFeatureException** (error path): several strips of Group
4, of two-dimensional Group 3, and of Group 3 with a strip that does not start with an end-of-line code throw with
`image.tiff-unsupported` and a message that names `FromPixels`. This scenario is tested by
`TiffReader_Read_StripsThatCannotBeJoined_ThrowsPdfUnsupportedFeatureException`.

**TiffReader_Read_PixelProcessingRequired_ThrowsPdfUnsupportedFeatureException** (error path): other compressions,
photometric interpretations, depths, and sample counts, fill order 2, the uncompressed mode, a second directory, and
BigTIFF throw with `image.tiff-unsupported`. This scenario is tested by
`TiffReader_Read_PixelProcessingRequired_ThrowsPdfUnsupportedFeatureException`.

**TiffReader_Read_MalformedData_ThrowsPdfFormatException** (error path): garbage, a bad magic number or directory
offset, a cut-off directory or strip, missing required tags, a zero size, a strip count that does not match the image,
zero rows per strip, and an empty strip throw `PdfFormatException`. This scenario is tested by
`TiffReader_Read_MalformedData_ThrowsPdfFormatException`.

**TiffReader_Read_OverlappingStrips_ThrowsPdfFormatException** (error path): a small file declaring several strips that
all start at the same bytes, so their combined size would exceed the data, throws `PdfFormatException` with
`format.image-invalid` before any allocation. This scenario is tested by
`TiffReader_Read_OverlappingStrips_ThrowsPdfFormatException`.
