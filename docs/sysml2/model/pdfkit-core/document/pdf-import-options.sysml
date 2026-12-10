package PdfKitCore_PdfImportOptions {
    private import SoftwareItemMetadata::*;

    part def PdfImportOptions {
        doc /* The immutable choices that control which document-level features travel with pages imported from another document: whether the outline items that lead to the pages, the form fields whose widgets are on them, and the logical structure of their tagged content are imported (all by default), the title of one outline item and the structure type of one element that hold the imported items, and whether a target without document information takes the source's (off by default); with a shared default instance. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Document/PdfImportOptions.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfImportOptionsTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-import-options.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-import-options.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-import-options.yaml");
        }
    }

    // Names the structure type of the wrapper element (the standard types belong to the structure builder, which refers back to the document, so the qualified name is used here)
    dependency PdfImportOptions to PdfKitCore_PdfStructureBuilder::PdfStructureBuilder;
}
