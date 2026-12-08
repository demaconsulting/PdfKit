package PdfKitCore_PdfString {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;

    part def PdfString {
        doc /* PDF string objects with their syntax form, text-string decoding (UTF-16BE, UTF-8, and PDFDocEncoding), and text-string creation for writing. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Objects/PdfString.cs",
                "src/DemaConsulting.PdfKit.Core/Objects/PdfStringFormat.cs",
                "src/DemaConsulting.PdfKit.Core/Objects/PdfDocEncoding.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Objects/PdfStringTests.cs");
            designFiles = ("docs/design/pdfkit-core/objects/pdf-string.md");
            verificationFiles = ("docs/verification/pdfkit-core/objects/pdf-string.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/objects/pdf-string.yaml");
        }
    }

    // Derives from the object hierarchy root
    dependency PdfString to PdfObject;
}
