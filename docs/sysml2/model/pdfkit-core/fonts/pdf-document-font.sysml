package PdfKitCore_PdfDocumentFont {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_CMapParser::*;
    private import PdfKitCore_SimpleFontEncoding::*;
    private import PdfKitCore_StandardEncodings::*;
    private import PdfKitCore_PdfStandardFont::*;
    private import PdfKitCore_Type1FontReader::*;
    private import PdfKitCore_CffFontReader::*;
    private import PdfKitCore_SfntReader::*;
    private import PdfKitCore_CmapTable::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_PdfException::*;

    part def PdfDocumentFont {
        doc /* The public decoded font of an existing document, loaded tolerantly from its font dictionary: kind and name, the standard font a name refers to, character codes (one byte, or by the Type 0 CMap's codespace ranges), Unicode text (ToUnicode CMap, then the simple font's encoding and glyph names), CIDs and glyph IDs (CIDToGIDMap, CID-keyed CFF charsets, and for simple fonts the TrueType character map by ISO 32000-2 9.6.5.4 or the CFF charset by glyph name), the built-in encodings of embedded Type 1 and CFF programs as base encodings, widths (Widths, the embedded TrueType program's advances without Widths, MissingWidth, AFM fallback, W, DW) and vertical metrics (W2, DW2), the font descriptor, the Type 3 font matrix and glyph procedures, the embedded font program, whether a glyph of an embedded TrueType, OpenType, or CFF program has no outline (from the structure of the program only), a fallback font, and warnings for every defect, and a reason a code is unmapped to Unicode; each font stream is decoded within a size limit, and fonts loaded with one stream cache decode a shared stream once within the cache's budget. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFont.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFont.Simple.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFont.Composite.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFont.Type3.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFont.Widths.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFont.Programs.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/GlyphOutlineProbe.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFont.Streams.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfDocumentFontKind.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfFontDescriptor.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfFontProgram.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfFontProgramKind.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfCharacterCode.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Fonts/PdfDocumentFontTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Fonts/GlyphOutlineProbeTests.cs"
            );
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

    // Reads the embedded programs: Type 1 cleartext encodings and matrices, CFF charsets and encodings, and the
    // lenient table directory and character map subtables of TrueType and OpenType programs
    dependency PdfDocumentFont to Type1FontReader;
    dependency PdfDocumentFont to CffFontReader;
    dependency PdfDocumentFont to SfntReader;
    dependency PdfDocumentFont to CmapTable;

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
