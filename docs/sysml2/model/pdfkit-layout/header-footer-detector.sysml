package PdfKitLayout_HeaderFooterDetector {
    private import SoftwareItemMetadata::*;
    private import PdfKitLayout_LayoutGeometry::*;
    private import PdfKitLayout_WordGrouper::*;
    private import PdfKitLayout_LineGrouper::*;
    private import PdfKitLayout_BlockSegmenter::*;

    part def HeaderFooterDetector {
        doc /* Finds the running headers, footers, page numbers, and margin texts that repeat across pages (Klampfl et al. 2014, after Dejean and Meunier): the first blocks from each page edge are scored against the same ordering of the neighboring pages, and of the pages two away for odd and even pages, by the product of their bounds overlap and the edit similarity of their texts with digits treated as equal; blocks scoring above the threshold become decoration candidates, which are kept only when the document has at least three pages (two for page numbers), the candidate lies in the top or bottom page margin band beyond the body's first or last block or beside the body, and the page keeps some body, and are then classified as page numbers by their text, margin text by their position beside the body, or headers and footers by their position; and turns the letters of each artifact marked-content sequence into one decoration classified by its subtype or text; with its options and the public decoration result; polls a cancellation token before each page and artifact sequence. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Layout/HeaderFooterDetector.cs",
                "src/DemaConsulting.PdfKit.Layout/HeaderFooterPage.cs",
                "src/DemaConsulting.PdfKit.Layout/HeaderFooterResult.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutDecoration.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutDecorationKind.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfHeaderFooterOptions.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Layout.Tests/HeaderFooterDetectorTests.cs");
            designFiles = ("docs/design/pdfkit-layout/header-footer-detector.md");
            verificationFiles = ("docs/verification/pdfkit-layout/header-footer-detector.md");
            requirementFiles = ("docs/reqstream/pdfkit-layout/header-footer-detector.yaml");
        }
    }

    // Uses the glyphs with their artifact sequences and subtypes, the overlap helper, and the option checks
    dependency HeaderFooterDetector to LayoutGeometry;

    // Groups the letters of each artifact sequence into words and lines
    dependency HeaderFooterDetector to WordGrouper;
    dependency HeaderFooterDetector to LineGrouper;

    // Compares the blocks of the pages and forms the block of each decoration
    dependency HeaderFooterDetector to BlockSegmenter;
}
