package PdfKitCore_JpegReader {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;

    part def JpegReader {
        doc /* Reads the frame header and the Adobe APP14 marker of JPEG data for embedding it unchanged, walking the marker segments to the first scan and rejecting malformed data and JPEG variants readers widely lack. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Images/JpegReader.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Images/JpegReaderTests.cs");
            designFiles = ("docs/design/pdfkit-core/images/jpeg-reader.md");
            verificationFiles = ("docs/verification/pdfkit-core/images/jpeg-reader.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/images/jpeg-reader.yaml");
        }
    }

    // Reports malformed and unsupported JPEG data
    dependency JpegReader to PdfException;
}
