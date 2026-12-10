package PdfKitCore_PageFeatureEditor {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfDocumentInfo::*;
    private import PdfKitCore_ObjectImporter::*;
    private import PdfKitCore_PdfImportOptions::*;
    private import PdfKitCore_StructureBookkeeper::*;
    private import PdfKitCore_StructureRoleMap::*;

    part def PageFeatureEditor {
        doc /* Carries the document-level features that belong to pages when pages are imported into a document, and removes them when a page is removed: appends the outline items that lead to imported pages with explicit destinations to the page copies (dropping dead items unless they have kept descendants, resolving named destinations, optionally under one titled item), adds the form fields whose widgets are on imported pages with their parent fields and imported kids (renaming colliding names, merging default resources and appearances, importing signature fields empty), copies the structure elements of the imported pages' tagged content into the target's structure tree with new parent tree keys and merged role and class maps, and copies the document information on request; and removes a page's outline items, widgets and emptied fields, and structure content with its parent tree keys, bounding every walk over source or target data. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PageFeatureEditor.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PageFeatureEditor.Forms.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PageFeatureEditor.Structure.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PageFeatureEditor.Removal.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PageFeatureEditorTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/page-feature-editor.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/page-feature-editor.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/page-feature-editor.yaml");
        }
    }

    // Reads the mappings of the imported pages and annotations and copies the values of the features with them
    dependency PageFeatureEditor to ObjectImporter;

    // Reads which features an import carries
    dependency PageFeatureEditor to PdfImportOptions;

    // Reads the catalogs, pages, information, and named destinations of the documents (the document imports this unit, so the qualified name is used here)
    dependency PageFeatureEditor to PdfKitCore_PdfDocument::PdfDocument;
    dependency PageFeatureEditor to PdfPage;
    dependency PageFeatureEditor to PdfDocumentInfo;

    // Opens the structure tree for editing, adds element objects, and gives imported pages and annotations parent tree keys (qualified, because the builder refers back to the document)
    dependency PageFeatureEditor to PdfKitCore_PdfStructureBuilder::PdfStructureBuilder;
    dependency PageFeatureEditor to StructureBookkeeper;

    // Resolves the standard type that a role map leads to
    dependency PageFeatureEditor to StructureRoleMap;

    // Copies and writes the outline items, fields, and structure elements
    dependency PageFeatureEditor to PdfDictionary;
    dependency PageFeatureEditor to PdfArray;
    dependency PageFeatureEditor to PdfName;
    dependency PageFeatureEditor to PdfObject;
}
