package PdfKitSigning_PdfDocumentSigner {
    private import SoftwareItemMetadata::*;
    private import PdfKitSigning_PdfSigningTypes::*;
    private import PdfKitSigning_PdfCertificateSigner::*;
    private import PdfKitSigning_CmsSignatureBuilder::*;
    private import PdfKitSigning_PdfHttpTimestampClient::*;
    private import PdfKitSigning_SignatureByteRange::*;
    private import PdfKitSigning_SignatureFieldReader::*;
    private import PdfKitSigning_SignatureFieldBuilder::*;
    private import PdfKitSigning_SignatureAppearanceBuilder::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfSaveOptions::*;
    private import PdfKitCore_PdfSaveResult::*;
    private import PdfKitCore_PdfDate::*;
    private import PdfKitCore_PdfException::*;

    part def PdfDocumentSigner {
        doc /* The public signing facade: signs a document or adds a document timestamp by one incremental update, leaving the document and its earlier signatures unchanged; refuses encrypted and repaired documents, signatures a certification forbids, and late certifications; adds the signature dictionary, permissions, appearance, and field, saves with placeholders, patches the byte range, builds the CMS or checks the timestamp token, and writes it in place, rebuilding once with a larger reservation when the estimate was too small; wraps signer failures as signing exceptions and reports authority failures, including timeouts the caller did not request, as timestamp exceptions, while the caller's own cancellation stays a cancellation; always applies a filled field's own lock and refuses a different requested one; with the signing options, timestamp options, encodings, and result; adds empty signature fields to a document for later signers, refusing a certification that forbids them. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Signing/PdfDocumentSigner.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfSignatureOptions.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfDocumentTimestampOptions.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfSubFilter.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfSigningResult.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Signing.Tests/PdfDocumentSignerTests.cs");
            designFiles = ("docs/design/pdfkit-signing/pdf-document-signer.md");
            verificationFiles = ("docs/verification/pdfkit-signing/pdf-document-signer.md");
            requirementFiles = ("docs/reqstream/pdfkit-signing/pdf-document-signer.yaml");
        }
    }

    // Takes any signer and reads its certificate
    dependency PdfDocumentSigner to PdfCertificateSigner;

    // Builds the CMS and estimates the space to reserve
    dependency PdfDocumentSigner to CmsSignatureBuilder;

    // Requests document timestamps and checks their tokens
    dependency PdfDocumentSigner to PdfHttpTimestampClient;

    // Creates and patches the placeholders and digests the covered bytes
    dependency PdfDocumentSigner to SignatureByteRange;

    // Reads the fields and the certification before signing
    dependency PdfDocumentSigner to SignatureFieldReader;

    // Adds the field, certification, and lock structures
    dependency PdfDocumentSigner to SignatureFieldBuilder;

    // Draws the appearance of the widget
    dependency PdfDocumentSigner to SignatureAppearanceBuilder;

    // Takes the certification level and field lock options, compares locks, and throws the signing exception
    dependency PdfDocumentSigner to PdfSigningTypes;

    // Opens the snapshot, saves the update with tracked placeholders, writes the signing time, and reports failures
    dependency PdfDocumentSigner to PdfDocument;
    dependency PdfDocumentSigner to PdfSaveOptions;
    dependency PdfDocumentSigner to PdfSaveResult;
    dependency PdfDocumentSigner to PdfDate;
    dependency PdfDocumentSigner to PdfException;
}