package PdfKitCore_PdfContentParser {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfContentOperation::*;
    private import PdfKitCore_Lexer::*;
    private import PdfKitCore_ObjectParser::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_PdfException::*;

    part def PdfContentParser {
        doc /* The public tolerant parser of content-stream data into content operations, lazily once or into an editable list: operands of every object type, every other keyword an operator, inline images delimited by declared or computed length or a scan for EI followed by content, lexical defects skipped and recorded as issues, and nesting, operator length, operand count, recorded issues, and parsed values bounded; with an internal scan mode that reads only the operators of interest and the names they use without building operands or operations (the device color scan of the PDF/A checker), and the issue record (which carries the location content interpretation gives it and the font, font resource name, limit name, and limit value it sets for font and limit issues) and its kinds. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Content/PdfContentParser.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfContentParser.InlineImages.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfContentParser.Scan.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfContentIssue.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfContentIssueKind.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Content/PdfContentParserTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Content/PdfContentParserScanTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/content/pdf-content-parser.md");
            verificationFiles = ("docs/verification/pdfkit-core/content/pdf-content-parser.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/content/pdf-content-parser.yaml");
        }
    }

    // Creates the operations it reads and expands inline image parameters to compute data lengths
    dependency PdfContentParser to PdfContentOperation;

    // Reads tokens, and array and dictionary operands, charging every value to a value budget
    dependency PdfContentParser to Lexer;
    dependency PdfContentParser to ObjectParser;

    // Builds the scalar operands and inline image parameters, and decodes content streams before parsing them
    dependency PdfContentParser to PdfObject;
    dependency PdfContentParser to PdfName;
    dependency PdfContentParser to PdfString;
    dependency PdfContentParser to PdfArray;
    dependency PdfContentParser to PdfDictionary;
    dependency PdfContentParser to PdfStream;

    // The issue record carries the location content interpretation reports it with (PdfContentDevice imports this
    // unit for the issues it receives, so the qualified name is used here)
    dependency PdfContentParser to PdfKitCore_PdfContentDevice::PdfContentDevice;

    // Passes on a budget or stack refusal, and recovers from the lexer's and object parser's syntax errors
    dependency PdfContentParser to PdfException;
}
