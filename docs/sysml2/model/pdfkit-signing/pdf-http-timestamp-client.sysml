package PdfKitSigning_PdfHttpTimestampClient {
    private import SoftwareItemMetadata::*;
    private import PdfKitSigning_PdfSigningTypes::*;
    private import PdfKitSigning_PdfCertificateSigner::*;

    part def PdfHttpTimestampClient {
        doc /* RFC 3161 timestamps: the IPdfTimestampClient contract of a time-stamping authority (token size estimate and a token for a digest), the client for authorities reached over HTTP or HTTPS (requests with a fresh nonce, a certificate request, and an optional policy through the caller's HttpClient, responses bounded while they are read, checked answers, failures reported as timestamp exceptions with a kind and a status, and an opt-in, bounded per-attempt timeout and retry policy for transient failures that sends a single request by default), and the token check that reports a token's time, authority, policy, imprint algorithm, serial number, whether its imprint and signature are valid, and whether its imprint uses the weak SHA-1 hash. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Signing/IPdfTimestampClient.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfHttpTimestampClient.cs",
                "src/DemaConsulting.PdfKit.Signing/TimestampToken.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Signing.Tests/PdfHttpTimestampClientTests.cs");
            designFiles = ("docs/design/pdfkit-signing/pdf-http-timestamp-client.md");
            verificationFiles = ("docs/verification/pdfkit-signing/pdf-http-timestamp-client.md");
            requirementFiles = ("docs/reqstream/pdfkit-signing/pdf-http-timestamp-client.yaml");
        }
    }

    // Maps the digest algorithms of requests and tokens
    dependency PdfHttpTimestampClient to PdfCertificateSigner;

    // Throws the signing exception for HTTP errors, oversize responses, and rejections
    dependency PdfHttpTimestampClient to PdfSigningTypes;

    // Builds and processes requests and decodes and verifies tokens
    dependency PdfHttpTimestampClient to OtsDependencies::CryptographyPkcs;
}