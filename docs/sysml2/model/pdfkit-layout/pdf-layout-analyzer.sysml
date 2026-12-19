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
    private import PdfKitLayout_GeometricRegions::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfTextExtractor::*;
    private import PdfKitCore_PdfImageExtractor::*;
    private import PdfKitCore_PdfStructureTree::*;
    private import PdfKitCore_PdfLogicalStructure::*;
    private import PdfKitCore_PdfStructureContent::*;
    private import PdfKitCore_PdfAnnotation::*;

    part def PdfLayoutAnalyzer {
        doc /* The public facade of the layout analysis library: validates the options and resolves them into the analysis settings; reads the structure tree once and, in automatic mode with a usable tree, the logical structure (the whole document, or each requested page on its own); lays out each page whose structure verdict is usable from the structure and every other page by geometry (text and image extraction, artifacts as decorations, words, lines, and blocks, header and footer detection across the analyzed geometric pages, columns, figures, and one reading order of blocks and figures); analyzes one page on its own and caller-extracted letters by the same geometry path; and reports the document and page results with their source, coverage, body font size, limit flags, and issues (PdfKitCore's extraction issues, the structure tree's issues attributed to the pages that have the elements, the layout's own limits, and the unmapped glyph count with one issue per font); handles the text a reader cannot see as the hidden text option says (included, marked with word splitting, or excluded, forwarding the effective text and optional content options to both paths and to caller-supplied content options, and filtering caller-extracted letters), keeps text of undetermined visibility as visible text and flags its words and blocks, counts the hidden and the undetermined glyphs per page, reason, and document, and reports a hidden text issue; on request reads the text of annotations (form field values, free text, stamps) by a separate extraction pass and reports it as separate annotation text items apart from the body and the structure coverage, also for caller-extracted letters that have a source annotation; exposes the structured regions the structure layout reports next to the items, with the outermost region of an item; gives the words and the text of a page under a region (quadrilaterals, rectangles in page or display space) and under text markup annotations and links by PdfKitCore's overlap rule applied to the letters of each word; and takes a cancellation token that it polls between pages and stages and passes to the structure reading, the extraction, and the layout units; and links the blocks of a paragraph that a column or page break cuts (by the structure element when tagged, otherwise by the end and start of the text and the style of the blocks), giving each block its page index; infers the heading level of the blocks of geometry pages from their font size and weight against the body text of the analyzed pages (short standalone blocks that are clearly larger, or bold lines introducing text, ranked by size to levels 1 to 6, never over the structure's level, switched off by an option) and reports where a level comes from; counts the letters whose text is a private use character per page and document with one issue per font; and tells for each page whether its content is text, the invisible text layer of a scan, a page-sized image without text, or nothing, and whether it is probably scanned. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutAnalyzer.cs",
                "src/DemaConsulting.PdfKit.Layout/AnnotationLayout.cs",
                "src/DemaConsulting.PdfKit.Layout/BlockContinuation.cs",
                "src/DemaConsulting.PdfKit.Layout/HeadingInference.cs",
                "src/DemaConsulting.PdfKit.Layout/PageContentClassifier.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutContentKind.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutHeadingSource.cs",
                "src/DemaConsulting.PdfKit.Layout/LayoutIssues.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutOptions.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutAnnotationText.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutAnnotationExtensions.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutMode.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutSource.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutDocument.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutPage.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutPage.Text.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Layout.Tests/PdfLayoutAnalyzerTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/PdfLayoutPageTextTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/BlockContinuationTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/HeadingInferenceTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/VisibleBodySizeTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/LayoutTextQualityTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/LayoutPageContentTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/TestSupport/AnnotationTestFile.cs"
            );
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

    // Detects the tables and lists of geometry pages when asked, and applies and joins them
    dependency PdfLayoutAnalyzer to GeometricRegions;

    // Analyzes the pages of an open document
    dependency PdfLayoutAnalyzer to PdfDocument;

    // Uses each page's index, display transformation, and size
    dependency PdfLayoutAnalyzer to PdfPage;

    // Extracts the letters of geometric pages, with their issues, unmapped glyph count, and hidden text handling and counts, and the text of annotations by a separate pass
    dependency PdfLayoutAnalyzer to PdfTextExtractor;

    // Extracts the drawn images of geometric pages, with the limit issues of the image pass
    dependency PdfLayoutAnalyzer to PdfImageExtractor;

    // Reads the structure tree once to decide whether the structure is worth reading, and attributes its issues to pages
    dependency PdfLayoutAnalyzer to PdfStructureTree;

    // Reads the logical structure and the per-page usability verdicts
    dependency PdfLayoutAnalyzer to PdfLogicalStructure;

    // Reports the structure coverage of each page and passes the content options
    dependency PdfLayoutAnalyzer to PdfStructureContent;

    // Reports the annotation (and its field name and source) of each annotation text item
    dependency PdfLayoutAnalyzer to PdfAnnotation;
}