package PdfKitTool_MetadataCommand {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_ArgumentReader::*;
    private import PdfKitTool_PdfFile::*;
    private import PdfKitTool_Context::*;

    part def MetadataCommand {
        doc /* The metadata command: shows or changes the document information and XMP metadata of a PDF file. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/MetadataCommand.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/MetadataCommandTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/metadata-command.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/metadata-command.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/metadata-command.yaml");
        }
    }

    // Parses the command line
    dependency MetadataCommand to ArgumentReader;
    // Opens the input, describes the information, and saves the changed output; the XMP files are written through it
    dependency MetadataCommand to PdfFile;
    // Writes the information and result lines
    dependency MetadataCommand to Context;
}
