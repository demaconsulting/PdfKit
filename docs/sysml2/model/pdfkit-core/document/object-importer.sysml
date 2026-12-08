package PdfKitCore_ObjectImporter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_ObjectParser::*;
    private import PdfKitCore_ChangeTracker::*;
    private import PdfKitCore_PageTree::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PageEditor::*;
    private import PdfKitCore_FilterPipeline::*;

    part def ObjectImporter {
        doc /* Copies pages and every object they reach from another document into a document, numbering each copy before copying it so cycles end, copying objects shared by imports from the same source once, and leaving out the source's page tree, parents, structure parents, beads, links to pages that were not imported, and the crypt filters of copied streams. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Document/ObjectImporter.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/ObjectImporterTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/object-importer.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/object-importer.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/object-importer.yaml");
        }
    }

    // Reserves target object numbers and stores the copies
    dependency ObjectImporter to ChangeTracker;

    // Makes the attributes a page inherits in the source its own
    dependency ObjectImporter to PageEditor;

    // Reads the source pages, their identities, and their ancestry
    dependency ObjectImporter to PdfPage;
    dependency ObjectImporter to PageTree;

    // Copies object-model values
    dependency ObjectImporter to PdfDictionary;
    dependency ObjectImporter to PdfArray;
    dependency ObjectImporter to PdfStream;
    dependency ObjectImporter to PdfName;
    dependency ObjectImporter to PdfObject;

    // Bounds the copying of direct values by the parser's nesting limit
    dependency ObjectImporter to ObjectParser;

    // Removes the crypt filters of every copied stream, keeping the decode parameters aligned
    dependency ObjectImporter to FilterPipeline;
}