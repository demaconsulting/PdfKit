package PdfKitCore_PdfAnnotation {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfDate::*;
    private import PdfKitCore_PdfAction::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_PdfOptionalContent::*;

    part def PdfAnnotation {
        doc /* Reads the annotations of a page into typed read-only snapshots (links with their action, destination, and quadrilaterals; highlight, underline, squiggly, and strikeout text markup with oriented quadrilaterals; popups; other types generically) with their rectangles in page and display space, common and markup entries, flags, and popup, parent, and reply relationships among the page's annotations, and tells whether an annotation is visible by evaluating its optional content entry, skipping and reporting malformed entries without throwing. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfAnnotation.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfLinkAnnotation.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfTextMarkupAnnotation.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPopupAnnotation.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAnnotationFlag.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAnnotationIssue.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfAnnotationTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-annotation.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-annotation.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-annotation.yaml");
        }
    }

    // Reads the page's /Annots, resolver, owning document, and display transformation, and its rectangle and quadrilateral types
    dependency PdfAnnotation to PdfPage;

    // Maps rectangles into display space
    dependency PdfAnnotation to PdfMatrix;

    // Reads link actions and destinations, resolved in the owning document
    dependency PdfAnnotation to PdfAction;
    dependency PdfAnnotation to PdfDocument;

    // Parses the modification date
    dependency PdfAnnotation to PdfDate;

    // Resolves every entry tolerantly
    dependency PdfAnnotation to NameTreeReader;

    // Evaluates the optional content entry against the document's optional content
    dependency PdfAnnotation to PdfOptionalContent;

    // Reads annotation dictionaries, rectangles, QuadPoints, names, strings, numbers, and references
    dependency PdfAnnotation to PdfDictionary;
    dependency PdfAnnotation to PdfArray;
    dependency PdfAnnotation to PdfName;
    dependency PdfAnnotation to PdfString;
    dependency PdfAnnotation to PdfObject;

    // Skips entries that cannot be loaded
    dependency PdfAnnotation to PdfException;
}