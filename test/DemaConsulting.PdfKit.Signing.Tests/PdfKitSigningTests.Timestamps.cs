using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     System tests for PdfKitSigning: signature timestamps and document timestamps.
/// </summary>
public partial class PdfKitSigningTests
{
    /// <summary>
    ///     Proves that a signature timestamp (PAdES B-T) is embedded, verifies over the signature value, and chains to
    ///     the trusted root.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Sign_SignatureTimestamp_EmbedsValidToken()
    {
        // Arrange: the in-process authority
        var authority = new TestTimestampAuthority();
        using var output = new MemoryStream();
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());

        // Act: sign with a signature timestamp and verify trusting the test root
        var result = await PdfDocumentSigner.SignAsync(
            document, output, TestCertificates.Signer(), new PdfSignatureOptions { TimestampClient = authority }, TestContext.Current.CancellationToken);
        var signature = Assert.Single(PdfSignatureVerifier.Verify(
            output.ToArray(), new PdfVerificationOptions { ChainPolicy = TestCertificates.TrustPolicy() }).Signatures);

        // Assert: one token request, the authority's time, and a valid trusted timestamp
        Assert.Equal(1, authority.Calls);
        Assert.Equal(authority.Time, result.TimestampTime);
        Assert.NotNull(signature.Timestamp);
        Assert.True(signature.Timestamp.IsValid);
        Assert.Equal(authority.Time, signature.Timestamp.Time);
        Assert.Equal(TestTimestampAuthority.PolicyOid, signature.Timestamp.PolicyOid);
        Assert.True(signature.Timestamp.Chain!.IsValid);
        Assert.True(signature.IsTrusted);
    }

    /// <summary>
    ///     Proves that a document timestamp covers the signed document, is listed as a document timestamp, and keeps
    ///     the earlier signature intact as a document security change.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_AddDocumentTimestamp_ValidDocTimeStamp()
    {
        // Arrange: a signed document
        var token = TestContext.Current.CancellationToken;
        var signed = await PdfDocumentSigner.SignAsync(SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), null, token);

        // Act: add a document timestamp and verify
        var timestamped = await PdfDocumentSigner.AddDocumentTimestampAsync(signed, new TestTimestampAuthority(), null, token);
        var verification = PdfSignatureVerifier.Verify(timestamped);

        // Assert: the signature and the timestamp are listed and intact
        Assert.Equal(2, verification.Signatures.Count);
        var timestamp = verification.Signatures[1];
        Assert.Equal(PdfSignatureKind.DocumentTimestamp, timestamp.Kind);
        Assert.Equal("ETSI.RFC3161", timestamp.SubFilter);
        Assert.Equal("Timestamp1", timestamp.FieldName);
        Assert.True(timestamp.IsIntact);
        Assert.True(timestamp.Timestamp!.IsValid);
        Assert.Equal(PdfModificationLevel.DocumentSecurity, verification.Signatures[0].Modifications);
        Assert.True(verification.AreAllIntact);
    }

    /// <summary>
    ///     Proves that a token that does not cover what it timestamps is refused when signing and reported when
    ///     verifying.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Verify_TimestampWrongImprint_ReportsInvalidTimestamp()
    {
        // Arrange: an authority that timestamps the wrong digest, and a correctly timestamped document
        var token = TestContext.Current.CancellationToken;
        var original = SigningTestDocuments.SimpleDocument();
        var wrong = new TestTimestampAuthority { Fault = TestTimestampFault.WrongImprint };
        var timestamped = await PdfDocumentSigner.AddDocumentTimestampAsync(original, new TestTimestampAuthority(), null, token);

        // Act: sign with the faulty authority, and verify the document timestamp after a covered byte changed
        await Assert.ThrowsAsync<PdfTimestampException>(() => PdfDocumentSigner.SignAsync(
            original, TestCertificates.Signer(), new PdfSignatureOptions { TimestampClient = wrong }, token));
        timestamped[7] = (byte)(timestamped[7] == '7' ? '6' : '7');
        var timestamp = Assert.Single(PdfSignatureVerifier.Verify(timestamped).Signatures);

        // Assert: the changed document no longer matches the token's imprint
        Assert.False(timestamp.Timestamp!.IsImprintValid);
        Assert.True(timestamp.Timestamp.IsSignatureValid);
        Assert.False(timestamp.IsIntact);
        Assert.Contains(timestamp.Issues, issue => issue.Kind == PdfSignatureIssueKind.InvalidTimestamp);
    }
}
