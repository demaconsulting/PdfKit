package PdfKitTool_CommandDispatcher {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_Context::*;
    private import PdfKitTool_Program::*;
    private import PdfKitTool_InfoCommand::*;
    private import PdfKitTool_TextCommand::*;
    private import PdfKitTool_StructureCommand::*;
    private import PdfKitTool_MergeCommand::*;
    private import PdfKitTool_PagesCommand::*;
    private import PdfKitTool_MetadataCommand::*;
    private import PdfKitTool_DecryptCommand::*;
    private import PdfKitTool_VerifyCommand::*;
    private import PdfKitTool_CheckUaCommand::*;
    private import PdfKitTool_CheckPdfACommand::*;

    part def CommandDispatcher {
        doc /* Dispatches the PDF command named on the command line to the unit that implements it, lists the command names, and reports an expected failure of a command through the context as an Error line with exit code 1. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/CommandDispatcher.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/CommandDispatcherTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/command-dispatcher.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/command-dispatcher.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/command-dispatcher.yaml");
        }
    }

    // Reads the command name and arguments from the context and writes errors through it
    dependency CommandDispatcher to Context;

    // Decides which exceptions are expected failures
    dependency CommandDispatcher to Program;

    // The commands that are dispatched
    dependency CommandDispatcher to InfoCommand;
    dependency CommandDispatcher to TextCommand;
    dependency CommandDispatcher to StructureCommand;
    dependency CommandDispatcher to MergeCommand;
    dependency CommandDispatcher to PagesCommand;
    dependency CommandDispatcher to MetadataCommand;
    dependency CommandDispatcher to DecryptCommand;
    dependency CommandDispatcher to VerifyCommand;
    dependency CommandDispatcher to CheckUaCommand;
    dependency CommandDispatcher to CheckPdfACommand;
}
