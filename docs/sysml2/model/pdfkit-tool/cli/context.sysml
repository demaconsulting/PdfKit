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

    // Owns the trusted file scope of the run, and opens the log through it (Scope.CreateOrReplace)
    dependency Context to SharedPackages::FileScope;
}
