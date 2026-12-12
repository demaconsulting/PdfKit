package PdfKitCore_PdfLogicalStructure {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfStructureTree::*;
    private import PdfKitCore_PdfStructureElement::*;
    private import PdfKitCore_PdfStructureContent::*;
    private import PdfKitCore_PdfTextExtractor::*;
    private import PdfKitCore_PdfImageExtractor::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfAnnotation::*;
    private import PdfKitCore_PdfName::*;

    part def PdfLogicalStructure {
        doc /* The logical reading order of a tagged document or one page: reads the structure tree, extracts and links each page once in page order, and mirrors the tree without recursion as logical elements (type, standard type, heading level, depth, parent, children, own pages, alternate description, replacement text, language) whose content follows the element's kids in order as child elements, text items with their letters and cached text, images, and annotations, each content group appearing at its owning reference only; pruned to the elements with content on the page for one page; element text by the substitution rules within a length limit; per-page and whole coverage, truncation, and usability against a minimum coverage and references that found content, with artifacts and unreferenced content kept on request; each page carries its extraction issues, unmapped glyph count, and hidden glyph count with the count per reason, and the reading overloads honor a cancellation token by throwing. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Structure/PdfLogicalStructure.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfLogicalElement.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfLogicalContent.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfLogicalContentKind.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfLogicalPage.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfLogicalReadingOptions.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Structure/PdfLogicalStructureTests.cs");
            designFiles = ("docs/design/pdfkit-core/structure/pdf-logical-structure.md");
            verificationFiles = ("docs/verification/pdfkit-core/structure/pdf-logical-structure.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/structure/pdf-logical-structure.yaml");
        }
    }

    // Reads the tree, links each page, and mirrors the elements with the content their references own
    dependency PdfLogicalStructure to PdfStructureTree;
    dependency PdfLogicalStructure to PdfStructureElement;
    dependency PdfLogicalStructure to PdfStructureContent;

    // Exposes the letters, images, and annotations of the content items, and the extraction options
    dependency PdfLogicalStructure to PdfTextExtractor;
    dependency PdfLogicalStructure to PdfImageExtractor;
    dependency PdfLogicalStructure to PdfAnnotation;

    // Reads the document's pages, or one page and its document
    dependency PdfLogicalStructure to PdfDocument;
    dependency PdfLogicalStructure to PdfPage;
    dependency PdfLogicalStructure to PdfName;
}
