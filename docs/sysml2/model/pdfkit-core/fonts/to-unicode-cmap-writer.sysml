package PdfKitCore_ToUnicodeCMapWriter {
    private import SoftwareItemMetadata::*;

    part def ToUnicodeCMapWriter {
        doc /* Writes the ToUnicode CMaps that map the two-byte glyph codes of a composite font back to the Unicode text each glyph shows, and glyphs that show no text of their own to no text. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Fonts/ToUnicodeCMapWriter.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/ToUnicodeCMapWriterTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/to-unicode-cmap-writer.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/to-unicode-cmap-writer.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/to-unicode-cmap-writer.yaml");
        }
    }
}