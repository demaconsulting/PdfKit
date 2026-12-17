package PdfKitLayout_BlockSegmenter {
    private import SoftwareItemMetadata::*;
    private import PdfKitLayout_LayoutGeometry::*;
    private import PdfKitLayout_WordGrouper::*;
    private import PdfKitLayout_LineGrouper::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfLogicalStructure::*;
    private import PdfKitCore_PdfTextExtractor::*;

    part def BlockSegmenter {
        doc /* Segments the lines of a page into text blocks (paragraphs, headings, captions): per text direction, lines are linked to their nearest compatible neighbor below when each is the other's only column-consistent candidate, so chains never cross a column boundary or a change of font size, and each chain is split at paragraph gaps and indented paragraph starts; detects the page's columns from the extents of the blocks that do not span columns; and provides the public item model shared by text and figures (the item base with its kind, reading and content indexes, and structure properties, the block with its text, font statistics, line spacing, column, line-break or joined text with soft-hyphen removal and optional de-hyphenation, and the column), the content-order key shared by text and images, and the block and block-text options; polls a cancellation token while it segments and detects columns. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Layout/BlockSegmenter.cs",
                "src/DemaConsulting.PdfKit.Layout/BlockSegmenter.Columns.cs",
                "src/DemaConsulting.PdfKit.Layout/LayoutContentKey.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutItem.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutItemKind.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutBlock.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutColumn.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfBlockOptions.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfBlockTextOptions.cs",
                "src/DemaConsulting.PdfKit.Layout/HyphenatedBreak.cs",
                "src/DemaConsulting.PdfKit.Layout/WordEvidence.cs",
                "src/DemaConsulting.PdfKit.Layout/LayoutTextContext.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Layout.Tests/BlockSegmenterTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/BlockTextNormalizationTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/HyphenatedBreakTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/WordEvidenceTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/BlockTextOptionsTests.cs"
            );
            designFiles = ("docs/design/pdfkit-layout/block-segmenter.md");
            verificationFiles = ("docs/verification/pdfkit-layout/block-segmenter.md");
            requirementFiles = ("docs/reqstream/pdfkit-layout/block-segmenter.yaml");
        }
    }

    // Uses the frame geometry, the neighbor grid, the shared statistics, the option checks, and the font statistics
    dependency BlockSegmenter to LayoutGeometry;

    // Segments the lines the line grouper produces, whose words come from the word grouper
    dependency BlockSegmenter to LineGrouper;
    dependency BlockSegmenter to WordGrouper;

    // Blocks expose their letters and display bounds from the extracted letters and display rectangles
    dependency BlockSegmenter to PdfTextExtractor;
    dependency BlockSegmenter to PdfPage;

    // Items carry the structure type name and the logical element they come from on structured pages
    dependency BlockSegmenter to PdfName;
    dependency BlockSegmenter to PdfLogicalStructure;
}
