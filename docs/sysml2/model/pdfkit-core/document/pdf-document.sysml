package PdfKitCore_PdfDocument {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_CrossReferenceReader::*;
    private import PdfKitCore_ObjectStore::*;
    private import PdfKitCore_PageTree::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfDocumentInfo::*;

    part def PdfDocument {
        doc /* Public entry point: opens a document from a stream, file, or memory, reports its versions, trailer, catalog, revisions, encryption, and repair, resolves objects, and builds the page list and document information on first access. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfRevision.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfDocumentTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-document.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-document.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-document.yaml");
        }
    }

    // Loads, decrypts, and caches the objects, and supplies the trailer, catalog, and sections
    dependency PdfDocument to ObjectStore;

    // Builds the page list and the document information on first access
    dependency PdfDocument to PageTree;
    dependency PdfDocument to PdfPage;
    dependency PdfDocument to PdfDocumentInfo;

    // Finds the header to read the version
    dependency PdfDocument to CrossReferenceReader;

    // Resolves references and reads the catalog version and information entries
    dependency PdfDocument to PdfObject;
    dependency PdfDocument to PdfDictionary;
    dependency PdfDocument to PdfName;

    // Reports malformed data
    dependency PdfDocument to PdfException;
}
