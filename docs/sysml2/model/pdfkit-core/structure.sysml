package PdfKitCore_StructureSubsystem {
    public import PdfKitCore_PdfStructureTree::*;
    public import PdfKitCore_PdfStructureElement::*;
    public import PdfKitCore_PdfStructureAttribute::*;
    public import PdfKitCore_StructureRoleMap::*;
    public import PdfKitCore_PdfStructureContent::*;
    public import PdfKitCore_PdfLogicalStructure::*;
    private import SoftwareItemMetadata::*;

    part def StructureSubsystem {
        doc /* Reads the logical structure of tagged PDF documents: the mark information, the structure tree of elements in logical order with marked-content and object references, standard types resolved through the role maps and PDF 2.0 namespaces, properties with inherited page and language, own and class attributes with the standard table, list, and layout attributes, and lookups by identifier and from content through the parent tree; the tree linked to each page's extracted letters, images, and annotations in both directions, with artifacts, unreferenced content, and coverage; and the logical reading order of a document or page with element content and text across pages and a usability verdict per page and for the whole; bounded and cycle-safe against hostile trees, with issues reported and a usability verdict. The tree is read only; no structure is written. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Structure/StructureSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/structure.md");
            verificationFiles = ("docs/verification/pdfkit-core/structure.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/structure.yaml");
        }

        part pdfStructureTree : PdfStructureTree;
        part pdfStructureElement : PdfStructureElement;
        part pdfStructureAttribute : PdfStructureAttribute;
        part structureRoleMap : StructureRoleMap;
        part pdfStructureContent : PdfStructureContent;
        part pdfLogicalStructure : PdfLogicalStructure;
    }
}
