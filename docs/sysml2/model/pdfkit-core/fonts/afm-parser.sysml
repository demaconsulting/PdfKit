package PdfKitCore_AfmParser {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;

    part def AfmParser {
        doc /* Reads Adobe Font Metrics files: the font-wide values, the character codes, widths, and glyph names, and the horizontal kerning pairs, rejecting malformed data. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/AfmParser.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/AfmFontMetrics.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/AfmParserTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/afm-parser.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/afm-parser.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/afm-parser.yaml");
        }
    }

    // Reports malformed font metrics
    dependency AfmParser to PdfException;
}
