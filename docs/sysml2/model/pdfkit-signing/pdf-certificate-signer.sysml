package PdfKitSigning_PdfCertificateSigner {
    private import SoftwareItemMetadata::*;

    part def PdfCertificateSigner {
        doc /* The key operation of a signature, separated from PDF hashing and CMS assembly: the IPdfSigner contract (signer certificate, chain certificates to embed, signature algorithm, and an asynchronous signature over a digest) and the signer for certificates whose private key the process can use, held by the certificate or as a separate key object; signs with RSA PKCS #1 v1.5, RSA-PSS, and ECDSA on P-256, P-384, and P-521 over SHA-256, SHA-384, and SHA-512 digests, and refuses weak keys, other curves, mismatched algorithms, and foreign keys. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Signing/IPdfSigner.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfCertificateSigner.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfSignatureAlgorithm.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfDigestAlgorithm.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Signing.Tests/PdfCertificateSignerTests.cs");
            designFiles = ("docs/design/pdfkit-signing/pdf-certificate-signer.md");
            verificationFiles = ("docs/verification/pdfkit-signing/pdf-certificate-signer.md");
            requirementFiles = ("docs/reqstream/pdfkit-signing/pdf-certificate-signer.yaml");
        }
    }
}