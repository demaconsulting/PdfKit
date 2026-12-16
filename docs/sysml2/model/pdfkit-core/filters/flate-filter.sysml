package PdfKitCore_FlateFilter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_DecodeOutput::*;

    part def FlateFilter {
        doc /* Tolerant decoder for FlateDecode (zlib/deflate) data that returns the data decoded before truncation or corruption, ignores the checksum, and bounds the output size; a strict inspection that inflates a zlib stream into a sink and reports its header, completeness, checksum, and length; also compresses data into zlib streams for writing. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Filters/FlateFilter.cs",
                "src/DemaConsulting.PdfKit.Core/Filters/FlateInspection.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Filters/FlateFilterTests.cs");
            designFiles = ("docs/design/pdfkit-core/filters/flate-filter.md");
            verificationFiles = ("docs/verification/pdfkit-core/filters/flate-filter.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/filters/flate-filter.yaml");
        }
    }

    // Reports output beyond the size limit
    dependency FlateFilter to PdfException;

    // Collects the decoded output within the limit
    dependency FlateFilter to DecodeOutput;
}
