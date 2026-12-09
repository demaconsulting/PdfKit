namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The public-key signature algorithms a signer can produce.
/// </summary>
/// <remarks>
///     The algorithm decides how the signature value is computed from the digest and which algorithm identifier the
///     CMS signature records, so it must match the key of the signer certificate: RSA keys sign with
///     <see cref="RsaPkcs1"/> or <see cref="RsaPss"/>, EC keys with <see cref="Ecdsa"/>.
/// </remarks>
public enum PdfSignatureAlgorithm
{
    /// <summary>
    ///     RSA with PKCS #1 v1.5 padding (RFC 8017 RSASSA-PKCS1-v1_5): the signature over the DER DigestInfo of
    ///     the digest, as computed by <c>RSA.SignHash</c> with <c>RSASignaturePadding.Pkcs1</c>. The most widely
    ///     supported choice.
    /// </summary>
    RsaPkcs1,

    /// <summary>
    ///     RSA with probabilistic signature scheme padding (RFC 8017 RSASSA-PSS, RFC 4056 for CMS): MGF1 with the
    ///     same hash as the digest and a salt as long as the digest, as computed by <c>RSA.SignHash</c> with
    ///     <c>RSASignaturePadding.Pss</c>.
    /// </summary>
    RsaPss,

    /// <summary>
    ///     ECDSA on the NIST P-256, P-384, or P-521 curve (RFC 5758 for CMS). Signers return the IEEE P1363 form
    ///     (r and s concatenated, as computed by <c>ECDsa.SignHash</c> and returned by Azure Key Vault); the DER
    ///     form is accepted too.
    /// </summary>
    Ecdsa,
}
