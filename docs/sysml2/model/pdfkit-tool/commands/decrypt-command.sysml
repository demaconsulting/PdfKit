package PdfKitTool_DecryptCommand {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_ArgumentReader::*;
    private import PdfKitTool_PdfFile::*;
    private import PdfKitTool_Context::*;

    part def DecryptCommand {
        doc /* The decrypt command: writes an unencrypted copy of an encrypted PDF file. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/DecryptCommand.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/DecryptCommandTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/decrypt-command.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/decrypt-command.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/decrypt-command.yaml");
        }
    }

    // Parses the options and the input path
    dependency DecryptCommand to ArgumentReader;
    // Opens the input and saves the copy
    dependency DecryptCommand to PdfFile;
    // Writes the result line
    dependency DecryptCommand to Context;
}
