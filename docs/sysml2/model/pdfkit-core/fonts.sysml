package PdfKitCore_FontsSubsystem {
    public import PdfKitCore_PdfFont::*;
    public import PdfKitCore_PdfStandardFont::*;
    public import PdfKitCore_AfmParser::*;
    public import PdfKitCore_StandardEncodings::*;
    private import SoftwareItemMetadata::*;

    part def FontsSubsystem {
        doc /* Provides the 14 standard fonts with Adobe's Core14 metrics, encodes text into font codes with WinAnsiEncoding and the built-in Symbol and ZapfDingbats encodings, measures text with or without kerning, and creates the font dictionaries documents refer to, behind a font abstraction that the planned TrueType fonts will implement. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/FontsSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts.yaml");
        }

        part pdfFont : PdfFont;
        part pdfStandardFont : PdfStandardFont;
        part afmParser : AfmParser;
        part standardEncodings : StandardEncodings;
    }
}
