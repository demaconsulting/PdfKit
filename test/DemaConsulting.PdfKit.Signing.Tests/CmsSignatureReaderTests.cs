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
    ///     Proves that a signer certificate with a damaged extension (a non-minimal object identifier) makes the
    ///     signature unverifiable instead of throwing. The platforms reject such a certificate differently (Windows with
    ///     an ArgumentException when the extensions are read, Linux with a CryptographicException when the certificate
    ///     is loaded), so the test asserts only the outcome that is the same everywhere (found by fuzzing).
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CmsSignatureReader_Read_CertificateExtensionWithEmptyOid_SignatureInvalidWithoutThrowing()
    {
        // Arrange: a valid ECDSA signature whose certificate extensions name the OID 2.5.29.x in a non-minimal
        // encoding (the second arc byte 0x80 starts a component that ends in 0x00), which reads as an empty OID
        var signature = await CmsSignatureBuilder.BuildAsync(
            TestCertificates.Signer(TestCertificates.EcP256), PdfDigestAlgorithm.Sha256, SHA256.HashData(Content), null, null, TestContext.Current.CancellationToken);
        var encoded = signature.Encoded.ToArray();
        byte[] extensionOid = [0x06, 0x03, 0x55, 0x1D];
        var patched = 0;
        int FindNext() => encoded.AsSpan().IndexOf(extensionOid);
        for (var at = FindNext(); at >= 0; at = FindNext())
        {
            encoded[at + 3] = 0x80;
            encoded[at + 4] = 0x00;
            patched++;
        }

        // Act: read it
        var content = CmsSignatureReader.Read(encoded, () => Content);

        // Assert: it was decoded, found a certificate extension to damage, and the signature does not verify
        Assert.True(patched > 0);
        Assert.False(content.IsSignatureValid);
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
    ///     Proves that a CMS whose encapsulated content type is not id-data is reported as a problem.
    /// </summary>
    [Fact]
    public void CmsSignatureReader_Read_NonDataContentType_ReportsProblem()
    {
        // Arrange: a signature over content typed as a timestamp TSTInfo, whose contentType attribute follows suit
        var cms = new SignedCms(new ContentInfo(new Oid("1.2.840.113549.1.9.16.1.4"), Content), detached: true);
        cms.ComputeSignature(new CmsSigner(TestCertificates.Rsa2048));

        // Act: read it
        var content = CmsSignatureReader.Read(cms.Encode(), () => Content);

        // Assert: not accepted as intact PDF signature content
        Assert.False(content.IsDecoded);
        Assert.Contains("id-data", content.Problem, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a signed contentType attribute that is not id-data is reported as a problem.
    /// </summary>
    [Fact]
    public void CmsSignatureReader_Read_NonDataContentTypeAttribute_ReportsProblem()
    {
        // Arrange: an id-data signature whose signed contentType attribute (the last id-data in the encoding, after the
        // encapsulated content type) is changed to the id-digestedData identifier
        var cms = new SignedCms(new ContentInfo(Content), detached: true);
        var signer = new CmsSigner(TestCertificates.Rsa2048);
        signer.SignedAttributes.Add(new Pkcs9SigningTime());
        cms.ComputeSignature(signer);
        var encoded = cms.Encode();
        byte[] idData = [0x06, 0x09, 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x07, 0x01];
        var position = encoded.AsSpan().LastIndexOf(idData);
        Assert.True(position > encoded.AsSpan().IndexOf(idData));
        encoded[position + idData.Length - 1] = 0x06;

        // Act: read it
        var content = CmsSignatureReader.Read(encoded, () => Content);

        // Assert: reported, not intact
        Assert.False(content.IsDecoded);
        Assert.Contains("contentType", content.Problem, StringComparison.Ordinal);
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
