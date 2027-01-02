namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The source of RFC 3161 timestamp tokens: a time-stamping authority that certifies that a digest existed at a
///     point in time.
/// </summary>
/// <remarks>
///     <para>
///         Used for the signature timestamp of a PAdES B-T signature (the digest of the signature value) and for
///         document timestamps (the digest of the signed bytes of the document). <see cref="PdfHttpTimestampClient"/>
///         talks to an authority over HTTP; other implementations can add authentication, retries, or a different
///         transport. Every token is checked before it is embedded: it must decode, its imprint must be the
///         requested digest, and its signature must verify.
///     </para>
///     <para>
///         <b>Contract for implementers.</b> Retries and timeouts belong to the implementation: the signer requests a
///         token once per seal and never repeats a request. Whatever an implementation throws, the signer reports as a
///         <see cref="PdfTimestampException"/> with the exception as its inner exception: an
///         <see cref="HttpRequestException"/> as <see cref="PdfTimestampFailureKind.Unreachable"/>, an
///         <see cref="OperationCanceledException"/> while the caller's token is not canceled (a timeout) as
///         <see cref="PdfTimestampFailureKind.TimedOut"/>, anything else as <see cref="PdfTimestampFailureKind.Other"/>;
///         a <see cref="PdfTimestampException"/> passes through unchanged, so an implementation can state the kind itself.
///         Cancellation through the caller's token is never converted.
///     </para>
///     <para>
///         Implementations used concurrently by several signing operations must be thread-safe.
///     </para>
/// </remarks>
/// <example>
///     Make signature and document timestamps without a live authority, with an in-process test authority that
///     implements the interface, and read the timestamps back (a real authority is a <see cref="PdfHttpTimestampClient"/>):
///     <code language="csharp">
///     using System.Formats.Asn1;
///     using System.Security.Cryptography;
///     using System.Security.Cryptography.Pkcs;
///     using System.Security.Cryptography.X509Certificates;
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Signing;
///
///     // A certificate for the time-stamping authority: RFC 3161 requires the (critical) timeStamping extended key usage
///     using var tsaKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
///     var tsaRequest = new CertificateRequest("CN=Test TSA", tsaKey, HashAlgorithmName.SHA256);
///     tsaRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
///     tsaRequest.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.8")], true));
///     using var tsaCertificate = tsaRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
///
///     using var signerKey = RSA.Create(2048);
///     var signerRequest = new CertificateRequest("CN=Example Signer", signerKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
///     using var signerCertificate = signerRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
///
///     using var document = PdfDocument.Create();
///     document.AddPage(PdfPageSize.A4);
///     var authority = new LocalTimestampAuthority(tsaCertificate);
///
///     // A signature timestamp (PAdES B-T) is requested by the signer for the signature value...
///     var signed = await PdfDocumentSigner.SignAsync(document.ToArray(), new PdfCertificateSigner(signerCertificate), new PdfSignatureOptions
///     {
///         Reason = "Approved",
///         TimestampClient = authority,
///     });
///
///     // ...and a document timestamp (/DocTimeStamp) certifies the whole file as it is, with no signer
///     var stamped = await PdfDocumentSigner.AddDocumentTimestampAsync(signed, authority);
///
///     foreach (var signature in PdfSignatureVerifier.Verify(stamped).Signatures)
///     {
///         var timestamp = signature.Timestamp;
///         Console.WriteLine($"{signature.FieldName} ({signature.Kind}): intact {signature.IsIntact}, timestamp {timestamp?.Time:u}, " +
///             $"valid {timestamp?.IsValid}, imprint {timestamp?.IsImprintValid}, authority {timestamp?.Authority?.Subject}");
///     }
///
///     // An in-process authority: it answers with a token signed by the test certificate, so no network or real authority is needed.
///     // A real authority is a PdfHttpTimestampClient, and its certificate chain is checked with
///     // PdfVerificationOptions.TimestampChainPolicy
///     sealed class LocalTimestampAuthority(X509Certificate2 certificate) : IPdfTimestampClient
///     {
///         public int EstimatedTokenSize =&gt; 4096;
///
///         public Task&lt;byte[]&gt; GetTimestampTokenAsync(ReadOnlyMemory&lt;byte&gt; hash, PdfDigestAlgorithm digestAlgorithm, CancellationToken cancellationToken)
///         {
///             var hashOid = digestAlgorithm switch
///             {
///                 PdfDigestAlgorithm.Sha384 =&gt; "2.16.840.1.101.3.4.2.2",
///                 PdfDigestAlgorithm.Sha512 =&gt; "2.16.840.1.101.3.4.2.3",
///                 _ =&gt; "2.16.840.1.101.3.4.2.1",
///             };
///
///             // The TSTInfo certifies that the digest existed at a time
///             var info = new Rfc3161TimestampTokenInfo(
///                 new Oid("1.3.6.1.4.1.55555.1.1"), new Oid(hashOid), hash, serialNumber: new byte[] { 1 }, DateTimeOffset.UtcNow);
///             var cms = new SignedCms(new ContentInfo(new Oid("1.2.840.113549.1.9.16.1.4"), info.Encode()), detached: false);
///             var signer = new CmsSigner(SubjectIdentifierType.IssuerAndSerialNumber, certificate)
///             {
///                 IncludeOption = X509IncludeOption.EndCertOnly,
///                 DigestAlgorithm = new Oid("2.16.840.1.101.3.4.2.1"),
///             };
///
///             // RFC 3161 tokens name their signing certificate with the signing-certificate-v2 attribute
///             var writer = new AsnWriter(AsnEncodingRules.DER);
///             using (writer.PushSequence())
///             using (writer.PushSequence())
///             using (writer.PushSequence())
///             {
///                 writer.WriteOctetString(SHA256.HashData(certificate.RawData));
///             }
///
///             signer.SignedAttributes.Add(new AsnEncodedData(new Oid("1.2.840.113549.1.9.16.2.47"), writer.Encode()));
///             cms.ComputeSignature(signer);
///             return Task.FromResult(cms.Encode());
///         }
///     }
///     </code>
/// </example>
public interface IPdfTimestampClient
{
    /// <summary>
    ///     Gets the number of bytes to reserve in a signature for the token, including the authority's certificates;
    ///     a larger token makes the signer build the update again with more space.
    /// </summary>
    int EstimatedTokenSize { get; }

    /// <summary>
    ///     Obtains a timestamp token for a digest.
    /// </summary>
    /// <param name="hash">The digest to timestamp (the message imprint).</param>
    /// <param name="digestAlgorithm">The algorithm that produced <paramref name="hash"/>.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    ///     The DER-encoded TimeStampToken: a CMS ContentInfo holding the SignedData of a TSTInfo whose imprint is
    ///     <paramref name="hash"/>.
    /// </returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
    Task<byte[]> GetTimestampTokenAsync(
        ReadOnlyMemory<byte> hash,
        PdfDigestAlgorithm digestAlgorithm,
        CancellationToken cancellationToken);
}
