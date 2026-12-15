using System.Security.Cryptography.Pkcs;
using System.Text;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     System tests for PdfKitSigning: integrity, trust, later changes, encrypted and independently signed documents,
///     and hostile signatures.
/// </summary>
public partial class PdfKitSigningTests
{
    /// <summary>
    ///     Proves that changing one signed byte is reported as a digest mismatch and breaks the signature.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Verify_TamperedByte_ReportsDigestMismatch()
    {
        // Arrange: a signed document whose header version digit is changed afterwards
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), cancellationToken: TestContext.Current.CancellationToken);
        signed[7] = (byte)(signed[7] == '7' ? '6' : '7');

        // Act: verify
        var signature = Assert.Single(PdfSignatureVerifier.Verify(signed).Signatures);

        // Assert: the byte range is still valid, but the digest and signature are not
        Assert.True(signature.IsByteRangeValid);
        Assert.False(signature.IsDigestValid);
        Assert.False(signature.IsSignatureValid);
        Assert.False(signature.IsIntact);
        Assert.Contains(signature.Issues, issue => issue.Kind == PdfSignatureIssueKind.DigestMismatch);
    }

    /// <summary>
    ///     Proves that a later incremental update that changes page content is reported as an other modification that is
    ///     not permitted, while the signature itself still verifies over the revision it covers.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Verify_LaterContentChange_ReportedAsOtherModification()
    {
        // Arrange: a signed document whose page content is changed in a later update
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), cancellationToken: TestContext.Current.CancellationToken);
        var changed = SigningTestDocuments.ChangeContent(signed);

        // Act: verify
        var signature = Assert.Single(PdfSignatureVerifier.Verify(changed).Signatures);

        // Assert: digest and signature still valid over revision 1; the later revision is a not-permitted other change
        Assert.True(signature.IsDigestValid);
        Assert.True(signature.IsSignatureValid);
        Assert.False(signature.CoversWholeFile);
        var change = Assert.Single(signature.LaterRevisions);
        Assert.Equal(2, change.RevisionIndex);
        Assert.Equal(PdfModificationLevel.Other, change.Level);
        Assert.NotEmpty(change.ModifiedObjects);
        Assert.False(signature.AreChangesPermitted);
        Assert.False(signature.IsIntact);
    }

    /// <summary>
    ///     Proves that the signer chain is validated only under the caller's policy: trusted under the test root,
    ///     untrusted under an unrelated root, and not evaluated without a policy.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Verify_ChainPolicy_TrustedRootValidatesUntrustedFails()
    {
        // Arrange: a document signed by a leaf of the test hierarchy
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(TestCertificates.EcP521), cancellationToken: TestContext.Current.CancellationToken);

        // Act: verify without a policy, trusting the test root, and trusting another root
        var untrusted = Assert.Single(PdfSignatureVerifier.Verify(signed).Signatures);
        var trusted = Assert.Single(PdfSignatureVerifier.Verify(
            signed, new PdfVerificationOptions { ChainPolicy = TestCertificates.TrustPolicy() }).Signatures);
        var other = Assert.Single(PdfSignatureVerifier.Verify(
            signed, new PdfVerificationOptions { ChainPolicy = TestCertificates.TrustPolicy(TestCertificates.OtherRoot) }).Signatures);

        // Assert: intact in every case; trusted only under the test root, with the full chain
        Assert.True(untrusted.IsIntact);
        Assert.Null(untrusted.Chain);
        Assert.False(untrusted.IsTrusted);
        Assert.True(trusted.IsTrusted);
        Assert.Equal(
            [TestCertificates.EcP521.Thumbprint, TestCertificates.Intermediate.Thumbprint, TestCertificates.Root.Thumbprint],
            trusted.Chain!.Elements.Select(element => element.Thumbprint));
        Assert.False(other.IsTrusted);
        Assert.False(other.Chain!.IsValid);
        Assert.Contains(other.Issues, issue => issue.Kind == PdfSignatureIssueKind.UntrustedCertificate);
    }

    /// <summary>
    ///     Proves that a signature in an encrypted document, made by an independent implementation, verifies from the
    ///     raw file bytes.
    /// </summary>
    [Fact]
    public void PdfKitSigning_Verify_EncryptedSignedFixture_VerifiesSignature()
    {
        // Arrange: the pyHanko-signed AES-256 fixture (empty user password)
        var pdf = Fixtures.Load("pyhanko-encrypted-signed.pdf");

        // Act: verify
        var verification = PdfSignatureVerifier.Verify(pdf);

        // Assert: encrypted, with one intact PAdES signature and its reason decrypted
        Assert.True(verification.IsEncrypted);
        var signature = Assert.Single(verification.Signatures);
        Assert.True(signature.IsIntact, string.Join("; ", signature.Issues.Select(issue => issue.Message)));
        Assert.Equal("Fixture", signature.Reason);
        Assert.Equal("ETSI.CAdES.detached", signature.SubFilter);
    }

    /// <summary>
    ///     Proves that a signature made by an independent implementation (pyHanko) verifies and chains to its root.
    /// </summary>
    [Fact]
    public void PdfKitSigning_Verify_PyHankoSignedFixture_VerifiesSignature()
    {
        // Arrange: the pyHanko-signed fixture and its root
        var pdf = Fixtures.Load("pyhanko-signed.pdf");
        var root = System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadCertificate(Fixtures.Load("pyhanko-root.cer"));

        // Act: verify trusting the fixture root
        var signature = Assert.Single(PdfSignatureVerifier.Verify(
            pdf, new PdfVerificationOptions { ChainPolicy = TestCertificates.TrustPolicy(root) }).Signatures);

        // Assert: intact and trusted, from the expected signer and field
        Assert.True(signature.IsTrusted, string.Join("; ", signature.Issues.Select(issue => issue.Message)));
        Assert.Equal("PyHankoSignature", signature.FieldName);
        Assert.Equal("CN=PyHanko Fixture Signer", signature.SignerCertificate!.Subject);
        Assert.True(signature.IsSigningCertificateBound);
    }

    /// <summary>
    ///     Proves that hostile signatures (malformed, out-of-file, or overlapping byte ranges, a gap that is not the
    ///     contents string, a signature dictionary that cannot be parsed, contents larger than the limit, malformed CMS,
    ///     and a CMS with two signers) are reported as issues without throwing.
    /// </summary>
    /// <param name="attack">The kind of hostile change.</param>
    /// <param name="expected">The issue kind expected.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("NotArray", PdfSignatureIssueKind.InvalidByteRange)]
    [InlineData("Negative", PdfSignatureIssueKind.InvalidByteRange)]
    [InlineData("Overlapping", PdfSignatureIssueKind.InvalidByteRange)]
    [InlineData("OutOfFile", PdfSignatureIssueKind.InvalidByteRange)]
    [InlineData("GapNotContents", PdfSignatureIssueKind.InvalidByteRange)]
    [InlineData("NonHexGap", PdfSignatureIssueKind.MalformedSignature)]
    [InlineData("HugeContents", PdfSignatureIssueKind.InvalidByteRange)]
    [InlineData("MalformedCms", PdfSignatureIssueKind.MalformedCms)]
    [InlineData("TwoSigners", PdfSignatureIssueKind.MalformedCms)]
    public async Task PdfKitSigning_Verify_HostileInputs_ReportsIssuesWithoutThrowing(string attack, PdfSignatureIssueKind expected)
    {
        // Arrange: a signed document changed in place to carry the hostile value
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), cancellationToken: TestContext.Current.CancellationToken);
        var range = Assert.Single(PdfSignatureVerifier.Verify(signed).Signatures).ByteRange.ToValues();
        var options = new PdfVerificationOptions();
        switch (attack)
        {
            case "NotArray": ReplaceByteRange(signed, range, "5"); break;
            case "Negative": ReplaceByteRange(signed, range, $"[0 -1 {range[2]} {range[3]}]"); break;
            case "Overlapping": ReplaceByteRange(signed, range, $"[0 {range[2]} {range[1]} {range[3]}]"); break;
            case "OutOfFile": ReplaceByteRange(signed, range, $"[0 {range[1]} {range[2]} {range[3] + 1000}]"); break;
            case "GapNotContents": ReplaceByteRange(signed, range, $"[0 {range[1] - 10} {range[2]} {range[3]}]"); break;
            case "NonHexGap": signed[range[1] + 3] = (byte)'Z'; break;
            case "HugeContents": options = new PdfVerificationOptions { MaxSignatureContentsSize = 1024 }; break;
            case "MalformedCms": WriteGap(signed, range, [0x30, 0x03, 0x02, 0x01, 0x07]); break;
            default: WriteGap(signed, range, TwoSignerCms()); break;
        }

        // Act: verify the hostile file
        var verification = PdfSignatureVerifier.Verify(signed, options);

        // Assert: reported, not intact, never thrown
        var signature = Assert.Single(verification.Signatures);
        Assert.False(signature.IsIntact);
        Assert.Contains(signature.Issues, issue => issue.Kind == expected);
    }

    /// <summary>
    ///     Proves that a signature is bound to the dictionary and field it signed: a later, unsigned revision that adds a
    ///     field copying an existing signature's byte range and contents with its own reason, name, and time, adds a field
    ///     that points at the existing signature, or rewrites the existing signature's reason is reported, with the
    ///     signed reason shown and the spoofed one never, whether or not later changes are analyzed.
    /// </summary>
    /// <param name="attack">The kind of spoofing update.</param>
    /// <param name="analyzeChanges">Whether later revisions are analyzed.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("CopiedSignature", true)]
    [InlineData("CopiedSignature", false)]
    [InlineData("SharedValue", true)]
    [InlineData("SharedValue", false)]
    [InlineData("RewrittenReason", true)]
    [InlineData("RewrittenReason", false)]
    public async Task PdfKitSigning_Verify_SpoofedSignatureDictionary_ReportedNotCovered(string attack, bool analyzeChanges)
    {
        // Arrange: Alice signs; an unsigned update then spoofs a signature or rewrites hers
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions { Reason = "Reviewed" },
            TestContext.Current.CancellationToken);
        var spoofed = SigningTestDocuments.Update(signed, document =>
        {
            var original = SignatureFieldReader.ReadFields(document, out _).Single(field => field.IsSignature);
            var dictionary = original.ValueDictionary!;
            switch (attack)
            {
                case "CopiedSignature":
                    var copy = new PdfDictionary
                    {
                        [SignatureNames.Type] = new PdfName("Sig"),
                        ["Filter"] = dictionary["Filter"],
                        ["SubFilter"] = dictionary["SubFilter"],
                        ["ByteRange"] = dictionary["ByteRange"],
                        [SignatureNames.Contents] = dictionary[SignatureNames.Contents],
                        ["Reason"] = PdfString.FromText("APPROVED FOR RELEASE"),
                        ["Name"] = PdfString.FromText("Mallory"),
                        ["M"] = PdfString.FromText("D:20301231000000Z"),
                    };
                    SigningTestDocuments.AddField(document, "FinalApproval", document.AddObject(copy));
                    break;
                case "SharedValue":
                    SigningTestDocuments.AddField(document, "FinalApproval", new PdfReference(original.ValueId!.Value));
                    break;
                default:
                    dictionary["Reason"] = PdfString.FromText("APPROVED FOR RELEASE");
                    break;
            }
        });

        // Act: verify
        var verification = PdfSignatureVerifier.Verify(spoofed, new PdfVerificationOptions { AnalyzeChanges = analyzeChanges });

        // Assert: the spoofed or rewritten signature is not intact and never shows the spoofed text
        var spoof = verification.Signatures.Single(signature => attack == "RewrittenReason" || signature.FieldName == "FinalApproval");
        Assert.False(spoof.IsIntact);
        Assert.Contains(spoof.Issues, issue => issue.Kind == PdfSignatureIssueKind.SignatureNotCovered);
        Assert.NotEqual("APPROVED FOR RELEASE", spoof.Reason);
        Assert.NotEqual("Mallory", spoof.Name);
        if (attack != "CopiedSignature")
        {
            Assert.Equal("Reviewed", spoof.Reason);
        }

        // Alice's own signature is bound; with analysis, an update that is not a real signature is not permitted
        var alice = verification.Signatures[0];
        Assert.Equal("Reviewed", alice.Reason);
        if (attack != "RewrittenReason")
        {
            Assert.DoesNotContain(alice.Issues, issue => issue.Kind == PdfSignatureIssueKind.SignatureNotCovered);
            Assert.Equal(!analyzeChanges, alice.IsIntact);
        }
    }

    /// <summary>
    ///     Proves that an unsigned later revision cannot change what a signature is reported to be: permissions added
    ///     after Alice's approval signature naming it, permissions naming a later approval signature, and a
    ///     certification added after another signature are each reported as an approval signature with an
    ///     invalid-certification issue and no certification level, whether or not later changes are analyzed; with
    ///     analysis, the update is not a permitted change for the earlier signatures.
    /// </summary>
    /// <param name="attack">The kind of forged certification.</param>
    /// <param name="analyzeChanges">Whether later revisions are analyzed.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("PermsAddedLater", true)]
    [InlineData("PermsAddedLater", false)]
    [InlineData("PermsToLaterSignature", true)]
    [InlineData("PermsToLaterSignature", false)]
    [InlineData("CertificationAfterSignature", true)]
    [InlineData("CertificationAfterSignature", false)]
    public async Task PdfKitSigning_Verify_ForgedCertification_ReportedAsApproval(string attack, bool analyzeChanges)
    {
        // Arrange: Alice approves (and Bob approves after her); an unsigned update then claims a certification
        var token = TestContext.Current.CancellationToken;
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.FormDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions { FieldName = "Approval", Reason = "Reviewed" },
            token);
        byte[] forged;
        string target;
        switch (attack)
        {
            case "PermsAddedLater":
                forged = SigningTestDocuments.SetPermissions(signed, "Approval");
                target = "Approval";
                break;
            case "PermsToLaterSignature":
                var bob = await PdfDocumentSigner.SignAsync(
                    signed, TestCertificates.Signer(), new PdfSignatureOptions { FieldName = "Bob", Reason = "Approved" }, token);
                forged = SigningTestDocuments.SetPermissions(bob, "Bob");
                target = "Bob";
                break;
            default:
                forged = SigningTestDocuments.AddSignatureField(signed, "Mallory", certifyLevel: 3);
                target = "Mallory";
                break;
        }

        // Act: verify
        var verification = PdfSignatureVerifier.Verify(forged, new PdfVerificationOptions { AnalyzeChanges = analyzeChanges });

        // Assert: no certification is reported; the claimed one is an approval with the issue
        Assert.DoesNotContain(verification.Signatures, signature => signature.Kind == PdfSignatureKind.Certification);
        Assert.All(verification.Signatures, signature => Assert.Null(signature.CertificationLevel));
        var claimed = verification.Signatures.Single(signature => signature.FieldName == target);
        Assert.Equal(PdfSignatureKind.Approval, claimed.Kind);
        Assert.Contains(claimed.Issues, issue => issue.Kind == PdfSignatureIssueKind.InvalidCertification);

        // Alice's approval is as signed; with analysis, the forging update is another change, not a permitted one
        var alice = verification.Signatures.Single(signature => signature.FieldName == "Approval");
        Assert.Equal("Reviewed", alice.Reason);
        Assert.Equal(!analyzeChanges, alice.IsIntact);
        if (analyzeChanges)
        {
            Assert.Equal(PdfModificationLevel.Other, alice.Modifications);
            Assert.Contains(alice.Issues, issue => issue.Kind == PdfSignatureIssueKind.DisallowedChanges);
        }
    }

    /// <summary>
    ///     Proves that a legitimate certification stays the certification, with the level it signed, when a later
    ///     unsigned revision removes the catalog's permissions or points them at a later approval signature, and that,
    ///     with change analysis, that update is not permitted.
    /// </summary>
    /// <param name="attack">The kind of change to the permissions.</param>
    /// <param name="analyzeChanges">Whether later revisions are analyzed.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("Removed", true)]
    [InlineData("Removed", false)]
    [InlineData("Redirected", true)]
    [InlineData("Redirected", false)]
    public async Task PdfKitSigning_Verify_PermissionsChangedAfterCertification_NotPermitted(string attack, bool analyzeChanges)
    {
        // Arrange: Alice certifies permitting form filling; Bob may approve; an unsigned update changes the permissions
        var token = TestContext.Current.CancellationToken;
        var certified = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.FormDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions { FieldName = "Approval", Certification = PdfCertificationLevel.FormFilling, Reason = "Authored" },
            token);
        var changed = attack == "Removed"
            ? SigningTestDocuments.SetPermissions(certified, null)
            : SigningTestDocuments.SetPermissions(
                await PdfDocumentSigner.SignAsync(
                    certified,
                    TestCertificates.Signer(),
                    new PdfSignatureOptions { FieldName = "Bob", AllowNewSignatureFieldsUnderFormFillCertification = true },
                    token),
                "Bob");

        // Act: verify
        var verification = PdfSignatureVerifier.Verify(changed, new PdfVerificationOptions { AnalyzeChanges = analyzeChanges });

        // Assert: the certification is the one Alice signed, at her level; the change is not permitted with analysis
        var alice = verification.Signatures.Single(signature => signature.FieldName == "Approval");
        Assert.Equal(PdfSignatureKind.Certification, alice.Kind);
        Assert.Equal(PdfCertificationLevel.FormFilling, alice.CertificationLevel);
        Assert.Equal(!analyzeChanges, alice.IsIntact);
        if (analyzeChanges)
        {
            Assert.Equal(PdfModificationLevel.Other, alice.Modifications);
            Assert.Contains(alice.Issues, issue => issue.Kind == PdfSignatureIssueKind.DisallowedChanges);
        }

        // A redirected claim makes Bob's signature an approval with the issue, never a second certification
        if (attack == "Redirected")
        {
            var bob = verification.Signatures.Single(signature => signature.FieldName == "Bob");
            Assert.Equal(PdfSignatureKind.Approval, bob.Kind);
            Assert.Null(bob.CertificationLevel);
            Assert.Contains(bob.Issues, issue => issue.Kind == PdfSignatureIssueKind.InvalidCertification);
        }
    }

    /// <summary>
    ///     Overwrites the written byte range array with other text of the same length.
    /// </summary>
    /// <param name="file">The signed file.</param>
    /// <param name="range">The byte range values as written.</param>
    /// <param name="replacement">The replacement text (shorter than the array).</param>
    private static void ReplaceByteRange(byte[] file, IReadOnlyList<long> range, string replacement)
    {
        var written = Encoding.ASCII.GetBytes($"[0 {range[1]} {range[2]} {range[3]}");
        var offset = file.AsSpan().IndexOf(written);
        var end = Array.IndexOf(file, (byte)']', offset);
        Encoding.ASCII.GetBytes(replacement.PadRight(end - offset + 1)).CopyTo(file, offset);
    }

    /// <summary>
    ///     Overwrites the signature contents in the gap with other bytes, zero padded.
    /// </summary>
    /// <param name="file">The signed file.</param>
    /// <param name="range">The byte range values.</param>
    /// <param name="contents">The new contents.</param>
    private static void WriteGap(byte[] file, IReadOnlyList<long> range, byte[] contents)
    {
        var hex = Convert.ToHexString(contents).PadRight((int)(range[2] - range[1] - 2), '0');
        Encoding.ASCII.GetBytes(hex).CopyTo(file, range[1] + 1);
    }

    /// <summary>
    ///     Creates a detached CMS signature with two signers.
    /// </summary>
    /// <returns>The encoded CMS.</returns>
    private static byte[] TwoSignerCms()
    {
        var cms = new SignedCms(new ContentInfo([1, 2, 3]), detached: true);
        cms.ComputeSignature(new CmsSigner(TestCertificates.Rsa2048));
        cms.ComputeSignature(new CmsSigner(TestCertificates.EcP256));
        return cms.Encode();
    }
}
