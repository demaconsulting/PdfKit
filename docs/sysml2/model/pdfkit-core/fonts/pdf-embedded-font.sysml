package PdfKitCore_PdfEmbeddedFont {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_PdfFont::*;
    private import PdfKitCore_SfntReader::*;
    private import PdfKitCore_CmapTable::*;
    private import PdfKitCore_TrueTypeSubsetter::*;
    private import PdfKitCore_CffSubsetter::*;
    private import PdfKitCore_ToUnicodeCMapWriter::*;

    part def PdfEmbeddedFont {
        doc /* The public embedded TrueType and OpenType font: loads and fully validates one face from bytes, streams, files, or collections, refuses fonts whose embedding permissions forbid embedding, maps text through the font's character map to two-byte glyph ID codes, measures it with rounded widths and kern-table kerning, and forms per document a Type0/Identity-H composite font whose font program (a subset with stable glyph IDs, or the whole face), width array, and ToUnicode map are completed when the document is saved. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfEmbeddedFont.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfFontOutlineFormat.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/EmbeddedFontResource.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/PdfEmbeddedFontTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/pdf-embedded-font.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/pdf-embedded-font.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/pdf-embedded-font.yaml");
        }
    }

    // Implements the font abstraction and its glyph, metrics, and resource types
    dependency PdfEmbeddedFont to PdfFont;

    // Reads and validates the face, its character map, and its glyph data; builds the font program and ToUnicode map
    dependency PdfEmbeddedFont to SfntReader;
    dependency PdfEmbeddedFont to CmapTable;
    dependency PdfEmbeddedFont to TrueTypeSubsetter;
    dependency PdfEmbeddedFont to CffSubsetter;
    dependency PdfEmbeddedFont to ToUnicodeCMapWriter;

    // Builds the composite font's dictionaries and streams added to a document
    dependency PdfEmbeddedFont to PdfObject;
    dependency PdfEmbeddedFont to PdfName;
    dependency PdfEmbeddedFont to PdfString;
    dependency PdfEmbeddedFont to PdfArray;
    dependency PdfEmbeddedFont to PdfDictionary;
    dependency PdfEmbeddedFont to PdfStream;

    // Reports the font bounding box as a PdfRectangle; qualified, so that content building can use the fonts without an import cycle
    dependency PdfEmbeddedFont to PdfKitCore_PdfPage::PdfPage;

    // Reports license refusals, malformed fonts, and unsupported font formats
    dependency PdfEmbeddedFont to PdfException;
}
