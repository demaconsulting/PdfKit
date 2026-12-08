package PdfKitCore_FontsSubsystem {
    public import PdfKitCore_PdfFont::*;
    public import PdfKitCore_PdfStandardFont::*;
    public import PdfKitCore_AfmParser::*;
    public import PdfKitCore_StandardEncodings::*;
    public import PdfKitCore_SfntReader::*;
    public import PdfKitCore_CmapTable::*;
    public import PdfKitCore_TrueTypeSubsetter::*;
    public import PdfKitCore_ToUnicodeCMapWriter::*;
    public import PdfKitCore_PdfEmbeddedFont::*;
    private import SoftwareItemMetadata::*;

    part def FontsSubsystem {
        doc /* Provides the 14 standard fonts with Adobe's Core14 metrics, encodes text into font codes with WinAnsiEncoding and the built-in Symbol and ZapfDingbats encodings, measures text with or without kerning, and creates the font dictionaries documents refer to; loads embedded TrueType and OpenType fonts behind the same font abstraction, honoring their embedding permissions, encodes their text as glyph IDs through their character maps, and embeds them as composite fonts whose subset or whole font program, widths, and ToUnicode map are completed when the document is saved, without shaping, font discovery, or rasterization. */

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
        part sfntReader : SfntReader;
        part cmapTable : CmapTable;
        part trueTypeSubsetter : TrueTypeSubsetter;
        part toUnicodeCMapWriter : ToUnicodeCMapWriter;
        part pdfEmbeddedFont : PdfEmbeddedFont;
    }
}
