package PdfKitTool_CliSubsystem {
    public import PdfKitTool_Context::*;
    public import PdfKitTool_FileScopeGaps::*;
    public import PdfKitTool_HelpCommand::*;
    private import SoftwareItemMetadata::*;

    part def CliSubsystem {
        doc /* Command-line argument parsing, output-channel management, exit-code tracking, and the built-in help command. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Cli/CliSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-tool/cli.md");
            verificationFiles = ("docs/verification/pdfkit-tool/cli.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/cli.yaml");
        }

        part context : Context;
        part fileScopeGaps : FileScopeGaps;
        part helpCommand : HelpCommand;
    }
}
