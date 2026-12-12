package PdfKitCore_NameTreeReader {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;

    part def NameTreeReader {
        doc /* Looks a key up in a PDF name tree by bytes, guided by the kids' limits with a full second pass when limits excluded a kid, visiting each node once per pass, at most 32 levels deep and 1,048,576 tree entries per lookup (the root, each kid entry, and each name and value pair, charged before it is resolved), and skipping damaged nodes; also reads every key and value pair of a name tree in tree order within the same bounds; and provides the tolerant resolution shared by the readers of document structure. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Document/NameTreeReader.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/NameTreeReaderTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/name-tree-reader.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/name-tree-reader.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/name-tree-reader.yaml");
        }
    }

    // Reads the nodes, their kids, limits, and name and value pairs, with string or name keys
    dependency NameTreeReader to PdfDictionary;
    dependency NameTreeReader to PdfArray;
    dependency NameTreeReader to PdfString;
    dependency NameTreeReader to PdfName;
    dependency NameTreeReader to PdfObject;

    // Treats objects that cannot be loaded as absent
    dependency NameTreeReader to PdfException;
}