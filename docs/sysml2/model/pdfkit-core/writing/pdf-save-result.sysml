package PdfKitCore_PdfSaveResult {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;

    part def PdfSaveResult {
        doc /* The public report of a save: lengths, the new section offset, object offsets and identities, and the byte ranges of tracked values. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Writing/PdfSaveResult.cs",
                "src/DemaConsulting.PdfKit.Core/Writing/PdfByteRange.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Writing/PdfSaveResultTests.cs");
            designFiles = ("docs/design/pdfkit-core/writing/pdf-save-result.md");
            verificationFiles = ("docs/verification/pdfkit-core/writing/pdf-save-result.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/writing/pdf-save-result.yaml");
        }
    }

    // Reports object identities and looks up tracked values of the object model
    dependency PdfSaveResult to PdfObject;
}