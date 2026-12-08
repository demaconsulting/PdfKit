package PdfKitCore_PdfDocumentFont {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_CMapParser::*;
    private import PdfKitCore_SimpleFontEncoding::*;
    private import PdfKitCore_StandardEncodings::*;
    private import PdfKitCore_PdfStandardFont::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_PdfException::*;

    part def PdfDocumentFont {
        doc /* The public decoded font of an existing document, loaded tolerantly from its font dictionary: kind and name, the standard font a name refers to, character codes (one byte, or by the Type 0 CMap's codespace ranges), Unicode text (ToUnicode CMap, then the simple font's encoding and glyph names), CIDs and glyph IDs (CIDToGIDMap), widths (Widths, MissingWidth, AFM fallback, W, DW) and vertical metrics (W2, DW2), the font descriptor, the Type 3 font matrix and glyph procedures, the embedded font program, a fallback font, and warnings for every defect. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFont.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFont.Simple.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFont.Composite.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFont.Type3.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFont.Widths.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFontKind.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfFontDescriptor.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfFontProgram.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfFontProgramKind.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfCharacterCode.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/PdfDocumentFontTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/pdf-document-font.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/pdf-document-font.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/pdf-document-font.yaml");
        }
    }

    // Reads the encoding and ToUnicode CMap streams and builds the predefined Identity CMaps
    dependency PdfDocumentFont to CMapParser;

    // Builds the simple-font encoding and selects its default base encoding
    dependency PdfDocumentFont to SimpleFontEncoding;
    dependency PdfDocumentFont to StandardEncodings;

    // Finds the standard font a name refers to, its built-in encoding, and its AFM widths by glyph name
    dependency PdfDocumentFont to PdfStandardFont;

    // Reports the font matrix
    dependency PdfDocumentFont to PdfMatrix;

    // Reads the font dictionary, descendant CIDFont, descriptor, widths, and the CMap, glyph map, and program streams
    dependency PdfDocumentFont to PdfObject;
    dependency PdfDocumentFont to PdfName;
    dependency PdfDocumentFont to PdfString;
    dependency PdfDocumentFont to PdfArray;
    dependency PdfDocumentFont to PdfDictionary;
    dependency PdfDocumentFont to PdfStream;

    // Reports bounding boxes as PdfRectangle; qualified, as for the standard fonts, so content code can use fonts without an import cycle
    dependency PdfDocumentFont to PdfKitCore_PdfPage::PdfPage;

    // Records the document's failures to read font objects as warnings
    dependency PdfDocumentFont to PdfException;
}
