package PdfKitCore_NumberTreeReader {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;

    part def NumberTreeReader {
        doc /* Reads every key and value pair of a PDF number tree once into a map, in kid order with the first value of a repeated key kept and the limits ignored, reading each node once, at most 32 levels deep and 1,048,576 tree entries (the root, each kid entry charged before it is resolved, and each pair; or a caller's budget), reporting truncation and skipping damaged nodes and keys that are not integers. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Document/NumberTreeReader.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/NumberTreeReaderTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/number-tree-reader.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/number-tree-reader.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/number-tree-reader.yaml");
        }
    }

    // Reads the nodes, their kids, and the key and value pairs
    dependency NumberTreeReader to PdfDictionary;
    dependency NumberTreeReader to PdfArray;
    dependency NumberTreeReader to PdfObject;

    // Resolves nodes and keys tolerantly with the resolution shared by the readers of document structure
    dependency NumberTreeReader to NameTreeReader;
}
