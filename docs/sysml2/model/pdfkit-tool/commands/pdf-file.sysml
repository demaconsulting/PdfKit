package PdfKitTool_PdfFile {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_PathHelpers::*;

    part def PdfFile {
        doc /* Opens, saves, and describes PDF files for the commands, turning library failures into clear messages, refusing an output that is an input, listing the document information as Key: value lines, and defining the page-import flags and the import options they select. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/PdfFile.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/PdfFileTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/pdf-file.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/pdf-file.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/pdf-file.yaml");
        }
    }

    // Creates the folder of an output file before saving it
    dependency PdfFile to PathHelpers;
}
