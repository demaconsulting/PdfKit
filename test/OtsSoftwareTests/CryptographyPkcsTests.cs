// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests of the System.Security.Cryptography.Pkcs OTS package: they prove the CMS decoding and
///     signature checks and the RFC 3161 request, response, and token features that PdfKitSigning uses.
/// </summary>
/// <remarks>
///     Keys and certificates are created in memory for each test run and never written to disk; nothing uses the
///     network.
/// </remarks>
public class CryptographyPkcsTests
{
    /// <summary>
    ///     The content signed by the tests.
    /// </summary>
    private static readonly byte[] Content = "%PDF-1.7 signed bytes"u8.ToArray();

    /// <summary>
    ///     Proves that a detached CMS signature with RSA PKCS #1, RSA-PSS, or ECDSA decodes and passes
    ///     CheckSignature with verifySignatureOnly over its content.
    /// </summary>
    /// <param name="algorithm">The key and padding: Rsa, Pss, or Ecdsa.</param>
    [Theory]
    [InlineData("Rsa")]
    [InlineData("Pss")]
    [InlineData("Ecdsa")]
    public void CryptographyPkcs_SignedCms_DetachedRsaEcdsaPss_CheckSignature(string algorithm)
    {
        // Arrange: a self-signed certificate and a detached signature over the content
        using var certificate = CreateCertificate(algorithm == "Ecdsa");
        using var rsaKey = algorithm == "Pss" ? certificate.GetRSAPrivateKey() : null;
        var signer = rsaKey is null
            ? new CmsSigner(certificate)
            : new CmsSigner(SubjectIdentifierType.IssuerAndSerialNumber, certificate, rsaKey, RSASignaturePadding.Pss);

        var signing = new SignedCms(new ContentInfo(Content), detached: true);
        signing.ComputeSignature(signer);
        var encoded = signing.Encode();

        // Act: decode with the detached content and check the signature
        var cms = new SignedCms(new ContentInfo(Content), detached: true);
        cms.Decode(encoded);
        cms.CheckSignature(verifySignatureOnly: true);

        // Assert: one signer with the certificate
        var item = Assert.Single(cms.SignerInfos.Cast<SignerInfo>());
        Assert.Equal(certificate.Thumbprint, item.Certificate!.Thumbprint);
    }

    /// <summary>
    ///     Proves that CheckSignature refuses a detached signature when the content changed.
    /// </summary>
    [Fact]
    public void CryptographyPkcs_SignedCms_TamperedContent_Throws()
    {
        // Arrange: a signature over the content, and changed content
        using var certificate = CreateCertificate(ecdsa: false);
        var signing = new SignedCms(new ContentInfo(Content), detached: true);
        signing.ComputeSignature(new CmsSigner(certificate));
        var changed = (byte[])Content.Clone();
        changed[0] ^= 1;

        // Act / Assert: the check against the changed content throws
        var cms = new SignedCms(new ContentInfo(changed), detached: true);
        cms.Decode(signing.Encode());
        Assert.ThrowsAny<CryptographicException>(() => cms.CheckSignature(verifySignatureOnly: true));
    }

    /// <summary>
    ///     Proves that the signed and unsigned attributes, the algorithms, the certificates, and the signature value of
    ///     a SignerInfo are read.
    /// </summary>
    [Fact]
    public void CryptographyPkcs_SignerInfo_Attributes_ReadSignedAndUnsigned()
    {
        // Arrange: a signature with a signing time, and an unsigned attribute added afterwards
        using var certificate = CreateCertificate(ecdsa: true);
        var time = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var signer = new CmsSigner(certificate);
        signer.SignedAttributes.Add(new Pkcs9SigningTime(time));
        var signing = new SignedCms(new ContentInfo(Content), detached: true);
        signing.ComputeSignature(signer);
        signing.SignerInfos[0].AddUnsignedAttribute(new AsnEncodedData(new Oid("1.2.840.113549.1.9.16.2.14"), [0x05, 0x00]));

        // Act: decode
        var cms = new SignedCms();
        cms.Decode(signing.Encode());
        var signerInfo = cms.SignerInfos[0];

        // Assert: the attributes, algorithms, certificate, and signature value
        var signedTypes = signerInfo.SignedAttributes.Cast<CryptographicAttributeObject>().Select(item => item.Oid.Value).ToList();
        Assert.Contains("1.2.840.113549.1.9.4", signedTypes);
        Assert.Contains("1.2.840.113549.1.9.5", signedTypes);
        var unsigned = Assert.Single(signerInfo.UnsignedAttributes.Cast<CryptographicAttributeObject>());
        Assert.Equal("1.2.840.113549.1.9.16.2.14", unsigned.Oid.Value);
        Assert.Equal(new byte[] { 0x05, 0x00 }, unsigned.Values[0].RawData);
        Assert.Equal("2.16.840.1.101.3.4.2.1", signerInfo.DigestAlgorithm.Value);
        Assert.StartsWith("1.2.840.10045", signerInfo.SignatureAlgorithm.Value, StringComparison.Ordinal);
        Assert.NotEmpty(signerInfo.GetSignature());
        Assert.Single(cms.Certificates);
    }

    /// <summary>
    ///     Proves that a request made from a hash with a nonce and a certificate request is encoded and decoded, and that
    ///     a granted response answering it yields the token.
    /// </summary>
    [Fact]
    public void CryptographyPkcs_Rfc3161TimestampRequest_CreateFromHash_ProcessesGrantedResponse()
    {
        // Arrange: a request, and a granted response built by a test authority
        using var authority = CreateTsaCertificate();
        var hash = SHA256.HashData(Content);
        var request = Rfc3161TimestampRequest.CreateFromHash(
            hash, HashAlgorithmName.SHA256, nonce: new byte[] { 0x01, 0x23, 0x45 }, requestSignerCertificates: true);
        Assert.True(Rfc3161TimestampRequest.TryDecode(request.Encode(), out var decoded, out _));
        var response = GrantedResponse(CreateToken(authority, hash, decoded.GetNonce()));

        // Act: process the response
        var token = request.ProcessResponse(response, out var consumed);

        // Assert: the token answers the request
        Assert.Equal(response.Length, consumed);
        Assert.True(decoded.RequestSignerCertificate);
        Assert.True(token.TokenInfo.GetMessageHash().Span.SequenceEqual(hash));
        Assert.True(token.TokenInfo.GetNonce()!.Value.Span.SequenceEqual(new byte[] { 0x01, 0x23, 0x45 }));
    }

    /// <summary>
    ///     Proves that a token verifies for its hash with the authority certificate, and not for another hash.
    /// </summary>
    [Fact]
    public void CryptographyPkcs_Rfc3161TimestampToken_VerifySignatureForHash_Valid()
    {
        // Arrange: a token for the content hash
        using var authority = CreateTsaCertificate();
        var hash = SHA256.HashData(Content);
        Assert.True(Rfc3161TimestampToken.TryDecode(CreateToken(authority, hash, null), out var token, out _));

        // Act: verify for the hash and for another hash
        var valid = token.VerifySignatureForHash(hash, HashAlgorithmName.SHA256, out var signer, null);
        var other = token.VerifySignatureForHash(SHA256.HashData("other"u8), HashAlgorithmName.SHA256, out _, null);

        // Assert: only the right hash verifies, with the authority certificate
        Assert.True(valid);
        Assert.Equal(authority.Thumbprint, signer!.Thumbprint);
        Assert.False(other);
    }

    /// <summary>
    ///     Proves that a token without a signing-certificate attribute is not decoded as an RFC 3161 token.
    /// </summary>
    [Fact]
    public void CryptographyPkcs_Rfc3161TimestampToken_MissingSigningCertificateAttribute_NotDecoded()
    {
        // Arrange: a token signed without the attribute
        using var authority = CreateTsaCertificate();
        var token = CreateToken(authority, SHA256.HashData(Content), null, includeSigningCertificate: false);

        // Act: decode it
        var decoded = Rfc3161TimestampToken.TryDecode(token, out _, out _);

        // Assert: refused
        Assert.False(decoded);
    }

    /// <summary>
    ///     Creates a self-signed signer certificate with its private key.
    /// </summary>
    /// <param name="ecdsa">Whether to use an ECDSA P-256 key instead of RSA 2048.</param>
    /// <returns>The certificate.</returns>
    private static X509Certificate2 CreateCertificate(bool ecdsa)
    {
        var now = DateTimeOffset.UtcNow;
        if (ecdsa)
        {
            using var ecKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            return new CertificateRequest("CN=OTS Signer", ecKey, HashAlgorithmName.SHA256).CreateSelfSigned(now.AddDays(-1), now.AddDays(1));
        }

        using var rsaKey = RSA.Create(2048);
        return new CertificateRequest("CN=OTS Signer", rsaKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(now.AddDays(-1), now.AddDays(1));
    }

    /// <summary>
    ///     Creates a self-signed time-stamping authority certificate with the critical timeStamping usage.
    /// </summary>
    /// <returns>The certificate with its private key.</returns>
    private static X509Certificate2 CreateTsaCertificate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=OTS TSA", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.8")], true));
        var now = DateTimeOffset.UtcNow;
        return request.CreateSelfSigned(now.AddDays(-1), now.AddDays(1));
    }

    /// <summary>
    ///     Creates a timestamp token signed by an authority certificate.
    /// </summary>
    /// <param name="authority">The authority certificate with its key.</param>
    /// <param name="hash">The SHA-256 imprint.</param>
    /// <param name="nonce">The nonce, or null.</param>
    /// <param name="includeSigningCertificate">Whether to add the signing-certificate-v2 attribute.</param>
    /// <returns>The DER token.</returns>
    private static byte[] CreateToken(X509Certificate2 authority, byte[] hash, ReadOnlyMemory<byte>? nonce, bool includeSigningCertificate = true)
    {
        var info = new Rfc3161TimestampTokenInfo(
            new Oid("1.3.6.1.4.1.55555.1.1"), new Oid("2.16.840.1.101.3.4.2.1"), hash, new byte[] { 0x01, 0x02 }, DateTimeOffset.UtcNow, nonce: nonce);
        var cms = new SignedCms(new ContentInfo(new Oid("1.2.840.113549.1.9.16.1.4"), info.Encode()));
        var signer = new CmsSigner(SubjectIdentifierType.IssuerAndSerialNumber, authority) { IncludeOption = X509IncludeOption.EndCertOnly };
        if (includeSigningCertificate)
        {
            // SigningCertificateV2 ::= SEQUENCE { certs SEQUENCE OF ESSCertIDv2 { certHash } } with the default SHA-256
            var writer = new AsnWriter(AsnEncodingRules.DER);
            using (writer.PushSequence())
            using (writer.PushSequence())
            using (writer.PushSequence())
            {
                writer.WriteOctetString(SHA256.HashData(authority.RawData));
            }

            signer.SignedAttributes.Add(new AsnEncodedData(new Oid("1.2.840.113549.1.9.16.2.47"), writer.Encode()));
        }

        cms.ComputeSignature(signer);
        return cms.Encode();
    }

    /// <summary>
    ///     Encodes a granted TimeStampResp holding a token.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <returns>The DER response.</returns>
    private static byte[] GrantedResponse(byte[] token)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            using (writer.PushSequence())
            {
                writer.WriteInteger(0);
            }

            writer.WriteEncodedValue(token);
        }

        return writer.Encode();
    }
}
