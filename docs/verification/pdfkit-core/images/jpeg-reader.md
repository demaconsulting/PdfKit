### JpegReader

#### Verification Approach

The `JpegReader` unit is verified with unit tests in `Images/JpegReaderTests.cs`. The inputs are synthetic marker
streams from `TestSupport/TestJpegBuilder.cs` (stub tables, frame headers, Adobe and JFIF markers, a scan with a few
entropy-coded bytes), so every value read can be checked against the bytes it came from, and malformed variants can be
made by changing one segment. The unit has no dependencies beyond the exception types, so nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Baseline, extended sequential, and progressive frames report their size, components, precision, and coding.
- The Adobe transform is reported wherever the Adobe marker is before the scan; other APP14 segments are not Adobe's.
- Fill bytes and standalone markers are skipped.
- Every unsupported coding process and frame value throws `PdfUnsupportedFeatureException`.
- Every malformed variant throws `PdfFormatException` with the offset of the defect, including a missing EOI.
- Multi-scan data, fill bytes before EOI, and bytes after EOI are accepted.

#### Test Scenarios

**JpegReader_Read_BaselineRgb_ReadsFrameValues**: a 640 × 480 baseline JPEG with three components reads as
`(640, 480, 3, 8, not progressive, no transform)`. This scenario is tested by
`JpegReader_Read_BaselineRgb_ReadsFrameValues`.

**JpegReader_Read_Gray_ReadsOneComponent**: a 17 × 9 gray JPEG reads one 8-bit component. This scenario is tested by
`JpegReader_Read_Gray_ReadsOneComponent`.

**JpegReader_Read_ExtendedAndProgressiveFrames_Accepted**: SOF1 and SOF2 frames are read, and only SOF2 is
progressive. This scenario is tested by `JpegReader_Read_ExtendedAndProgressiveFrames_Accepted`.

**JpegReader_Read_AdobeCmyk_ReportsTransform**: four-component JPEGs with Adobe transforms 0 and 2 report them. This
scenario is tested by `JpegReader_Read_AdobeCmyk_ReportsTransform`.

**JpegReader_Read_AdobeMarkerAfterFrame_Reported**: an Adobe marker between the frame header and the scan is
reported. This scenario is tested by `JpegReader_Read_AdobeMarkerAfterFrame_Reported`.

**JpegReader_Read_OtherApp14_NotAdobe** (boundary): a too short Adobe-named APP14 and another application's APP14
report no transform. This scenario is tested by `JpegReader_Read_OtherApp14_NotAdobe`.

**JpegReader_Read_FillBytesAndStandaloneMarkers_Skipped**: TEM, fill bytes before the frame marker, and RST0 between
segments are skipped. This scenario is tested by `JpegReader_Read_FillBytesAndStandaloneMarkers_Skipped`.

**JpegReader_Read_UnsupportedCodingProcess_ThrowsPdfUnsupportedFeatureException** (error path): each of SOF3, SOF5
to SOF7, SOF9 to SOF11, and SOF13 to SOF15 is rejected naming its marker. This scenario is tested by
`JpegReader_Read_UnsupportedCodingProcess_ThrowsPdfUnsupportedFeatureException`.

**JpegReader_Read_UnsupportedFrameValues_ThrowsPdfUnsupportedFeatureException** (error path): 12-bit precision, two
and five components, and a height of zero are rejected. This scenario is tested by
`JpegReader_Read_UnsupportedFrameValues_ThrowsPdfUnsupportedFeatureException`.

**JpegReader_Read_MultipleScansAndTrailingBytes_Accepted** (boundary): a progressive JPEG with two scans and a table
between them, fill bytes before EOI, and bytes after EOI is accepted. This scenario is tested by
`JpegReader_Read_MultipleScansAndTrailingBytes_Accepted`.

**JpegReader_Read_MalformedData_ThrowsPdfFormatException** (error path): twenty-three damaged variants (empty, no SOI,
ending after SOI, garbage or a stuffed zero where a marker belongs, ending in fill bytes, a cut-off, too small, or
overlong segment length, a second SOI, EOI before the scan, a scan before the frame, a second frame header, a frame
length mismatch, zero width, zero components, precision 16, no scan, ending after the scan header, ending in the
entropy-coded data without EOI, a scan without entropy-coded data, a second SOI in the scan, and a segment between
scans that runs past the end) are each reported at the expected offset. This scenario is tested by
`JpegReader_Read_MalformedData_ThrowsPdfFormatException`.
