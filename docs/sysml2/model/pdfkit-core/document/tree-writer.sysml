package PdfKitCore_TreeWriter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_NameTreeReader::*;

    part def TreeWriter {
        doc /* Writes the key and value pairs of a number tree or name tree as a balanced tree of nodes of at most 32 pairs or kids, a single root without limits for a small tree and leaves with limits, intermediate levels, and a root of kids otherwise, handing each node to a callback in a fixed order, leaves first and the root last, and refusing null arguments and keys that are not strictly ascending before writing anything; and merges entries into a name tree of the catalog's names dictionary, keeping what the tree has, and reuses the node objects of an earlier write. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/TreeWriter.cs",
                "src/DemaConsulting.PdfKit.Core/Document/TreeNodePool.cs",
                "src/DemaConsulting.PdfKit.Core/Document/NameTreeEditor.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Document/TreeWriterTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/NameTreeEditorTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/document/tree-writer.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/tree-writer.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/tree-writer.yaml");
        }
    }

    // Builds the nodes, their kids, limits, and the flattened key and value arrays
    dependency TreeWriter to PdfDictionary;
    dependency TreeWriter to PdfArray;
    dependency TreeWriter to PdfName;
    dependency TreeWriter to PdfString;
    dependency TreeWriter to PdfObject;

    // Reads the existing name tree that the editor merges into
    dependency TreeWriter to NameTreeReader;

    // Reads and changes the catalog and adds and replaces objects (the document imports this unit, so the qualified name is used here)
    dependency TreeWriter to PdfKitCore_PdfDocument::PdfDocument;
}
