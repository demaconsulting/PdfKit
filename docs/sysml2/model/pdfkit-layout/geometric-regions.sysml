package PdfKitLayout_GeometricRegions {
    private import SoftwareItemMetadata::*;
    private import PdfKitLayout_LayoutGeometry::*;
    private import PdfKitLayout_WordGrouper::*;
    private import PdfKitLayout_LineGrouper::*;
    private import PdfKitLayout_BlockSegmenter::*;
    private import PdfKitLayout_FigureDetector::*;
    private import PdfKitLayout_StructureLayout::*;
    private import PdfKitCore_PdfContentDevice::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfName::*;

    part def GeometricRegions {
        doc /* Finds the tables and lists of an untagged page, as an opt-in extension of the geometry path: reads the axis-aligned lines a page draws (stroked line segments, the edges of stroked rectangles, thin filled rectangles) in display space with a content device, bounded by a candidate limit; snaps them into line segments, connects the segments that cross with a disjoint-set forest under a bounded number of crossing tests, makes a grid of each connected set whose drawn edges decide the cells and their spans over empty neighbors, gives each word to the smallest grid cell that holds its center, and reports a grid with enough rows, columns, drawn edges, and filled cells as a ruled table; groups the lines of the remaining words into rows by baseline and finds whitespace tables (consecutive evenly spaced rows of short texts whose vertical whitespace channels and aligned edges make the columns, cut where the spacing jumps and tried again without a first or last row) and lists (lines that start with a bullet glyph or an enumerator at one left edge with continuation lines at the hanging indent, split into a label block and a body block per item); groups the cells and items as blocks that are consecutive in reading order; builds the public tables and lists with a source and a confidence below one, joins a table at the foot of a page with a table of the same columns at the head of the next page, keeps the blocks of regions out of figure captions and paragraph continuation, bounds its work and reports the limits it reached, takes its thresholds from the geometric region options, and polls a cancellation token. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Layout/RulingCollector.cs",
                "src/DemaConsulting.PdfKit.Layout/RuledTableDetector.cs",
                "src/DemaConsulting.PdfKit.Layout/WhitespaceTableDetector.cs",
                "src/DemaConsulting.PdfKit.Layout/ListDetector.cs",
                "src/DemaConsulting.PdfKit.Layout/GeometricRegions.cs",
                "src/DemaConsulting.PdfKit.Layout/RegionAssembly.cs",
                "src/DemaConsulting.PdfKit.Layout/RegionPlans.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfGeometricRegionOptions.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutRegionDetection.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutRegionSource.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Layout.Tests/RuledTableDetectorTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/WhitespaceTableDetectorTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/ListDetectorTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/RegionAssemblyTests.cs"
            );
            designFiles = ("docs/design/pdfkit-layout/geometric-regions.md");
            verificationFiles = ("docs/verification/pdfkit-layout/geometric-regions.md");
            requirementFiles = ("docs/reqstream/pdfkit-layout/geometric-regions.yaml");
        }
    }

    // Uses the statistics, polling, option checks, and the word, line, and block types
    dependency GeometricRegions to LayoutGeometry;

    // Takes the words of the page as the input of the detections
    dependency GeometricRegions to WordGrouper;

    // Groups the words of cells and the lines of items into lines
    dependency GeometricRegions to LineGrouper;

    // Segments the lines of cells and of the remaining text into blocks and orders the blocks
    dependency GeometricRegions to BlockSegmenter;

    // Gives the figure captions the regions whose blocks are not caption candidates
    dependency GeometricRegions to FigureDetector;

    // Builds the public region model it shares with the tagged regions
    dependency GeometricRegions to StructureLayout;

    // Reads the paths of the page as a content device
    dependency GeometricRegions to PdfContentDevice;

    // Maps the paths to display space
    dependency GeometricRegions to PdfPage;

    // Reports the numbering of a list as a name
    dependency GeometricRegions to PdfName;
}
