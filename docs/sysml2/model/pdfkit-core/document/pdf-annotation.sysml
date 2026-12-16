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
    private import PdfKitCore_PdfForm::*;
    private import PdfKitCore_PdfContentInterpreter::*;
    private import PdfKitCore_PdfTextExtractor::*;

    part def PdfAnnotation {
        doc /* Reads the annotations of a page into typed read-only snapshots (links with their action, destination, and quadrilaterals; highlight, underline, squiggly, and strikeout text markup with oriented quadrilaterals; popups; text notes with their open flag, icon, state, and state model; free text with its default appearance, rich text, intent, and justification; other types generically) with their rectangles in page and display space, common and markup entries, flags, popup, parent, and reply relationships among the page's annotations (indexed once per page), and the review state of an annotation resolved from its state-change replies (the latest Review and Marked state with author and date), and tells whether an annotation is visible by evaluating its optional content entry, skipping and reporting malformed entries without throwing; selects the normal, rollover, or down appearance stream an annotation shows (a stream, or the state its appearance state, its form field's value, or Off names, falling back to the normal appearance) and maps it into the annotation's rectangle as ISO 32000-2 section 12.5.5 specifies, giving the fit matrix and the form-to-page matrix, and refusing degenerate or overflowing geometry with a reason; and gives, for a text markup annotation and a link, the letters and the text of a page's text under its quadrilaterals (or its rectangle when it has none) by an overlap rule. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfAnnotation.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAnnotation.Appearance.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAnnotation.Review.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAnnotation.Added.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAnnotationReviewState.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAppearance.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAppearanceKind.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfLinkAnnotation.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfTextMarkupAnnotation.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPopupAnnotation.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfTextAnnotation.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfFreeTextAnnotation.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfTextJustification.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAnnotationFlags.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfAnnotationTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfAnnotationReviewTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfAnnotationAppearanceTests.cs"
            );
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

    // Finds the form field of a widget for the appearance state of a widget without an appearance state
    dependency PdfAnnotation to PdfForm;

    // Reads a form's matrix as the interpreter does, so that the appearance map agrees with running the form
    dependency PdfAnnotation to PdfContentInterpreter;

    // Selects the letters under the annotation from the page's text, with the overlap rule and the text joining
    dependency PdfAnnotation to PdfTextExtractor;

    // Reads annotation dictionaries, rectangles, QuadPoints, names, strings, numbers, and references
    dependency PdfAnnotation to PdfDictionary;
    dependency PdfAnnotation to PdfArray;
    dependency PdfAnnotation to PdfName;
    dependency PdfAnnotation to PdfString;
    dependency PdfAnnotation to PdfObject;

    // Skips entries that cannot be loaded
    dependency PdfAnnotation to PdfException;
}