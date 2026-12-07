package PdfKitCore_PdfName {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;

    part def PdfName {
        doc /* PDF name objects with byte-exact equality, UTF-8 text presentation, and predefined well-known names. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Objects/PdfName.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Objects/PdfNameTests.cs");
            designFiles = ("docs/design/pdfkit-core/objects/pdf-name.md");
            verificationFiles = ("docs/verification/pdfkit-core/objects/pdf-name.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/objects/pdf-name.yaml");
        }
    }

    // Derives from the object hierarchy root
    dependency PdfName to PdfObject;
}
