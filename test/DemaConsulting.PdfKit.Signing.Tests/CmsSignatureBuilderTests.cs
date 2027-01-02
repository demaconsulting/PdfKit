using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the CmsSignatureBuilder unit: assembling the detached CMS SignedData around an asynchronous
///     signature value.
/// </summary>
/// <remarks>
///     The results are decoded and checked with System.Security.Cryptography.Pkcs, the runtime OTS item the unit
///     depends on; the signers and the time-stamping authority are the in-process test doubles.
/// </remarks>
public class CmsSignatureBuilderTests
{
    /// <summary>
    ///     The signed content of the tests.
    /// </summary>
    private static readonly byte[] Content = "%PDF-1.7 signed bytes"u8.ToArray();

    /// <summary>
    ///     Proves that the PAdES signed attributes are content type, message digest, and signing-certificate-v2
    ///     naming the signer certificate, without a signing time.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureBuilder_BuildAsync_NoSigningTime_PadesAttributesBindCertificate()
    {
        // Arrange: the digest of the content
        var digest = SHA256.HashData(Content);

        // Act: build without a signing time
        var signature = await CmsSignatureBuilder.BuildAsync(
            TestCertificates.Signer(), PdfDigestAlgorithm.Sha256, digest, null, null, TestContext.Current.CancellationToken);
        var cms = Decode(signature.Encoded);
        var attributes = cms.SignerInfos[0].SignedAttributes;

        // Assert: exactly the three attributes, the digest, and the binding of the signer certificate
        Assert.Equal(
            ["1.2.840.113549.1.9.16.2.47", "1.2.840.113549.1.9.3", "1.2.840.113549.1.9.4"],
            attributes.Cast<CryptographicAttributeObject>().Select(item => item.Oid.Value!).Order(StringComparer.Ordinal));
        var messageDigest = attributes.Cast<CryptographicAttributeObject>().Single(item => item.Oid.Value == "1.2.840.113549.1.9.4");
        Assert.Equal(digest, Assert.IsType<Pkcs9MessageDigest>(messageDigest.Values[0]).MessageDigest);
        Assert.True(CmsSignatureReader.CheckSigningCertificate(attributes, TestCertificates.Rsa2048));
        Assert.Null(signature.TimestampTime);
    }

    /// <summary>
    ///     Proves that a signing time is recorded as a signing-time attribute when requested.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureBuilder_BuildAsync_SigningTime_AddsSigningTimeAttribute()
    {
        // Arrange: a signing time
        var time = new DateTimeOffset(2026, 7, 8, 9, 10, 11, TimeSpan.Zero);

        // Act: build with the time
        var signature = await CmsSignatureBuilder.BuildAsync(
            TestCertificates.Signer(), PdfDigestAlgorithm.Sha256, SHA256.HashData(Content), time, null, TestContext.Current.CancellationToken);
        var attribute = Decode(signature.Encoded).SignerInfos[0].SignedAttributes
            .Cast<CryptographicAttributeObject>()
            .Single(item => item.Oid.Value == "1.2.840.113549.1.9.5");

        // Assert: the recorded time
        Assert.Equal(time.UtcDateTime, Assert.IsType<Pkcs9SigningTime>(attribute.Values[0]).SigningTime);
    }

    /// <summary>
    ///     Proves that the detached signature of every algorithm and digest is accepted by SignedCms.CheckSignature over
    ///     the content.
    /// </summary>
    /// <param name="key">The test key.</param>
    /// <param name="algorithm">The signature algorithm.</param>
    /// <param name="digestAlgorithm">The digest algorithm.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("RSA2048", PdfSignatureAlgorithm.RsaPkcs1, PdfDigestAlgorithm.Sha256)]
    [InlineData("RSA3072", PdfSignatureAlgorithm.RsaPss, PdfDigestAlgorithm.Sha384)]
    [InlineData("P256", PdfSignatureAlgorithm.Ecdsa, PdfDigestAlgorithm.Sha256)]
    [InlineData("P521", PdfSignatureAlgorithm.Ecdsa, PdfDigestAlgorithm.Sha512)]
    public async Task CmsSignatureBuilder_BuildAsync_DetachedContent_CheckSignatureSucceeds(
        string key, PdfSignatureAlgorithm algorithm, PdfDigestAlgorithm digestAlgorithm)
    {
        // Arrange: an external signer for the key
        var signer = new AsyncTestSigner(TestCertificates.ByName(key), algorithm: algorithm);

        // Act: build over the content digest
        var signature = await CmsSignatureBuilder.BuildAsync(
            signer, digestAlgorithm, digestAlgorithm.Hash(Content), null, null, TestContext.Current.CancellationToken);

        // Assert: the OTS checks the signature over the detached content
        var cms = new SignedCms(new ContentInfo(Content), detached: true);
        cms.Decode(signature.Encoded);
        cms.CheckSignature(verifySignatureOnly: true);
        Assert.Equal(digestAlgorithm.ToOid(), cms.SignerInfos[0].DigestAlgorithm.Value);
    }

    /// <summary>
    ///     Proves that an ECDSA value in DER form is accepted like the IEEE P1363 form.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureBuilder_BuildAsync_EcdsaDerValue_Accepted()
    {
        // Arrange: a signer that returns DER values
        var signer = new AsyncTestSigner(TestCertificates.EcP384, TestSignerBehavior.DerEcdsa);

        // Act: build
        var signature = await CmsSignatureBuilder.BuildAsync(
            signer, PdfDigestAlgorithm.Sha384, SHA384.HashData(Content), null, null, TestContext.Current.CancellationToken);

        // Assert: the signature checks
        var cms = new SignedCms(new ContentInfo(Content), detached: true);
        cms.Decode(signature.Encoded);
        cms.CheckSignature(verifySignatureOnly: true);
    }

    /// <summary>
    ///     Proves that a DER ECDSA value exactly as long as the IEEE P1363 form (two coordinates) is used as DER rather
    ///     than misread as P1363, and that a malformed value is refused.
    /// </summary>
    [Fact]
    public void CmsSignatureBuilder_NormalizeSignature_DerValueOfP1363Length_UsedAsDer()
    {
        // Arrange: a P-256 signer and a valid signature (r, s) whose DER form is 64 bytes, made by choosing s with a
        // known nonce k and solving the digest: h = s * k - r * d (mod n)
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var certificate = new CertificateRequest("CN=Normalize", key, HashAlgorithmName.SHA256)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var nonce = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var order = new BigInteger(Convert.FromHexString(
            "FFFFFFFF00000000FFFFFFFFFFFFFFFFBCE6FAADA7179E84F3B9CAC2FC632551"), isUnsigned: true, isBigEndian: true);
        var nonceParameters = nonce.ExportParameters(true);
        var k = new BigInteger(nonceParameters.D, isUnsigned: true, isBigEndian: true);
        var r = new BigInteger(nonceParameters.Q.X, isUnsigned: true, isBigEndian: true) % order;
        var d = new BigInteger(key.ExportParameters(true).D, isUnsigned: true, isBigEndian: true);
        var sBytes = RandomNumberGenerator.GetBytes(58 - r.GetByteCount());
        sBytes[0] = (byte)((sBytes[0] & 0x7F) | 0x01);
        var s = new BigInteger(sBytes, isUnsigned: true, isBigEndian: true);
        var h = (((s * k) - (r * d)) % order + order) % order;
        var hash = new byte[32];
        var hBytes = h.ToByteArray(isUnsigned: true, isBigEndian: true);
        hBytes.CopyTo(hash, 32 - hBytes.Length);
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            writer.WriteInteger(r);
            writer.WriteInteger(s);
        }

        var der = writer.Encode();

        // Act: normalize the DER value, and a malformed value of another length
        var normalized = CmsSignatureBuilder.NormalizeSignature(certificate, PdfSignatureAlgorithm.Ecdsa, PdfDigestAlgorithm.Sha256, hash, der);

        // Assert: the 64-byte DER value verifies and is used unchanged; the malformed value is refused
        Assert.Equal(64, der.Length);
        Assert.True(key.VerifyHash(hash, der, DSASignatureFormat.Rfc3279DerSequence));
        Assert.Equal(der, normalized);
        Assert.Throws<PdfSigningException>(() => CmsSignatureBuilder.NormalizeSignature(
            certificate, PdfSignatureAlgorithm.Ecdsa, PdfDigestAlgorithm.Sha256, hash, new byte[63]));
    }

    /// <summary>
    ///     Proves that a signature value that does not verify with the certificate is refused.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureBuilder_BuildAsync_WrongSignatureValue_Throws()
    {
        // Arrange: a signer that returns random bytes
        var signer = new AsyncTestSigner(TestCertificates.Rsa2048, TestSignerBehavior.WrongSignature);

        // Act / Assert: the value is refused
        await Assert.ThrowsAsync<PdfSigningException>(() => CmsSignatureBuilder.BuildAsync(
            signer, PdfDigestAlgorithm.Sha256, SHA256.HashData(Content), null, null, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that the signer certificate and chain are embedded, and that the estimate is at least the actual size.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureBuilder_EstimateSize_SignerWithChain_CoversActualSize()
    {
        // Arrange: a signer with a chain and the authority's reservation
        var signer = TestCertificates.Signer(TestCertificates.Rsa3072);
        var authority = new TestTimestampAuthority();

        // Act: estimate and build with a timestamp
        var estimate = CmsSignatureBuilder.EstimateSize(signer, PdfDigestAlgorithm.Sha512, authority.EstimatedTokenSize);
        var signature = await CmsSignatureBuilder.BuildAsync(
            signer, PdfDigestAlgorithm.Sha512, SHA512.HashData(Content), null, authority, TestContext.Current.CancellationToken);

        // Assert: the estimate covers the result, which embeds both certificates
        Assert.True(estimate >= signature.Encoded.Length, $"estimate {estimate} < actual {signature.Encoded.Length}");
        var expected = new[] { TestCertificates.Rsa3072.Thumbprint, TestCertificates.Intermediate.Thumbprint };
        var embedded = Decode(signature.Encoded).Certificates.Cast<X509Certificate2>().Select(item => item.Thumbprint);
        Assert.Equal(expected.Order(StringComparer.Ordinal), embedded.Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that a signature timestamp over the signature value is added as an unsigned attribute.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureBuilder_BuildAsync_TimestampClient_AddsTokenAttribute()
    {
        // Arrange: the in-process authority
        var authority = new TestTimestampAuthority();

        // Act: build with a timestamp
        var signature = await CmsSignatureBuilder.BuildAsync(
            TestCertificates.Signer(), PdfDigestAlgorithm.Sha256, SHA256.HashData(Content), null, authority, TestContext.Current.CancellationToken);
        var signerInfo = Decode(signature.Encoded).SignerInfos[0];
        var attribute = signerInfo.UnsignedAttributes.Cast<CryptographicAttributeObject>().Single();

        // Assert: the token attribute, whose imprint is the digest of the signature value
        Assert.Equal("1.2.840.113549.1.9.16.2.14", attribute.Oid.Value);
        Assert.True(Rfc3161TimestampToken.TryDecode(attribute.Values[0].RawData, out var token, out _));
        Assert.True(token.TokenInfo.GetMessageHash().Span.SequenceEqual(SHA256.HashData(signerInfo.GetSignature())));
        Assert.Equal(authority.Time, signature.TimestampTime);
    }

    /// <summary>
    ///     Proves that a timestamp token that is not valid is refused.
    /// </summary>
    /// <param name="fault">The authority's fault.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(TestTimestampFault.Garbage)]
    [InlineData(TestTimestampFault.WrongImprint)]
    [InlineData(TestTimestampFault.TamperedSignature)]
    public async Task CmsSignatureBuilder_BuildAsync_InvalidToken_Throws(TestTimestampFault fault)
    {
        // Arrange: a faulty authority
        var authority = new TestTimestampAuthority { Fault = fault };

        // Act / Assert: the token is refused
        await Assert.ThrowsAsync<PdfTimestampException>(() => CmsSignatureBuilder.BuildAsync(
            TestCertificates.Signer(), PdfDigestAlgorithm.Sha256, SHA256.HashData(Content), null, authority, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that a signature timestamp token must use the requested digest algorithm: a client that answers a
    ///     SHA-256 request with a token whose imprint is a SHA-1 digest of the same signature value is refused, while a
    ///     SHA-256 token over the same value is accepted.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureBuilder_BuildAsync_TokenOfOtherDigestAlgorithm_Throws()
    {
        // Arrange: the signature value, which RSA PKCS#1 v1.5 makes the same on every build of the same content
        var token = TestContext.Current.CancellationToken;
        var signer = TestCertificates.Signer();
        var digest = SHA256.HashData(Content);
        var plain = await CmsSignatureBuilder.BuildAsync(signer, PdfDigestAlgorithm.Sha256, digest, null, null, token);
        var value = Decode(plain.Encoded).SignerInfos[0].GetSignature();
        var time = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);
        var sha1 = new FixedTokenClient(TestTimestampAuthority.CreateToken(SHA1.HashData(value), "1.3.14.3.2.26", null, time));
        var sha256 = new FixedTokenClient(TestTimestampAuthority.CreateToken(SHA256.HashData(value), TestTimestampAuthority.HashOid(PdfDigestAlgorithm.Sha256), null, time));

        // Act / Assert: the SHA-1 token is refused, and the SHA-256 token over the same value is embedded
        await Assert.ThrowsAsync<PdfTimestampException>(() => CmsSignatureBuilder.BuildAsync(
            signer, PdfDigestAlgorithm.Sha256, digest, null, sha1, token));
        var stamped = await CmsSignatureBuilder.BuildAsync(signer, PdfDigestAlgorithm.Sha256, digest, null, sha256, token);
        Assert.Equal(time, stamped.TimestampTime);
    }

    /// <summary>
    ///     Proves that a signature timestamp token signed by a certificate that is not a time-stamping certificate (here
    ///     an ordinary signer leaf that the test hierarchy trusts) is refused although its imprint is right.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureBuilder_BuildAsync_TokenFromNonTimeStampingCertificate_Throws()
    {
        // Arrange: a client whose token is correct in every respect but the certificate that signed it
        var token = TestContext.Current.CancellationToken;
        var signer = TestCertificates.Signer();
        var digest = SHA256.HashData(Content);
        var plain = await CmsSignatureBuilder.BuildAsync(signer, PdfDigestAlgorithm.Sha256, digest, null, null, token);
        var value = Decode(plain.Encoded).SignerInfos[0].GetSignature();
        var forged = new FixedTokenClient(TestTimestampAuthority.CreateToken(
            SHA256.HashData(value), TestTimestampAuthority.HashOid(PdfDigestAlgorithm.Sha256), null, DateTimeOffset.UtcNow, authority: TestCertificates.EcP256));

        // Act / Assert: the token is refused
        await Assert.ThrowsAsync<PdfTimestampException>(() => CmsSignatureBuilder.BuildAsync(
            signer, PdfDigestAlgorithm.Sha256, digest, null, forged, token));
    }

    /// <summary>
    ///     Proves that a signature timestamp token signed by a certificate whose extended key usage lists
    ///     time stamping together with another purpose is refused although its imprint is right.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureBuilder_BuildAsync_TokenFromMixedPurposeCertificate_Throws()
    {
        // Arrange: a client whose token is correct in every respect but the extra purpose of the certificate that signed it
        var token = TestContext.Current.CancellationToken;
        var signer = TestCertificates.Signer();
        var digest = SHA256.HashData(Content);
        var plain = await CmsSignatureBuilder.BuildAsync(signer, PdfDigestAlgorithm.Sha256, digest, null, null, token);
        var value = Decode(plain.Encoded).SignerInfos[0].GetSignature();
        using var mixed = TestCertificates.CreateAuthorityWithUsages("CN=Mixed TSA", ["1.3.6.1.5.5.7.3.8", "1.3.6.1.5.5.7.3.3"], true);
        var forged = new FixedTokenClient(TestTimestampAuthority.CreateToken(
            SHA256.HashData(value), TestTimestampAuthority.HashOid(PdfDigestAlgorithm.Sha256), null, DateTimeOffset.UtcNow, authority: mixed));

        // Act / Assert: the token is refused
        await Assert.ThrowsAsync<PdfTimestampException>(() => CmsSignatureBuilder.BuildAsync(
            signer, PdfDigestAlgorithm.Sha256, digest, null, forged, token));
    }

    /// <summary>
    ///     Proves that every failure of the authority reaches the caller as a timestamp exception with the cause as its
    ///     inner exception and the right kind, that a timestamp exception of a client passes through unchanged, and
    ///     that an unusable token is an invalid-token failure.
    /// </summary>
    /// <param name="failure">The failure the authority raises.</param>
    /// <param name="kind">The expected kind.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("Http", PdfTimestampFailureKind.Unreachable)]
    [InlineData("Timeout", PdfTimestampFailureKind.TimedOut)]
    [InlineData("Custom", PdfTimestampFailureKind.Other)]
    [InlineData("Passthrough", PdfTimestampFailureKind.Rejected)]
    public async Task CmsSignatureBuilder_BuildAsync_AuthorityFails_RaisesTimestampExceptionWithInnerCause(
        string failure,
        PdfTimestampFailureKind kind)
    {
        // Arrange: an authority that fails in the given way
        var cause = failure switch
        {
            "Http" => new HttpRequestException("connection refused"),
            "Timeout" => (Exception)new TaskCanceledException("timed out"),
            "Passthrough" => new PdfTimestampException("rejected") { Kind = PdfTimestampFailureKind.Rejected },
            _ => new InvalidOperationException("custom failure"),
        };
        var authority = new FailingTimestampClient(cause);

        // Act: build with a timestamp while the caller does not cancel
        var exception = await Assert.ThrowsAsync<PdfTimestampException>(() => CmsSignatureBuilder.BuildAsync(
            TestCertificates.Signer(), PdfDigestAlgorithm.Sha256, SHA256.HashData(Content), null, authority, TestContext.Current.CancellationToken));

        // Assert: the kind, and the cause (the exception itself for a timestamp exception)
        Assert.Equal(kind, exception.Kind);
        Assert.Same(cause, failure == "Passthrough" ? exception : exception.InnerException);
    }

    /// <summary>
    ///     Proves that an unusable token is raised as a timestamp exception of kind invalid token, and that the caller's
    ///     own cancellation is not converted.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureBuilder_BuildAsync_GarbageTokenOrCallerCancel_InvalidTokenOrCancellation()
    {
        // Arrange: an authority with garbage, and a token that is already canceled
        var garbage = new TestTimestampAuthority { Fault = TestTimestampFault.Garbage };
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();

        // Act
        var invalid = await Assert.ThrowsAsync<PdfTimestampException>(() => CmsSignatureBuilder.BuildAsync(
            TestCertificates.Signer(), PdfDigestAlgorithm.Sha256, SHA256.HashData(Content), null, garbage, TestContext.Current.CancellationToken));
        var cancellation = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CmsSignatureBuilder.BuildAsync(
            TestCertificates.Signer(), PdfDigestAlgorithm.Sha256, SHA256.HashData(Content), null, new FailingTimestampClient(new TaskCanceledException()), canceled.Token));

        // Assert: invalid token kind; the caller's cancellation stays a cancellation
        Assert.Equal(PdfTimestampFailureKind.InvalidToken, invalid.Kind);
        Assert.IsNotAssignableFrom<PdfException>(cancellation);
    }

    /// <summary>
    ///     Decodes an encoded CMS.
    /// </summary>
    /// <param name="encoded">The encoding.</param>
    /// <returns>The decoded CMS.</returns>
    private static SignedCms Decode(byte[] encoded)
    {
        var cms = new SignedCms();
        cms.Decode(encoded);
        AsnDecoder.ReadEncodedValue(encoded, AsnEncodingRules.DER, out _, out _, out var consumed);
        Assert.Equal(encoded.Length, consumed);
        return cms;
    }

    /// <summary>
    ///     A timestamp client that always answers with one prepared token.
    /// </summary>
    /// <param name="token">The token to return.</param>
    private sealed class FixedTokenClient(byte[] token) : IPdfTimestampClient
    {
        /// <inheritdoc />
        public int EstimatedTokenSize => 4096;

        /// <inheritdoc />
        public Task<byte[]> GetTimestampTokenAsync(
            ReadOnlyMemory<byte> hash,
            PdfDigestAlgorithm digestAlgorithm,
            CancellationToken cancellationToken) => Task.FromResult(token);
    }
}
