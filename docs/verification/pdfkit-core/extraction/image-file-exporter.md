### ImageFileExporter

#### Verification Approach

The `ImageFileExporter` unit is verified with unit tests in `Extraction/ImageFileExporterTests.cs`. Each test opens a
hand-written one-page document (`TestSupport/ExtractionTestFile.cs`) with the image XObject (or inline image) of its
case, extracts the image with `PdfImageExtractor`, and exports it, so the unit runs with its real dependencies: the
image extractor, the typed color spaces, `JpegReader`, `PngReader`, `ImageContainerMap`, the writers, and the filter
pipeline. The exported files are read back with independent code: a PNG chunk walk with its own CRC-32
(`TestPngWriter`), and `TestTiffReader` for TIFF files; the PNG files are also read by PdfKit's `PngReader`. Image data
is a zlib stream compressed with the .NET compressor (rows built by the test with their filter-type bytes), JPEG data
comes from `TestJpegBuilder`, and the damage cases cut, flip, extend, and rebuild those streams: the compressed data in
the exported files is compared byte for byte with the stream data.

PdfKit embeds images; it does not decode pixels. The tests verify the boundary in two ways: the exported compressed data
is byte-identical to the stream data (so no reversing of row filters or compressing again of pixel data
happened), and images
that would need pixel access are refused with a reason code instead of being exported.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every supported combination of color space and bit depth gives a PNG whose `IDAT` payload is the stream data and whose
  header matches the image; `PngReader` accepts it.
- Palette, color key, and ICC profile chunks are right; a gray palette is padded to RGB; the palette is extended with
  black.
- JPEG and JPEG 2000 streams are exported unchanged, with the documented decode-array and color-transform rules.
- CCITT streams become a baseline TIFF with one unchanged strip and the tags of the mapping table.
- Every refusal has the documented `export.*` code, and malformed data never throws.
- Damaged Flate data (truncated, invalid, wrong checksum, extra bytes, invalid row filter type) is refused with
  `export.corrupt-data`, and an intact stream of the wrong size with `export.length-mismatch`; a stream larger than one
  decode chunk is validated.

#### Test Scenarios

**ImageFileExporter_TryExportFile_PredictedFlate_PngWithUnchangedImageData**: eleven combinations (DeviceGray at 1, 2,
4, 8, and 16 bits; DeviceRGB at 8 and 16 bits; Indexed at 1, 2, 4, and 8 bits) give a PNG with the header values and the
stream data as `IDAT` data, accepted by `PngReader`. This scenario is tested by
`ImageFileExporter_TryExportFile_PredictedFlate_PngWithUnchangedImageData`.

**ImageFileExporter_TryExportFile_LargeStream_SplitIntoImageDataChunks** (boundary): a 40,000-row image whose stored
zlib stream is about 200,000 bytes becomes `IDAT` chunks of 65 536, 65 536, 65 536, and the remaining bytes that join to
the stream. This scenario is tested by `ImageFileExporter_TryExportFile_LargeStream_SplitIntoImageDataChunks`.

**ImageFileExporter_TryExportFile_DamagedFlateData_CorruptOrLengthMismatch** (error path): the 8 × 8 DeviceRGB repro of
the issue with predictor 15: the intact stream is exported unchanged; a stream cut in half, a header alone, a flipped
Adler-32 byte, a missing checksum, an extra byte after the checksum, a row filter type of 5, and an invalid stored
block are `export.corrupt-data`; seven rows, nine rows, and a partial last row are `export.length-mismatch`. This
scenario is tested by `ImageFileExporter_TryExportFile_DamagedFlateData_CorruptOrLengthMismatch`.

**ImageFileExporter_TryExportFile_MultiChunkFlateData_Validated** (boundary): 3.1 MiB of rows whose compressed data has
back-references across the 1 MiB decode chunks is exported, and the same data with a flipped checksum byte is
`export.corrupt-data`. This scenario is tested by `ImageFileExporter_TryExportFile_MultiChunkFlateData_Validated`.

**ImageFileExporter_TryExportFile_DamagedFlateDataBehindAsciiFilter_Corrupt** (error path): a damaged checksum behind
an ASCII hex filter is `export.corrupt-data`. This scenario is tested by
`ImageFileExporter_TryExportFile_DamagedFlateDataBehindAsciiFilter_Corrupt`.

**ImageFileExporter_TryExportFile_PreCanceledToken_ThrowsOperationCanceledException** (error path): an image exported
with a token that is already canceled throws `OperationCanceledException`, for Flate data and for an image that needs a
decoder, instead of returning a refusal reason; the same image with a live token exports. This scenario is tested by
`ImageFileExporter_TryExportFile_PreCanceledToken_ThrowsOperationCanceledException`.

**ImageFileExporter_TryExportFile_CanceledWhileInflating_ThrowsOperationCanceledException** (boundary, error path): a
64 MiB stream (8 192 rows of 8 192 gray samples that compress to a few kilobytes) is validated with a token that a
test hook on the validating sink cancels after the second chunk of output (the sink calls the hook after its
cancellation check of each chunk, so the test does not depend on timing); the validation throws
`OperationCanceledException` at the third chunk, after exactly two chunks of the 64, and the same data validates with a
live token. This scenario is tested by
`ImageFileExporter_TryExportFile_CanceledWhileInflating_ThrowsOperationCanceledException`.

**ImageFileExporter_TryExportFile_IndexedPalette_PlteExtendedAndGrayBasePadded**: an RGB palette and a gray palette of
three entries at 2 bits give four `PLTE` entries, the gray ones as RGB, the fourth black. This scenario is tested by
`ImageFileExporter_TryExportFile_IndexedPalette_PlteExtendedAndGrayBasePadded`.

**ImageFileExporter_TryExportFile_ColorKeyMask_TransparencyChunk**: gray, 16-bit gray, RGB, and indexed masks give their
`tRNS` data, and a key beyond the depth gives none. This scenario is tested by
`ImageFileExporter_TryExportFile_ColorKeyMask_TransparencyChunk`.

**ImageFileExporter_TryExportFile_IccBased_ProfileChunk**: one- and three-component profiles (stored Flate-compressed)
give an `iCCP` chunk named `ICC` before the image data that inflates to the profile. This scenario is tested by
`ImageFileExporter_TryExportFile_IccBased_ProfileChunk`.

**ImageFileExporter_TryExportFile_AsciiFilters_RemovedBeforeExport**: ASCII hex and ASCII 85 (abbreviated names) in
front of the Flate filter are removed. This scenario is tested by
`ImageFileExporter_TryExportFile_AsciiFilters_RemovedBeforeExport`.

**ImageFileExporter_TryExportFile_NeedsDecodeOrLosesInformation_ReasonCode** (error path): 31 variants (Flate without a
predictor, TIFF predictor, LZW, run length, Brotli, JBIG2, unfiltered, ASCII only, filter chains, stencil, soft mask,
`/SMaskInData`, masks, decode arrays, CMYK, Lab, CalRGB, bad Indexed bases, no color space, bit depths, mismatching
parameters, malformed parameters, malformed ASCII 85 data) give their reason code and no file. This scenario is tested
by `ImageFileExporter_TryExportFile_NeedsDecodeOrLosesInformation_ReasonCode`.

**ImageFileExporter_TryExportFile_IccBasedMismatches_Refused** (error path): four components, a profile for another
color space, a short profile, and a non-default range are refused. This scenario is tested by
`ImageFileExporter_TryExportFile_IccBasedMismatches_Refused`.

**ImageFileExporter_TryExportFile_NotZlibData_InvalidData** (error path): data without a zlib header is refused. This
scenario is tested by `ImageFileExporter_TryExportFile_NotZlibData_InvalidData`.

**ImageFileExporter_TryExportFile_Jpeg_StreamUnchanged**: a JPEG is exported as the stream bytes, also behind ASCII hex.
This scenario is tested by `ImageFileExporter_TryExportFile_Jpeg_StreamUnchanged`.

**ImageFileExporter_TryExportFile_JpegDecodeArray_OnlyAdobeInversionAccepted**: the inverting decode array is accepted
for an Adobe CMYK JPEG only. This scenario is tested by
`ImageFileExporter_TryExportFile_JpegDecodeArray_OnlyAdobeInversionAccepted`.

**ImageFileExporter_TryExportFile_JpegMismatches_Refused** (error path): a calibrated color space, a wrong component
count, a disagreeing color transform, a color key mask, and data that is not a JPEG are refused; an agreeing transform
and an Adobe marker are accepted. This scenario is tested by `ImageFileExporter_TryExportFile_JpegMismatches_Refused`.

**ImageFileExporter_TryExportFile_Jpeg2000_StreamUnchanged**: JP2 data (with `/SMaskInData`) and codestream data are
exported unchanged with their extensions; unknown data, a soft mask, and a color key mask are refused. This scenario is
tested by `ImageFileExporter_TryExportFile_Jpeg2000_StreamUnchanged`.

**ImageFileExporter_TryExportFile_Ccitt_TiffWithUnchangedStrip**: nine parameter combinations give a little-endian TIFF
with the compression, option tag, photometric interpretation, size, one unchanged strip, and a resolution from the drawn
size. This scenario is tested by `ImageFileExporter_TryExportFile_Ccitt_TiffWithUnchangedStrip`.

**ImageFileExporter_TryExportFile_CcittDefaults_LengthFromRowsAndDefaultResolution** (boundary): Group 3 data starting
with an end-of-line code without the `/EndOfLine` flag, a length from `/Rows`, and an image that is not drawn (72 pixels
per inch). This scenario is tested by
`ImageFileExporter_TryExportFile_CcittDefaults_LengthFromRowsAndDefaultResolution`.

**ImageFileExporter_TryExportFile_CcittThatTiffCannotDescribe_ReasonCode** (error path): thirteen variants (byte-aligned
Group 4, Group 3 without end-of-line codes, size mismatches, unknown length, other color spaces and depths, decode
array, mask, malformed parameters) give their reason code. This scenario is tested by
`ImageFileExporter_TryExportFile_CcittThatTiffCannotDescribe_ReasonCode`.

**ImageFileExporter_TryExportFile_InlineImage_Exported**: an inline image with abbreviated keys and an abbreviated
filter is exported like an XObject. This scenario is tested by `ImageFileExporter_TryExportFile_InlineImage_Exported`.
