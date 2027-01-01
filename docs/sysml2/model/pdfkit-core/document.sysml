package PdfKitCore_DocumentSubsystem {
    public import PdfKitCore_PdfDocument::*;
    public import PdfKitCore_ObjectStore::*;
    public import PdfKitCore_ChangeTracker::*;
    public import PdfKitCore_PageTree::*;
    public import PdfKitCore_PdfPage::*;
    public import PdfKitCore_PageEditor::*;
    public import PdfKitCore_ObjectImporter::*;
    public import PdfKitCore_PageFeatureEditor::*;
    public import PdfKitCore_PdfImportOptions::*;
    public import PdfKitCore_PdfDocumentInfo::*;
    public import PdfKitCore_PdfDate::*;
    public import PdfKitCore_PdfAnnotation::*;
    public import PdfKitCore_PdfOptionalContent::*;
    public import PdfKitCore_PdfForm::*;
    public import PdfKitCore_PdfEmbeddedFiles::*;
    public import PdfKitCore_PdfPageLabels::*;
    public import PdfKitCore_PdfOutline::*;
    public import PdfKitCore_PdfFontInventory::*;
    public import PdfKitCore_PdfJavaScriptInventory::*;
    public import PdfKitCore_PdfLinearization::*;
    public import PdfKitCore_PdfViewerPreferences::*;
    public import PdfKitCore_PdfXmpInfo::*;
    public import PdfKitCore_PdfXmpProperties::*;
    public import PdfKitCore_PdfAOutput::*;
    public import PdfKitCore_PdfAChecker::*;
    public import PdfKitCore_PdfAProfile::*;
    public import PdfKitCore_PdfAction::*;
    public import PdfKitCore_PdfNamedDestinationBuilder::*;
    public import PdfKitCore_ReviewAnnotationWriter::*;
    public import PdfKitCore_NameTreeReader::*;
    public import PdfKitCore_NumberTreeReader::*;
    public import PdfKitCore_TreeWriter::*;
    private import SoftwareItemMetadata::*;

    part def DocumentSubsystem {
        doc /* Opens a PDF document from a stream, file, or memory with an optional password, or creates an empty one, loads, decrypts, and caches its objects with repair of damaged files, reports its version and revisions, walks the page tree to expose pages with inherited geometry, resources, and decoded content, and the document information, records added, replaced, and edited objects, inserts, removes, moves, and imports pages (with the outline items, form fields, and structure that belong to them as the import options choose), saves the document in full or as an incremental update, reads, writes, and removes the XMP metadata stream, and lists each page's typed annotations with their link actions and destinations resolved through the page list and the named destinations of the catalog, reads the optional content (layers) of a document and evaluates whether content in a layer is visible in a context, reads the interactive form (AcroForm) of a document with its fields, values, and widgets, reads the files embedded in a document (attachments, file attachment annotations, and associated files) with their descriptive entries and lazily decoded data, reads the page labels of a document and gives the label of each page and the page of a label, reads the outline (bookmarks) of a document as a tree of items with titles, levels, destinations, and actions within fixed bounds, lists the fonts the pages of a document use with their kind, embedding, and pages within fixed bounds, lists the JavaScript a document carries with its locations, triggers, and source within fixed bounds, reports whether a document is linearized (fast web view) with its parameters and whether the linearization still holds, reads and writes the viewer preferences (a typed, nullable, live view of the catalog's viewer preferences dictionary), the page layout, and the page mode of a document, gives the language of a document and a typed view of its XMP metadata with the PDF/A and PDF/UA identification, reads, sets, and removes custom text properties of the XMP metadata in a namespace the caller names (declared in a PDF/A extension schema description), and reads the name and number trees of the document within fixed bounds, adds link annotations to a URI or to a page, writes number trees and name trees as balanced trees of small nodes, writes PDF/A-3 output (identification, synchronized metadata, an sRGB output intent with a generated profile, and associated files) and checks documents for common PDF/A-1 to PDF/A-4 problems, adds review annotations (notes with replies and review states, free text, and text markups with popups and generated appearances), and gives the builder of tagged structure and completes the structure it wrote at every save. */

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
        part pageFeatureEditor : PageFeatureEditor;
        part pdfImportOptions : PdfImportOptions;
        part pdfDocumentInfo : PdfDocumentInfo;
        part pdfDate : PdfDate;
        part pdfAnnotation : PdfAnnotation;
        part pdfOptionalContent : PdfOptionalContent;
        part pdfForm : PdfForm;
        part pdfEmbeddedFiles : PdfEmbeddedFiles;
        part pdfPageLabels : PdfPageLabels;
        part pdfOutline : PdfOutline;
        part pdfFontInventory : PdfFontInventory;
        part pdfJavaScriptInventory : PdfJavaScriptInventory;
        part pdfLinearization : PdfLinearization;
        part pdfViewerPreferences : PdfViewerPreferences;
        part pdfXmpInfo : PdfXmpInfo;
        part pdfXmpProperties : PdfXmpProperties;
        part pdfAOutput : PdfAOutput;
        part pdfAChecker : PdfAChecker;
        part pdfAProfile : PdfAProfile;
        part pdfAction : PdfAction;
        part pdfNamedDestinationBuilder : PdfNamedDestinationBuilder;
        part reviewAnnotationWriter : ReviewAnnotationWriter;
        part nameTreeReader : NameTreeReader;
        part numberTreeReader : NumberTreeReader;
        part treeWriter : TreeWriter;
    }
}
