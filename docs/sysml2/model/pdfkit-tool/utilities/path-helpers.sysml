package PdfKitTool_PathHelpers {
    private import SoftwareItemMetadata::*;

    part def PathHelpers {
        doc /* Safe path-combination utility guarding against path-traversal. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Utilities/PathHelpers.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Utilities/PathHelpersTests.cs");
            designFiles = ("docs/design/pdfkit-tool/utilities/path-helpers.md");
            verificationFiles = ("docs/verification/pdfkit-tool/utilities/path-helpers.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/utilities/path-helpers.yaml");
        }
    }
}
