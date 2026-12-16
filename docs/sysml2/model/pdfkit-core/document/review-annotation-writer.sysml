package PdfKitCore_ReviewAnnotationWriter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfDate::*;
    private import PdfKitCore_PdfContentBuilder::*;
    private import PdfKitCore_PdfFormXObject::*;
    private import PdfKitCore_PdfExtGState::*;
    private import PdfKitCore_PdfFont::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfAnnotation::*;

    part def ReviewAnnotationWriter {
        doc /* Writes the review annotations that a page adds (notes and hidden review-state changes, free text, and highlight, underline, strikeout, and squiggly underline markups): the annotation dictionaries with the entries every markup annotation has (rectangle, text, author, subject, creation and modification dates in PDF date format, a generated or given unique name, page, color, opacity below 1, flags with the print flag, and the annotation replied to with its relationship), a popup with a link back to its annotation at a given or default place, and appearance streams drawn as forms in page space (icons of a page with a folded corner or a speech bubble, a filled Multiply blend for a highlight, lines and a zigzag along quadrilaterals, and free text with its background, border, and text wrapped at spaces and line breaks, aligned, and clipped), described to the page by validated options records (the common markup entries, the note with its icon, open state, and review state, and free text with its font, size, color, justification, and border), checking that a reply refers to an indirect annotation of the page and that a review state belongs to its model. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/ReviewAnnotationWriter.cs",
                "src/DemaConsulting.PdfKit.Core/Document/ReviewAppearance.cs",
                "src/DemaConsulting.PdfKit.Core/Document/FreeTextAppearance.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfMarkupAnnotationOptions.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfTextAnnotationOptions.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfFreeTextAnnotationOptions.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAnnotationReplyType.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/ReviewAnnotationWriterTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/review-annotation-writer.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/review-annotation-writer.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/review-annotation-writer.yaml");
        }
    }

    // Reads the page's dictionary, resolver, and object identifier, and appends the annotations it writes
    dependency ReviewAnnotationWriter to PdfPage;

    // Creates the appearance forms of the document
    dependency ReviewAnnotationWriter to PdfDocument;
    dependency ReviewAnnotationWriter to PdfFormXObject;

    // Draws the appearance streams with fonts, colors, paths, and transparency states
    dependency ReviewAnnotationWriter to PdfContentBuilder;
    dependency ReviewAnnotationWriter to PdfExtGState;
    dependency ReviewAnnotationWriter to PdfFont;

    // Formats the creation and modification dates
    dependency ReviewAnnotationWriter to PdfDate;

    // Reads back the annotations it wrote as typed snapshots
    dependency ReviewAnnotationWriter to PdfAnnotation;

    // Writes the annotation dictionaries
    dependency ReviewAnnotationWriter to PdfDictionary;
    dependency ReviewAnnotationWriter to PdfArray;
    dependency ReviewAnnotationWriter to PdfName;
    dependency ReviewAnnotationWriter to PdfString;
    dependency ReviewAnnotationWriter to PdfObject;
}
