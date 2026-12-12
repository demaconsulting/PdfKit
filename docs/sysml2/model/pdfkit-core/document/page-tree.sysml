package PdfKitCore_PageTree {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfPage::*;

    part def PageTree {
        doc /* Walks the page tree in document order, applying the inherited resources, media box, crop box, and rotation, recording each page's ancestry, skipping invalid kids and revisited nodes, and limiting the depth and the stack it uses; the strict walk throws for a missing root or a tree that is too deep, and the tolerant walk never throws for a damaged tree and records revisited nodes, skipped kids, pruned branches, and a missing root or one that cannot be loaded as extraction issues, capped in number. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Document/PageTree.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PageTreeTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/page-tree.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/page-tree.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/page-tree.yaml");
        }
    }

    // Creates the pages and reads their rectangles
    dependency PageTree to PdfPage;

    // Reads the page tree nodes
    dependency PageTree to PdfDictionary;
    dependency PageTree to PdfArray;
    dependency PageTree to PdfName;
    dependency PageTree to PdfObject;

    // Reports a missing root or a tree nested too deeply
    dependency PageTree to PdfException;

    // Records the issues of the tolerant walk as extraction issues (the unit owning the issue type; the qualified name avoids a cyclic import)
    dependency PageTree to PdfKitCore_PdfTextExtractor::PdfTextExtractor;
}
