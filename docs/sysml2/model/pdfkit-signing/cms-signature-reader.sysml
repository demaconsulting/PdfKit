package PdfKitSigning_CmsSignatureReader {
    private import SoftwareItemMetadata::*;
    private import PdfKitSigning_PdfCertificateSigner::*;
    private import PdfKitSigning_CmsSignatureBuilder::*;

    part def CmsSignatureReader {
        doc /* Decodes the CMS SignedData of a PDF signature from an untrusted file and checks it against the signed bytes: exactly one signer, the signer certificate and embedded certificates, the digest and signature algorithms, the message digest, the signature (without any trust decision), the signing-certificate binding, the signing time, the signature value, and the signature timestamp token; reports malformed content as a problem and SHA-1 as weak. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Signing/CmsSignatureReader.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Signing.Tests/CmsSignatureReaderTests.cs");
            designFiles = ("docs/design/pdfkit-signing/cms-signature-reader.md");
            verificationFiles = ("docs/verification/pdfkit-signing/cms-signature-reader.md");
            requirementFiles = ("docs/reqstream/pdfkit-signing/cms-signature-reader.yaml");
        }
    }

    // Shares the object identifiers of the attributes and algorithms
    dependency CmsSignatureReader to CmsSignatureBuilder;

    // Maps digest algorithm identifiers to hash algorithms
    dependency CmsSignatureReader to PdfCertificateSigner;

    // Decodes the SignedData and checks the signature
    dependency CmsSignatureReader to OtsDependencies::CryptographyPkcs;
}