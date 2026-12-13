package PdfKitCore_LzwFilter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_DecodeOutput::*;

    part def LzwFilter {
        doc /* Tolerant decoder for LZWDecode data with both code-width timings and a bounded output size. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Filters/LzwFilter.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Filters/LzwFilterTests.cs");
            designFiles = ("docs/design/pdfkit-core/filters/lzw-filter.md");
            verificationFiles = ("docs/verification/pdfkit-core/filters/lzw-filter.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/filters/lzw-filter.yaml");
        }
    }

    // Reports output beyond the size limit
    dependency LzwFilter to PdfException;

    // Collects the decoded output within the limit
    dependency LzwFilter to DecodeOutput;
}
