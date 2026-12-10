package PdfKitTool_MergeCommand {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_ArgumentReader::*;
    private import PdfKitTool_PdfFile::*;
    private import PdfKitTool_PageRangeParser::*;
    private import PdfKitTool_Context::*;

    part def MergeCommand {
        doc /* The merge command: combines the pages of several PDF files into a new file. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/MergeCommand.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/MergeCommandTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/merge-command.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/merge-command.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/merge-command.yaml");
        }
    }

    // Parses the command line
    dependency MergeCommand to ArgumentReader;
    // Opens the inputs and saves the merged output
    dependency MergeCommand to PdfFile;
    // Resolves the page range of an input
    dependency MergeCommand to PageRangeParser;
    // Writes the result line
    dependency MergeCommand to Context;
}
