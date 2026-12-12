package PdfKitCore_CMapParser {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_Lexer::*;
    private import PdfKitCore_SimpleFontEncoding::*;
    private import PdfKitCore_PdfException::*;

    part def CMapParser {
        doc /* Reads the CMaps embedded in documents (Type 0 encodings and ToUnicode maps) tolerantly into a CMap: codespace ranges that split strings into one- to four-byte codes, cidchar, cidrange, and notdef mappings, bfchar and bfrange Unicode mappings (strings, arrays, surrogate pairs, ligatures, glyph names), usecmap parents, the writing mode, the predefined Identity CMaps, and the registry of providers of other predefined CMaps (the CJK CMaps and the CID to Unicode maps of the Adobe collections, supplied by the optional DemaConsulting.PdfKit.CJK package, found automatically by a one-time assembly load or registered explicitly), with range spans, mapping counts, and the Unicode text of one code bounded, blocks read entry by entry in constant memory, and defects recorded as warnings. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/CMapParser.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/CMap.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/CodespaceRange.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/PdfPredefinedCMaps.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/IPdfPredefinedCMapProvider.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Fonts/CMapParserTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Fonts/PredefinedCMapsTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/fonts/cmap-parser.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/cmap-parser.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/cmap-parser.yaml");
        }
    }

    // Reads the CMap program's tokens
    dependency CMapParser to Lexer;

    // Maps bfchar glyph-name destinations to Unicode text
    dependency CMapParser to SimpleFontEncoding;

    // Recovers from the lexer's syntax errors
    dependency CMapParser to PdfException;
}
