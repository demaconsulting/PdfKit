package PdfKitCore_PdfStructureContent {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfStructureTree::*;
    private import PdfKitCore_PdfStructureElement::*;
    private import PdfKitCore_PdfTextExtractor::*;
    private import PdfKitCore_PdfImageExtractor::*;
    private import PdfKitCore_PdfContentDevice::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfAnnotation::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;

    part def PdfStructureContent {
        doc /* Links a structure tree to one page's content: extracts the page's letters and images (or takes the caller's results) and annotations, classifies each by its innermost artifact or MCID sequence (memoized per sequence) into shared groups per marked-content key of the page or form stream, per form XObject without MCIDs, and per image XObject, gives each group to the first reference in tree order (marked-content references to their key, object references to an annotation, image, or form), and gives each element's letters, images, annotations, and text in logical order (replacement text and spans applied, bounded by the text length limit), the element of each letter, image, and annotation (forward, then the parent tree), the artifacts in content order with their type, subtype, bounding box, and attached edges (bounded and read once per array), the unreferenced content, the empty references, and the coverage counts and text coverage; the extraction issues of the page's text and images, and an overload that honors a cancellation token by throwing. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Structure/PdfStructureContent.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfStructureContentOptions.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfArtifact.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfStructureCoverage.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Structure/PdfStructureContentTests.cs");
            designFiles = ("docs/design/pdfkit-core/structure/pdf-structure-content.md");
            verificationFiles = ("docs/verification/pdfkit-core/structure/pdf-structure-content.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/structure/pdf-structure-content.yaml");
        }
    }

    // Links the tree's references of the page, classifies content into marked-content keys, and falls back to the
    // tree's parent tree for reverse lookups
    dependency PdfStructureContent to PdfStructureTree;
    dependency PdfStructureContent to PdfStructureElement;

    // Extracts the page's letters and images, whose marked content, scopes, and locations decide their owner
    dependency PdfStructureContent to PdfTextExtractor;
    dependency PdfStructureContent to PdfImageExtractor;
    dependency PdfStructureContent to PdfContentDevice;

    // Reads the page's annotations, checks the page belongs to the tree's document, and reads artifact properties
    dependency PdfStructureContent to PdfAnnotation;
    dependency PdfStructureContent to PdfPage;
    dependency PdfStructureContent to PdfDocument;
    dependency PdfStructureContent to NameTreeReader;
    dependency PdfStructureContent to PdfDictionary;
    dependency PdfStructureContent to PdfArray;
    dependency PdfStructureContent to PdfName;
    dependency PdfStructureContent to PdfStream;
    dependency PdfStructureContent to PdfObject;
}
