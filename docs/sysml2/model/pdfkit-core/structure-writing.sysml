package PdfKitCore_StructureWritingSubsystem {
    public import PdfKitCore_PdfStructureBuilder::*;
    public import PdfKitCore_PdfStructureElementBuilder::*;
    public import PdfKitCore_StructureBookkeeper::*;
    public import PdfKitCore_PdfUaChecker::*;
    private import SoftwareItemMetadata::*;

    part def StructureWritingSubsystem {
        doc /* Writes the logical structure of tagged PDF documents: the structure tree root and elements of standard types and of the caller's own types mapped in the role map, with properties, attributes, classes, identifiers, and annotations as object references; the marked-content identifiers and parent tree keys of pages and form XObjects with the parent tree that leads from content back to elements; the ID tree, the catalog's mark information, language, title preference, and the pages' tab order, completed at every save with the objects reused; appending to an existing tree for incremental updates or refusing what cannot be merged; the guard against untagged content; and the PDF/UA identification with a checker for common accessibility problems. The caller decides what each piece of content belongs to; nothing is laid out or inferred. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/StructureWriting/StructureWritingSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/structure-writing.md");
            verificationFiles = ("docs/verification/pdfkit-core/structure-writing.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/structure-writing.yaml");
        }

        part pdfStructureBuilder : PdfStructureBuilder;
        part pdfStructureElementBuilder : PdfStructureElementBuilder;
        part structureBookkeeper : StructureBookkeeper;
        part pdfUaChecker : PdfUaChecker;
    }
}
