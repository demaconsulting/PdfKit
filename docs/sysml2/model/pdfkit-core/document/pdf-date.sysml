package PdfKitCore_PdfDate {
    private import SoftwareItemMetadata::*;

    part def PdfDate {
        doc /* Parses PDF date strings, tolerating partial dates, a missing prefix, and the apostrophe forms of the offset, and formats dates as complete PDF date strings. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Document/PdfDate.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfDateTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-date.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-date.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-date.yaml");
        }
    }
}
