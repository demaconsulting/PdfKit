package PdfKitLayout_PdfLayoutAnalyzer {
    private import SoftwareItemMetadata::*;
    private import PdfKitLayout_LayoutGeometry::*;
    private import PdfKitLayout_WordGrouper::*;
    private import PdfKitLayout_LineGrouper::*;
    private import PdfKitLayout_BlockSegmenter::*;
    private import PdfKitLayout_FigureDetector::*;
    private import PdfKitLayout_ReadingOrderDetector::*;
    private import PdfKitLayout_HeaderFooterDetector::*;
    private import PdfKitLayout_StructureLayout::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfTextExtractor::*;
    private import PdfKitCore_PdfImageExtractor::*;
    private import PdfKitCore_PdfStructureTree::*;
    private import PdfKitCore_PdfLogicalStructure::*;
    private import PdfKitCore_PdfStructureContent::*;

    part def PdfLayoutAnalyzer {
        doc /* The public facade of the layout analysis library: validates the options and resolves them into the analysis settings; reads the structure tree once and, in automatic mode with a usable tree, the logical structure (the whole document, or each requested page on its own); lays out each page whose structure verdict is usable from the structure and every other page by geometry (text and image extraction, artifacts as decorations, words, lines, and blocks, header and footer detection across the analyzed geometric pages, columns, figures, and one reading order of blocks and figures); analyzes one page on its own and caller-extracted letters by the same geometry path; and reports the document and page results with their source, coverage, body font size, and limit flags. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutAnalyzer.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutOptions.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutMode.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutSource.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutDocument.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutPage.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Layout.Tests/PdfLayoutAnalyzerTests.cs");
            designFiles = ("docs/design/pdfkit-layout/pdf-layout-analyzer.md");
            verificationFiles = ("docs/verification/pdfkit-layout/pdf-layout-analyzer.md");
            requirementFiles = ("docs/reqstream/pdfkit-layout/pdf-layout-analyzer.yaml");
        }
    }

    // Projects the extracted letters into glyphs, splits out artifacts, and computes body font sizes
    dependency PdfLayoutAnalyzer to LayoutGeometry;

    // Groups the letters of geometric pages into words
    dependency PdfLayoutAnalyzer to WordGrouper;

    // Groups the words of geometric pages into lines
    dependency PdfLayoutAnalyzer to LineGrouper;

    // Segments the lines into blocks and detects the columns of every page
    dependency PdfLayoutAnalyzer to BlockSegmenter;

    // Finds the figures among the images of geometric pages
    dependency PdfLayoutAnalyzer to FigureDetector;

    // Orders the blocks and figures of geometric pages together
    dependency PdfLayoutAnalyzer to ReadingOrderDetector;

    // Finds repeating headers and footers across geometric pages and turns artifacts into decorations
    dependency PdfLayoutAnalyzer to HeaderFooterDetector;

    // Lays out the pages whose structure is usable
    dependency PdfLayoutAnalyzer to StructureLayout;

    // Analyzes the pages of an open document
    dependency PdfLayoutAnalyzer to PdfDocument;

    // Uses each page's index, display transformation, and size
    dependency PdfLayoutAnalyzer to PdfPage;

    // Extracts the letters of geometric pages
    dependency PdfLayoutAnalyzer to PdfTextExtractor;

    // Extracts the drawn images of geometric pages
    dependency PdfLayoutAnalyzer to PdfImageExtractor;

    // Reads the structure tree once to decide whether the structure is worth reading
    dependency PdfLayoutAnalyzer to PdfStructureTree;

    // Reads the logical structure and the per-page usability verdicts
    dependency PdfLayoutAnalyzer to PdfLogicalStructure;

    // Reports the structure coverage of each page and passes the content options
    dependency PdfLayoutAnalyzer to PdfStructureContent;
}