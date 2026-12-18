package PdfKitCore_PdfUaChecker {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfStructureTree::*;
    private import PdfKitCore_PdfStructureElement::*;
    private import PdfKitCore_PdfStructureContent::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfAnnotation::*;
    private import PdfKitCore_PdfDocumentFont::*;
    private import PdfKitCore_PdfDocumentInfo::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfDictionary::*;

    part def PdfUaChecker {
        doc /* Looks for common structural problems that keep a document from being accessible and from conforming to PDF/UA, as a checker and not a validator: the document-level language, title, title display, and PDF/UA identification; a document that is not tagged or whose structure is unreliable; figures and formulas without a description; table rows and cells outside their parents and tables with irregular rows or headers without scope; lists and headings in the wrong structure; untagged page content; text in fonts that are not embedded or that shows the .notdef glyph; annotations without a description; and annotations outside the structure with a tab order that does not follow it, each reported as a PdfUaIssue of a PdfUaIssueKind with its page. Also writes and reads the PDF/UA identification (pdfuaid:part) and the title (dc:title) in the XMP metadata. Never changes the document. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/StructureWriting/PdfUaChecker.cs",
                "src/DemaConsulting.PdfKit.Core/StructureWriting/PdfUaIssue.cs",
                "src/DemaConsulting.PdfKit.Core/StructureWriting/PdfUaIssueKind.cs",
                "src/DemaConsulting.PdfKit.Core/StructureWriting/PdfUaMetadata.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/StructureWriting/PdfUaCheckerTests.cs");
            designFiles = ("docs/design/pdfkit-core/structure-writing/pdf-ua-checker.md");
            verificationFiles = ("docs/verification/pdfkit-core/structure-writing/pdf-ua-checker.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/structure-writing/pdf-ua-checker.yaml");
        }
    }

    // Reads the structure tree, its elements, and each page's content coverage and unreferenced annotations
    dependency PdfUaChecker to PdfStructureTree;
    dependency PdfUaChecker to PdfStructureElement;
    dependency PdfUaChecker to PdfStructureContent;

    // Reads the catalog, pages, annotations, information dictionary, and XMP metadata, and resolves a page's /Tabs tolerantly
    dependency PdfUaChecker to PdfDocument;
    dependency PdfUaChecker to PdfPage;
    dependency PdfUaChecker to PdfAnnotation;
    dependency PdfUaChecker to PdfDocumentFont;
    dependency PdfUaChecker to PdfDocumentInfo;
    dependency PdfUaChecker to NameTreeReader;
    dependency PdfUaChecker to PdfException;

    // Reads the entries of the catalog and the viewer preferences (through PdfViewerPreferences, the typed view of the title display setting)
    dependency PdfUaChecker to PdfDictionary;
    dependency PdfUaChecker to PdfKitCore_PdfViewerPreferences::PdfViewerPreferences;
    dependency PdfUaChecker to PdfName;
    dependency PdfUaChecker to PdfString;
    dependency PdfUaChecker to PdfObject;
}
