package PdfKitSigning_PdfSignatureVerifier {
    private import SoftwareItemMetadata::*;
    private import PdfKitSigning_PdfSigningTypes::*;
    private import PdfKitSigning_SignatureFieldReader::*;
    private import PdfKitSigning_SignatureByteRange::*;
    private import PdfKitSigning_CmsSignatureReader::*;
    private import PdfKitSigning_PdfHttpTimestampClient::*;
    private import PdfKitSigning_RevisionChangeAnalyzer::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfDate::*;

    part def PdfSignatureVerifier {
        doc /* The public verification facade: finds every signature and document timestamp of a document and reports its descriptive entries as signed (read from the covered revision), certificates, byte range and covered revision, binding to the signed revision (signature dictionary written in or before it and never rewritten, byte range gap inside that dictionary's own object, field holding the signature in that revision), the certification kind and level only as signed (named in the covered revision's catalog permissions, a valid DocMDP transform, the first signature; otherwise an approval with an invalid-certification issue), contents match, digest and signature validity, certificate binding, timestamp, chain under the caller's policy (never implicit trust), and the later revisions with the verdict of the certification level and field lock; reports hostile content as issues and stays within the configured limits; with the verification options and result model. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Signing/PdfSignatureVerifier.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfVerificationOptions.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfSignatureVerification.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfSignatureInfo.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfSignatureKind.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfTimestampInfo.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfChainValidation.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfSignatureIssue.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Signing.Tests/PdfSignatureVerifierTests.cs");
            designFiles = ("docs/design/pdfkit-signing/pdf-signature-verifier.md");
            verificationFiles = ("docs/verification/pdfkit-signing/pdf-signature-verifier.md");
            requirementFiles = ("docs/reqstream/pdfkit-signing/pdf-signature-verifier.yaml");
        }
    }

    // Enumerates the signed fields and reads the certification and field locks
    dependency PdfSignatureVerifier to SignatureFieldReader;

    // Checks the byte ranges and digests the covered bytes
    dependency PdfSignatureVerifier to SignatureByteRange;

    // Reads and checks the CMS of approval and certification signatures
    dependency PdfSignatureVerifier to CmsSignatureReader;

    // Checks signature and document timestamp tokens
    dependency PdfSignatureVerifier to PdfHttpTimestampClient;

    // Analyzes the revisions after each signature
    dependency PdfSignatureVerifier to RevisionChangeAnalyzer;

    // Reports the certification level and field lock of each signature and applies the lock to later changes
    dependency PdfSignatureVerifier to PdfSigningTypes;

    // Opens the document and parses the signing time
    dependency PdfSignatureVerifier to PdfDocument;
    dependency PdfSignatureVerifier to PdfDate;
}