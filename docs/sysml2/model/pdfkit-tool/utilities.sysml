package PdfKitTool_UtilitiesSubsystem {
    public import PdfKitTool_PathHelpers::*;
    private import SoftwareItemMetadata::*;

    part def UtilitiesSubsystem {
        doc /* Shared, independently testable helper functions used by other subsystems. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Utilities/UtilitiesSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-tool/utilities.md");
            verificationFiles = ("docs/verification/pdfkit-tool/utilities.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/utilities.yaml");
        }

        part pathHelpers : PathHelpers;
    }
}
