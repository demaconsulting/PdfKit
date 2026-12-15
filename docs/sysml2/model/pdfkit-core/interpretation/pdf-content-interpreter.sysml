package PdfKitCore_PdfContentInterpreter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfContentDevice::*;
    private import PdfKitCore_PdfGraphicsState::*;
    private import PdfKitCore_PdfPath::*;
    private import PdfKitCore_TextPositioner::*;
    private import PdfKitCore_PdfContentParser::*;
    private import PdfKitCore_PdfContentOperation::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfContentBuilder::*;
    private import PdfKitCore_PdfDocumentFont::*;
    private import PdfKitCore_PdfStandardFont::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfOptionalContent::*;

    part def PdfContentInterpreter {
        doc /* The public interpreter of pages, form XObjects, and operation lists: executes every operator family of ISO 32000-2 against the graphics state, text matrices, current path, and marked-content stack, applies fixed operand rules to malformed content, decodes fonts once per cache (a font stream several fonts share once, within a run-wide font limit of the interpreter that loads it; the cache is the interpreter's own or shared with the interpreters a device starts from its callbacks), reports every save and restore of the graphics state as the interpreter performed it, runs form XObjects and Type 3 glyph procedures in scopes of their own within depth, cycle, and run limits (operations, glyphs, images, shadings, and path segments) and run-wide limits on the content decoded and parsed that interpreters sharing a thread-safe render-wide budget also draw on, reports the exact work of its latest run as statistics, does the work of an operand or resource once per run and shares it, stops when its device asks, and reports located events and issues to a device, the issues bounded in number and the parser's issues of a stream reported once per run, the limit and font issues carrying the limit name and value and the font and its resource name; and overloads that honor a cancellation token, polled before the run, at each content stream, every 64 work units, and before a font loads, by throwing; with its options and operator table; evaluates the optional content of marked content (BDC /OC), forms, and images against the document its resolver is, flags and optionally skips hidden content, and tracks the bounds of the clip in the graphics state. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfContentInterpreter.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfContentInterpreter.GraphicsState.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfContentInterpreter.Paths.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfContentInterpreter.Text.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfContentInterpreter.XObjects.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfContentInterpreter.MarkedContent.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfContentInterpreter.OptionalContent.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfInterpreterOptions.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfInterpreterCache.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfInterpreterBudget.cs",
                "src/DemaConsulting.PdfKit.Core/Foundation/BudgetCounter.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfRunStatistics.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/OperatorTable.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Interpretation/PdfContentInterpreterTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Interpretation/PdfContentInterpreterOptionalContentTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Interpretation/PdfInterpreterBudgetTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/interpretation/pdf-content-interpreter.md");
            verificationFiles = ("docs/verification/pdfkit-core/interpretation/pdf-content-interpreter.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/interpretation/pdf-content-interpreter.yaml");
        }
    }

    // Reports every event and issue to the device, with scopes, locations, and marked-content nodes
    dependency PdfContentInterpreter to PdfContentDevice;

    // Keeps the graphics state, builds paths in page space, and computes text positions and matrix products
    dependency PdfContentInterpreter to PdfGraphicsState;
    dependency PdfContentInterpreter to PdfPath;
    dependency PdfContentInterpreter to TextPositioner;

    // Parses form XObjects and Type 3 glyph procedures, reads operations and inline image parameters, and reports
    // the parser's issues; uses matrices and the graphics state enumerations
    dependency PdfContentInterpreter to PdfContentParser;
    dependency PdfContentInterpreter to PdfContentOperation;
    dependency PdfContentInterpreter to PdfMatrix;
    dependency PdfContentInterpreter to PdfContentBuilder;

    // Decodes the fonts content selects, and reads standard font metrics for glyph boxes
    dependency PdfContentInterpreter to PdfDocumentFont;
    dependency PdfContentInterpreter to PdfStandardFont;

    // Runs a page's operations with its resources, crop box, and resolver, and builds quadrilaterals and rectangles
    dependency PdfContentInterpreter to PdfPage;

    // Reads operands, resources, and content streams
    dependency PdfContentInterpreter to PdfObject;
    dependency PdfContentInterpreter to PdfName;
    dependency PdfContentInterpreter to PdfString;
    dependency PdfContentInterpreter to PdfArray;
    dependency PdfContentInterpreter to PdfDictionary;
    dependency PdfContentInterpreter to PdfStream;

    // Catches the exceptions of resolving and decoding and reports them as issues
    dependency PdfContentInterpreter to PdfException;

    // Evaluates the optional content of a run against the document that is the run's resolver
    dependency PdfContentInterpreter to PdfDocument;
    dependency PdfContentInterpreter to PdfOptionalContent;
}
