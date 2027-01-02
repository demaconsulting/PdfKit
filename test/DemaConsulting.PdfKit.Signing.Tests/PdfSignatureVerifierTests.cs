using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the PdfSignatureVerifier unit: the verification facade and its result model.
/// </summary>
/// <remarks>
///     Inputs are files signed by the library (the signer is test infrastructure here, not a dependency of the unit)
///     and the pyHanko fixtures, changed in place where a test needs a defect.
/// </remarks>
public partial class PdfSignatureVerifierTests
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
    ///     Proves that a signed file whose signer certificate is damaged (an extension object identifier in a
    ///     non-minimal encoding, which every platform rejects, each with a different exception) is verified as a
    ///     signature that does not verify, without an exception (found by fuzzing).
    /// </summary>
    [Fact]
    public void PdfSignatureVerifier_Verify_DamagedSignerCertificate_SignatureNotIntactWithoutThrowing()
    {
        // Arrange: the pyHanko-signed fixture with the certificate extension identifiers 2.5.29.x rewritten in the
        // hexadecimal signature value (06 03 55 1D xx becomes 06 03 55 80 00)
        var pdf = Fixtures.Load("pyhanko-signed.pdf");
        var pattern = "0603551D"u8;
        var patched = 0;
        for (var at = IndexOfIgnoreCase(pdf, pattern); at >= 0; at = IndexOfIgnoreCase(pdf, pattern))
        {
            pdf[at + 6] = (byte)'8';
            pdf[at + 7] = (byte)'0';
            pdf[at + 8] = (byte)'0';
            pdf[at + 9] = (byte)'0';
            patched++;
        }

        // Act: verify
        var verification = PdfSignatureVerifier.Verify(pdf);

        // Assert: the extension was found, and the signature is reported but is not intact or valid
        Assert.True(patched > 0);
        var signature = Assert.Single(verification.Signatures);
        Assert.False(signature.IsSignatureValid);
    }

    private static int IndexOfIgnoreCase(byte[] data, ReadOnlySpan<byte> pattern)
    {
        var text = Encoding.ASCII.GetString(data);
        return text.IndexOf(Encoding.ASCII.GetString(pattern), StringComparison.OrdinalIgnoreCase);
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
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfVerificationOptions { MaxSignatureContentsSize = 10 });
        Assert.Throws<ArgumentNullException>(() => PdfSignatureVerifier.Verify((Stream)null!));
        Assert.Throws<PdfFormatException>(() => PdfSignatureVerifier.Verify("not a pdf"u8.ToArray()));
        Assert.Throws<PdfPasswordException>(() => PdfSignatureVerifier.Verify(
            Fixtures.Load("pyhanko-encrypted-signed.pdf"), new PdfVerificationOptions { Password = "wrong" }));
    }

    /// <summary>
    ///     Proves that the stream overload refuses a stream longer than the maximum input size without reading it all:
    ///     a stream that tells its length is refused before any read, a stream without an end is stopped just past the
    ///     limit, and a stream within the limit is verified.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_StreamLongerThanMaxInputSize_RefusedBounded()
    {
        // Arrange: a signed file, a limit just below its size, a stream without an end, and an invalid limit
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), cancellationToken: TestContext.Current.CancellationToken);
        var tooSmall = new PdfVerificationOptions { MaxInputSize = 4096 };
        var exact = new PdfVerificationOptions { MaxInputSize = signed.Length };
        using var endless = new EndlessStream();
        using var seekable = new MemoryStream(signed);

        // Act / Assert: the endless stream is refused after a bounded read
        Assert.Throws<PdfFormatException>(() => PdfSignatureVerifier.Verify(endless, tooSmall));
        Assert.InRange(endless.BytesRead, 4097, 4096 + 81920);

        // Assert: a stream that is longer than the limit is refused before it is read, and one of exactly the limit is not
        Assert.Throws<PdfFormatException>(() => PdfSignatureVerifier.Verify(seekable, new PdfVerificationOptions { MaxInputSize = 4096 }));
        Assert.Equal(0, seekable.Position);
        Assert.True(Assert.Single(PdfSignatureVerifier.Verify(seekable, exact).Signatures).IsIntact);
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfVerificationOptions { MaxInputSize = 1000 });
        Assert.Equal(1_073_741_824, PdfVerificationOptions.Default.MaxInputSize);
    }

    /// <summary>
    ///     Proves that the largest allowed input size does not overflow the bounded read: with the limit at
    ///     <see cref="int.MaxValue"/> a stream within it is verified.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_MaxInputSizeIntMaxValue_ReadsStream()
    {
        // Arrange: a signed file in a stream, and the largest limit
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), cancellationToken: TestContext.Current.CancellationToken);
        using var stream = new MemoryStream(signed);
        var options = new PdfVerificationOptions { MaxInputSize = int.MaxValue };

        // Act: verify the stream
        var verification = PdfSignatureVerifier.Verify(stream, options);

        // Assert: the stream was read in full
        Assert.True(Assert.Single(verification.Signatures).IsIntact);
    }

    /// <summary>
    ///     Proves that the chain of a time-stamping authority that comes from the signer chain policy is evaluated at the
    ///     time the token certifies: certificates that expired since are accepted although the policy's own time is after
    ///     their validity, while a policy given for timestamps is used as given, with its own time.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_TimestampChain_EvaluatedAtTokenTime()
    {
        // Arrange: a signature whose token certifies a time inside the validity of the test certificates, and a policy
        // whose own verification time is after it
        var token = TestContext.Current.CancellationToken;
        var authority = new TestTimestampAuthority { Time = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero) };
        var pdf = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), new PdfSignatureOptions { TimestampClient = authority }, token);
        var afterExpiry = TestCertificates.TrustPolicy();
        afterExpiry.VerificationTime = new DateTime(2040, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        // Act: verify with the signer chain policy only, and with the same policy given for timestamps
        var inherited = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { ChainPolicy = afterExpiry });
        var asGiven = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { TimestampChainPolicy = afterExpiry });

        // Assert: the inherited policy judges the authority at the token's time, so the chain is valid, while the signer's
        // own chain is judged at the policy's time and has expired
        var signature = Assert.Single(inherited.Signatures);
        Assert.True(signature.Timestamp!.Chain!.IsValid);
        Assert.False(signature.Chain!.IsValid);

        // Assert: a policy given for timestamps keeps its own verification time
        Assert.False(Assert.Single(asGiven.Signatures).Timestamp!.Chain!.IsValid);
        Assert.Contains(asGiven.Signatures[0].Timestamp!.Chain!.Status, status => status.Status == X509ChainStatusFlags.NotTimeValid);
    }

    /// <summary>
    ///     Proves that a document timestamp whose token is signed by a certificate that is not a time-stamping
    ///     certificate is not accepted, and that the chain of an authority is built for the time-stamping purpose: a
    ///     certificate issued for another purpose does not validate for it.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_TimestampAuthorityNotForTimeStamping_NotAccepted()
    {
        // Arrange: a document timestamp whose token is replaced in place by one signed by an ordinary signer certificate
        var stamped = await PdfDocumentSigner.AddDocumentTimestampAsync(
            SigningTestDocuments.SimpleDocument(), new TestTimestampAuthority(), null, TestContext.Current.CancellationToken);
        var range = Assert.Single(PdfSignatureVerifier.Verify(stamped).Signatures).ByteRange.ToValues();
        var imprint = SHA256.HashData(SignatureByteRange.GetSignedBytes(stamped, range));
        var forged = TestTimestampAuthority.CreateToken(
            imprint, TestTimestampAuthority.HashOid(PdfDigestAlgorithm.Sha256), null, DateTimeOffset.UtcNow, authority: TestCertificates.EcP256);
        Encoding.ASCII.GetBytes(Convert.ToHexString(forged).PadRight((int)(range[2] - range[1] - 2), '0')).CopyTo(stamped, range[1] + 1);

        // Act: verify, and build chains for a certificate meant for code signing, with and without the purpose
        var timestamp = Assert.Single(PdfSignatureVerifier.Verify(stamped).Signatures);
        using var codeSigning = TestCertificates.CreateAuthority("CN=Code Signer", "1.3.6.1.5.5.7.3.3", true);
        var forPurpose = PdfSignatureVerifier.ValidateChain(
            codeSigning, [], TestCertificates.TrustPolicy(), null, CmsObjectIdentifiers.TimeStamping);
        var anyPurpose = PdfSignatureVerifier.ValidateChain(codeSigning, [], TestCertificates.TrustPolicy());
        var tsaChain = PdfSignatureVerifier.ValidateChain(
            TestCertificates.Tsa, [], TestCertificates.TrustPolicy(), null, CmsObjectIdentifiers.TimeStamping);

        // Assert: the token is not accepted as a valid timestamp
        Assert.False(timestamp.Timestamp!.IsValid);
        Assert.False(timestamp.IsIntact);
        Assert.Contains(timestamp.Issues, issue => issue.Kind is PdfSignatureIssueKind.MalformedCms or PdfSignatureIssueKind.InvalidTimestamp);

        // Assert: a chain of a certificate for another purpose fails for time stamping and passes without that purpose
        Assert.False(forPurpose.IsValid);
        Assert.Contains(forPurpose.Status, status => status.Status == X509ChainStatusFlags.NotValidForUsage);
        Assert.True(anyPurpose.IsValid);
        Assert.True(tsaChain.IsValid);
    }

    /// <summary>
    ///     Proves that a document timestamp whose token is signed by a certificate that lists time stamping together
    ///     with another purpose is not accepted as a valid timestamp, although its imprint is right.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_TimestampAuthorityWithOtherPurposes_NotAccepted()
    {
        // Arrange: a document timestamp whose token is replaced in place by one signed by a mixed-purpose certificate
        var stamped = await PdfDocumentSigner.AddDocumentTimestampAsync(
            SigningTestDocuments.SimpleDocument(), new TestTimestampAuthority(), null, TestContext.Current.CancellationToken);
        var range = Assert.Single(PdfSignatureVerifier.Verify(stamped).Signatures).ByteRange.ToValues();
        var imprint = SHA256.HashData(SignatureByteRange.GetSignedBytes(stamped, range));
        using var mixed = TestCertificates.CreateAuthorityWithUsages("CN=Mixed TSA", [CmsObjectIdentifiers.TimeStamping, "1.3.6.1.5.5.7.3.3"], true);
        var forged = TestTimestampAuthority.CreateToken(
            imprint, TestTimestampAuthority.HashOid(PdfDigestAlgorithm.Sha256), null, DateTimeOffset.UtcNow, authority: mixed);
        Encoding.ASCII.GetBytes(Convert.ToHexString(forged).PadRight((int)(range[2] - range[1] - 2), '0')).CopyTo(stamped, range[1] + 1);

        // Act: verify
        var timestamp = Assert.Single(PdfSignatureVerifier.Verify(stamped).Signatures);

        // Assert: the token covers the document but does not verify, so the timestamp is not valid
        Assert.True(timestamp.Timestamp!.IsImprintValid);
        Assert.False(timestamp.Timestamp.IsSignatureValid);
        Assert.False(timestamp.Timestamp.IsValid);
        Assert.Contains(timestamp.Issues, issue => issue.Kind == PdfSignatureIssueKind.InvalidTimestamp);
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
        var first = signatures[0].ByteRange.ToValues();
        var second = signatures[1].ByteRange.ToValues();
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
    ///     Proves that verification that stopped at a limit is incomplete, so a document is not reported as having all
    ///     signatures intact even when the signatures that were verified are.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_SignatureLimit_IncompleteNotAllIntact()
    {
        // Arrange: two intact signatures and a limit of one
        var token = TestContext.Current.CancellationToken;
        var signed = await PdfDocumentSigner.SignAsync(SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), null, token);
        signed = await PdfDocumentSigner.SignAsync(signed, TestCertificates.Signer(TestCertificates.EcP256), null, token);

        // Act: verify with and without the limit
        var complete = PdfSignatureVerifier.Verify(signed);
        var limited = PdfSignatureVerifier.Verify(signed, new PdfVerificationOptions { MaxSignatures = 1 });

        // Assert: the full run is complete and intact; the limited one verified an intact signature but is incomplete
        Assert.True(complete.IsComplete);
        Assert.True(complete.AreAllIntact);
        var item = Assert.Single(limited.Signatures);
        Assert.True(item.IsIntact);
        Assert.False(limited.IsComplete);
        Assert.False(limited.AreAllIntact);
        Assert.NotEmpty(limited.Issues);
    }

    /// <summary>
    ///     Proves that the field locks of earlier signatures apply to the changes after a later signature: a change to
    ///     a field an earlier signature locked, made after a later signature, makes the later signature not intact too.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_EarlierSignatureLock_AppliesToLaterSignature()
    {
        // Arrange: Alice signs locking Comment, Bob signs another field without a lock, then Comment is changed
        var token = TestContext.Current.CancellationToken;
        var alice = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.FormDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions
            {
                FieldName = "Approval",
                FieldLock = new PdfFieldLock { Action = PdfFieldLockAction.Include, Fields = ["Comment"] },
            },
            token);
        var bob = await PdfDocumentSigner.SignAsync(
            alice, TestCertificates.Signer(TestCertificates.EcP256), new PdfSignatureOptions { FieldName = "Bob" }, token);
        var changed = SigningTestDocuments.FillField(bob, "Comment", "changed after both signed");
        var unchanged = PdfSignatureVerifier.Verify(bob);

        // Act: verify after the change
        var verification = PdfSignatureVerifier.Verify(changed);

        // Assert: before the change both are intact; after it neither is, and Bob's issue names the locked field
        Assert.True(unchanged.AreAllIntact);
        var bobResult = verification.Signatures.Single(signature => signature.FieldName == "Bob");
        Assert.Null(bobResult.FieldLock);
        Assert.False(bobResult.AreChangesPermitted);
        Assert.False(bobResult.IsIntact);
        Assert.Contains(bobResult.Issues, issue => issue.Kind == PdfSignatureIssueKind.DisallowedChanges &&
                                                    issue.Message.Contains("Comment", StringComparison.Ordinal));
        Assert.False(verification.Signatures.Single(signature => signature.FieldName == "Approval").IsIntact);
    }

    /// <summary>
    ///     Proves that a <c>/Contents</c> that is an indirect object is not accepted as the bytes the byte range
    ///     excludes.
    /// </summary>
    [Fact]
    public void PdfSignatureVerifier_Verify_IndirectContents_ContentsMismatch()
    {
        // Arrange: an unsigned signature layout whose /Contents string is an indirect object
        var pdf = SigningTestDocuments.AddSignatureField(SigningTestDocuments.FormDocument(), "First", indirectContents: true);

        // Act: verify without change analysis
        var signature = Assert.Single(PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { AnalyzeChanges = false }).Signatures);

        // Assert: reported as a contents mismatch
        Assert.Contains(signature.Issues, issue => issue.Kind == PdfSignatureIssueKind.ContentsMismatch);
        Assert.False(signature.IsIntact);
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

    /// <summary>
    ///     Proves that, even without change analysis, a signature whose dictionary a later revision rewrote is not
    ///     covered and reports the entries as signed, and a later field that borrows the signature is not covered.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_RewrittenOrBorrowedDictionary_NotCovered()
    {
        // Arrange: a signature, then an update that rewrites its location and one that adds a field pointing at it
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions { Reason = "Reviewed", Location = "Lab" },
            TestContext.Current.CancellationToken);
        var rewritten = SigningTestDocuments.Update(signed, document =>
            SignatureFieldReader.ReadFields(document, out _).Single().ValueDictionary!["Location"] = PdfString.FromText("Elsewhere"));
        var borrowed = SigningTestDocuments.Update(signed, document => SigningTestDocuments.AddField(
            document, "Borrowed", new PdfReference(SignatureFieldReader.ReadFields(document, out _).Single().ValueId!.Value)));
        var options = new PdfVerificationOptions { AnalyzeChanges = false };

        // Act: verify both without change analysis
        var rewrittenSignature = Assert.Single(PdfSignatureVerifier.Verify(rewritten, options).Signatures);
        var borrowedSignatures = PdfSignatureVerifier.Verify(borrowed, options).Signatures;

        // Assert: the rewritten signature is not covered but shows what was signed; only the borrowing field fails
        Assert.False(rewrittenSignature.IsIntact);
        Assert.Contains(rewrittenSignature.Issues, issue => issue.Kind == PdfSignatureIssueKind.SignatureNotCovered);
        Assert.Equal("Lab", rewrittenSignature.Location);
        Assert.Equal("Reviewed", rewrittenSignature.Reason);
        Assert.True(borrowedSignatures[0].IsIntact);
        Assert.Equal("Borrowed", borrowedSignatures[1].FieldName);
        Assert.False(borrowedSignatures[1].IsIntact);
        Assert.Contains(borrowedSignatures[1].Issues, issue => issue.Kind == PdfSignatureIssueKind.SignatureNotCovered);
    }

    /// <summary>
    ///     Proves that a document timestamp whose token uses a SHA-1 imprint is verified but reported as weak.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_Sha1DocumentTimestamp_ReportedWeak()
    {
        // Arrange: a document timestamp whose token is replaced in place by a SHA-1 token over the same covered bytes
        var stamped = await PdfDocumentSigner.AddDocumentTimestampAsync(
            SigningTestDocuments.SimpleDocument(), new TestTimestampAuthority(), null, TestContext.Current.CancellationToken);
        var range = Assert.Single(PdfSignatureVerifier.Verify(stamped).Signatures).ByteRange.ToValues();
        var imprint = SHA1.HashData(SignatureByteRange.GetSignedBytes(stamped, range));
        var sha1Token = TestTimestampAuthority.CreateToken(imprint, "1.3.14.3.2.26", null, DateTimeOffset.UtcNow);
        var hex = Convert.ToHexString(sha1Token).PadRight((int)(range[2] - range[1] - 2), '0');
        Encoding.ASCII.GetBytes(hex).CopyTo(stamped, range[1] + 1);

        // Act: verify
        var timestamp = Assert.Single(PdfSignatureVerifier.Verify(stamped).Signatures);

        // Assert: valid and intact, but the weak digest is reported
        Assert.True(timestamp.Timestamp!.IsValid);
        Assert.True(timestamp.IsIntact);
        Assert.Contains(timestamp.Issues, issue => issue.Kind == PdfSignatureIssueKind.WeakAlgorithm);
    }

    /// <summary>
    ///     Proves that a signature is reported as the certification signature, with its level, only when the revision
    ///     it covers names it in the catalog's permissions, its signed dictionary declares a DocMDP transform with a
    ///     valid level, and it is the first signature; otherwise it is an approval signature with an
    ///     invalid-certification issue. A certification whose permissions a later revision removed stays one.
    /// </summary>
    /// <param name="layout">The arrangement of signatures and permissions.</param>
    /// <param name="fieldName">The field whose signature is checked.</param>
    /// <param name="expected">The expected certification level, or null for an approval signature.</param>
    [Theory]
    [InlineData("Signed", "First", PdfCertificationLevel.FormFilling)]
    [InlineData("SignedNoChanges", "First", PdfCertificationLevel.NoChanges)]
    [InlineData("PermsRemoved", "First", PdfCertificationLevel.FormFilling)]
    [InlineData("PermsAddedLater", "First", null)]
    [InlineData("NotFirst", "Second", null)]
    [InlineData("NoDocMdpTransform", "First", null)]
    [InlineData("InvalidLevel", "First", null)]
    public void PdfSignatureVerifier_Verify_CertificationClaims_OnlySignedFirstCertification(
        string layout,
        string fieldName,
        PdfCertificationLevel? expected)
    {
        // Arrange: unsigned signature layouts (no cryptography is needed to decide the kind)
        var form = SigningTestDocuments.FormDocument();
        var pdf = layout switch
        {
            "Signed" => SigningTestDocuments.AddSignatureField(form, "First", certifyLevel: 2),
            "SignedNoChanges" => SigningTestDocuments.AddSignatureField(form, "First", certifyLevel: 1),
            "PermsRemoved" => SigningTestDocuments.SetPermissions(SigningTestDocuments.AddSignatureField(form, "First", certifyLevel: 2), null),
            "PermsAddedLater" => SigningTestDocuments.SetPermissions(SigningTestDocuments.AddSignatureField(form, "First"), "First"),
            "NotFirst" => SigningTestDocuments.AddSignatureField(SigningTestDocuments.AddSignatureField(form, "First"), "Second", certifyLevel: 2),
            "NoDocMdpTransform" => SigningTestDocuments.AddSignatureField(form, "First", certifyLevel: 2, docMdpTransform: false),
            _ => SigningTestDocuments.AddSignatureField(form, "First", certifyLevel: 7),
        };

        // Act: verify without change analysis, so only the kind decision is exercised
        var verification = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { AnalyzeChanges = false });

        // Assert: the kind and level as signed; a claim the signed bytes do not support is reported, never shown
        var signature = verification.Signatures.Single(item => item.FieldName == fieldName);
        Assert.Equal(expected is null ? PdfSignatureKind.Approval : PdfSignatureKind.Certification, signature.Kind);
        Assert.Equal(expected, signature.CertificationLevel);
        Assert.Equal(expected is null, signature.Issues.Any(issue => issue.Kind == PdfSignatureIssueKind.InvalidCertification));
        Assert.DoesNotContain(verification.Signatures, item => item.FieldName != fieldName && item.Kind == PdfSignatureKind.Certification);
    }

    /// <summary>
    ///     A readable stream that never ends and cannot report its length: it yields zero bytes forever and counts them.
    /// </summary>
    private sealed class EndlessStream : Stream
    {
        /// <summary>
        ///     Gets the number of bytes read so far.
        /// </summary>
        public long BytesRead { get; private set; }

        /// <inheritdoc />
        public override bool CanRead => true;

        /// <inheritdoc />
        public override bool CanSeek => false;

        /// <inheritdoc />
        public override bool CanWrite => false;

        /// <inheritdoc />
        public override long Length => throw new NotSupportedException();

        /// <inheritdoc />
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <inheritdoc />
        public override int Read(byte[] buffer, int offset, int count)
        {
            Array.Clear(buffer, offset, count);
            BytesRead += count;
            return count;
        }

        /// <inheritdoc />
        public override void Flush()
        {
        }

        /// <inheritdoc />
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
