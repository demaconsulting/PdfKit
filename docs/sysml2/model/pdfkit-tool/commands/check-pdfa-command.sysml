package PdfKitTool_CheckPdfACommand {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_ArgumentReader::*;
    private import PdfKitTool_PdfFile::*;
    private import PdfKitTool_Context::*;

    part def CheckPdfACommand {
        doc /* The check-pdfa command: checks a PDF file for common violations of the PDF/A level it claims, or of the level named with --level, names the level that was checked, and never reports a claim of a part that is not checked as clean; not a conformance validator. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/CheckPdfACommand.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/CheckPdfACommandTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/check-pdfa-command.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/check-pdfa-command.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/check-pdfa-command.yaml");
        }
    }

    // Parses the options and the input path
    dependency CheckPdfACommand to ArgumentReader;
    // Opens the document
    dependency CheckPdfACommand to PdfFile;
    // Writes the issue lines and the result
    dependency CheckPdfACommand to Context;
}
