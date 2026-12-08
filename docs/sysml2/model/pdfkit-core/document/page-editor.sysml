package PdfKitCore_PageEditor {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_ObjectParser::*;
    private import PdfKitCore_PageTree::*;
    private import PdfKitCore_PdfPage::*;

    part def PageEditor {
        doc /* Inserts, removes, and moves pages in the page tree without rebalancing it, prunes nodes left without kids, rewrites only the counts that changed, and gives pages that change parent their inherited resources, media box, crop box, and rotation as their own entries. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Document/PageEditor.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PageEditorTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/page-editor.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/page-editor.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/page-editor.yaml");
        }
    }

    // Reads the page list, the ancestry of each page, and the root, and walks the tree again to count pages
    dependency PageEditor to PageTree;
    dependency PageEditor to PdfPage;

    // Edits the kids, counts, parents, and inheritable entries of the tree nodes
    dependency PageEditor to PdfDictionary;
    dependency PageEditor to PdfArray;
    dependency PageEditor to PdfName;
    dependency PageEditor to PdfObject;

    // Bounds the copying of direct values by the parser's nesting limit
    dependency PageEditor to ObjectParser;

    // Reports edits that need a direct node to be referred to
    dependency PageEditor to PdfException;
}