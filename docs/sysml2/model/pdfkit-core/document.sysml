package PdfKitCore_DocumentSubsystem {
    public import PdfKitCore_PdfDocument::*;
    public import PdfKitCore_ObjectStore::*;
    public import PdfKitCore_ChangeTracker::*;
    public import PdfKitCore_PageTree::*;
    public import PdfKitCore_PdfPage::*;
    public import PdfKitCore_PageEditor::*;
    public import PdfKitCore_ObjectImporter::*;
    public import PdfKitCore_PdfDocumentInfo::*;
    public import PdfKitCore_PdfDate::*;
    public import PdfKitCore_PdfAnnotation::*;
    public import PdfKitCore_PdfAction::*;
    public import PdfKitCore_NameTreeReader::*;
    public import PdfKitCore_NumberTreeReader::*;
    private import SoftwareItemMetadata::*;

    part def DocumentSubsystem {
        doc /* Opens a PDF document from a stream, file, or memory with an optional password, or creates an empty one, loads, decrypts, and caches its objects with repair of damaged files, reports its version and revisions, walks the page tree to expose pages with inherited geometry, resources, and decoded content, and the document information, records added, replaced, and edited objects, inserts, removes, moves, and imports pages, saves the document in full or as an incremental update, reads, writes, and removes the XMP metadata stream, and lists each page's typed annotations with their link actions and destinations resolved through the page list and the named destinations of the catalog, and reads the name and number trees of the document within fixed bounds. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/DocumentSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/document.md");
            verificationFiles = ("docs/verification/pdfkit-core/document.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document.yaml");
        }

        part pdfDocument : PdfDocument;
        part objectStore : ObjectStore;
        part changeTracker : ChangeTracker;
        part pageTree : PageTree;
        part pdfPage : PdfPage;
        part pageEditor : PageEditor;
        part objectImporter : ObjectImporter;
        part pdfDocumentInfo : PdfDocumentInfo;
        part pdfDate : PdfDate;
        part pdfAnnotation : PdfAnnotation;
        part pdfAction : PdfAction;
        part nameTreeReader : NameTreeReader;
        part numberTreeReader : NumberTreeReader;
    }
}
