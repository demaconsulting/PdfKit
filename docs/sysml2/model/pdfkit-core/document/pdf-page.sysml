package PdfKitCore_PdfPage {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_ChangeTracker::*;
    private import PdfKitCore_PdfContentBuilder::*;
    private import PdfKitCore_ResourceRegistry::*;
    private import PdfKitCore_PdfContentParser::*;
    private import PdfKitCore_PdfContentOperation::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfPageLabels::*;

    part def PdfPage {
        doc /* One page with its dictionary, effective and settable geometry as normalized rectangles, resources, content streams decoded and joined in order within a 64 MiB default limit that the caller can change, content that can be replaced, appended to, read and stored as an editable list of content operations, or built with a content builder (with the page content target that isolates appended content and gives the page its own resources), the page-space quadrilateral of a transformed rectangle with its corners in their own order, the display transformation from page space to the top-left-origin space of the cropped and rotated page with the display size and the display rectangle of page-space shapes, the standard paper sizes, the page's user unit and the display transformation scaled by it on request, the content streams reported with the entries it skips as issues, and the list of its annotations read through its owning document with the entries skipped, and link annotations that open an ASCII URI or go to a page of the same document, with a description, quadrilateral areas, no border, and the print flag, appended to its annotations array and returned as a reference for the structure of a tagged document, and review annotations (notes with replies and review states, free text, and highlight, underline, strikeout, and squiggly underline markups with popups and appearance streams) returned as typed annotations, and its page label as a viewer shows it, asked of its owning document at each read with the decimal page number as the fallback. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfPage.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPage.Links.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPage.Review.cs",
                "src/DemaConsulting.PdfKit.Core/Foundation/PdfPoint.cs",
                "src/DemaConsulting.PdfKit.Core/Foundation/PdfRectangle.cs",
                "src/DemaConsulting.PdfKit.Core/Foundation/PdfQuadrilateral.cs",
                "src/DemaConsulting.PdfKit.Core/Foundation/PdfDisplayRectangle.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPageSize.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PageContentTarget.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfPageTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfPageLinkTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfPageReviewTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Foundation/PdfPointTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Foundation/PdfRectangleTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/document/pdf-page.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-page.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-page.yaml");
        }
    }

    // Loads and decodes the content streams, and creates new ones
    dependency PdfPage to PdfStream;

    // Adds new content streams and link annotations to the owning document
    dependency PdfPage to ChangeTracker;

    // Gives the decimal page number a page has without a label
    dependency PdfPage to PdfPageLabels;

    // Hands out content builders over a page content target and names resources in the page's own dictionary
    dependency PdfPage to PdfContentBuilder;
    dependency PdfPage to ResourceRegistry;

    // Parses the joined content into content operations and serializes edited operation lists
    dependency PdfPage to PdfContentParser;
    dependency PdfPage to PdfContentOperation;

    // Transforms rectangles into quadrilaterals and page space into display space
    dependency PdfPage to PdfMatrix;

    // Lists its annotations (PdfAnnotation imports PdfPage, so the qualified name is used here)
    dependency PdfPage to PdfKitCore_PdfAnnotation::PdfAnnotation;

    // Writes the dictionaries and appearance streams of its review annotations (ReviewAnnotationWriter imports PdfPage, so the qualified name is used here)
    dependency PdfPage to PdfKitCore_ReviewAnnotationWriter::ReviewAnnotationWriter;

    // Keeps the owning document, through which annotations resolve destinations (PdfDocument imports PdfPage, so the qualified name is used here)
    dependency PdfPage to PdfKitCore_PdfDocument::PdfDocument;

    // Keeps the ancestry the page tree walk recorded (PageTree imports PdfPage, so the qualified name is used here)
    dependency PdfPage to PdfKitCore_PageTree::PageTree;

    // Reads and writes /Contents, rectangle arrays, /Rotate, and the link annotations (the URI and description strings)
    dependency PdfPage to PdfDictionary;
    dependency PdfPage to PdfArray;
    dependency PdfPage to PdfName;
    dependency PdfPage to PdfString;
    dependency PdfPage to PdfObject;

    // Reports content beyond the limit
    dependency PdfPage to PdfException;

    // Reports the content entries it skips as extraction issues (the unit owning the issue type; the qualified name avoids a cyclic import)
    dependency PdfPage to PdfKitCore_PdfTextExtractor::PdfTextExtractor;
}
