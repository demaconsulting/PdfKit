package PdfKitTool_FileScopeGaps {
    private import SoftwareItemMetadata::*;

    part def FileScopeGaps {
        doc /* The one unit that uses the banned System.IO types, for the file operations FileScope does not offer yet. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Cli/FileScopeGaps.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Cli/FileScopeGapsTests.cs");
            designFiles = ("docs/design/pdfkit-tool/cli/file-scope-gaps.md");
            verificationFiles = ("docs/verification/pdfkit-tool/cli/file-scope-gaps.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/cli/file-scope-gaps.yaml");
        }
    }

    // Resolves paths and creates and removes the temporary file through the file scope
    dependency FileScopeGaps to SharedPackages::FileScope;
}
