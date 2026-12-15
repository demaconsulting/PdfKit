package PdfKitCore_PdfName {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;

    part def PdfName {
        doc /* PDF name objects with byte-exact equality, UTF-8 text presentation, a factory that creates any name and shares the common ones, and the internal table of predefined well-known names. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Objects/PdfName.cs",
                "src/DemaConsulting.PdfKit.Core/Objects/PdfNames.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Objects/PdfNameTests.cs");
            designFiles = ("docs/design/pdfkit-core/objects/pdf-name.md");
            verificationFiles = ("docs/verification/pdfkit-core/objects/pdf-name.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/objects/pdf-name.yaml");
        }
    }

    // Derives from the object hierarchy root
    dependency PdfName to PdfObject;
}
