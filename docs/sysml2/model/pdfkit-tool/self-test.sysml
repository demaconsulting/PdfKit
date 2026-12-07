package PdfKitTool_SelfTestSubsystem {
    public import PdfKitTool_Validation::*;
    private import SoftwareItemMetadata::*;

    part def SelfTestSubsystem {
        doc /* Self-validation framework exercising the tool's own capabilities on demand. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/SelfTest/SelfTestSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-tool/self-test.md");
            verificationFiles = ("docs/verification/pdfkit-tool/self-test.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/self-test.yaml");
        }

        part validation : Validation;
    }
}
