package PdfKitTool_TextCommand {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_ArgumentReader::*;
    private import PdfKitTool_PdfFile::*;
    private import PdfKitTool_PageRangeParser::*;
    private import PdfKitTool_Context::*;

    part def TextCommand {
        doc /* Implements the text command: prints the text of a PDF file page by page, and with --show-issues reports the extraction issues and the glyphs without Unicode text as warnings on standard error; with --hidden keeps, marks (wrapping hidden words in the reading-order text), or leaves out the text a reader cannot see and warns about each page that has some, and about each page with text of undetermined visibility (never dropped or marked as hidden); with --annotations prints the text of the selected kinds of annotation (form field values, free text, stamps) as labeled lines after each page's text. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/TextCommand.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/TextCommandTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/text-command.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/text-command.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/text-command.yaml");
        }
    }

    // Parses the command arguments
    dependency TextCommand to ArgumentReader;
    // Opens the PDF file
    dependency TextCommand to PdfFile;
    // Parses the --pages range list
    dependency TextCommand to PageRangeParser;
    // Receives the output lines
    dependency TextCommand to Context;
}
