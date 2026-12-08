package PdfKitCore_ObjectStreamReader {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_FilterPipeline::*;
    private import PdfKitCore_Lexer::*;
    private import PdfKitCore_ObjectParser::*;

    part def ObjectStreamReader {
        doc /* Decodes an object stream and parses the objects stored compressed inside it, by index or by number, and searches Extends chains with cycle protection, charging its header and objects to a value budget. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Parsing/ObjectStreamReader.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Parsing/ObjectStreamReaderTests.cs");
            designFiles = ("docs/design/pdfkit-core/parsing/object-stream-reader.md");
            verificationFiles = ("docs/verification/pdfkit-core/parsing/object-stream-reader.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/parsing/object-stream-reader.yaml");
        }
    }

    // Reads the header and parses the compressed objects
    dependency ObjectStreamReader to Lexer;
    dependency ObjectStreamReader to ObjectParser;

    // Decodes the object stream data
    dependency ObjectStreamReader to FilterPipeline;

    // Reads the stream dictionary and returns object-model values
    dependency ObjectStreamReader to PdfStream;
    dependency ObjectStreamReader to PdfDictionary;
    dependency ObjectStreamReader to PdfName;
    dependency ObjectStreamReader to PdfObject;

    // Reports malformed object streams and entries
    dependency ObjectStreamReader to PdfException;
}
