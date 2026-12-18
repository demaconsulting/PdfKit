using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The signer for a certificate whose private key is available to the process: in the certificate itself (a
///     PKCS #12 file or a certificate store entry), or as a separate RSA or ECDSA key object.
/// </summary>
/// <remarks>
///     <para>
///         Supports RSA keys of at least 2048 bits with PKCS #1 v1.5 or PSS padding, and ECDSA keys on the NIST
///         P-256, P-384, and P-521 curves; other keys are refused when the signer is constructed, because
///         validators reject weaker keys and other curves. The private key is never exported: the signature is
///         computed by the platform key object, so keys in a Windows certificate store, a CNG key storage provider,
///         or a smart card work as long as the platform can use them.
///     </para>
///     <para>
///         With a certificate that holds its private key, the key object is obtained for each signature and disposed
///         afterwards, so the signer holds no key state and needs no disposal. With a separate key object the caller
///         keeps ownership of it and must keep it alive while the signer is used; signatures with it are serialized
///         so that one key object is never used by two threads at once. The signer is thread-safe.
///     </para>
/// </remarks>
public sealed class PdfCertificateSigner : IPdfSigner
{
    /// <summary>
    ///     The smallest RSA key accepted, in bits.
    /// </summary>
    private const int MinimumRsaKeySize = 2048;

    /// <summary>
    ///     The separate private key, or <see langword="null"/> when the certificate holds it.
    /// </summary>
    private readonly AsymmetricAlgorithm? _privateKey;

    /// <summary>
    ///     Serializes the use of a separate private key object, which need not be thread-safe.
    /// </summary>
    private readonly Lock _keyLock = new();

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfCertificateSigner"/> class for a certificate that holds its
    ///     private key.
    /// </summary>
    /// <param name="certificate">The signer certificate with its private key; must not be null.</param>
    /// <param name="chain">The intermediate certificates to embed; null or empty for none; null entries are not allowed.</param>
    /// <param name="algorithm">
    ///     The signature algorithm; <see langword="null"/> for the key's default (<see cref="PdfSignatureAlgorithm.RsaPkcs1"/>
    ///     for RSA, <see cref="PdfSignatureAlgorithm.Ecdsa"/> for EC keys).
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="certificate"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the certificate has no private key, its key is not RSA of at least 2048 bits or ECDSA on
    ///     P-256, P-384, or P-521, the algorithm does not match the key, or the chain holds a null entry.
    /// </exception>
    public PdfCertificateSigner(
        X509Certificate2 certificate,
        IEnumerable<X509Certificate2>? chain = null,
        PdfSignatureAlgorithm? algorithm = null)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        if (!certificate.HasPrivateKey)
        {
            throw new ArgumentException(
                "The certificate has no private key; supply the key separately or use an IPdfSigner for an external key.",
                nameof(certificate));
        }

        Certificate = certificate;
        CertificateChain = CopyChain(chain);
        SignatureAlgorithm = ChooseAlgorithm(certificate, algorithm);
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfCertificateSigner"/> class for a certificate and a separate
    ///     private key object, for example a key handle from a hardware token or a key store.
    /// </summary>
    /// <param name="certificate">The signer certificate; a private key is not needed. Must not be null.</param>
    /// <param name="privateKey">
    ///     The private key: an <see cref="RSA"/> or <see cref="ECDsa"/> object whose public key is the certificate's.
    ///     Must not be null; the caller keeps ownership and must not dispose it while the signer is used.
    /// </param>
    /// <param name="chain">The intermediate certificates to embed; null or empty for none; null entries are not allowed.</param>
    /// <param name="algorithm">The signature algorithm; <see langword="null"/> for the key's default.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="certificate"/> or <paramref name="privateKey"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the key is not RSA or ECDSA, does not belong to the certificate, is too weak or on another
    ///     curve, the algorithm does not match it, or the chain holds a null entry.
    /// </exception>
    public PdfCertificateSigner(
        X509Certificate2 certificate,
        AsymmetricAlgorithm privateKey,
        IEnumerable<X509Certificate2>? chain = null,
        PdfSignatureAlgorithm? algorithm = null)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(privateKey);
        Certificate = certificate;
        CertificateChain = CopyChain(chain);
        SignatureAlgorithm = ChooseAlgorithm(certificate, algorithm);

        // The key must be of the certificate's kind and hold the certificate's public key
        if (!KeyMatchesCertificate(certificate, privateKey))
        {
            throw new ArgumentException("The private key does not belong to the certificate.", nameof(privateKey));
        }

        _privateKey = privateKey;
    }

    /// <inheritdoc />
    public X509Certificate2 Certificate { get; }

    /// <inheritdoc />
    public IReadOnlyList<X509Certificate2> CertificateChain { get; }

    /// <inheritdoc />
    public PdfSignatureAlgorithm SignatureAlgorithm { get; }

    /// <summary>
    ///     Computes the signature value over a digest with the private key.
    /// </summary>
    /// <remarks>
    ///     The computation is local and synchronous; the returned task is already complete. ECDSA signatures are
    ///     returned in the IEEE P1363 form.
    /// </remarks>
    /// <param name="hash">The digest to sign; its length must match <paramref name="digestAlgorithm"/>.</param>
    /// <param name="digestAlgorithm">The algorithm that produced <paramref name="hash"/>.</param>
    /// <param name="cancellationToken">Cancels the operation before the key is used.</param>
    /// <returns>The signature value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="digestAlgorithm"/> is not defined.</exception>
    /// <exception cref="ArgumentException">Thrown when the digest length does not match the algorithm.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
    /// <exception cref="PdfSigningException">
    ///     Thrown (with the code <see cref="PdfErrorCodes.SigningFailed"/> and the platform's
    ///     <see cref="CryptographicException"/> as the cause) when the platform cannot use the private key.
    /// </exception>
    public Task<byte[]> SignHashAsync(
        ReadOnlyMemory<byte> hash,
        PdfDigestAlgorithm digestAlgorithm,
        CancellationToken cancellationToken)
    {
        PdfDigestAlgorithms.Validate(digestAlgorithm, nameof(digestAlgorithm));
        if (hash.Length != digestAlgorithm.ToLength())
        {
            throw new ArgumentException("The digest length does not match the digest algorithm.", nameof(hash));
        }

        cancellationToken.ThrowIfCancellationRequested();

        // A separate key object is shared, so its use is serialized; a certificate key is obtained per call
        try
        {
            if (_privateKey is not null)
            {
                lock (_keyLock)
                {
                    return Task.FromResult(Sign(_privateKey, hash.Span, digestAlgorithm));
                }
            }

            using var key = SignatureAlgorithm == PdfSignatureAlgorithm.Ecdsa
                ? (AsymmetricAlgorithm?)Certificate.GetECDsaPrivateKey()
                : Certificate.GetRSAPrivateKey();
            if (key is null)
            {
                throw new CryptographicException("The certificate's private key cannot be used for this algorithm.");
            }

            return Task.FromResult(Sign(key, hash.Span, digestAlgorithm));
        }
        catch (CryptographicException ex)
        {
            // A key the platform cannot use is a signing failure of the library, with the platform's exception as the cause
            throw new PdfSigningException("The private key could not be used to sign: " + ex.Message, ex);
        }
    }

    /// <summary>
    ///     Computes the signature value with a key object.
    /// </summary>
    /// <param name="key">The RSA or ECDSA key.</param>
    /// <param name="hash">The digest.</param>
    /// <param name="digestAlgorithm">The digest algorithm.</param>
    /// <returns>The signature value; IEEE P1363 for ECDSA.</returns>
    /// <exception cref="CryptographicException">Thrown when the key cannot sign.</exception>
    private byte[] Sign(AsymmetricAlgorithm key, ReadOnlySpan<byte> hash, PdfDigestAlgorithm digestAlgorithm) => key switch
    {
        ECDsa ecdsa => ecdsa.SignHash(hash.ToArray()),
        RSA rsa => rsa.SignHash(
            hash.ToArray(),
            digestAlgorithm.ToHashAlgorithmName(),
            SignatureAlgorithm == PdfSignatureAlgorithm.RsaPss ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1),
        _ => throw new CryptographicException("The private key is neither RSA nor ECDSA."),
    };

    /// <summary>
    ///     Copies the chain certificates, refusing null entries.
    /// </summary>
    /// <param name="chain">The chain, or null.</param>
    /// <returns>A read-only copy.</returns>
    /// <exception cref="ArgumentException">Thrown when an entry is null.</exception>
    private static ReadOnlyCollection<X509Certificate2> CopyChain(IEnumerable<X509Certificate2>? chain)
    {
        var copy = chain?.ToList() ?? [];
        if (copy.Any(item => item is null))
        {
            throw new ArgumentException("The certificate chain must not contain null entries.", nameof(chain));
        }

        return copy.AsReadOnly();
    }

    /// <summary>
    ///     Chooses and checks the signature algorithm for the certificate's public key.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="requested">The requested algorithm, or null for the key's default.</param>
    /// <returns>The algorithm.</returns>
    /// <exception cref="ArgumentException">Thrown when the key is unsupported or does not match the algorithm.</exception>
    private static PdfSignatureAlgorithm ChooseAlgorithm(X509Certificate2 certificate, PdfSignatureAlgorithm? requested)
    {
        if (requested is { } value && !Enum.IsDefined(value))
        {
            throw new ArgumentException("The signature algorithm is not defined.", nameof(requested));
        }

        // RSA keys: at least 2048 bits, PKCS #1 v1.5 unless PSS is requested
        using (var rsa = certificate.GetRSAPublicKey())
        {
            if (rsa is not null)
            {
                if (rsa.KeySize < MinimumRsaKeySize)
                {
                    throw new ArgumentException($"RSA keys must have at least {MinimumRsaKeySize} bits.", nameof(certificate));
                }

                return ChooseRsaAlgorithm(requested);
            }
        }

        // EC keys: the three NIST curves PAdES validators accept
        using (var ecdsa = certificate.GetECDsaPublicKey())
        {
            if (ecdsa is not null)
            {
                if (!IsSupportedCurve(ecdsa))
                {
                    throw new ArgumentException(
                        "ECDSA keys must be on the NIST P-256 (1.2.840.10045.3.1.7), P-384 (1.3.132.0.34), or P-521 (1.3.132.0.35) curve.",
                        nameof(certificate));
                }

                return ChooseEcdsaAlgorithm(requested);
            }
        }

        throw new ArgumentException("The certificate key must be RSA or ECDSA.", nameof(certificate));
    }

    /// <summary>
    ///     Chooses the algorithm for an RSA key whose size has been checked.
    /// </summary>
    /// <param name="requested">The requested algorithm, or null for PKCS #1 v1.5.</param>
    /// <returns>The algorithm.</returns>
    /// <exception cref="ArgumentException">Thrown when ECDSA is requested.</exception>
    private static PdfSignatureAlgorithm ChooseRsaAlgorithm(PdfSignatureAlgorithm? requested) =>
        requested switch
        {
            null => PdfSignatureAlgorithm.RsaPkcs1,
            PdfSignatureAlgorithm.Ecdsa => throw new ArgumentException(
                "ECDSA cannot be used with an RSA key.", nameof(requested)),
            _ => requested.Value,
        };

    /// <summary>
    ///     Chooses the algorithm for an EC key whose curve has been checked.
    /// </summary>
    /// <param name="requested">The requested algorithm, or null for ECDSA.</param>
    /// <returns>The algorithm.</returns>
    /// <exception cref="ArgumentException">Thrown when an RSA padding is requested.</exception>
    private static PdfSignatureAlgorithm ChooseEcdsaAlgorithm(PdfSignatureAlgorithm? requested) =>
        requested is null or PdfSignatureAlgorithm.Ecdsa
            ? PdfSignatureAlgorithm.Ecdsa
            : throw new ArgumentException("RSA padding cannot be used with an EC key.", nameof(requested));

    /// <summary>
    ///     Determines whether an EC public key is on one of the NIST curves that PAdES validators accept.
    /// </summary>
    /// <remarks>
    ///     The curve is identified by object identifier or name: a 256-bit key could be secp256k1 or brainpoolP256r1,
    ///     which PAdES validators do not accept.
    /// </remarks>
    /// <param name="ecdsa">The certificate's EC public key.</param>
    /// <returns><see langword="true"/> for P-256, P-384, or P-521.</returns>
    private static bool IsSupportedCurve(ECDsa ecdsa)
    {
        var curve = ecdsa.ExportParameters(false).Curve;
        return curve.IsNamed &&
               (curve.Oid.Value is "1.2.840.10045.3.1.7" or "1.3.132.0.34" or "1.3.132.0.35" ||
                curve.Oid.FriendlyName is "nistP256" or "nistP384" or "nistP521");
    }
    /// <summary>
    ///     Determines whether a private key object holds the public key of a certificate.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="privateKey">The key object.</param>
    /// <returns><see langword="true"/> when the public parts are equal.</returns>
    private static bool KeyMatchesCertificate(X509Certificate2 certificate, AsymmetricAlgorithm privateKey)
    {
        switch (privateKey)
        {
            case RSA rsa:
                {
                    // The modulus and the public exponent together are the public key
                    using var publicKey = certificate.GetRSAPublicKey();
                    if (publicKey is null)
                    {
                        return false;
                    }

                    var actual = rsa.ExportParameters(false);
                    var expected = publicKey.ExportParameters(false);
                    return actual.Modulus.AsSpan().SequenceEqual(expected.Modulus) &&
                           actual.Exponent.AsSpan().SequenceEqual(expected.Exponent);
                }

            case ECDsa ecdsa:
                {
                    using var publicKey = certificate.GetECDsaPublicKey();
                    if (publicKey is null)
                    {
                        return false;
                    }

                    var expected = publicKey.ExportParameters(false).Q;
                    var actual = ecdsa.ExportParameters(false).Q;
                    return actual.X.AsSpan().SequenceEqual(expected.X) && actual.Y.AsSpan().SequenceEqual(expected.Y);
                }

            default:
                return false;
        }
    }
}
