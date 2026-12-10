package PdfKitTool_CheckUaCommand {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_ArgumentReader::*;
    private import PdfKitTool_PdfFile::*;
    private import PdfKitTool_Context::*;

    part def CheckUaCommand {
        doc /* The check-ua command: checks a PDF file for PDF/UA accessibility issues. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/CheckUaCommand.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/CheckUaCommandTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/check-ua-command.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/check-ua-command.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/check-ua-command.yaml");
        }
    }

    // Parses the options and the input path
    dependency CheckUaCommand to ArgumentReader;
    // Opens the document
    dependency CheckUaCommand to PdfFile;
    // Writes the issue lines and the result
    dependency CheckUaCommand to Context;
}
