package PdfKitSigning {
    public import PdfKitSigning_PdfSigningTypes::*;
    public import PdfKitSigning_PdfCertificateSigner::*;
    public import PdfKitSigning_CmsSignatureBuilder::*;
    public import PdfKitSigning_CmsSignatureReader::*;
    public import PdfKitSigning_PdfHttpTimestampClient::*;
    public import PdfKitSigning_SignatureByteRange::*;
    public import PdfKitSigning_SignatureFieldReader::*;
    public import PdfKitSigning_SignatureFieldBuilder::*;
    public import PdfKitSigning_SignatureAppearanceBuilder::*;
    public import PdfKitSigning_PdfDocumentSigner::*;
    public import PdfKitSigning_RevisionChangeAnalyzer::*;
    public import PdfKitSigning_PdfSignatureVerifier::*;
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    doc
    /*
     * PdfKitSigning is the DemaConsulting.PdfKit.Signing library, the digital signature library of PdfKit built on
     * the public API of PdfKitCore and on the System.Security.Cryptography.Pkcs runtime OTS item. It signs PDF
     * documents by incremental update, keeping the signed bytes and earlier signatures intact (PAdES baseline
     * B-B and B-T or adbe.pkcs7.detached, invisible or visible with a signature manifestation, certification and
     * field locks, sequential signatures by several signers), with local certificates or external key stores behind
     * an asynchronous signer contract, adds RFC 3161 signature and document timestamps, and verifies the
     * signatures and timestamps of a document: integrity, signer certificates, trust under a caller policy, covered
     * revision, and the changes made after each signature.
     */

    part def PdfKitSigningSystem {
        doc /* The PdfKitSigning library system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.PdfKit.Signing.Tests/PdfKitSigningTests.cs",
                "test/DemaConsulting.PdfKit.Signing.Tests/PdfKitSigningTests.Workflow.cs",
                "test/DemaConsulting.PdfKit.Signing.Tests/PdfKitSigningTests.Verification.cs",
                "test/DemaConsulting.PdfKit.Signing.Tests/PdfKitSigningTests.Timestamps.cs"
            );
            designFiles = ("docs/design/pdfkit-signing.md");
            verificationFiles = ("docs/verification/pdfkit-signing.md");
            requirementFiles = ("docs/reqstream/pdfkit-signing.yaml");
        }

        part signingTypes : PdfSigningTypes;
        part certificateSigner : PdfCertificateSigner;
        part cmsSignatureBuilder : CmsSignatureBuilder;
        part cmsSignatureReader : CmsSignatureReader;
        part httpTimestampClient : PdfHttpTimestampClient;
        part byteRange : SignatureByteRange;
        part fieldReader : SignatureFieldReader;
        part fieldBuilder : SignatureFieldBuilder;
        part appearanceBuilder : SignatureAppearanceBuilder;
        part documentSigner : PdfDocumentSigner;
        part changeAnalyzer : RevisionChangeAnalyzer;
        part signatureVerifier : PdfSignatureVerifier;
        part cryptographyPkcs : CryptographyPkcs;
    }
}