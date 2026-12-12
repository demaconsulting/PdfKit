package PdfKitLayout_ReadingOrderDetector {
    private import SoftwareItemMetadata::*;
    private import PdfKitLayout_LayoutGeometry::*;
    private import PdfKitLayout_BlockSegmenter::*;
    private import PdfKitCore_PdfPage::*;

    part def ReadingOrderDetector {
        doc /* Orders the items of a page (text blocks and image figures alike) for reading: measures them in the page's reading frame (the dominant text direction rounded to a quarter turn), relates every pair by Allen's interval relations on both axes with a tolerance relative to the body font size, adds an edge for an item above another in the same column band and for an item left of another unless a third item spanning both separates them vertically, sorts the graph topologically with the shared content order as tie-breaker, breaks cycles deterministically, and orders a page beyond the item limit approximately and flags it; numbers the ordered items; with Allen's relations and its options; polls a cancellation token while it builds and sorts the relation graph. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Layout/ReadingOrderDetector.cs",
                "src/DemaConsulting.PdfKit.Layout/IntervalRelation.cs",
                "src/DemaConsulting.PdfKit.Layout/IntervalRelations.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfReadingOrderOptions.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Layout.Tests/ReadingOrderDetectorTests.cs");
            designFiles = ("docs/design/pdfkit-layout/reading-order-detector.md");
            verificationFiles = ("docs/verification/pdfkit-layout/reading-order-detector.md");
            requirementFiles = ("docs/reqstream/pdfkit-layout/reading-order-detector.yaml");
        }
    }

    // Uses the frames, the statistics, and the option checks
    dependency ReadingOrderDetector to LayoutGeometry;

    // Orders the layout items (blocks and figures) by their bounds and content keys and numbers them; uses the
    // dominant direction of the blocks
    dependency ReadingOrderDetector to BlockSegmenter;

    // Measures the items' display rectangles
    dependency ReadingOrderDetector to PdfPage;
}
