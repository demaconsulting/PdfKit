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
/// </remarks>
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
