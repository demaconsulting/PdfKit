package PdfKitCore_StandardEncodings {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_AfmParser::*;
    private import PdfKitCore_PdfException::*;

    part def StandardEncodings {
        doc /* The single-byte base encodings: WinAnsiEncoding, StandardEncoding (from the Helvetica AFM codes), MacRomanEncoding and MacExpertEncoding (Annex D glyph-name tables), and the built-in encodings of Symbol and ZapfDingbats, mapped to Unicode through the Adobe glyph lists (with Greek aliases for Symbol and the multi-character Adobe Glyph List entries), and access to the embedded font data files and Adobe's notice. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/StandardEncodings.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/BaseEncodingTables.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/FontDataResources.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/StandardEncodingsTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/standard-encodings.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/standard-encodings.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/standard-encodings.yaml");
        }
    }

    // Reads the character codes of the Helvetica AFM file for StandardEncoding
    dependency StandardEncodings to AfmParser;

    // Reports malformed glyph lists
    dependency StandardEncodings to PdfException;
}
