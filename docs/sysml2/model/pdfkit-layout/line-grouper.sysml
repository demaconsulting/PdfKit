package PdfKitLayout_LineGrouper {
    private import SoftwareItemMetadata::*;
    private import PdfKitLayout_LayoutGeometry::*;
    private import PdfKitLayout_WordGrouper::*;

    part def LineGrouper {
        doc /* Groups the words of a page into lines: per text direction, words whose bands across the baseline overlap the row's main band enough form a row (so superscripts and subscripts stay in their line), and each row is split into lines at gaps wider than a size-relative threshold (column gutters and table cells); lines are ordered along the baseline with their text, bounds, direction, and font statistics; classifies the words of each line as superscript, subscript, or neither from their size and baseline against the line's reference text, with option thresholds and a switch; with its options and the public line result; polls a cancellation token before each row. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Layout/LineGrouper.cs",
                "src/DemaConsulting.PdfKit.Layout/LineGrouper.Scripts.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutLine.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLineOptions.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Layout.Tests/LineGrouperTests.cs");
            designFiles = ("docs/design/pdfkit-layout/line-grouper.md");
            verificationFiles = ("docs/verification/pdfkit-layout/line-grouper.md");
            requirementFiles = ("docs/reqstream/pdfkit-layout/line-grouper.yaml");
        }
    }

    // Uses the frame geometry, the shared statistics, and the font statistics of lines
    dependency LineGrouper to LayoutGeometry;

    // Groups the words the word grouper produces
    dependency LineGrouper to WordGrouper;
}
