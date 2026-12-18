package PdfKitCore_PdfDocument {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_CrossReferenceReader::*;
    private import PdfKitCore_ObjectStore::*;
    private import PdfKitCore_PageTree::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfDocumentInfo::*;
    private import PdfKitCore_PdfEncryptionInfo::*;
    private import PdfKitCore_ChangeTracker::*;
    private import PdfKitCore_PageEditor::*;
    private import PdfKitCore_ObjectImporter::*;
    private import PdfKitCore_PageFeatureEditor::*;
    private import PdfKitCore_PdfImportOptions::*;
    private import PdfKitCore_DocumentWriter::*;
    private import PdfKitCore_IncrementalWriter::*;
    private import PdfKitCore_PdfSaveOptions::*;
    private import PdfKitCore_PdfSaveResult::*;
    private import PdfKitCore_PdfFormXObject::*;
    private import PdfKitCore_ResourceRegistry::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_PdfOptionalContent::*;
    private import PdfKitCore_PdfForm::*;
    private import PdfKitCore_PdfEmbeddedFiles::*;
    private import PdfKitCore_PdfPageLabels::*;
    private import PdfKitCore_PdfOutline::*;
    private import PdfKitCore_PdfXmpInfo::*;
    private import PdfKitCore_PdfLinearization::*;
    private import PdfKitCore_PdfViewerPreferences::*;

    part def PdfDocument {
        doc /* Public entry point: opens a document from a stream, file, or memory (optionally with open options that check the pages, share a memory stream's buffer, and choose the document-level resource limits) or creates an empty one, reports its versions, trailer, catalog, revisions (with the objects each revision defines and frees), encryption, and repair, resolves, adds, and replaces objects, sets the version, edits and imports pages, with the outline items, form fields, and structure of the imported pages as the import options choose, and removes pages with theirs, creates form XObjects and the per-document resource cache shared by its pages and forms, builds the page list and document information on first access, and saves the document in full or incrementally, completing its embedded fonts and the tagged structure its builder wrote before every save and completing its embedded fonts before its pages are imported elsewhere; gives the builder of tagged PDF structure on first access; reads its XMP metadata stream as text decoded from its filters and encoding and as safely parsed XML, writes checked XML as a new uncompressed metadata stream named by the catalog, removes it, and finds the index of a page by its dictionary and the value of a named destination in the catalog's destinations dictionary and name tree for the annotation readers; lists the damage it tolerated (a damaged page tree, a page tree that declared or listed pages and yielded none, page content entries that are not streams, and objects a repaired file defines twice) as extraction issues, reports the page count that the root of its page tree declares, checks the pages' content entries on request or when opened with options, and opens documents with open options; gives its optional content (layers) read from the catalog on first access and cached; gives its interactive form (AcroForm) read from the catalog on first access and cached; gives the files embedded in it read from the catalog and the pages on first access and cached; gives its page labels read from the catalog on first access and cached, the label of a page and the first page that has a label, its outline (bookmarks) read from the catalog on first access and cached under a lock, its language from the catalog, its viewer preferences (a live typed view of the catalog's viewer preferences dictionary), page layout, and page mode, read from and written to the catalog, whether its file is linearized (fast web view) and whether that still holds, read from the first object and the revisions on first access and cached, and a typed view of its XMP metadata that never throws for metadata it cannot read; gives the builder of its outline (bookmarks), the builder of named destinations, and the builder of embedded files, sets and removes its page labels, and writes what the builders hold into the catalog before every save and before the outline is read or a named destination is looked up. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.Editing.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.Saving.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.Metadata.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.Destinations.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.Structure.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.Issues.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.OptionalContent.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.Form.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.EmbeddedFiles.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.PageLabels.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.Outline.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.Linearization.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.ViewerPreferences.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOpenOptions.cs",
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
    dependency PdfDocument to PdfEncryptionInfo;

    // Holds the added and replaced objects, allocates numbers, and collects the changes of an incremental save
    dependency PdfDocument to ChangeTracker;

    // Performs the two save operations and exposes their public options and result
    dependency PdfDocument to DocumentWriter;
    dependency PdfDocument to IncrementalWriter;
    dependency PdfDocument to PdfSaveOptions;
    dependency PdfDocument to PdfSaveResult;

    // Inserts, removes, moves, and imports pages
    dependency PdfDocument to PageEditor;
    dependency PdfDocument to ObjectImporter;

    // Brings the outline items, form fields, structure, and information of imported pages as the import options choose, and takes the features of a removed page with it
    dependency PdfDocument to PageFeatureEditor;
    dependency PdfDocument to PdfImportOptions;

    // Builds the page list and the document information on first access
    dependency PdfDocument to PageTree;
    dependency PdfDocument to PdfPage;
    dependency PdfDocument to PdfDocumentInfo;

    // Creates form XObjects and the resource cache shared by every page and form of the document; completes the embedded fonts through the cache before saving and importing
    dependency PdfDocument to PdfFormXObject;
    dependency PdfDocument to ResourceRegistry;
    dependency PdfDocument to PdfMatrix;

    // Decodes and creates the XMP metadata stream
    dependency PdfDocument to PdfStream;

    // Searches the named destinations name tree and resolves the destination entries tolerantly
    dependency PdfDocument to NameTreeReader;

    // Finds the header to read the version
    dependency PdfDocument to CrossReferenceReader;

    // Gives the builder of tagged PDF structure and completes it before every save (the builder imports PdfDocument, so the qualified name is used here)
    dependency PdfDocument to PdfKitCore_PdfStructureBuilder::PdfStructureBuilder;

    // Resolves references, reads the catalog version and information entries, and builds the created document
    dependency PdfDocument to PdfObject;
    dependency PdfDocument to PdfArray;
    dependency PdfDocument to PdfDictionary;
    dependency PdfDocument to PdfName;

    // Reports malformed data
    dependency PdfDocument to PdfException;

    // Reports the damage it tolerated as extraction issues (the unit owning the issue type; the qualified name avoids a cyclic import)
    dependency PdfDocument to PdfKitCore_PdfTextExtractor::PdfTextExtractor;

    // Reads the optional content (layers) of the catalog on first access
    dependency PdfDocument to PdfOptionalContent;

    // Reads the interactive form of the catalog on first access
    dependency PdfDocument to PdfForm;

    // Reads the embedded files of the catalog and the pages on first access
    dependency PdfDocument to PdfEmbeddedFiles;

    // Reads the page labels of the catalog on first access and answers label lookups
    dependency PdfDocument to PdfPageLabels;

    // Reads the outline (bookmarks) of the catalog on first access and writes the outline its builder holds
    dependency PdfDocument to PdfOutline;

    // Gives the builder of named destinations and looks names up through it
    dependency PdfDocument to PdfKitCore_PdfNamedDestinationBuilder::PdfNamedDestinationBuilder;

    // Gives the typed view of the XMP metadata stream
    dependency PdfDocument to PdfXmpInfo;

    // Reports whether the file is linearized, read from its first object and revisions on first access and cached
    dependency PdfDocument to PdfLinearization;

    // Gives the live typed view of the viewer preferences, and reads and writes the page layout and page mode names through its tables
    dependency PdfDocument to PdfViewerPreferences;
}
