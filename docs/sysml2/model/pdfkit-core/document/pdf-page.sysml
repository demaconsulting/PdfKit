package PdfKitCore_PdfPage {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;

    part def PdfPage {
        doc /* One page with its dictionary, effective geometry as normalized rectangles, resources, and content streams decoded and joined in order within a 512 MiB limit. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfPage.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfRectangle.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfPageTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-page.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-page.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-page.yaml");
        }
    }

    // Loads and decodes the content streams
    dependency PdfPage to PdfStream;

    // Reads /Contents and rectangle arrays
    dependency PdfPage to PdfDictionary;
    dependency PdfPage to PdfArray;
    dependency PdfPage to PdfName;
    dependency PdfPage to PdfObject;

    // Reports content beyond the limit
    dependency PdfPage to PdfException;
}
