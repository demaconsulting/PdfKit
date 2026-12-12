package PdfKitCore_PdfStructureTree {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfStructureElement::*;
    private import PdfKitCore_PdfStructureAttribute::*;
    private import PdfKitCore_StructureRoleMap::*;
    private import PdfKitCore_NumberTreeReader::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfAnnotation::*;
    private import PdfKitCore_PdfTextExtractor::*;
    private import PdfKitCore_PdfImageExtractor::*;
    private import PdfKitCore_PdfContentDevice::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;

    part def PdfStructureTree {
        doc /* The public entry point of the structure subsystem: reads a document's mark information and its structure tree with a bounded walk without recursion (cycles cut, shared elements read once, depth and node limits, truncation and issues reported, at most 1,024 issues kept), the page and language inherited as each node is built, the role map, namespaces, and next parent tree key; enumerates elements in tree order; resolves standard types and class attributes; finds elements by identifier through the ID tree and from page, form, annotation, letter, and image content through the parent tree, read once; judges usability; and classifies extracted content by its innermost artifact or MCID sequence into keys of the content stream that owns it; and overloads that honor a cancellation token by throwing. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Structure/PdfStructureTree.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/StructureTreeReader.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/ContentOwnerKey.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfMarkInfo.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfStructureReadOptions.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfStructureIssue.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfStructureIssueKind.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Structure/PdfStructureTreeTests.cs");
            designFiles = ("docs/design/pdfkit-core/structure/pdf-structure-tree.md");
            verificationFiles = ("docs/verification/pdfkit-core/structure/pdf-structure-tree.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/structure/pdf-structure-tree.yaml");
        }
    }

    // Builds the elements, content references, and attributes of the tree, resolving types through the role maps
    dependency PdfStructureTree to PdfStructureElement;
    dependency PdfStructureTree to PdfStructureAttribute;
    dependency PdfStructureTree to StructureRoleMap;

    // Reads the parent tree and the ID tree, and resolves damaged objects tolerantly
    dependency PdfStructureTree to NumberTreeReader;
    dependency PdfStructureTree to NameTreeReader;
    dependency PdfStructureTree to PdfException;

    // Reads the catalog, maps /Pg to the document's pages, and looks up annotations' parent tree keys
    dependency PdfStructureTree to PdfDocument;
    dependency PdfStructureTree to PdfPage;
    dependency PdfStructureTree to PdfAnnotation;

    // Classifies extracted letters and images by their marked content and the content scope it belongs to
    dependency PdfStructureTree to PdfTextExtractor;
    dependency PdfStructureTree to PdfImageExtractor;
    dependency PdfStructureTree to PdfContentDevice;

    // Reads the tree's dictionaries, arrays, names, strings, and streams
    dependency PdfStructureTree to PdfDictionary;
    dependency PdfStructureTree to PdfArray;
    dependency PdfStructureTree to PdfName;
    dependency PdfStructureTree to PdfString;
    dependency PdfStructureTree to PdfStream;
    dependency PdfStructureTree to PdfObject;
}
