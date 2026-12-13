package PdfKitCore_PdfAChecker {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfAOutput::*;
    private import PdfKitCore_PdfStructureTree::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfDocumentInfo::*;
    private import PdfKitCore_PdfXmpInfo::*;
    private import PdfKitCore_PdfEmbeddedFiles::*;
    private import PdfKitCore_PdfDocumentFont::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;

    part def PdfAChecker {
        doc /* Looks for common problems that keep a document from conforming to PDF/A-3, as a checker and not a validator: the pdfaid identification and its part and conformance; for level A the tags and the language; the encryption, header version, and file identifier; the GTS_PDFA1 output intents and the header of their ICC profiles; the XMP schemas used without an extension schema description and the information entries that differ from the XMP metadata; the catalog entries PDF/A forbids; fonts whose program is not embedded and, for levels A and U, fonts without a Unicode mapping; LZW and crypt filters, external streams, forbidden actions, transfer functions, and forbidden annotation types found by an iterative scan of the reachable objects; and embedded files that are not associated files, each reported as a PdfAIssue of a PdfAIssueKind, without reporting transparency, which PDF/A-3 allows. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfAChecker.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAObjectScan.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAIssue.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAIssueKind.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfACheckerTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-a-checker.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-a-checker.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-a-checker.yaml");
        }
    }

    // Finds schemas without descriptions and checks profile headers
    dependency PdfAChecker to PdfAOutput;

    // Reads the catalog, trailer, information, XMP metadata, and embedded files
    dependency PdfAChecker to PdfDocument;
    dependency PdfAChecker to PdfDocumentInfo;
    dependency PdfAChecker to PdfXmpInfo;
    dependency PdfAChecker to PdfEmbeddedFiles;
    dependency PdfAChecker to PdfException;

    // Tells whether the document is tagged
    dependency PdfAChecker to PdfStructureTree;

    // Tells whether a font program is embedded
    dependency PdfAChecker to PdfDocumentFont;

    // Walks the object model
    dependency PdfAChecker to PdfDictionary;
    dependency PdfAChecker to PdfArray;
    dependency PdfAChecker to PdfStream;
    dependency PdfAChecker to PdfName;
    dependency PdfAChecker to PdfString;
    dependency PdfAChecker to PdfObject;
}
