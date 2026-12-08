package PdfKitCore_AsciiHexFilter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;

    part def AsciiHexFilter {
        doc /* Decoder for ASCIIHexDecode data that tolerates a missing end-of-data marker, and encoder of hexadecimal data for writing. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Filters/AsciiHexFilter.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Filters/AsciiHexFilterTests.cs");
            designFiles = ("docs/design/pdfkit-core/filters/ascii-hex-filter.md");
            verificationFiles = ("docs/verification/pdfkit-core/filters/ascii-hex-filter.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/filters/ascii-hex-filter.yaml");
        }
    }

    // Reports characters that are not hexadecimal digits
    dependency AsciiHexFilter to PdfException;
}
