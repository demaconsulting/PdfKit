package PdfKitCore_ObjectParser {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_Lexer::*;

    part def ObjectParser {
        doc /* Builds object-model values from tokens, parses indirect objects, and delimits stream data by length or by the endstream keyword, within a nesting limit, a stack check, and a value budget that can be shared by the parsers of one document. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Parsing/ObjectParser.cs",
                "src/DemaConsulting.PdfKit.Core/Parsing/IndirectObject.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Parsing/ObjectParserTests.cs");
            designFiles = ("docs/design/pdfkit-core/parsing/object-parser.md");
            verificationFiles = ("docs/verification/pdfkit-core/parsing/object-parser.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/parsing/object-parser.yaml");
        }
    }

    // Reads tokens and searches for the endstream keyword
    dependency ObjectParser to Lexer;

    // Builds the object-model values
    dependency ObjectParser to PdfObject;
    dependency ObjectParser to PdfName;
    dependency ObjectParser to PdfString;
    dependency ObjectParser to PdfArray;
    dependency ObjectParser to PdfDictionary;
    dependency ObjectParser to PdfStream;

    // Reports malformed syntax and excessive nesting
    dependency ObjectParser to PdfException;
}
