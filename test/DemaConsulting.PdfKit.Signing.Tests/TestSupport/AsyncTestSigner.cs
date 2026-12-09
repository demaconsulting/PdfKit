using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing.Tests.TestSupport;

/// <summary>
///     How the test external signer behaves.
/// </summary>
internal enum TestSignerBehavior
{
    /// <summary>Correct signatures (IEEE P1363 for ECDSA).</summary>
    Correct,

    /// <summary>Correct ECDSA signatures in DER form.</summary>
    DerEcdsa,

    /// <summary>Random bytes of the right length.</summary>
    WrongSignature,

    /// <summary>An exception from the key store.</summary>
    Throws,
}

/// <summary>
///     An external signer for the tests: it holds the key apart from the certificate (like a key vault or hardware
///     token), completes asynchronously, and records its calls.
/// </summary>
/// <remarks>
///     The certificate it reports carries no private key, so the library can only sign through this signer. Thread-safe.
/// </remarks>
internal sealed class AsyncTestSigner : IPdfSigner
{
    /// <summary>
    ///     The certificate with its private key, used only inside this signer.
    /// </summary>
    private readonly X509Certificate2 _keyHolder;

    /// <summary>
    ///     The number of signature calls.
    /// </summary>
    private int _calls;

    /// <summary>
    ///     Initializes a new instance of the <see cref="AsyncTestSigner"/> class.
    /// </summary>
    /// <param name="keyHolder">A test certificate with its private key.</param>
    /// <param name="behavior">The behavior.</param>
    /// <param name="algorithm">The signature algorithm.</param>
    public AsyncTestSigner(
        X509Certificate2 keyHolder,
        TestSignerBehavior behavior = TestSignerBehavior.Correct,
        PdfSignatureAlgorithm? algorithm = null)
    {
        _keyHolder = keyHolder;
        Behavior = behavior;
        Certificate = X509CertificateLoader.LoadCertificate(keyHolder.RawData);
        SignatureAlgorithm = algorithm ?? (keyHolder.GetECDsaPublicKey() is null
            ? PdfSignatureAlgorithm.RsaPkcs1
            : PdfSignatureAlgorithm.Ecdsa);
    }

    /// <summary>
    ///     Gets the behavior.
    /// </summary>
    public TestSignerBehavior Behavior { get; }

    /// <inheritdoc />
    public X509Certificate2 Certificate { get; }

    /// <inheritdoc />
    public IReadOnlyList<X509Certificate2> CertificateChain => TestCertificates.Chain;

    /// <inheritdoc />
    public PdfSignatureAlgorithm SignatureAlgorithm { get; }

    /// <summary>
    ///     Gets the number of signature calls so far.
    /// </summary>
    public int Calls => Volatile.Read(ref _calls);

    /// <summary>
    ///     Gets the digests the signer was asked to sign, in call order.
    /// </summary>
    public List<byte[]> Hashes { get; } = [];

    /// <inheritdoc />
    public async Task<byte[]> SignHashAsync(
        ReadOnlyMemory<byte> hash,
        PdfDigestAlgorithm digestAlgorithm,
        CancellationToken cancellationToken)
    {
        // Behave like a remote key store: complete asynchronously
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref _calls);
        lock (Hashes)
        {
            Hashes.Add(hash.ToArray());
        }

        var name = digestAlgorithm switch
        {
            PdfDigestAlgorithm.Sha384 => HashAlgorithmName.SHA384,
            PdfDigestAlgorithm.Sha512 => HashAlgorithmName.SHA512,
            _ => HashAlgorithmName.SHA256,
        };
        return Behavior switch
        {
            TestSignerBehavior.Throws => throw new CryptographicException("The key store is unavailable."),
            TestSignerBehavior.WrongSignature => RandomNumberGenerator.GetBytes(Sign(hash.ToArray(), name).Length),
            TestSignerBehavior.DerEcdsa => ToDer(Sign(hash.ToArray(), name)),
            _ => Sign(hash.ToArray(), name),
        };
    }

    /// <summary>
    ///     Signs with the held key.
    /// </summary>
    /// <param name="hash">The digest.</param>
    /// <param name="name">The hash algorithm.</param>
    /// <returns>The signature value (IEEE P1363 for ECDSA).</returns>
    private byte[] Sign(byte[] hash, HashAlgorithmName name)
    {
        if (SignatureAlgorithm == PdfSignatureAlgorithm.Ecdsa)
        {
            using var ecdsa = _keyHolder.GetECDsaPrivateKey()!;
            return ecdsa.SignHash(hash);
        }

        using var rsa = _keyHolder.GetRSAPrivateKey()!;
        var padding = SignatureAlgorithm == PdfSignatureAlgorithm.RsaPss ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1;
        return rsa.SignHash(hash, name, padding);
    }

    /// <summary>
    ///     Converts an IEEE P1363 ECDSA signature to DER.
    /// </summary>
    /// <param name="p1363">The signature.</param>
    /// <returns>The DER form.</returns>
    private static byte[] ToDer(byte[] p1363)
    {
        var half = p1363.Length / 2;
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            writer.WriteIntegerUnsigned(Minimal(p1363.AsSpan(0, half)));
            writer.WriteIntegerUnsigned(Minimal(p1363.AsSpan(half)));
        }

        return writer.Encode();
    }

    /// <summary>
    ///     Removes leading zero bytes, keeping at least one.
    /// </summary>
    /// <param name="value">The integer bytes.</param>
    /// <returns>The minimal bytes.</returns>
    private static ReadOnlySpan<byte> Minimal(ReadOnlySpan<byte> value)
    {
        var start = 0;
        while (start < value.Length - 1 && value[start] == 0)
        {
            start++;
        }

        return value[start..];
    }
}
