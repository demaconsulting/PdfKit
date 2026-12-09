package PdfKitSigning_SignatureFieldReader {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfName::*;

    part def SignatureFieldReader {
        doc /* Reads the interactive form of a document with a bounded, cycle-safe walk: every terminal field with its fully qualified name, inherited type and value, value dictionary (null when unreadable), and widgets; the certification signature named by the catalog's permissions; the certification level and field lock of a signature's DocMDP and FieldMDP transforms; and field lock dictionaries; with the shared PDF names of forms and signatures. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Signing/SignatureFieldReader.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Signing.Tests/SignatureFieldReaderTests.cs");
            designFiles = ("docs/design/pdfkit-signing/signature-field-reader.md");
            verificationFiles = ("docs/verification/pdfkit-signing/signature-field-reader.md");
            requirementFiles = ("docs/reqstream/pdfkit-signing/signature-field-reader.yaml");
        }
    }

    // Resolves the catalog, the form, and the field objects
    dependency SignatureFieldReader to PdfDocument;
    dependency SignatureFieldReader to PdfDictionary;
    dependency SignatureFieldReader to PdfArray;
    dependency SignatureFieldReader to PdfName;

    // Returns the public field lock and certification level types of the signing facade
    dependency SignatureFieldReader to PdfKitSigning_PdfDocumentSigner::PdfDocumentSigner;
}