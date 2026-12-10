package PdfKitTool_StructureCommand {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_ArgumentReader::*;
    private import PdfKitTool_PdfFile::*;
    private import PdfKitTool_Context::*;

    part def StructureCommand {
        doc /* Implements the structure command: prints the tag tree of a tagged PDF file. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/StructureCommand.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/StructureCommandTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/structure-command.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/structure-command.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/structure-command.yaml");
        }
    }

    // Parses the command arguments
    dependency StructureCommand to ArgumentReader;
    // Opens the PDF file
    dependency StructureCommand to PdfFile;
    // Receives the output lines
    dependency StructureCommand to Context;
}
