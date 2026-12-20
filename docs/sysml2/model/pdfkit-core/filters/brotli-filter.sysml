package PdfKitCore_BrotliFilter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_DecodeOutput::*;

    part def BrotliFilter {
        doc /* Tolerant decoder for BrotliDecode data, using the Brotli decoder of the .NET base class library, with a bounded output size. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Filters/BrotliFilter.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Filters/BrotliFilterTests.cs");
            designFiles = ("docs/design/pdfkit-core/filters/brotli-filter.md");
            verificationFiles = ("docs/verification/pdfkit-core/filters/brotli-filter.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/filters/brotli-filter.yaml");
        }
    }

    // Reports output beyond the size limit
    dependency BrotliFilter to PdfException;

    // Collects the decoded output within the limit
    dependency BrotliFilter to DecodeOutput;
}
