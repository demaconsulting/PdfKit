package PdfKitTool_Context {
    private import SoftwareItemMetadata::*;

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

    // Owns the trusted file scope of the run, and replaces and creates the log file and its folder through it
    dependency Context to SharedPackages::FileScope;
}
