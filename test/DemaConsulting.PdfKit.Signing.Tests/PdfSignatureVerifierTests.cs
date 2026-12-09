using System.Text;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the PdfSignatureVerifier unit: the verification facade and its result model.
/// </summary>
/// <remarks>
///     Inputs are files signed by the library (the signer is test infrastructure here, not a dependency of the unit)
///     and the pyHanko fixtures, changed in place where a test needs a defect.
/// </remarks>
public class PdfSignatureVerifierTests
{
    /// <summary>
    ///     Proves that an unsigned document has no signatures and reports its revisions.
    /// </summary>
    [Fact]
    public void PdfSignatureVerifier_Verify_UnsignedDocument_NoSignatures()
    {
        // Arrange: an unsigned form
        var pdf = SigningTestDocuments.FormDocument();

        // Act: verify
        var verification = PdfSignatureVerifier.Verify(pdf);

        // Assert: no signatures (the empty signature field is not a signature)
        Assert.Empty(verification.Signatures);
        Assert.Equal(1, verification.RevisionCount);
        Assert.False(verification.IsEncrypted);
        Assert.False(verification.AreAllIntact);
        Assert.Empty(verification.Issues);
    }

    /// <summary>
    ///     Proves that the stream overload reads the stream and gives the same result, and that invalid arguments are
    ///     refused.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_StreamAndArguments_SameResultOrThrows()
    {
        // Arrange: a signed file in a stream
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), cancellationToken: TestContext.Current.CancellationToken);
        using var stream = new MemoryStream(signed);

        // Act: verify from the stream
        var verification = PdfSignatureVerifier.Verify(stream);

        // Assert: one intact signature; invalid options, a null stream, garbage, and a wrong password are refused
        Assert.True(Assert.Single(verification.Signatures).IsIntact);
        Assert.Throws<ArgumentException>(() => PdfSignatureVerifier.Verify(signed, new PdfVerificationOptions { MaxSignatureContentsSize = 10 }));
        Assert.Throws<ArgumentNullException>(() => PdfSignatureVerifier.Verify((Stream)null!));
        Assert.Throws<PdfFormatException>(() => PdfSignatureVerifier.Verify("not a pdf"u8.ToArray()));
        Assert.Throws<PdfPasswordException>(() => PdfSignatureVerifier.Verify(
            Fixtures.Load("pyhanko-encrypted-signed.pdf"), new PdfVerificationOptions { Password = "wrong" }));
    }

    /// <summary>
    ///     Proves that an unsupported signature encoding is reported without checking the signature.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_UnsupportedSubFilter_Reported()
    {
        // Arrange: a signed file whose encoding name is replaced by one of the same length
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), cancellationToken: TestContext.Current.CancellationToken);
        var name = Encoding.ASCII.GetBytes("ETSI.CAdES.detached");
        Encoding.ASCII.GetBytes("adbe.x509.rsa_sha1X").CopyTo(signed, signed.AsSpan().IndexOf(name));

        // Act: verify
        var signature = Assert.Single(PdfSignatureVerifier.Verify(signed).Signatures);

        // Assert: unsupported and not intact
        Assert.Equal("adbe.x509.rsa_sha1X", signature.SubFilter);
        Assert.Contains(signature.Issues, issue => issue.Kind == PdfSignatureIssueKind.Unsupported);
        Assert.False(signature.IsIntact);
    }

    /// <summary>
    ///     Proves that a byte range pointing at another signature's contents is reported as a contents mismatch.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_ByteRangeOfOtherSignature_ContentsMismatch()
    {
        // Arrange: two signatures; the second byte range is replaced by the first
        var token = TestContext.Current.CancellationToken;
        var signed = await PdfDocumentSigner.SignAsync(SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), null, token);
        signed = await PdfDocumentSigner.SignAsync(signed, TestCertificates.Signer(TestCertificates.EcP256), null, token);
        var signatures = PdfSignatureVerifier.Verify(signed).Signatures;
        var first = signatures[0].ByteRange;
        var second = signatures[1].ByteRange;
        var written = Encoding.ASCII.GetBytes($"[0 {second[1]} {second[2]} {second[3]}");
        var offset = signed.AsSpan().LastIndexOf(written);
        Encoding.ASCII.GetBytes($"[0 {first[1]} {first[2]} {first[3]}".PadRight(44) + "]").CopyTo(signed, offset);

        // Act: verify
        var replaced = PdfSignatureVerifier.Verify(signed).Signatures[1];

        // Assert: the excluded bytes are not this signature's contents
        Assert.Contains(replaced.Issues, issue => issue.Kind == PdfSignatureIssueKind.ContentsMismatch);
        Assert.False(replaced.IsIntact);
    }

    /// <summary>
    ///     Proves that change analysis can be turned off, and that its limits report an incomplete analysis.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_ChangeAnalysisOptions_OffOrIncomplete()
    {
        // Arrange: a signature followed by two signature updates
        var token = TestContext.Current.CancellationToken;
        var pdf = await PdfDocumentSigner.SignAsync(SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), null, token);
        pdf = SigningTestDocuments.AddSignatureField(pdf, "Later1");
        pdf = SigningTestDocuments.AddSignatureField(pdf, "Later2");

        // Act: verify without analysis and with a limit of one revision
        var off = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { AnalyzeChanges = false }).Signatures[0];
        var limited = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { MaxRevisionsAnalyzed = 1 }).Signatures[0];

        // Assert: no later revisions when off; an incomplete analysis is not intact
        Assert.Empty(off.LaterRevisions);
        Assert.True(off.IsIntact);
        Assert.Equal(2, limited.LaterRevisions.Count);
        Assert.Contains(limited.Issues, issue => issue.Kind == PdfSignatureIssueKind.ChangeAnalysisIncomplete);
        Assert.False(limited.IsIntact);
    }

    /// <summary>
    ///     Proves that a document timestamp and the timestamp of a signature are reported with their authority and chain.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_Timestamps_ReportAuthorityAndChain()
    {
        // Arrange: a B-T signature and a document timestamp
        var token = TestContext.Current.CancellationToken;
        var authority = new TestTimestampAuthority();
        var pdf = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), new PdfSignatureOptions { TimestampClient = authority }, token);
        pdf = await PdfDocumentSigner.AddDocumentTimestampAsync(pdf, authority, null, token);

        // Act: verify with a separate timestamp chain policy
        var verification = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { TimestampChainPolicy = TestCertificates.TrustPolicy() });

        // Assert: both timestamps valid with the authority and a valid chain; no signer chain without a policy
        var signature = verification.Signatures[0];
        var documentTimestamp = verification.Signatures[1];
        Assert.Equal(TestCertificates.Tsa.Thumbprint, signature.Timestamp!.Authority!.Thumbprint);
        Assert.True(signature.Timestamp.Chain!.IsValid);
        Assert.Null(signature.Chain);
        Assert.Equal(PdfSignatureKind.DocumentTimestamp, documentTimestamp.Kind);
        Assert.Equal(TestCertificates.Tsa.Thumbprint, documentTimestamp.SignerCertificate!.Thumbprint);
        Assert.True(documentTimestamp.Timestamp!.IsValid);
        Assert.True(documentTimestamp.Chain!.IsValid);
        Assert.True(documentTimestamp.IsIntact);
    }
}
