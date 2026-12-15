package PdfKitCore_PdfGlyphRun {
    private import SoftwareItemMetadata::*;

    part def PdfGlyphRun {
        doc /* The public shaped glyph run that callers produce with their own shaping engine: glyph IDs with optional advances, offsets (PdfPoint), and cluster-to-text mapping (one to one, ligatures, decompositions, and many to many), checked completely and kept immutable, giving each cluster's text to its first glyph and laying the run out as TJ adjustments and text-rise segments relative to the font's widths. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Content/PdfGlyphRun.cs",
                "src/DemaConsulting.PdfKit.Core/Content/GlyphRunSegment.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Content/PdfGlyphRunTests.cs");
            designFiles = ("docs/design/pdfkit-core/content/pdf-glyph-run.md");
            verificationFiles = ("docs/verification/pdfkit-core/content/pdf-glyph-run.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/content/pdf-glyph-run.yaml");
        }
    }

    // Holds the offsets of the glyphs as PdfPoint values; qualified, because PdfPage imports the content units
    dependency PdfGlyphRun to PdfKitCore_PdfPage::PdfPage;
}
