using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the PdfCertificateSigner unit: the local-certificate signer.
/// </summary>
public class PdfCertificateSignerTests
{
    /// <summary>
    ///     Proves that the signer chooses the key's default algorithm and keeps the certificate and chain.
    /// </summary>
    [Fact]
    public void PdfCertificateSigner_Constructor_KeyDefaults_ChoosesAlgorithmAndKeepsChain()
    {
        // Arrange / Act: signers for an RSA and an EC certificate
        var rsa = new PdfCertificateSigner(TestCertificates.Rsa2048, TestCertificates.Chain);
        var ec = new PdfCertificateSigner(TestCertificates.EcP256);

        // Assert: the defaults, the certificate, and the chain
        Assert.Equal(PdfSignatureAlgorithm.RsaPkcs1, rsa.SignatureAlgorithm);
        Assert.Equal(PdfSignatureAlgorithm.Ecdsa, ec.SignatureAlgorithm);
        Assert.Same(TestCertificates.Rsa2048, rsa.Certificate);
        Assert.Equal([TestCertificates.Intermediate], rsa.CertificateChain);
        Assert.Empty(ec.CertificateChain);
    }

    /// <summary>
    ///     Proves that unusable certificates, keys, and algorithm choices are refused when the signer is constructed.
    /// </summary>
    [Fact]
    public void PdfCertificateSigner_Constructor_UnusableKeyOrAlgorithm_Throws()
    {
        // Arrange: a certificate without its private key
        using var publicOnly = X509CertificateLoader.LoadCertificate(TestCertificates.Rsa2048.RawData);

        // Act / Assert: no key, a weak key, mismatched algorithms, a foreign key, and null arguments are refused
        Assert.Throws<ArgumentException>(() => new PdfCertificateSigner(publicOnly));
        Assert.Throws<ArgumentException>(() => new PdfCertificateSigner(TestCertificates.WeakRsa));
        Assert.Throws<ArgumentException>(() => new PdfCertificateSigner(TestCertificates.EcP256, algorithm: PdfSignatureAlgorithm.RsaPss));
        Assert.Throws<ArgumentException>(() => new PdfCertificateSigner(TestCertificates.Rsa2048, algorithm: PdfSignatureAlgorithm.Ecdsa));
        Assert.Throws<ArgumentException>(() => new PdfCertificateSigner(TestCertificates.Rsa2048, [null!]));
        using var otherKey = RSA.Create(2048);
        Assert.Throws<ArgumentException>(() => new PdfCertificateSigner(publicOnly, otherKey));
        Assert.Throws<ArgumentNullException>(() => new PdfCertificateSigner(null!));
    }

    /// <summary>
    ///     Proves that a separate key belongs to the certificate only with the same modulus and the same public
    ///     exponent: a key with the certificate's modulus and another exponent is refused, and the genuine key is accepted.
    /// </summary>
    [Fact]
    public void PdfCertificateSigner_Constructor_SameModulusOtherExponent_Throws()
    {
        // Arrange: a public key object with the certificate's modulus and the exponent 3
        var certificate = TestCertificates.Rsa2048;
        var parameters = certificate.GetRSAPublicKey()!.ExportParameters(false);
        using var otherExponent = RSA.Create();
        otherExponent.ImportParameters(new RSAParameters { Modulus = parameters.Modulus, Exponent = [3] });
        using var genuine = certificate.GetRSAPrivateKey()!;

        // Act / Assert: the key with another exponent is refused; the certificate's own key is accepted
        Assert.Equal("privateKey", Assert.Throws<ArgumentException>(() => new PdfCertificateSigner(certificate, otherExponent)).ParamName);
        Assert.Same(certificate, new PdfCertificateSigner(certificate, genuine).Certificate);
    }

    /// <summary>
    ///     Proves that an EC key is accepted by its curve rather than by its size: a 256-bit key on a non-NIST curve is
    ///     refused.
    /// </summary>
    [Fact]
    public void PdfCertificateSigner_Constructor_NonNistCurveOf256Bits_Throws()
    {
        // Arrange: a self-signed certificate on brainpoolP256r1, whose key size is 256 bits like P-256; platforms that
        // cannot create brainpool keys (macOS) skip the test
        ECDsa key;
        try
        {
            key = ECDsa.Create(ECCurve.NamedCurves.brainpoolP256r1);
        }
        catch (Exception ex) when (ex is PlatformNotSupportedException or CryptographicException)
        {
            Assert.Skip("This platform cannot create keys on the brainpoolP256r1 curve: " + ex.Message);
            return;
        }

        using var _ = key;
        var request = new CertificateRequest("CN=Brainpool", key, HashAlgorithmName.SHA256);
        using var certificate = request.CreateSelfSigned(TestCertificates.NotBefore, TestCertificates.NotAfter);

        // Act / Assert: refused with the supported curves named
        var exception = Assert.Throws<ArgumentException>(() => new PdfCertificateSigner(certificate));
        Assert.Contains("1.2.840.10045.3.1.7", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the signature value of every supported algorithm verifies with the certificate's public key.
    /// </summary>
    /// <param name="key">The test key.</param>
    /// <param name="pss">Whether to use RSA-PSS.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("RSA2048", false)]
    [InlineData("RSA2048", true)]
    [InlineData("P256", false)]
    [InlineData("P384", false)]
    [InlineData("P521", false)]
    public async Task PdfCertificateSigner_SignHashAsync_EachAlgorithm_VerifiesWithPublicKey(string key, bool pss)
    {
        // Arrange: a signer
        var certificate = TestCertificates.ByName(key);
        var signer = new PdfCertificateSigner(certificate, algorithm: pss ? PdfSignatureAlgorithm.RsaPss : null);

        // Act / Assert: the value for each digest algorithm verifies with the public key and the matching hash
        foreach (var digest in new[] { PdfDigestAlgorithm.Sha256, PdfDigestAlgorithm.Sha384, PdfDigestAlgorithm.Sha512 })
        {
            var name = digest.ToHashAlgorithmName();
            var hash = HashData(name, "content"u8);
            var signature = await signer.SignHashAsync(hash, digest, TestContext.Current.CancellationToken);

            // IEEE P1363 for ECDSA
            bool valid;
            if (certificate.GetECDsaPublicKey() is { } ecdsa)
            {
                using (ecdsa)
                {
                    valid = ecdsa.VerifyHash(hash, signature);
                }
            }
            else
            {
                using var rsa = certificate.GetRSAPublicKey()!;
                valid = rsa.VerifyHash(hash, signature, name, pss ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1);
            }

            Assert.True(valid, $"{key} {digest}");
        }
    }

    /// <summary>
    ///     Hashes data with a named algorithm.
    /// </summary>
    /// <param name="name">The hash algorithm: SHA-256, SHA-384, or SHA-512.</param>
    /// <param name="data">The data.</param>
    /// <returns>The digest.</returns>
    private static byte[] HashData(HashAlgorithmName name, ReadOnlySpan<byte> data)
    {
        if (name == HashAlgorithmName.SHA256)
        {
            return SHA256.HashData(data);
        }

        return name == HashAlgorithmName.SHA384 ? SHA384.HashData(data) : SHA512.HashData(data);
    }

    /// <summary>
    ///     Proves that a certificate without a private key signs with a separate key object.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfCertificateSigner_SignHashAsync_SeparateKeyHandle_Verifies()
    {
        // Arrange: the public certificate and the key held apart
        using var publicOnly = X509CertificateLoader.LoadCertificate(TestCertificates.EcP256.RawData);
        using var key = TestCertificates.EcP256.GetECDsaPrivateKey()!;
        var signer = new PdfCertificateSigner(publicOnly, key, TestCertificates.Chain);
        var hash = SHA256.HashData("content"u8);

        // Act: sign
        var signature = await signer.SignHashAsync(hash, PdfDigestAlgorithm.Sha256, TestContext.Current.CancellationToken);

        // Assert: the value verifies
        using var verifier = publicOnly.GetECDsaPublicKey()!;
        Assert.True(verifier.VerifyHash(hash, signature));
        Assert.Equal(PdfSignatureAlgorithm.Ecdsa, signer.SignatureAlgorithm);
    }

    /// <summary>
    ///     Proves that a digest of the wrong length, an undefined digest algorithm, and cancellation are refused.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfCertificateSigner_SignHashAsync_InvalidRequest_Throws()
    {
        // Arrange: a signer and a canceled token
        var signer = new PdfCertificateSigner(TestCertificates.Rsa2048);
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();

        // Act / Assert: each invalid request throws
        await Assert.ThrowsAsync<ArgumentException>(() => signer.SignHashAsync(new byte[20], PdfDigestAlgorithm.Sha256, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => signer.SignHashAsync(new byte[32], (PdfDigestAlgorithm)99, CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => signer.SignHashAsync(new byte[32], PdfDigestAlgorithm.Sha256, canceled.Token));
    }
}
