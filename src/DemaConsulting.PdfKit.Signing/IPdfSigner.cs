using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The key operation of a digital signature: the signer certificate and the computation of a signature value
///     over a digest, separated from PDF hashing and CMS assembly.
/// </summary>
/// <remarks>
///     <para>
///         The library computes everything a signature needs except the private-key operation: it digests the
///         signed bytes of the document, builds the CMS signed attributes, digests them, and asks the signer to
///         sign that digest. Keeping the key behind this contract lets keys stay in Azure Key Vault, a hardware
///         security module, a smart card, or a hardware token that never releases them. The operation is
///         asynchronous so that a remote key store is awaited rather than blocked on; <see cref="PdfCertificateSigner"/>
///         is the implementation for certificates with a local private key.
///     </para>
///     <para>
///         <see cref="SignHashAsync"/> is called once per signing attempt; when the reserved signature space turns
///         out to be too small, the document signer may build the update again and call it a second time. The
///         returned value is checked with the public key of <see cref="Certificate"/> before it is embedded, so a
///         wrong key or a corrupted value is refused instead of producing an invalid signature. Implementations
///         used concurrently by several signing operations must be thread-safe.
///     </para>
///     <para>
///         The library never sends an algorithm name anywhere: it passes only <see cref="SignatureAlgorithm"/> (from
///         the signer) and the <see cref="PdfDigestAlgorithm"/> argument of <see cref="SignHashAsync"/>. When the key
///         sits behind a remote service, the algorithm identifiers of that service's own protocol (for example the JWS
///         names <c>RS256</c> or <c>ES256</c> of a key vault, or a query parameter of your own service) belong to
///         the adapter: map the pair (<see cref="SignatureAlgorithm"/>, <see cref="PdfDigestAlgorithm"/>) to the
///         names the service documents, and refuse pairs it does not support.
///     </para>
/// </remarks>
/// <example>
///     Sign with a key held by a remote service: an adapter over an HTTP service that signs digests, followed by
///     signing a file with it (only the public certificate is needed locally):
///     <code language="csharp">
///     using System.Security.Cryptography.X509Certificates;
///     using DemaConsulting.PdfKit.Signing;
///
///     // Only the public certificate is needed here; the private key stays in the remote key service
///     // X509CertificateLoader needs .NET 9 or later; on .NET 8 use new X509Certificate2(path, password)
///     using var certificate = X509CertificateLoader.LoadCertificateFromFile("signer.cer");
///     using var http = new HttpClient(); // add the authentication the service requires (for example a bearer token)
///     var signer = new RemoteKeySigner(http, new Uri("https://keys.example.com/keys/contract-signing/sign"), certificate, []);
///
///     var signed = await PdfDocumentSigner.SignAsync(
///         await File.ReadAllBytesAsync("contract.pdf"),
///         signer,
///         new PdfSignatureOptions { Reason = "Approved" });
///     await File.WriteAllBytesAsync("contract-signed.pdf", signed);
///
///     // An IPdfSigner over a service that signs a digest with a key it never releases
///     public sealed class RemoteKeySigner(
///         HttpClient http,
///         Uri signUri,
///         X509Certificate2 certificate,
///         IReadOnlyList&lt;X509Certificate2&gt; chain) : IPdfSigner
///     {
///         // Embedded in the signature; its public key checks the value the service returns before it is used
///         public X509Certificate2 Certificate =&gt; certificate;
///
///         // Intermediate CA certificates to embed (not the signer certificate; the root is optional); none here
///         public IReadOnlyList&lt;X509Certificate2&gt; CertificateChain =&gt; chain;
///
///         // Must match the key of the certificate: Ecdsa for an EC key, RsaPkcs1 or RsaPss for an RSA key
///         public PdfSignatureAlgorithm SignatureAlgorithm =&gt; PdfSignatureAlgorithm.Ecdsa;
///
///         public async Task&lt;byte[]&gt; SignHashAsync(
///             ReadOnlyMemory&lt;byte&gt; hash,
///             PdfDigestAlgorithm digestAlgorithm,
///             CancellationToken cancellationToken)
///         {
///             // The hash is already a digest (of the CMS signed attributes): the service must sign it as it is,
///             // without hashing it again, so use its "sign a digest" operation, not "sign data". Here the digest
///             // name is passed as the enum name; a real service defines its own names (for example RS256), so map
///             // SignatureAlgorithm and digestAlgorithm to them
///             using var request = new HttpRequestMessage(HttpMethod.Post, $"{signUri}?digest={digestAlgorithm}")
///             {
///                 Content = new ByteArrayContent(hash.ToArray()),
///             };
///             using var response = await http.SendAsync(request, cancellationToken);
///             response.EnsureSuccessStatusCode();
///
///             // Ecdsa: return r followed by s, each padded to the curve size (64 bytes for P-256), or the DER form
///             // (key services such as Azure Key Vault return r || s). RsaPkcs1: return the PKCS #1 v1.5 signature
///             // over the DigestInfo of the digest, as RSA.SignHash does
///             return await response.Content.ReadAsByteArrayAsync(cancellationToken);
///         }
///     }
///     </code>
/// </example>
public interface IPdfSigner
{
    /// <summary>
    ///     Gets the signer certificate, whose public key verifies the signature; embedded in the signature. A private
    ///     key is not needed.
    /// </summary>
    X509Certificate2 Certificate { get; }

    /// <summary>
    ///     Gets the intermediate certificates to embed so that a verifier can build the chain to a trusted root;
    ///     may be empty. The signer certificate is not repeated here; including the root is optional.
    /// </summary>
    IReadOnlyList<X509Certificate2> CertificateChain { get; }

    /// <summary>
    ///     Gets the signature algorithm the signer produces, which must match the key of <see cref="Certificate"/>.
    /// </summary>
    PdfSignatureAlgorithm SignatureAlgorithm { get; }

    /// <summary>
    ///     Computes the signature value over a digest.
    /// </summary>
    /// <remarks>
    ///     For <see cref="PdfSignatureAlgorithm.RsaPkcs1"/> return the PKCS #1 v1.5 signature over the DigestInfo of
    ///     <paramref name="hash"/> (as <c>RSA.SignHash</c>); for <see cref="PdfSignatureAlgorithm.RsaPss"/> the
    ///     RSASSA-PSS signature with MGF1 of the same hash and a salt as long as the digest; for
    ///     <see cref="PdfSignatureAlgorithm.Ecdsa"/> the IEEE P1363 signature (r and s, each padded to the curve
    ///     size), or its DER form.
    /// </remarks>
    /// <param name="hash">The digest to sign: the digest of the DER-encoded CMS signed attributes.</param>
    /// <param name="digestAlgorithm">The algorithm that produced <paramref name="hash"/>.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The signature value.</returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
    Task<byte[]> SignHashAsync(
        ReadOnlyMemory<byte> hash,
        PdfDigestAlgorithm digestAlgorithm,
        CancellationToken cancellationToken);
}
