package PdfKitCore_PdfPage {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_ChangeTracker::*;

    part def PdfPage {
        doc /* One page with its dictionary, effective and settable geometry as normalized rectangles, resources, content streams decoded and joined in order within a 512 MiB limit, content that can be replaced or appended to, and the standard paper sizes. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfPage.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfRectangle.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPageSize.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfPageTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-page.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-page.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-page.yaml");
        }
    }

    // Loads and decodes the content streams, and creates new ones
    dependency PdfPage to PdfStream;

    // Adds new content streams to the owning document
    dependency PdfPage to ChangeTracker;

    // Keeps the ancestry the page tree walk recorded (PageTree imports PdfPage, so the qualified name is used here)
    dependency PdfPage to PdfKitCore_PageTree::PageTree;

    // Reads and writes /Contents, rectangle arrays, and /Rotate
    dependency PdfPage to PdfDictionary;
    dependency PdfPage to PdfArray;
    dependency PdfPage to PdfName;
    dependency PdfPage to PdfObject;

    // Reports content beyond the limit
    dependency PdfPage to PdfException;
}
