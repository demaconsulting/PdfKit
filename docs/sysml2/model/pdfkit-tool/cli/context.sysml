package PdfKitTool_Context {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_FileScopeGaps::*;

    part def Context {
        doc /* Command-line argument parser and I/O owner for one tool invocation. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Cli/Context.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Cli/ContextTests.cs");
            designFiles = ("docs/design/pdfkit-tool/cli/context.md");
            verificationFiles = ("docs/verification/pdfkit-tool/cli/context.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/cli/context.yaml");
        }
    }

    // Owns the file scope of the run
    dependency Context to SharedPackages::FileScope;
    // Opens the log stream and creates its folder
    dependency Context to FileScopeGaps;
}
