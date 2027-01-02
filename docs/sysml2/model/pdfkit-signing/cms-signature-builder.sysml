package PdfKitSigning_CmsSignatureBuilder {
    private import SoftwareItemMetadata::*;
    private import PdfKitSigning_PdfSigningTypes::*;
    private import PdfKitSigning_PdfCertificateSigner::*;
    private import PdfKitSigning_PdfHttpTimestampClient::*;

    part def CmsSignatureBuilder {
        doc /* Builds the detached CMS SignedData of a PDF signature around a signature value awaited from an IPdfSigner: DER-encodes the signed attributes (content type, message digest, signing-certificate-v2, and the signing time only when requested), has their digest signed, converts ECDSA values to DER (a complete DER value first, then the IEEE P1363 reading, keeping the one that verifies with the certificate's public key), adds a checked signature timestamp token as an unsigned attribute (raising every failure of the authority as a timestamp exception), assembles the SignedData with the certificates and algorithm identifiers, decodes it as a self-check, and estimates the encoded size for the space reservation. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Signing/CmsSignatureBuilder.cs",
                "src/DemaConsulting.PdfKit.Signing/CmsObjectIdentifiers.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Signing.Tests/CmsSignatureBuilderTests.cs");
            designFiles = ("docs/design/pdfkit-signing/cms-signature-builder.md");
            verificationFiles = ("docs/verification/pdfkit-signing/cms-signature-builder.md");
            requirementFiles = ("docs/reqstream/pdfkit-signing/cms-signature-builder.yaml");
        }
    }

    // Awaits the signer's key operation and maps the digest algorithms
    dependency CmsSignatureBuilder to PdfCertificateSigner;

    // Requests signature timestamps and checks the tokens before embedding them
    dependency CmsSignatureBuilder to PdfHttpTimestampClient;

    // Throws the signing exception for unusable signer values and timestamp tokens
    dependency CmsSignatureBuilder to PdfSigningTypes;

    // Decodes the built SignedData as a self-check
    dependency CmsSignatureBuilder to OtsDependencies::CryptographyPkcs;
}