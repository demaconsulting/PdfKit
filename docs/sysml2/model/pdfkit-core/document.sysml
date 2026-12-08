package PdfKitCore_DocumentSubsystem {
    public import PdfKitCore_PdfDocument::*;
    public import PdfKitCore_ObjectStore::*;
    public import PdfKitCore_PageTree::*;
    public import PdfKitCore_PdfPage::*;
    public import PdfKitCore_PdfDocumentInfo::*;
    public import PdfKitCore_PdfDate::*;
    private import SoftwareItemMetadata::*;

    part def DocumentSubsystem {
        doc /* Opens a PDF document from a stream, file, or memory with an optional password, loads, decrypts, and caches its objects with repair of damaged files, reports its version and revisions, and walks the page tree to expose pages with inherited geometry, resources, and decoded content, and the document information. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/DocumentSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/document.md");
            verificationFiles = ("docs/verification/pdfkit-core/document.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document.yaml");
        }

        part pdfDocument : PdfDocument;
        part objectStore : ObjectStore;
        part pageTree : PageTree;
        part pdfPage : PdfPage;
        part pdfDocumentInfo : PdfDocumentInfo;
        part pdfDate : PdfDate;
    }
}
