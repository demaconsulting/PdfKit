using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     System tests for PdfKitSigning: multi-step signing workflows, certification, and field locks.
/// </summary>
public partial class PdfKitSigningTests
{
    /// <summary>
    ///     Proves that three signers signing one after another each add a revision, and that every signature, including
    ///     the earlier ones, stays intact with the later signatures classified as signature changes.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Workflow_ThreeSequentialSigners_AllSignaturesValid()
    {
        // Arrange: an attestation and three signers, each with a visible manifestation in its own place
        var token = TestContext.Current.CancellationToken;
        var pdf = SigningTestDocuments.SimpleDocument();
        (System.Security.Cryptography.X509Certificates.X509Certificate2 Key, string Meaning)[] steps =
        [
            (TestCertificates.Rsa2048, "Authored"),
            (TestCertificates.Rsa3072, "Reviewed"),
            (TestCertificates.EcP256, "Approved"),
        ];

        // Act: each signer signs the previous signer's output
        for (var step = 0; step < steps.Length; step++)
        {
            var options = new PdfSignatureOptions
            {
                Reason = steps[step].Meaning,
                Appearance = new PdfSignatureAppearance { Rectangle = new PdfRectangle(72 + (step * 170.0), 72, 232 + (step * 170.0), 132) },
            };
            pdf = await PdfDocumentSigner.SignAsync(pdf, TestCertificates.Signer(steps[step].Key), options, token);
        }

        var verification = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { ChainPolicy = TestCertificates.TrustPolicy() });

        // Assert: four revisions, three trusted signatures covering revisions 1 to 3, later changes are signatures
        Assert.Equal(4, verification.RevisionCount);
        Assert.Equal(3, verification.Signatures.Count);
        Assert.True(verification.AreAllIntact);
        Assert.All(verification.Signatures, signature => Assert.True(signature.IsTrusted));
        Assert.Equal([1, 2, 3], verification.Signatures.Select(signature => signature.CoveredRevisionIndex!.Value));
        Assert.Equal(["Authored", "Reviewed", "Approved"], verification.Signatures.Select(signature => signature.Reason!));
        var first = verification.Signatures[0];
        Assert.False(first.CoversWholeFile);
        Assert.Equal(PdfModificationLevel.Signatures, first.Modifications);
        Assert.Equal(["Signature2", "Signature3"], first.LaterRevisions.SelectMany(change => change.AddedSignatureFields));
        Assert.True(verification.Signatures[2].CoversWholeFile);
    }

    /// <summary>
    ///     Proves that a certification permitting form filling keeps the certification and later approval signatures
    ///     intact while a form field is filled and an approval field is signed.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Workflow_CertifiedFormFillingThenApprovals_ChangesPermitted()
    {
        // Arrange: a form certified with form filling permitted
        var token = TestContext.Current.CancellationToken;
        var certified = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.FormDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions { Certification = PdfCertificationLevel.FormFilling, Reason = "Authored" },
            token);

        // Act: fill the comment field, then sign the approval field
        var filled = SigningTestDocuments.FillField(certified, "Comment", "final");
        var approved = await PdfDocumentSigner.SignAsync(
            filled,
            TestCertificates.Signer(TestCertificates.EcP384),
            new PdfSignatureOptions { FieldName = "Approval", Reason = "Approved" },
            token);
        var verification = PdfSignatureVerifier.Verify(approved);

        // Assert: both signatures intact; the certification saw form filling and a signature, both permitted
        Assert.True(verification.AreAllIntact, string.Join("; ", verification.Signatures.SelectMany(item => item.Issues).Select(issue => issue.Message)));
        var certification = verification.Signatures.Single(signature => signature.Kind == PdfSignatureKind.Certification);
        Assert.Equal(PdfCertificationLevel.FormFilling, certification.CertificationLevel);
        Assert.Equal(PdfModificationLevel.FormFilling, certification.Modifications);
        Assert.True(certification.AreChangesPermitted);
        Assert.Equal(["Comment"], certification.LaterRevisions.SelectMany(change => change.ChangedFields));
        Assert.Equal(["Approval"], certification.LaterRevisions.SelectMany(change => change.AddedSignatureFields));
    }

    /// <summary>
    ///     Proves that signing an existing signature field after a certification permitting form filling keeps it
    ///     intact, while creating a new signature field is a disallowed change unless the lenient option is set, and
    ///     that a certification permitting annotations accepts the new field.
    /// </summary>
    /// <param name="level">The certification level.</param>
    /// <param name="newField">Whether the second signature creates a new field rather than signing the existing one.</param>
    /// <param name="lenient">Whether the lenient option is set.</param>
    /// <param name="expectedIntact">Whether the certification and the document are expected to stay intact.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(PdfCertificationLevel.FormFilling, false, false, true)]
    [InlineData(PdfCertificationLevel.FormFilling, true, false, false)]
    [InlineData(PdfCertificationLevel.FormFilling, true, true, true)]
    [InlineData(PdfCertificationLevel.FormFillingAndAnnotations, true, false, true)]
    public async Task PdfKitSigning_Verify_NewSignatureFieldAfterCertification_StrictUnlessLenient(
        PdfCertificationLevel level,
        bool newField,
        bool lenient,
        bool expectedIntact)
    {
        // Arrange: a form certified at the level, then signed in an existing or a new signature field
        var token = TestContext.Current.CancellationToken;
        var certified = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.FormDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions { Certification = level, Reason = "Authored" },
            token);
        var signed = await PdfDocumentSigner.SignAsync(
            certified,
            TestCertificates.Signer(TestCertificates.EcP384),
            new PdfSignatureOptions { FieldName = newField ? "Late" : "Approval", AllowNewSignatureFieldsUnderFormFillCertification = true },
            token);

        // Act: verify with the default or the lenient option
        var verification = PdfSignatureVerifier.Verify(
            signed, new PdfVerificationOptions { AllowNewSignatureFieldsUnderFormFillCertification = lenient });

        // Assert: the late signature is intact; the certification is intact unless a new field broke form-fill permissions
        var certification = verification.Signatures.Single(signature => signature.Kind == PdfSignatureKind.Certification);
        Assert.True(verification.Signatures.Single(signature => signature.FieldName == (newField ? "Late" : "Approval")).IsIntact);
        Assert.Equal(expectedIntact, certification.IsIntact);
        Assert.Equal(expectedIntact, verification.AreAllIntact);
        Assert.Equal(
            newField && !lenient && level == PdfCertificationLevel.FormFilling,
            certification.Issues.Any(issue => issue.Kind == PdfSignatureIssueKind.DisallowedChanges));
        Assert.Equal(newField ? ["Late"] : [], certification.LaterRevisions.SelectMany(change => change.CreatedSignatureFields));
    }

    /// <summary>
    ///     Proves that a document certified with no changes permitted refuses another signature but still accepts a
    ///     document timestamp, which keeps the certification intact.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Sign_CertifiedNoChanges_RefusesFurtherSignature()
    {
        // Arrange: a document certified with no changes permitted
        var token = TestContext.Current.CancellationToken;
        var certified = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions { Certification = PdfCertificationLevel.NoChanges },
            token);
        var signer = new AsyncTestSigner(TestCertificates.EcP256);

        // Act: try another signature, then add a document timestamp
        await Assert.ThrowsAsync<PdfSigningException>(() => PdfDocumentSigner.SignAsync(certified, signer, null, token));
        var timestamped = await PdfDocumentSigner.AddDocumentTimestampAsync(certified, new TestTimestampAuthority(), null, token);
        var verification = PdfSignatureVerifier.Verify(timestamped);

        // Assert: no key operation; the certification is intact with only document security changes after it
        Assert.Equal(0, signer.Calls);
        var certification = verification.Signatures[0];
        Assert.Equal(PdfSignatureKind.Certification, certification.Kind);
        Assert.Equal(PdfCertificationLevel.NoChanges, certification.CertificationLevel);
        Assert.Equal(PdfModificationLevel.DocumentSecurity, certification.Modifications);
        Assert.True(verification.AreAllIntact);
    }

    /// <summary>
    ///     Proves that an annotation added after a certification is permitted only by the level that permits
    ///     annotations.
    /// </summary>
    /// <param name="level">The certification level.</param>
    /// <param name="permitted">Whether the annotation is expected to be permitted.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(PdfCertificationLevel.FormFilling, false)]
    [InlineData(PdfCertificationLevel.FormFillingAndAnnotations, true)]
    public async Task PdfKitSigning_Verify_AnnotationAfterCertification_PermittedOnlyAtLevel3(PdfCertificationLevel level, bool permitted)
    {
        // Arrange: a certified document with an annotation added afterwards
        var certified = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions { Certification = level },
            TestContext.Current.CancellationToken);
        var annotated = SigningTestDocuments.AddAnnotation(certified);

        // Act: verify
        var signature = Assert.Single(PdfSignatureVerifier.Verify(annotated).Signatures);

        // Assert: the change is an annotation, permitted only at level 3
        Assert.Equal(PdfModificationLevel.Annotations, signature.Modifications);
        Assert.Equal(permitted, signature.AreChangesPermitted);
        Assert.Equal(permitted, signature.IsIntact);
        Assert.True(signature.IsDigestValid);
        Assert.Equal(!permitted, signature.Issues.Any(issue => issue.Kind == PdfSignatureIssueKind.DisallowedChanges));
    }

    /// <summary>
    ///     Proves that a field lock makes a later change to a locked field not permitted, while the same change without a
    ///     lock is permitted.
    /// </summary>
    /// <param name="locked">Whether the signature locks the field.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PdfKitSigning_Sign_FieldLock_LockedFieldChangeNotPermitted(bool locked)
    {
        // Arrange: a form signed with or without a lock on the comment field, then the comment changed
        var options = new PdfSignatureOptions
        {
            FieldLock = locked ? new PdfFieldLock { Action = PdfFieldLockAction.Include, Fields = ["Comment"] } : null,
        };
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.FormDocument(), TestCertificates.Signer(), options, TestContext.Current.CancellationToken);
        var changed = SigningTestDocuments.FillField(signed, "Comment", "changed after signing");

        // Act: verify
        var signature = Assert.Single(PdfSignatureVerifier.Verify(changed).Signatures);

        // Assert: the lock is reported and decides whether the form filling is permitted
        Assert.Equal(PdfModificationLevel.FormFilling, signature.Modifications);
        Assert.Equal(locked, signature.FieldLock is not null);
        Assert.Equal(!locked, signature.AreChangesPermitted);
        Assert.Equal(!locked, signature.IsIntact);
    }

    /// <summary>
    ///     Proves that a created document with a signature field added in advance can be certified permitting form
    ///     filling, that a second signer then fills the pre-created field, and that the strict default verification
    ///     reports both signatures intact, with the second signature the only later change and no new field created.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Workflow_CertifyWithPreCreatedField_SecondSignerFillsField_AllIntactStrict()
    {
        // Arrange: a created document with an empty signature field for the reviewer
        var token = TestContext.Current.CancellationToken;
        using var document = PdfDocument.Create();
        document.AddPage(SigningTestDocuments.PageSize);
        PdfDocumentSigner.AddEmptySignatureField(document, "Reviewer", 0, new PdfRectangle(72, 72, 272, 132));

        // Act: the author certifies with form filling permitted, then the reviewer signs the prepared field
        using var certified = new MemoryStream();
        await PdfDocumentSigner.SignAsync(
            document,
            certified,
            TestCertificates.Signer(),
            new PdfSignatureOptions { Certification = PdfCertificationLevel.FormFilling, FieldName = "Author", Reason = "Authored" },
            token);
        var signed = await PdfDocumentSigner.SignAsync(
            certified.ToArray(),
            TestCertificates.Signer(TestCertificates.EcP384),
            new PdfSignatureOptions { FieldName = "Reviewer", Reason = "Reviewed", Appearance = new PdfSignatureAppearance() },
            token);
        var verification = PdfSignatureVerifier.Verify(signed, new PdfVerificationOptions { ChainPolicy = TestCertificates.TrustPolicy() });

        // Assert: both signatures intact under the strict policy; the certification saw only the reviewer's signature
        Assert.True(verification.AreAllIntact, string.Join("; ", verification.Signatures.SelectMany(item => item.Issues).Select(issue => issue.Message)));
        Assert.Equal(2, verification.Signatures.Count);
        var certification = verification.Signatures.Single(signature => signature.FieldName == "Author");
        var review = verification.Signatures.Single(signature => signature.FieldName == "Reviewer");
        Assert.Equal(PdfSignatureKind.Certification, certification.Kind);
        Assert.Equal(PdfCertificationLevel.FormFilling, certification.CertificationLevel);
        Assert.True(certification.AreChangesPermitted);
        Assert.Equal(["Reviewer"], certification.LaterRevisions.SelectMany(change => change.AddedSignatureFields));
        Assert.Empty(certification.LaterRevisions.SelectMany(change => change.CreatedSignatureFields));
        Assert.Equal("Reviewed", review.Reason);
        Assert.True(review.CoversWholeFile);
    }

    /// <summary>
    ///     Proves, end to end, that a document built with a custom Info entry and custom XMP properties keeps them
    ///     through signing: a created PDF/A-3b document is signed directly, the signature verifies and covers the whole
    ///     file, and both kinds of property read back from the signed file.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_SignedDocument_CustomProperties_Preserved()
    {
        // Arrange: a created PDF/A-3b document with an Info entry and an XMP property
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4);
        built.Info.Title = "Contract";
        built.EnablePdfA(PdfAConformance.A3b);
        built.Info.SetCustomEntry("ContractId", "C-2026-001");
        built.SetXmpProperty("https://example.com/ns/contract/1.0/", "con", "Digest", "sha256:1234", "The digest of the contract text");
        using var output = new MemoryStream();

        // Act: sign the created document and verify the result
        await PdfDocumentSigner.SignAsync(built, output, TestCertificates.Signer(), null, TestContext.Current.CancellationToken);
        var verification = PdfSignatureVerifier.Verify(output.ToArray());
        using var signed = PdfDocument.Open(output.ToArray());

        // Assert: one intact signature over the whole file, and both properties are still there
        Assert.True(verification.AreAllIntact);
        Assert.True(Assert.Single(verification.Signatures).CoversWholeFile);
        Assert.Equal("C-2026-001", signed.Info.FindText("ContractId"));
        Assert.Equal("sha256:1234", signed.FindXmpProperty("https://example.com/ns/contract/1.0/", "Digest"));
        Assert.Equal("PDF/A-3b", signed.GetXmpInfo()!.PdfA!.ToString());
    }
}
