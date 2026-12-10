package PdfKitCore_TreeWriter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;

    part def TreeWriter {
        doc /* Writes the key and value pairs of a number tree or name tree as a balanced tree of nodes of at most 32 pairs or kids, a single root without limits for a small tree and leaves with limits, intermediate levels, and a root of kids otherwise, handing each node to a callback in a fixed order, leaves first and the root last, and refusing null arguments and keys that are not strictly ascending before writing anything. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Document/TreeWriter.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/TreeWriterTests.cs");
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
}
