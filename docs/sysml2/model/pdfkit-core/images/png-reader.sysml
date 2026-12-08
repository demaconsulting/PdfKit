package PdfKitCore_PngReader {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfStream::*;

    part def PngReader {
        doc /* Reads the chunk structure of gray, RGB, and palette PNG files that are not interlaced so that their compressed image data can be embedded unchanged, checking chunk CRCs and order and the zlib header, extending the palette, turning tRNS into transparent sample ranges, bounding the image size, and rejecting PNGs that would need their pixels decoded; it never inflates image data or reverses its row filters. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Images/PngReader.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Images/PngReaderTests.cs");
            designFiles = ("docs/design/pdfkit-core/images/png-reader.md");
            verificationFiles = ("docs/verification/pdfkit-core/images/png-reader.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/images/png-reader.yaml");
        }
    }

    // Bounds the image size by the library's decoded size limit, so every image written can be read back
    dependency PngReader to PdfStream;

    // Reports malformed, oversized, and unsupported PNG data
    dependency PngReader to PdfException;
}
