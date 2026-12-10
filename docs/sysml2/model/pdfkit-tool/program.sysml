package PdfKitTool_Program {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_CommandDispatcher::*;

    part def Program {
        doc /* Entry point and execution orchestrator. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Program.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/ProgramTests.cs");
            designFiles = ("docs/design/pdfkit-tool/program.md");
            verificationFiles = ("docs/verification/pdfkit-tool/program.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/program.yaml");
        }
    }

    // Runs the PDF command that the context names
    dependency Program to CommandDispatcher;
}
