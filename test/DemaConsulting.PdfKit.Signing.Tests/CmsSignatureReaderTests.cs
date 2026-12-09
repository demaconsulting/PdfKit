using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the CmsSignatureReader unit: decoding and checking the CMS of a PDF signature.
/// </summary>
/// <remarks>
///     Signatures are built with the CmsSignatureBuilder unit (a documented dependency) or directly with
///     System.Security.Cryptography.Pkcs for shapes the builder never produces.
/// </remarks>
public class CmsSignatureReaderTests
{
    /// <summary>
    ///     The signed content of the tests.
    /// </summary>
    private static readonly byte[] Content = "%PDF-1.7 signed bytes"u8.ToArray();

    /// <summary>
    ///     Proves that a valid signature reports its signer, certificates, algorithms, and passing checks.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureReader_Read_ValidSignature_ReportsSignerAndChecks()
    {
        // Arrange: a PAdES signature over the content
        var signature = await CmsSignatureBuilder.BuildAsync(
            TestCertificates.Signer(TestCertificates.EcP256), PdfDigestAlgorithm.Sha256, SHA256.HashData(Content), null, null, TestContext.Current.CancellationToken);

        // Act: read it
        var content = CmsSignatureReader.Read(signature.Encoded, () => Content);

        // Assert: decoded, signer and chain, algorithms, and every check passing
        Assert.True(content.IsDecoded);
        Assert.Equal(TestCertificates.EcP256.Thumbprint, content.SignerCertificate!.Thumbprint);
        Assert.Equal(2, content.Certificates.Count);
        Assert.Equal("2.16.840.1.101.3.4.2.1", content.DigestAlgorithmOid);
        Assert.Equal("1.2.840.10045.4.3.2", content.SignatureAlgorithmOid);
        Assert.True(content.IsDigestValid);
        Assert.True(content.IsSignatureValid);
        Assert.True(content.IsSigningCertificateBound);
        Assert.False(content.IsDigestWeak);
        Assert.Null(content.SigningTime);
        Assert.Null(content.TimestampToken);
    }

    /// <summary>
    ///     Proves that changed signed bytes are reported as a digest mismatch and a failing signature.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureReader_Read_ChangedContent_DigestAndSignatureInvalid()
    {
        // Arrange: a signature over the content, and changed content
        var signature = await CmsSignatureBuilder.BuildAsync(
            TestCertificates.Signer(), PdfDigestAlgorithm.Sha256, SHA256.HashData(Content), null, null, TestContext.Current.CancellationToken);
        var changed = (byte[])Content.Clone();
        changed[0] ^= 1;

        // Act: read against the changed bytes
        var content = CmsSignatureReader.Read(signature.Encoded, () => changed);

        // Assert: decoded but neither check passes
        Assert.True(content.IsDecoded);
        Assert.False(content.IsDigestValid);
        Assert.False(content.IsSignatureValid);
    }

    /// <summary>
    ///     Proves that bytes that are not a CMS, and a CMS with two signers, are reported as problems.
    /// </summary>
    [Fact]
    public void CmsSignatureReader_Read_MalformedOrTwoSigners_ReportsProblem()
    {
        // Arrange: garbage and a CMS with two signers
        var cms = new SignedCms(new ContentInfo(Content), detached: true);
        cms.ComputeSignature(new CmsSigner(TestCertificates.Rsa2048));
        cms.ComputeSignature(new CmsSigner(TestCertificates.EcP256));

        // Act: read both
        var garbage = CmsSignatureReader.Read(new byte[] { 0x30, 0x80, 0x01 }, () => Content);
        var twoSigners = CmsSignatureReader.Read(cms.Encode(), () => Content);

        // Assert: not decoded, with a description
        Assert.False(garbage.IsDecoded);
        Assert.NotNull(garbage.Problem);
        Assert.False(twoSigners.IsDecoded);
        Assert.Contains("2 signers", twoSigners.Problem, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the signing-certificate binding is reported as missing, matching, or naming another certificate.
    /// </summary>
    [Fact]
    public void CmsSignatureReader_Read_SigningCertificateAttribute_ReportsBinding()
    {
        // Arrange: CMS signatures without the attribute and with an attribute that names another certificate
        var unbound = new SignedCms(new ContentInfo(Content), detached: true);
        unbound.ComputeSignature(new CmsSigner(TestCertificates.Rsa2048));
        var substituted = new SignedCms(new ContentInfo(Content), detached: true);
        var signer = new CmsSigner(TestCertificates.Rsa2048);
        signer.SignedAttributes.Add(new AsnEncodedData(
            new Oid("1.2.840.113549.1.9.16.2.47"), TestTimestampAuthority.SigningCertificateV2(TestCertificates.EcP256)));
        substituted.ComputeSignature(signer);

        // Act: read both
        var absent = CmsSignatureReader.Read(unbound.Encode(), () => Content);
        var other = CmsSignatureReader.Read(substituted.Encode(), () => Content);

        // Assert: null when absent, false when another certificate is named; the signatures still verify
        Assert.Null(absent.IsSigningCertificateBound);
        Assert.False(other.IsSigningCertificateBound);
        Assert.True(absent.IsSignatureValid);
        Assert.True(other.IsSignatureValid);
    }

    /// <summary>
    ///     Proves that the signing time and the signature timestamp token are reported.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureReader_Read_SigningTimeAndTimestamp_Reported()
    {
        // Arrange: a signature with a signing time and a signature timestamp
        var time = new DateTimeOffset(2026, 4, 5, 6, 7, 8, TimeSpan.Zero);
        var signature = await CmsSignatureBuilder.BuildAsync(
            TestCertificates.Signer(), PdfDigestAlgorithm.Sha256, SHA256.HashData(Content), time, new TestTimestampAuthority(), TestContext.Current.CancellationToken);

        // Act: read it
        var content = CmsSignatureReader.Read(signature.Encoded, () => Content);

        // Assert: the time, the token, and the signature value the token covers
        Assert.Equal(time, content.SigningTime);
        Assert.NotNull(content.TimestampToken);
        Assert.True(Rfc3161TimestampToken.TryDecode(content.TimestampToken, out var token, out _));
        Assert.True(token.TokenInfo.GetMessageHash().Span.SequenceEqual(SHA256.HashData(content.SignatureValue)));
    }

    /// <summary>
    ///     Proves that a SHA-1 signature is checked and reported as weak.
    /// </summary>
    [Fact]
    public void CmsSignatureReader_Read_Sha1Digest_ReportedWeak()
    {
        // Arrange: a SHA-1 CMS signature
        var cms = new SignedCms(new ContentInfo(Content), detached: true);
        cms.ComputeSignature(new CmsSigner(TestCertificates.Rsa2048) { DigestAlgorithm = new Oid("1.3.14.3.2.26") });

        // Act: read it
        var content = CmsSignatureReader.Read(cms.Encode(), () => Content);

        // Assert: supported, valid, and weak
        Assert.True(content.IsDigestSupported);
        Assert.True(content.IsDigestValid);
        Assert.True(content.IsDigestWeak);
    }
}
