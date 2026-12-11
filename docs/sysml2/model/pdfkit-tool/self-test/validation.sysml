package PdfKitTool_Validation {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_FileScopeGaps::*;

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
    // Writes the results file, and reads and writes the files of the scratch folder, through a scope
    dependency Validation to SharedPackages::FileScope;
    // Creates and deletes the scratch folder
    dependency Validation to FileScopeGaps;
}
