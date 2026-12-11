package PdfKitTool_Validation {
    private import SoftwareItemMetadata::*;

    part def Validation {
        doc /* Orchestrates the self-validation test suite and reports pass/fail results. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/SelfTest/Validation.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/SelfTest/ValidationTests.cs");
            designFiles = ("docs/design/pdfkit-tool/self-test/validation.md");
            verificationFiles = ("docs/verification/pdfkit-tool/self-test/validation.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/self-test/validation.yaml");
        }
    }

    // Writes the self-validation results as TRX or JUnit XML files
    dependency Validation to OtsDependencies::TestResults;
    // Writes the results file, and creates, uses, and deletes the scratch folder and its hard link, through FileScope
    dependency Validation to SharedPackages::FileScope;
}
