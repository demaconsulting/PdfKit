package PdfKitCore_Type1FontReader {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_Lexer::*;
    private import PdfKitCore_StandardEncodings::*;
    private import PdfKitCore_PdfException::*;

    part def Type1FontReader {
        doc /* Reads the cleartext part of an embedded Type 1 font program (the first Length1 bytes or the PFB ASCII segment, up to eexec and at most 1 MiB) tolerantly: the font name, the font matrix, and the built-in encoding (StandardEncoding or an encoding array), without decrypting or interpreting glyph programs, with defects recorded as warnings. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Fonts/Type1FontReader.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/Type1FontReaderTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/type1-font-reader.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/type1-font-reader.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/type1-font-reader.yaml");
        }
    }

    // Reads the PostScript cleartext's tokens and finds the eexec keyword
    dependency Type1FontReader to Lexer;

    // Gives StandardEncoding by name and holds the built-in encoding as a StandardEncoding
    dependency Type1FontReader to StandardEncodings;

    // Recovers from the lexer's syntax errors
    dependency Type1FontReader to PdfException;
}
