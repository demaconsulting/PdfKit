package PdfKitCore_PdfArray {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;

    part def PdfArray {
        doc /* The mutable, ordered PDF array object with typed element access and a modification flag. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Objects/PdfArray.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Objects/PdfArrayTests.cs");
            designFiles = ("docs/design/pdfkit-core/objects/pdf-array.md");
            verificationFiles = ("docs/verification/pdfkit-core/objects/pdf-array.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/objects/pdf-array.yaml");
        }
    }

    // Holds PDF objects and follows references through the resolver interface
    dependency PdfArray to PdfObject;
}
