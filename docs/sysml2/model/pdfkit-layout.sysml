package PdfKitLayout {
    public import PdfKitLayout_LayoutGeometry::*;
    public import PdfKitLayout_WordGrouper::*;
    public import PdfKitLayout_LineGrouper::*;
    public import PdfKitLayout_BlockSegmenter::*;
    public import PdfKitLayout_FigureDetector::*;
    public import PdfKitLayout_ReadingOrderDetector::*;
    public import PdfKitLayout_HeaderFooterDetector::*;
    public import PdfKitLayout_StructureLayout::*;
    public import PdfKitLayout_GeometricRegions::*;
    public import PdfKitLayout_PdfLayoutAnalyzer::*;
    private import SoftwareItemMetadata::*;

    doc
    /*
     * PdfKitLayout is the DemaConsulting.PdfKit.Layout library, the layout analysis library of PdfKit built only
     * on the public API of PdfKitCore. It groups the letters PdfKitCore extracts from a page into words, lines,
     * and blocks, detects columns and repeating headers, footers, and page numbers, keeps the images that are content
     * as figures, and orders blocks and figures together for reading, using the tagged structure of a document where
     * PdfKitCore reports it usable for a page and the page geometry elsewhere. The analysis is bounded and
     * deterministic, reports the issues it found and the glyphs without Unicode text, can keep, mark, or leave out the text
     * a reader cannot see and reports the hidden glyphs, can report the text of annotations such as form field values
     * apart from the reading order, reports the tables and lists of tagged pages as structured regions next to the items, and
     * on request finds the tables and lists of untagged pages by geometry with a source and a confidence,
     * gives the words and text under a region or a highlight or link, and can be cancelled.
     */

    part def PdfKitLayoutSystem {
        doc /* The PdfKitLayout library system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.PdfKit.Layout.Tests/PdfKitLayoutTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/PdfKitLayoutTests.Figures.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/PdfKitLayoutTests.Structure.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/PdfKitLayoutTests.Diagnostics.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/PdfKitLayoutTests.HiddenText.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/PdfKitLayoutTests.AnnotationText.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/PdfKitLayoutTests.Regions.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/PdfKitLayoutTests.RegionText.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/PdfKitLayoutTests.GeometricRegions.cs"
            );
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
        part structureLayout : StructureLayout;
        part geometricRegions : GeometricRegions;
        part analyzer : PdfLayoutAnalyzer;
    }
}
