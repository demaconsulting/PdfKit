package PdfKitCore_Ascii85Filter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_DecodeOutput::*;

    part def Ascii85Filter {
        doc /* Decoder for ASCII85Decode data that tolerates loosely marked data ends and bounds the output size, and encoder of base-85 data for writing. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Filters/Ascii85Filter.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Filters/Ascii85FilterTests.cs");
            designFiles = ("docs/design/pdfkit-core/filters/ascii85-filter.md");
            verificationFiles = ("docs/verification/pdfkit-core/filters/ascii85-filter.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/filters/ascii85-filter.yaml");
        }
    }

    // Reports malformed data or output beyond the size limit
    dependency Ascii85Filter to PdfException;

    // Collects the decoded output within the limit
    dependency Ascii85Filter to DecodeOutput;
}
