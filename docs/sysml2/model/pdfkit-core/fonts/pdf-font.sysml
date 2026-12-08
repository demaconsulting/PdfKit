package PdfKitCore_PdfFont {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;

    part def PdfFont {
        doc /* The public font abstraction: encodes text by Unicode scalar value into font codes, substituting or rejecting characters the font cannot encode, measures text with or without kerning, computes line heights, and defines the extension points (character mapping, kerning, and per-document font resources) that every font kind implements. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfFont.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfFontMetrics.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfUnmappableCharacterHandling.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfGlyph.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfFontResource.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/PdfFontTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/pdf-font.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/pdf-font.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/pdf-font.yaml");
        }
    }

    // Font resources hold the reference to the font dictionary that a font adds to a document
    dependency PdfFont to PdfObject;

    // Reports the font bounding box as a PdfRectangle; qualified, so that content building can use the fonts without an import cycle
    dependency PdfFont to PdfKitCore_PdfPage::PdfPage;
}
