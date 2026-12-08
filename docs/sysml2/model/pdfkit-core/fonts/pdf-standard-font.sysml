package PdfKitCore_PdfStandardFont {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfFont::*;
    private import PdfKitCore_AfmParser::*;
    private import PdfKitCore_StandardEncodings::*;

    part def PdfStandardFont {
        doc /* The 14 standard fonts, one instance each, with metrics, glyph widths, and kerning from the embedded Adobe Core14 AFM files, WinAnsiEncoding for the text fonts and built-in encodings for Symbol and ZapfDingbats, question mark (or space) substitutes, and Type1 font dictionaries. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfStandardFont.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfStandardFontName.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/PdfStandardFontTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/pdf-standard-font.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/pdf-standard-font.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/pdf-standard-font.yaml");
        }
    }

    // Implements the font abstraction and its glyph, metrics, and resource types
    dependency PdfStandardFont to PdfFont;

    // Reads the embedded AFM files and selects or builds the font's encoding
    dependency PdfStandardFont to AfmParser;
    dependency PdfStandardFont to StandardEncodings;

    // Builds the Type1 font dictionary added to a document
    dependency PdfStandardFont to PdfObject;
    dependency PdfStandardFont to PdfName;
    dependency PdfStandardFont to PdfDictionary;

    // Reports the font bounding box as a PdfRectangle; qualified, so that content building can use the fonts without an import cycle
    dependency PdfStandardFont to PdfKitCore_PdfPage::PdfPage;

    // Reports corrupt embedded data
    dependency PdfStandardFont to PdfException;
}
