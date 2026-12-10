package PdfKitCore_PdfStructureBuilder {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_StructureBookkeeper::*;
    private import PdfKitCore_PdfUaChecker::*;
    private import PdfKitCore_NumberTreeReader::*;
    private import PdfKitCore_TreeWriter::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;

    part def PdfStructureBuilder {
        doc /* The public entry point of structure writing, obtained from the document: creates the structure tree root (or opens an existing one for appending) and marks the document as tagged; begins elements of standard types and of types of the caller's own, mapped in the role map, under explicit parents; defines classes in the class map; allocates marked-content identifiers per page and form for tagged content; keeps the unique element identifiers; records annotations as object references; enforces the painting rules of tagged form XObjects and the handling of untagged content; writes the PDF/UA identification and title; and completes the structure at every save: the form references, parent tree, ID tree, root entries, page tab order, and catalog entries, reusing its objects, refusing a save with open elements and what cannot be merged into an existing tree; and opens the tree for editing, hands out its maps, adds element objects, and notes pages with structure for the import of whole pages. Also holds the standard structure types and the placement, table scope, list numbering, and untagged content enumerations. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/StructureWriting/PdfStructureBuilder.cs",
                "src/DemaConsulting.PdfKit.Core/StructureWriting/PdfStructureBuilder.Import.cs",
                "src/DemaConsulting.PdfKit.Core/StructureWriting/PdfStandardStructureType.cs",
                "src/DemaConsulting.PdfKit.Core/StructureWriting/PdfStructureWritingEnums.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/StructureWriting/PdfStructureBuilderTests.cs");
            designFiles = ("docs/design/pdfkit-core/structure-writing/pdf-structure-builder.md");
            verificationFiles = ("docs/verification/pdfkit-core/structure-writing/pdf-structure-builder.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/structure-writing/pdf-structure-builder.yaml");
        }
    }

    // Creates the elements it begins and is reached through them; qualified, because the element unit refers back to the builder
    dependency PdfStructureBuilder to PdfKitCore_PdfStructureElementBuilder::PdfStructureElementBuilder;

    // Numbers the content of pages and forms and writes the parent tree
    dependency PdfStructureBuilder to StructureBookkeeper;

    // Records untagged content as issues and writes the PDF/UA identification and title into the XMP metadata
    dependency PdfStructureBuilder to PdfUaChecker;

    // Reads the existing parent tree completely before appending to it, and writes the ID tree as a balanced name tree
    dependency PdfStructureBuilder to NumberTreeReader;
    dependency PdfStructureBuilder to TreeWriter;

    // Adds its objects to the document, completes the structure when the document is saved, and finishes the tagged
    // forms; qualified, because the document, page, content builder, and form refer back to the builder
    dependency PdfStructureBuilder to PdfKitCore_PdfDocument::PdfDocument;
    dependency PdfStructureBuilder to PdfKitCore_PdfPage::PdfPage;
    dependency PdfStructureBuilder to PdfKitCore_PdfContentBuilder::PdfContentBuilder;
    dependency PdfStructureBuilder to PdfKitCore_PdfFormXObject::PdfFormXObject;

    // Writes the structure tree, its elements, and the catalog entries
    dependency PdfStructureBuilder to PdfDictionary;
    dependency PdfStructureBuilder to PdfArray;
    dependency PdfStructureBuilder to PdfName;
    dependency PdfStructureBuilder to PdfString;
    dependency PdfStructureBuilder to PdfObject;
}
