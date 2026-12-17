package PdfKitTool_CommandsSubsystem {
    public import PdfKitTool_CommandDispatcher::*;
    public import PdfKitTool_ArgumentReader::*;
    public import PdfKitTool_PageRangeParser::*;
    public import PdfKitTool_PdfFile::*;
    public import PdfKitTool_InfoCommand::*;
    public import PdfKitTool_TextCommand::*;
    public import PdfKitTool_StructureCommand::*;
    public import PdfKitTool_MergeCommand::*;
    public import PdfKitTool_PagesCommand::*;
    public import PdfKitTool_MetadataCommand::*;
    public import PdfKitTool_DecryptCommand::*;
    public import PdfKitTool_VerifyCommand::*;
    public import PdfKitTool_CheckUaCommand::*;
    public import PdfKitTool_CheckPdfACommand::*;
    private import SoftwareItemMetadata::*;

    part def CommandsSubsystem {
        doc /* The PDF commands of the tool: dispatching, argument and page-range parsing, PDF file access, and one unit per command. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/CommandsSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands.yaml");
        }

        part commandDispatcher : CommandDispatcher;
        part argumentReader : ArgumentReader;
        part pageRangeParser : PageRangeParser;
        part pdfFile : PdfFile;
        part infoCommand : InfoCommand;
        part textCommand : TextCommand;
        part structureCommand : StructureCommand;
        part mergeCommand : MergeCommand;
        part pagesCommand : PagesCommand;
        part metadataCommand : MetadataCommand;
        part decryptCommand : DecryptCommand;
        part verifyCommand : VerifyCommand;
        part checkUaCommand : CheckUaCommand;
        part checkPdfACommand : CheckPdfACommand;
    }
}
