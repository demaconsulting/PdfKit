package PdfKitCore_RunLengthFilter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_DecodeOutput::*;

    part def RunLengthFilter {
        doc /* Tolerant decoder for RunLengthDecode data with a bounded output size. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Filters/RunLengthFilter.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Filters/RunLengthFilterTests.cs");
            designFiles = ("docs/design/pdfkit-core/filters/run-length-filter.md");
            verificationFiles = ("docs/verification/pdfkit-core/filters/run-length-filter.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/filters/run-length-filter.yaml");
        }
    }

    // Reports output beyond the size limit
    dependency RunLengthFilter to PdfException;

    // Collects the decoded output within the limit
    dependency RunLengthFilter to DecodeOutput;
}
