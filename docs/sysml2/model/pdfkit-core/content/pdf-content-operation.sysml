package PdfKitCore_PdfContentOperation {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_ContentWriter::*;
    private import PdfKitCore_Lexer::*;
    private import PdfKitCore_ObjectParser::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;

    part def PdfContentOperation {
        doc /* The public content operation: an operator with a read-only copy of its direct operands, or an inline image with its parameters as written and its data, checked to read back the same when created; expands inline image abbreviations and writes operation lists in the content builder's syntax. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Content/PdfContentOperation.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Content/PdfContentOperationTests.cs");
            designFiles = ("docs/design/pdfkit-core/content/pdf-content-operation.md");
            verificationFiles = ("docs/verification/pdfkit-core/content/pdf-content-operation.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/content/pdf-content-operation.yaml");
        }
    }

    // Writes operation lists and single values in the content builder's syntax (ContentWriter refers back to the
    // operation by its qualified name)
    dependency PdfContentOperation to ContentWriter;

    // Checks operators against the regular byte class and operands against the serializer's nesting limit
    dependency PdfContentOperation to Lexer;
    dependency PdfContentOperation to ObjectParser;

    // The operands and inline image parameters it holds, checked to hold no references or streams
    dependency PdfContentOperation to PdfObject;
    dependency PdfContentOperation to PdfName;
    dependency PdfContentOperation to PdfArray;
    dependency PdfContentOperation to PdfDictionary;
    dependency PdfContentOperation to PdfStream;
}
