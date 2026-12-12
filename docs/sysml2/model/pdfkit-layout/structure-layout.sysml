package PdfKitLayout_StructureLayout {
    private import SoftwareItemMetadata::*;
    private import PdfKitLayout_LayoutGeometry::*;
    private import PdfKitLayout_WordGrouper::*;
    private import PdfKitLayout_LineGrouper::*;
    private import PdfKitLayout_BlockSegmenter::*;
    private import PdfKitLayout_FigureDetector::*;
    private import PdfKitLayout_ReadingOrderDetector::*;
    private import PdfKitLayout_HeaderFooterDetector::*;
    private import PdfKitCore_PdfLogicalStructure::*;
    private import PdfKitCore_PdfStructureContent::*;
    private import PdfKitCore_PdfTextExtractor::*;
    private import PdfKitCore_PdfImageExtractor::*;
    private import PdfKitCore_PdfContentDevice::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfName::*;

    part def StructureLayout {
        doc /* Lays out a page from the tagged structure of its document: walks the logical elements with content on the page depth first in logical order with an explicit stack, using a page range computed once per element subtree; lays out paragraph-like elements (without block-level children) as one block of their text, inline descendants included, with lines in logical order; figure-like elements as one figure with their first drawn image, alternate description, text, and letters; and the runs of text and the images directly under containers as items of the container's type; gives each item the standard structure type, heading level, and element; puts the page's letters back into content order by their content location before projecting them, keeping the first ones up to the letter limit; groups and orders the content the structure misses by geometry after the structured items; and turns artifacts into decorations when they are honored; records which pages each indirect element has content of its own on, so that structure tree issues can be attributed to pages, and reports when the letter limit cut a page; builds, when the settings ask for it, the structured regions of the page (tables with caption, rows, cells, grid columns, spans, and header flags; lists with items, labels, bodies, and nested regions; nested regions to a fixed depth) by grouping the numbered items under their structure elements, with the identity of each region's element and the positions of its rows or items in the whole table or list; polls a cancellation token while it is constructed and while it lays a page out; with the resolved analysis settings and the page result it returns. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Layout/StructureLayout.cs",
                "src/DemaConsulting.PdfKit.Layout/StructureRegions.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutRegion.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutRegionKind.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutTable.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutTableRow.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutTableCell.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutList.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutListItem.cs",
                "src/DemaConsulting.PdfKit.Layout/StructurePage.cs",
                "src/DemaConsulting.PdfKit.Layout/LayoutSettings.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Layout.Tests/StructureLayoutTests.cs");
            designFiles = ("docs/design/pdfkit-layout/structure-layout.md");
            verificationFiles = ("docs/verification/pdfkit-layout/structure-layout.md");
            requirementFiles = ("docs/reqstream/pdfkit-layout/structure-layout.yaml");
        }
    }

    // Projects the page's letters into glyphs with content indexes and uses the geometry helpers
    dependency StructureLayout to LayoutGeometry;

    // Groups the letters of each structured item and of the missed content into words
    dependency StructureLayout to WordGrouper;

    // Groups those words into lines, ordered by the logical order of their letters
    dependency StructureLayout to LineGrouper;

    // Builds the structured blocks and segments the missed content into blocks
    dependency StructureLayout to BlockSegmenter;

    // Builds figures with content keys, and finds the figures among the images the structure misses
    dependency StructureLayout to FigureDetector;

    // Orders the content the structure misses by geometry
    dependency StructureLayout to ReadingOrderDetector;

    // Turns the page's artifacts into decorations
    dependency StructureLayout to HeaderFooterDetector;

    // Walks the logical elements and their content, and reads the page's artifacts and missed content
    dependency StructureLayout to PdfLogicalStructure;

    // Reads the artifacts of the page with their letters and images
    dependency StructureLayout to PdfStructureContent;

    // Lays out the letters the logical reading extracted
    dependency StructureLayout to PdfTextExtractor;

    // Lays out the images the logical reading found
    dependency StructureLayout to PdfImageExtractor;

    // Puts letters back into content order by their content location
    dependency StructureLayout to PdfContentDevice;

    // Uses the page's display transformation and size
    dependency StructureLayout to PdfPage;

    // Reports the structure types of the items
    dependency StructureLayout to PdfName;
}