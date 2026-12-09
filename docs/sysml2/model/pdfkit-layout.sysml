package PdfKitLayout {
    public import PdfKitLayout_LayoutGeometry::*;
    public import PdfKitLayout_WordGrouper::*;
    public import PdfKitLayout_LineGrouper::*;
    public import PdfKitLayout_BlockSegmenter::*;
    public import PdfKitLayout_FigureDetector::*;
    public import PdfKitLayout_ReadingOrderDetector::*;
    public import PdfKitLayout_HeaderFooterDetector::*;
    private import SoftwareItemMetadata::*;

    doc
    /*
     * PdfKitLayout is the DemaConsulting.PdfKit.Layout library, the layout analysis library of PdfKit built only
     * on the public API of PdfKitCore. It groups the letters PdfKitCore extracts from a page into words, lines,
     * and blocks, detects columns and repeating headers, footers, and page numbers, and orders the blocks for
     * reading, using the tagged structure of a document where PdfKitCore reports it usable and the page geometry
     * elsewhere. The analysis is bounded and deterministic.
     */

    part def PdfKitLayoutSystem {
        doc /* The PdfKitLayout library system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Layout.Tests/PdfKitLayoutTests.cs");
            designFiles = ("docs/design/pdfkit-layout.md");
            verificationFiles = ("docs/verification/pdfkit-layout.md");
            requirementFiles = ("docs/reqstream/pdfkit-layout.yaml");
        }

        part layoutGeometry : LayoutGeometry;
        part wordGrouper : WordGrouper;
        part lineGrouper : LineGrouper;
        part blockSegmenter : BlockSegmenter;
        part figureDetector : FigureDetector;
        part readingOrderDetector : ReadingOrderDetector;
        part headerFooterDetector : HeaderFooterDetector;
    }
}
