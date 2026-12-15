package PdfKitCore_PdfException {
    private import SoftwareItemMetadata::*;

    part def PdfException {
        doc /* Family of exception types that classify PDF-specific failures: malformed input, wrong password, unsupported features, and fonts whose license forbids embedding; also marks refusals and provides the stack check of the recursive walks, the catalog of stable codes, and the common issue interface and read result that every diagnostic family shares, and the diagnostic id of the experimental low-level members. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/PdfException.cs",
                "src/DemaConsulting.PdfKit.Core/PdfFormatException.cs",
                "src/DemaConsulting.PdfKit.Core/PdfPasswordException.cs",
                "src/DemaConsulting.PdfKit.Core/PdfUnsupportedFeatureException.cs",
                "src/DemaConsulting.PdfKit.Core/PdfFontLicenseException.cs",
                "src/DemaConsulting.PdfKit.Core/PdfErrorCodes.cs",
                "src/DemaConsulting.PdfKit.Core/IPdfIssue.cs",
                "src/DemaConsulting.PdfKit.Core/PdfReadResult.cs",
                "src/DemaConsulting.PdfKit.Core/Foundation/ExperimentalIds.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/PdfExceptionTests.cs");
            designFiles = ("docs/design/pdfkit-core/pdf-exception.md");
            verificationFiles = ("docs/verification/pdfkit-core/pdf-exception.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/pdf-exception.yaml");
        }
    }
}
