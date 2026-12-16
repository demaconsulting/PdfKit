namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The <see cref="DemaConsulting.PdfKit.Signing"/> namespace signs PDF documents and verifies their signatures.
///     <see cref="PdfDocumentSigner"/> adds a signature by incremental update, so the original bytes never change and
///     earlier signatures stay valid; the key comes from an <see cref="IPdfSigner"/> such as
///     <see cref="PdfCertificateSigner"/> (a local <see cref="System.Security.Cryptography.X509Certificates.X509Certificate2"/>),
///     and <see cref="PdfSignatureOptions"/> chooses the sub-filter (PAdES <see cref="PdfSubFilter.CadesDetached"/> or
///     <see cref="PdfSubFilter.Pkcs7Detached"/>), the digest, the visible appearance, certification, field locks, and
///     an RFC 3161 timestamp. <see cref="PdfSignatureVerifier"/> checks every signature and document timestamp.
/// </summary>
/// <remarks>
///     <para>
///         To sign with a key that never leaves a key store (a hardware token or a cloud key vault), implement
///         <see cref="IPdfSigner"/>; its <see cref="IPdfSigner.SignHashAsync"/> is awaited, so a remote call never
///         blocks a thread. A signature timestamp comes from an <see cref="IPdfTimestampClient"/>, for example
///         <see cref="PdfHttpTimestampClient"/>, and <see cref="PdfDocumentSigner"/> can also add a document timestamp
///         (<see cref="PdfDocumentTimestampOptions"/>). Failures are reported as <see cref="PdfSigningException"/>.
///     </para>
///     <para>
///         <see cref="PdfSignatureVerifier.Verify(ReadOnlyMemory{byte}, PdfVerificationOptions)"/> never throws for a bad
///         signature: it returns a <see cref="PdfSignatureVerification"/> with one <see cref="PdfSignatureInfo"/> per
///         signature, reporting the byte range, digest, CMS signature, signer certificate, timestamp
///         (<see cref="PdfTimestampInfo"/>), and what later revisions changed (<see cref="PdfRevisionChanges"/> and
///         <see cref="PdfModificationLevel"/>) judged against the certification (<see cref="PdfCertificationLevel"/>)
///         and field locks (<see cref="PdfFieldLock"/>). Problems are listed as <see cref="PdfSignatureIssue"/> items.
///         <see cref="PdfSignatureInfo.IsIntact"/> says the document is unchanged since a key signed it, not whose key it
///         was: supply trust roots in <see cref="PdfVerificationOptions"/> and read
///         <see cref="PdfSignatureInfo.IsTrusted"/> to check the signer.
///     </para>
///     <para>
///         This package builds on the Core package (<see cref="DemaConsulting.PdfKit"/> namespace): it takes and
///         opens <see cref="PdfDocument"/> instances and relies on <c>System.Security.Cryptography.Pkcs</c> for CMS
///         and timestamp tokens. The Core types that appear in this package's signatures, such as
///         <see cref="PdfDocument"/>, <see cref="PdfRectangle"/> (the signature widget's
///         <see cref="PdfSignatureAppearance.Rectangle"/>), <see cref="PdfFont"/>, and <see cref="PdfContentBuilder"/>,
///         are not in the <c>DemaConsulting.PdfKit.Signing</c> namespace: add <c>using DemaConsulting.PdfKit;</c>
///         next to <c>using DemaConsulting.PdfKit.Signing;</c>. Encrypted documents cannot be signed, because
///         signing appends an incremental update and the Core package does not update encrypted documents incrementally, but
///         they can be verified. Embedding revocation data for
///         long-term validation is not supported.
///     </para>
/// </remarks>
/// <example>
///     Sign a one-page document with a certificate and verify the result (a self-signed certificate is used here
///     only to keep the example self-contained; use a certificate from your certificate authority):
///     <code language="csharp">
///     using System.Security.Cryptography;
///     using System.Security.Cryptography.X509Certificates;
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Signing;
///
///     using var rsa = RSA.Create(2048);
///     var request = new CertificateRequest("CN=Example Signer", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
///     using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
///
///     using var document = PdfDocument.Create();
///     document.AddPage(PdfPageSize.A4);
///
///     var signer = new PdfCertificateSigner(certificate);
///     var signed = await PdfDocumentSigner.SignAsync(
///         document.ToArray(),
///         signer,
///         new PdfSignatureOptions { Reason = "Approved", Location = "Ottawa" });
///
///     var verification = PdfSignatureVerifier.Verify(signed);
///     foreach (var signature in verification.Signatures)
///     {
///         Console.WriteLine($"{signature.FieldName}: {signature.Name}, intact {signature.IsIntact}");
///     }
///     </code>
/// </example>
internal static class NamespaceDoc
{
}
