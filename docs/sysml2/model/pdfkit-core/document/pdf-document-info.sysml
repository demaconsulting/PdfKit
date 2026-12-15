package PdfKitCore_PdfDocumentInfo {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfDate::*;

    part def PdfDocumentInfo {
        doc /* The document information dictionary with its text entries decoded and its creation and modification dates parsed, and setters that write or remove them, attaching a new dictionary to the document on the first change. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Document/PdfDocumentInfo.cs", "src/DemaConsulting.PdfKit.Core/Document/PdfTrapped.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfDocumentInfoTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-document-info.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-document-info.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-document-info.yaml");
        }
    }

    // Parses and formats the dates
    dependency PdfDocumentInfo to PdfDate;

    // Decodes and encodes the text entries of the dictionary
    dependency PdfDocumentInfo to PdfString;
    dependency PdfDocumentInfo to PdfDictionary;
    dependency PdfDocumentInfo to PdfName;
    dependency PdfDocumentInfo to PdfObject;
}
