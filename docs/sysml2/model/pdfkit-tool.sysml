package PdfKitTool {
    public import PdfKitTool_Program::*;
    public import PdfKitTool_CliSubsystem::*;
    public import PdfKitTool_SelfTestSubsystem::*;
    public import PdfKitTool_UtilitiesSubsystem::*;
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    doc
    /*
     * PdfKitTool is the pdfkit .NET command-line tool, the companion of the PdfKitCore library.
     * Its PDF commands are planned; today it provides the standard options, self-validation,
     * and built-in help.
     */

    part def PdfKitToolSystem {
        doc /* The PdfKitTool system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/PdfKitToolTests.cs");
            designFiles = ("docs/design/pdfkit-tool.md");
            verificationFiles = ("docs/verification/pdfkit-tool.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool.yaml");
        }

        part program : Program;
        part cli : CliSubsystem;
        part selfTest : SelfTestSubsystem;
        part utilities : UtilitiesSubsystem;
        part helpCards : HelpCards;
        part testResults : TestResults;
    }
}
