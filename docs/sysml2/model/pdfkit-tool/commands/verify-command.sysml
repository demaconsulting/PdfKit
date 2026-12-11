package PdfKitTool_VerifyCommand {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_ArgumentReader::*;
    private import PdfKitTool_PdfFile::*;
    private import PdfKitTool_Context::*;

    part def VerifyCommand {
        doc /* The verify command: verifies the signatures and timestamps of a PDF file and reports the verdict. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/VerifyCommand.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/VerifyCommandTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/verify-command.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/verify-command.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/verify-command.yaml");
        }
    }

    // Parses the options and the input path
    dependency VerifyCommand to ArgumentReader;
    // Reads the file and formats dates
    dependency VerifyCommand to PdfFile;
    // Writes the report and the verdict
    dependency VerifyCommand to Context;
    // Reads the trust-root certificate files through the scope of the context
    dependency VerifyCommand to SharedPackages::FileScope;
}
