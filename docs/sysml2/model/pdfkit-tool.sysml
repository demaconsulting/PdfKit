package PdfKitTool {
    public import PdfKitTool_Program::*;
    public import PdfKitTool_CliSubsystem::*;
    public import PdfKitTool_CommandsSubsystem::*;
    public import PdfKitTool_SelfTestSubsystem::*;
    public import PdfKitTool_UtilitiesSubsystem::*;
    private import PdfKitCore::*;
    private import PdfKitLayout::*;
    private import PdfKitSigning::*;
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    doc
    /*
     * PdfKitTool is the pdfkit .NET command-line tool, the companion of the PdfKitCore, PdfKitLayout, and
     * PdfKitSigning libraries. It provides the PDF commands info, text, structure, merge, pages, metadata,
     * decrypt, verify, and check-ua, the standard options, self-validation, and built-in help. The tool package
     * ships the three libraries and, through PdfKitSigning, the System.Security.Cryptography.Pkcs runtime OTS item.
     */

    part def PdfKitToolSystem {
        doc /* The PdfKitTool system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.PdfKit.Tool.Tests/PdfKitToolTests.cs",
                "test/DemaConsulting.PdfKit.Tool.Tests/PdfKitToolTests.Commands.cs"
            );
            designFiles = ("docs/design/pdfkit-tool.md");
            verificationFiles = ("docs/verification/pdfkit-tool.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool.yaml");
        }

        part program : Program;
        part cli : CliSubsystem;
        part commands : CommandsSubsystem;
        part selfTest : SelfTestSubsystem;
        part utilities : UtilitiesSubsystem;
        part helpCards : HelpCards;
        part testResults : TestResults;
        part cryptographyPkcs : CryptographyPkcs;
    }

    // The commands read, change, and check PDF files through the public APIs of the three libraries
    dependency PdfKitToolSystem to PdfKitCoreSystem;
    dependency PdfKitToolSystem to PdfKitLayoutSystem;
    dependency PdfKitToolSystem to PdfKitSigningSystem;
}
