package PdfKitLayout_WordGrouper {
    private import SoftwareItemMetadata::*;
    private import PdfKitLayout_LayoutGeometry::*;
    private import PdfKitCore_PdfTextExtractor::*;

    part def WordGrouper {
        doc /* Groups the projected letters of a page into words: per text direction, letters on one baseline form a row, and each row is split at explicit spaces and at gaps above a size-relative threshold, derived from the row's own gaps when they form two clusters; duplicates of a simulated bold, combining marks, ligatures, replacement-text spans, and unmapped letters are handled so every letter lands in exactly one word; optionally splits words where the definite hidden state of the letters changes and reports each word's hidden state, whether it holds letters of undetermined visibility, and its reasons; reports each word's monospace state and its baseline shift (superscript or subscript, set by the line grouper); with its options and the public word result; polls a cancellation token before each row. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Layout/WordGrouper.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutWord.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfBaselineShift.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfWordOptions.cs",
                "src/DemaConsulting.PdfKit.Layout/WordTextRules.cs",
                "src/DemaConsulting.PdfKit.Layout/WordTextPart.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Layout.Tests/WordGrouperTests.cs");
            designFiles = ("docs/design/pdfkit-layout/word-grouper.md");
            verificationFiles = ("docs/verification/pdfkit-layout/word-grouper.md");
            requirementFiles = ("docs/reqstream/pdfkit-layout/word-grouper.yaml");
        }
    }

    // Groups projected glyphs by frame coordinates, using the shared statistics and font statistics
    dependency WordGrouper to LayoutGeometry;

    // Words expose the letters they were grouped from
    dependency WordGrouper to PdfTextExtractor;
}
