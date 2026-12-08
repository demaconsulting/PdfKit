package PdfKitCore_StandardEncodings {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;

    part def StandardEncodings {
        doc /* WinAnsiEncoding, the built-in encodings of Symbol and ZapfDingbats mapped to Unicode through the Adobe glyph lists (with Greek aliases for Symbol), and access to the embedded font data files and Adobe's notice. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/StandardEncodings.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/FontDataResources.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/StandardEncodingsTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/standard-encodings.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/standard-encodings.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/standard-encodings.yaml");
        }
    }

    // Reports malformed glyph lists
    dependency StandardEncodings to PdfException;
}
