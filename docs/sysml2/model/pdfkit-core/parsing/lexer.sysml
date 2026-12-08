package PdfKitCore_Lexer {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;

    part def Lexer {
        doc /* Splits PDF bytes into tokens according to the PDF lexical conventions, tolerating common number and name defects, and finds standalone keywords in raw data. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Parsing/Lexer.cs",
                "src/DemaConsulting.PdfKit.Core/Parsing/Token.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Parsing/LexerTests.cs");
            designFiles = ("docs/design/pdfkit-core/parsing/lexer.md");
            verificationFiles = ("docs/verification/pdfkit-core/parsing/lexer.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/parsing/lexer.yaml");
        }
    }

    // Reports unterminated strings, invalid characters, and stray delimiters
    dependency Lexer to PdfException;
}
