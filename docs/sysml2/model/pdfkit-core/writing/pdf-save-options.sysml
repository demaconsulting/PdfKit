package PdfKitCore_PdfSaveOptions {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;

    part def PdfSaveOptions {
        doc /* The public save options (mode, cross-reference format, object streams, stream compression, encryption removal, the encryption options of an encrypted save, and tracked values) with safe defaults and validation of their combinations. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Writing/PdfSaveOptions.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Writing/PdfSaveOptionsTests.cs");
            designFiles = ("docs/design/pdfkit-core/writing/pdf-save-options.md");
            verificationFiles = ("docs/verification/pdfkit-core/writing/pdf-save-options.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/writing/pdf-save-options.yaml");
        }
    }

    // Holds the tracked values as objects of the object model
    dependency PdfSaveOptions to PdfObject;
}