using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the PdfDocumentSigner unit: the signing facade, its options, and results.
/// </summary>
/// <remarks>
///     The external signer and the time-stamping authority are the in-process test doubles, which record their calls;
///     results are read back with PdfKitCore.
/// </remarks>
public class PdfDocumentSignerTests
{
    /// <summary>
    ///     Proves that invalid options and arguments are refused before any key operation.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_InvalidOptions_ThrowsBeforeSigning()
    {
        // Arrange: a document, a counting signer, and invalid option sets
        var pdf = SigningTestDocuments.SimpleDocument();
        var signer = new AsyncTestSigner(TestCertificates.Rsa2048);
        var token = TestContext.Current.CancellationToken;
        PdfSignatureOptions[] invalid =
        [
            new() { FieldLock = new PdfFieldLock { Action = PdfFieldLockAction.Include } },
            new() { Appearance = new PdfSignatureAppearance { Rectangle = new PdfRectangle(0, 0, 0.5, 10) } },
            new() { Appearance = new PdfSignatureAppearance { Rectangle = new PdfRectangle(0, 0, 100, 50), FontSize = 100 } },
            new() { Appearance = new PdfSignatureAppearance() },
        ];

        // Act / Assert: each object-level problem is refused when signing, without a signature, and each scalar value
        // that is out of range is refused when it is set
        foreach (var options in invalid)
        {
            await Assert.ThrowsAsync<ArgumentException>(() => PdfDocumentSigner.SignAsync(pdf, signer, options, token));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfSignatureOptions { SubFilter = (PdfSubFilter)9 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfSignatureOptions { DigestAlgorithm = (PdfDigestAlgorithm)9 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfSignatureOptions { PageIndex = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfSignatureOptions { ContentsSize = 10 });

        await Assert.ThrowsAsync<ArgumentNullException>(() => PdfDocumentSigner.SignAsync(pdf, null!, null, token));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => PdfDocumentSigner.SignAsync(pdf, signer, new PdfSignatureOptions { PageIndex = 3 }, token));
        using var document = PdfDocument.Open(pdf);
        using var readOnlyOutput = new MemoryStream([], writable: false);
        await Assert.ThrowsAsync<ArgumentException>(() => PdfDocumentSigner.SignAsync(document, readOnlyOutput, signer, null, token));
        Assert.Equal(0, signer.Calls);
    }

    /// <summary>
    ///     Proves that a signature field whose value exists, even when it is not a readable signature dictionary,
    ///     counts as signed, so a document with such a field cannot be certified.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_CertifyWithUnreadableSignatureValue_Throws()
    {
        // Arrange: a form whose signature field has a value that is not a dictionary
        var pdf = SigningTestDocuments.Update(
            SigningTestDocuments.FormDocument(),
            document => SignatureFieldReader.ReadFields(document, out _).Single(field => field.FullName == "Approval")
                .Field["V"] = PdfString.FromText("not a signature"));
        var signer = new AsyncTestSigner(TestCertificates.Rsa2048);

        // Act / Assert: certification is refused before the signer is called; a plain signature is not
        await Assert.ThrowsAsync<PdfSigningException>(() => PdfDocumentSigner.SignAsync(
            pdf, signer, new PdfSignatureOptions { Certification = PdfCertificationLevel.FormFilling }, TestContext.Current.CancellationToken));
        Assert.Equal(0, signer.Calls);
    }

    /// <summary>
    ///     Proves that a document certified with form filling permitted refuses a new signature field before the signer is
    ///     called, signs an existing empty field, and creates the field when the opt-in is set.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_NewFieldUnderFormFillCertification_RefusedUnlessAllowed()
    {
        // Arrange: a form certified permitting form filling, and a counting signer
        var token = TestContext.Current.CancellationToken;
        var certified = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.FormDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions { Certification = PdfCertificationLevel.FormFilling },
            token);
        var signer = new AsyncTestSigner(TestCertificates.Rsa2048);

        // Act: sign a new field, then the existing empty field, then the new field with the opt-in
        var refused = await Assert.ThrowsAsync<PdfSigningException>(() => PdfDocumentSigner.SignAsync(
            certified, signer, new PdfSignatureOptions { FieldName = "Late" }, token));
        var existing = await PdfDocumentSigner.SignAsync(
            certified, signer, new PdfSignatureOptions { FieldName = "Approval" }, token);
        var created = await PdfDocumentSigner.SignAsync(
            certified, signer, new PdfSignatureOptions { FieldName = "Late", AllowNewSignatureFieldsUnderFormFillCertification = true }, token);

        // Assert: the refusal names the field and came before any key operation; the other two signed
        Assert.Contains("Late", refused.Message, StringComparison.Ordinal);
        Assert.Equal(2, signer.Calls);
        Assert.True(PdfSignatureVerifier.Verify(existing).AreAllIntact);
        Assert.Equal(["Late"], PdfSignatureVerifier.Verify(created, new PdfVerificationOptions { AllowNewSignatureFieldsUnderFormFillCertification = true })
            .Signatures.Where(signature => signature.Kind == PdfSignatureKind.Approval).Select(signature => signature.FieldName));
    }

    /// <summary>
    ///     Proves that the effective certification is the one the first signed revision recorded: an unsigned update that
    ///     removes or redirects <c>/Perms /DocMDP</c> does not lift a no-changes certification.
    /// </summary>
    /// <param name="tamper">How the later unsigned update changes the permissions.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("Removed")]
    [InlineData("Redirected")]
    public async Task PdfDocumentSigner_SignAsync_CertificationPermsTamperedLater_StillRefused(string tamper)
    {
        // Arrange: a document certified with no changes permitted, then an unsigned update that tampers with /Perms
        var token = TestContext.Current.CancellationToken;
        var certified = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.FormDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions { Certification = PdfCertificationLevel.NoChanges },
            token);
        var tampered = tamper == "Removed"
            ? SigningTestDocuments.SetPermissions(certified, null)
            : SigningTestDocuments.Update(certified, document => document.Catalog["Perms"] = new PdfDictionary
            {
                ["DocMDP"] = document.AddObject(new PdfDictionary { [SignatureNames.Type] = new PdfName("Sig") }),
            });
        var signer = new AsyncTestSigner(TestCertificates.Rsa2048);

        // Act / Assert: signing is refused before the signer is called
        await Assert.ThrowsAsync<PdfSigningException>(() => PdfDocumentSigner.SignAsync(
            tampered, signer, new PdfSignatureOptions { FieldName = "Approval" }, token));
        Assert.Equal(0, signer.Calls);
    }

    /// <summary>
    ///     Proves that the covered revision's certification is matched by the signature value's object identity, not by the
    ///     field's mutable name: an unsigned update that renames the certifying field and removes <c>/Perms /DocMDP</c>
    ///     does not lift a no-changes certification.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_CertifyingFieldRenamedLater_StillRefused()
    {
        // Arrange: a document certified with no changes permitted, then an unsigned update that renames the signed field
        // and removes the permissions
        var token = TestContext.Current.CancellationToken;
        var certified = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.FormDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions { Certification = PdfCertificationLevel.NoChanges },
            token);
        var tampered = SigningTestDocuments.Update(certified, document =>
        {
            SignatureFieldReader.ReadFields(document, out _).Single(field => field.FullName == "Signature1")
                .Field["T"] = PdfString.FromText("Renamed");
            document.Catalog.Remove("Perms");
        });
        var signer = new AsyncTestSigner(TestCertificates.Rsa2048);
        using (var reopened = PdfDocument.Open(tampered))
        {
            Assert.Contains(SignatureFieldReader.ReadFields(reopened, out _), field => field.FullName == "Renamed" && field.IsSignature);
            Assert.Null(SignatureFieldReader.GetDocMdpId(reopened));
        }

        // Act / Assert: signing a new field is refused before the signer is called
        await Assert.ThrowsAsync<PdfSigningException>(() => PdfDocumentSigner.SignAsync(
            tampered, signer, new PdfSignatureOptions { FieldName = "Late" }, token));
        Assert.Equal(0, signer.Calls);
    }

    /// <summary>
    ///     Proves that a seekable output stream that already holds longer content ends up holding exactly the signed
    ///     file, without stale trailing bytes.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_LongerExistingStream_TruncatedToSignedFile()
    {
        // Arrange: a document and a stream at position 0 that holds far more bytes than the signed file
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        using var output = new MemoryStream();
        await output.WriteAsync(new byte[2_000_000], TestContext.Current.CancellationToken);
        output.Position = 0;

        // Act: sign into the stream
        var result = await PdfDocumentSigner.SignAsync(
            document, output, TestCertificates.Signer(), null, TestContext.Current.CancellationToken);

        // Assert: the stream is exactly the signed file, which verifies
        Assert.Equal(result.Length, output.Length);
        Assert.True(PdfSignatureVerifier.Verify(output.ToArray()).AreAllIntact);
    }

    /// <summary>
    ///     Proves that a seekable output stream that is not at position 0 is refused before anything is written.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_OutputNotAtStart_Throws()
    {
        // Arrange: a document and a seekable stream already holding bytes
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        using var output = new MemoryStream();
        output.Write([1, 2, 3]);
        var signer = new AsyncTestSigner(TestCertificates.Rsa2048);

        // Act / Assert: signing and adding a document timestamp are refused, with nothing signed or written
        await Assert.ThrowsAsync<ArgumentException>(
            () => PdfDocumentSigner.SignAsync(document, output, signer, null, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(
            () => PdfDocumentSigner.AddDocumentTimestampAsync(document, output, new TestTimestampAuthority(), null, TestContext.Current.CancellationToken));
        Assert.Equal(0, signer.Calls);
        Assert.Equal(3, output.Length);
    }

    /// <summary>
    ///     Proves that cancellation stops signing, and that a signer failure is wrapped and nothing is written.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_CanceledOrSignerFails_NothingWritten()
    {
        // Arrange: a canceled token, a failing signer, and an output stream
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        using var output = new MemoryStream();
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        var failing = new AsyncTestSigner(TestCertificates.Rsa2048, TestSignerBehavior.Throws);

        // Act: sign with each
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => PdfDocumentSigner.SignAsync(document, output, new AsyncTestSigner(TestCertificates.Rsa2048), null, canceled.Token));
        var exception = await Assert.ThrowsAsync<PdfSigningException>(
            () => PdfDocumentSigner.SignAsync(document, output, failing, null, TestContext.Current.CancellationToken));

        // Assert: the cause is kept and the output is empty
        Assert.IsType<System.Security.Cryptography.CryptographicException>(exception.InnerException);
        Assert.Equal(0, output.Length);
    }

    /// <summary>
    ///     Proves that the signature dictionary holds its entries, the result describes what was written, and pending
    ///     edits of the document are saved as their own revision before the signature.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_PendingEdits_SavedAsOwnRevisionWithResult()
    {
        // Arrange: an opened document with a pending edit
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        document.Info.Title = "Edited before signing";
        using var output = new MemoryStream();
        var time = new DateTimeOffset(2026, 3, 3, 3, 3, 3, 500, TimeSpan.Zero);

        // Act: sign with a reason and a time with milliseconds
        var result = await PdfDocumentSigner.SignAsync(
            document, output, TestCertificates.Signer(), new PdfSignatureOptions { Reason = "Approved", SigningTime = time }, TestContext.Current.CancellationToken);
        using var signed = PdfDocument.Open(output.ToArray());
        var field = SignatureFieldReader.ReadFields(signed, out _).Single();
        var signature = field.ValueDictionary!;

        // Assert: three revisions, the dictionary entries, and the result
        Assert.Equal(3, signed.Revisions.Count);
        Assert.Equal("Edited before signing", signed.Info.Title);
        Assert.Equal(new PdfName("Sig"), signature[SignatureNames.Type]);
        Assert.Equal(new PdfName("Adobe.PPKLite"), signature["Filter"]);
        Assert.Equal(new PdfName("ETSI.CAdES.detached"), signature["SubFilter"]);
        Assert.Equal("Alice Approver", signature.Get<PdfString>("Name")!.ToText());
        Assert.Equal("Approved", signature.Get<PdfString>("Reason")!.ToText());
        Assert.Equal("Signature1", result.FieldName);
        Assert.Equal(new DateTimeOffset(2026, 3, 3, 3, 3, 3, TimeSpan.Zero), result.SigningTime);
        Assert.Equal(output.Length, result.Length);
        Assert.Equal(signature.Get<PdfArray>("ByteRange")!.Select(item => ((PdfInteger)item).Value), result.ByteRange.ToValues());
        Assert.Equal(2, result.ByteRange.Count);
        Assert.Equal(0, result.ByteRange[0].Offset);
        Assert.Equal(output.Length, result.ByteRange[1].Offset + result.ByteRange[1].Length);
        Assert.True(result.SignatureSize <= result.ContentsSize);
        Assert.Null(result.TimestampTime);
    }

    /// <summary>
    ///     Proves that certification is refused after another signature, and that the lock of an existing field is
    ///     always applied: when no lock is given or the same lock is given, while a different requested lock is refused.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_PermissionRules_EnforcedAndLocksApplied()
    {
        // Arrange: a signed document, and a form whose approval field locks the comment field
        var token = TestContext.Current.CancellationToken;
        var signed = await PdfDocumentSigner.SignAsync(SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), null, token);
        var commentLock = new PdfFieldLock { Action = PdfFieldLockAction.Include, Fields = ["Comment"] };
        var form = SigningTestDocuments.FormDocument(commentLock);
        var signer = new AsyncTestSigner(TestCertificates.Rsa2048);

        // Act: certify the signed document, sign the locked field with a weaker lock, with no lock, and with the same lock
        await Assert.ThrowsAsync<PdfSigningException>(() => PdfDocumentSigner.SignAsync(
            signed, TestCertificates.Signer(), new PdfSignatureOptions { Certification = PdfCertificationLevel.FormFilling }, token));
        var weaker = new PdfSignatureOptions
        {
            FieldName = "Approval",
            FieldLock = new PdfFieldLock { Action = PdfFieldLockAction.Include, Fields = ["Other"] },
        };
        var refused = await Assert.ThrowsAsync<PdfSigningException>(() => PdfDocumentSigner.SignAsync(form, signer, weaker, token));
        var locked = await PdfDocumentSigner.SignAsync(form, TestCertificates.Signer(), new PdfSignatureOptions { FieldName = "Approval" }, token);
        var same = await PdfDocumentSigner.SignAsync(
            form, TestCertificates.Signer(), new PdfSignatureOptions { FieldName = "Approval", FieldLock = commentLock }, token);

        // Assert: the refusal names the field before the signer is called; the field's lock became the FieldMDP lock
        Assert.Contains("Approval", refused.Message, StringComparison.Ordinal);
        Assert.Equal(0, signer.Calls);
        static string[] ReadLockedFields(byte[] file)
        {
            using var document = PdfDocument.Open(file);
            var signature = SignatureFieldReader.ReadFields(document, out _).Single(field => field.FullName == "Approval").ValueDictionary!;
            return [.. SignatureFieldReader.GetFieldLock(document, signature)!.Fields];
        }

        Assert.Equal(["Comment"], ReadLockedFields(locked));
        Assert.Equal(["Comment"], ReadLockedFields(same));
    }

    /// <summary>
    ///     Proves that a document timestamp with a token that does not cover the document is refused, and that a valid
    ///     one reports the authority's time.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_AddDocumentTimestampAsync_TokenChecked()
    {
        // Arrange: a document, a wrong and a correct authority
        var pdf = SigningTestDocuments.SimpleDocument();
        var token = TestContext.Current.CancellationToken;
        var authority = new TestTimestampAuthority();
        using var document = PdfDocument.Open(pdf);
        using var output = new MemoryStream();

        // Act: timestamp with both
        await Assert.ThrowsAsync<PdfTimestampException>(() => PdfDocumentSigner.AddDocumentTimestampAsync(
            pdf, new TestTimestampAuthority { Fault = TestTimestampFault.WrongImprint }, null, token));
        var result = await PdfDocumentSigner.AddDocumentTimestampAsync(document, output, authority, new PdfDocumentTimestampOptions { FieldName = "Stamp" }, token);

        // Assert: the authority's time and the field name
        Assert.Equal(authority.Time, result.SigningTime);
        Assert.Equal(authority.Time, result.TimestampTime);
        Assert.Equal("Stamp", result.FieldName);
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfDocumentTimestampOptions { ContentsSize = 1 });
    }

    /// <summary>
    ///     Proves that a timeout of the authority while the caller did not cancel is a timestamp failure of kind
    ///     timed out, not a cancellation, and that the caller's own cancellation stays a cancellation.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_TimestampTimeout_NotReportedAsCancellation()
    {
        // Arrange: an authority that times out, and one that times out because the caller canceled
        var pdf = SigningTestDocuments.SimpleDocument();
        var timedOut = new FailingTimestampClient(new TaskCanceledException("timed out"));
        using var source = new CancellationTokenSource();
        var canceled = new FailingTimestampClient(token =>
        {
            source.Cancel();
            return new TaskCanceledException("canceled", null, token);
        });

        // Act
        var timeout = await Assert.ThrowsAsync<PdfTimestampException>(() => PdfDocumentSigner.SignAsync(
            pdf, TestCertificates.Signer(), new PdfSignatureOptions { TimestampClient = timedOut }, TestContext.Current.CancellationToken));
        var cancellation = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PdfDocumentSigner.SignAsync(
            pdf, TestCertificates.Signer(), new PdfSignatureOptions { TimestampClient = canceled }, source.Token));

        // Assert: the first is a seal failure of kind timed out that a base handler catches; the second is a cancellation
        Assert.Equal(PdfTimestampFailureKind.TimedOut, timeout.Kind);
        Assert.IsAssignableFrom<PdfSigningException>(timeout);
        Assert.IsNotAssignableFrom<PdfException>(cancellation);
    }

    /// <summary>
    ///     Proves that a timeout of the signer while the caller did not cancel is a signing failure, and that the
    ///     caller's own cancellation of the signer stays a cancellation.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_SignerTimeout_NotReportedAsCancellation()
    {
        // Arrange: a signer that times out without the caller canceling, and a canceled token for the second call
        var pdf = SigningTestDocuments.SimpleDocument();
        var inner = TestCertificates.Signer();
        var timingOut = new TimeoutSigner(inner);
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();

        // Act
        var failure = await Assert.ThrowsAsync<PdfSigningException>(() => PdfDocumentSigner.SignAsync(
            pdf, timingOut, null, TestContext.Current.CancellationToken));
        var cancellation = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PdfDocumentSigner.SignAsync(
            pdf, timingOut, null, canceled.Token));

        // Assert: a signing failure with the timeout as its cause; the canceled call is a cancellation
        Assert.IsAssignableFrom<OperationCanceledException>(failure.InnerException);
        Assert.IsNotAssignableFrom<PdfException>(cancellation);
    }

    /// <summary>
    ///     Proves that the failure of the authority while adding a document timestamp is a timestamp exception with the
    ///     cause as its inner exception, which a handler for the signing exception catches.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_AddDocumentTimestampAsync_AuthorityFails_RaisesTimestampException()
    {
        // Arrange: an authority that cannot be reached
        var pdf = SigningTestDocuments.SimpleDocument();
        var cause = new HttpRequestException("connection refused");

        // Act: add a document timestamp
        var exception = await Assert.ThrowsAsync<PdfTimestampException>(() => PdfDocumentSigner.AddDocumentTimestampAsync(
            pdf, new FailingTimestampClient(cause), null, TestContext.Current.CancellationToken));

        // Assert: kind, cause, and hierarchy
        Assert.Equal(PdfTimestampFailureKind.Unreachable, exception.Kind);
        Assert.Same(cause, exception.InnerException);
        Assert.IsAssignableFrom<PdfSigningException>(exception);
    }

    /// <summary>
    ///     Proves that an empty signature field is added to the document in memory, then saved with the document, and
    ///     is found as an empty signature field by a later signer, which fills it.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_AddEmptySignatureField_NewField_SavedAndFilledLater()
    {
        // Arrange: a document and a counting signer
        var token = TestContext.Current.CancellationToken;
        var signer = new AsyncTestSigner(TestCertificates.Rsa2048);
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var area = new PdfRectangle(72, 100, 272, 160);

        // Act: add the field, save it incrementally, and sign it
        PdfDocumentSigner.AddEmptySignatureField(document, "Reviewer", 0, area);
        var saved = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        var signed = await PdfDocumentSigner.SignAsync(
            saved, signer, new PdfSignatureOptions { FieldName = "Reviewer", Appearance = new PdfSignatureAppearance() }, token);

        // Assert: the saved field is empty, and signing it fills it in its own rectangle without a second field
        using var reopened = PdfDocument.Open(saved);
        var empty = Assert.Single(SignatureFieldReader.ReadFields(reopened, out _));
        Assert.True(empty.IsSignature);
        Assert.Null(empty.Value);
        using var result = PdfDocument.Open(signed);
        var filled = Assert.Single(SignatureFieldReader.ReadFields(result, out _));
        Assert.Equal("Reviewer", filled.FullName);
        Assert.NotNull(filled.Value);
        Assert.Equal([72.0, 100.0, 272.0, 160.0], filled.Field.Get<PdfArray>("Rect")!.Select(item => ((PdfNumber)item).ToDouble()));
        Assert.True(PdfSignatureVerifier.Verify(signed).AreAllIntact);
    }

    /// <summary>
    ///     Proves that invalid requests to add an empty signature field are refused and change nothing: null arguments,
    ///     a rectangle under one point, an invalid lock, a name in use, an encrypted document, and a document
    ///     certified at a level that forbids new fields, while a document certified with annotations permitted accepts
    ///     the field.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_AddEmptySignatureField_InvalidRequests_RefusedWithoutEdit()
    {
        // Arrange: the form document, an encrypted fixture, and documents certified at levels 2 and 3
        var token = TestContext.Current.CancellationToken;
        using var form = PdfDocument.Open(SigningTestDocuments.FormDocument());
        using var encrypted = PdfDocument.Open(Fixtures.Load("pyhanko-encrypted-signed.pdf"));
        using var formFilling = PdfDocument.Open(await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions { Certification = PdfCertificationLevel.FormFilling },
            token));
        using var annotations = PdfDocument.Open(await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(),
            TestCertificates.Signer(),
            new PdfSignatureOptions { Certification = PdfCertificationLevel.FormFillingAndAnnotations },
            token));

        // Act / Assert: each invalid request is refused
        Assert.Throws<ArgumentNullException>(() => PdfDocumentSigner.AddEmptySignatureField(null!, "Late"));
        Assert.Throws<ArgumentNullException>(() => PdfDocumentSigner.AddEmptySignatureField(form, null!));
        Assert.Throws<ArgumentException>(() => PdfDocumentSigner.AddEmptySignatureField(form, "Late", 0, new PdfRectangle(0, 0, 0.5, 10)));
        Assert.Throws<ArgumentException>(() => PdfDocumentSigner.AddEmptySignatureField(
            form, "Late", 0, null, new PdfFieldLock { Action = PdfFieldLockAction.Include }));
        Assert.Throws<ArgumentException>(() => PdfDocumentSigner.AddEmptySignatureField(form, "a.b"));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfDocumentSigner.AddEmptySignatureField(form, "Late", 3));
        Assert.Throws<PdfSigningException>(() => PdfDocumentSigner.AddEmptySignatureField(form, "Approval"));
        Assert.Throws<PdfUnsupportedFeatureException>(() => PdfDocumentSigner.AddEmptySignatureField(encrypted, "Late"));
        Assert.Throws<PdfSigningException>(() => PdfDocumentSigner.AddEmptySignatureField(formFilling, "Late"));
        Assert.Equal(2, SignatureFieldReader.ReadFields(form, out _).Count);
        Assert.Single(SignatureFieldReader.ReadFields(formFilling, out _));

        // Act: a certification that permits annotations accepts a new field
        PdfDocumentSigner.AddEmptySignatureField(annotations, "Late");

        // Assert: the field is added
        Assert.Contains(SignatureFieldReader.ReadFields(annotations, out _), field => field.FullName == "Late");
    }

    /// <summary>
    ///     Proves that a custom Info entry and custom XMP properties of a PDF/A-3b document survive signing: the signed
    ///     file starts with the unsigned bytes, both stores read back exactly, the signature is intact and covers the
    ///     whole file, and the PDF/A checker still finds nothing in the unsigned and the signed file.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_CustomInfoAndXmpProperties_ReadBackAndSignatureIntact()
    {
        // Arrange: a saved PDF/A-3b document with an Info entry and properties in two namespaces
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4);
        built.Info.Title = "Report";
        built.EnablePdfA(PdfAConformance.A3b);
        built.Info.SetCustomEntry("SourceId", "A-42");
        built.SetXmpProperty("https://example.com/ns/report/1.0/", "rep", "Digest", "sha256:9f2c", "The digest of the source text");
        built.SetXmpProperty("https://example.com/ns/audit/1.0/", "aud", "Approver", "Jane & Partners");
        var unsigned = built.ToArray();

        // Act: sign the saved bytes and verify
        var signedBytes = await PdfDocumentSigner.SignAsync(unsigned, TestCertificates.Signer(), null, TestContext.Current.CancellationToken);
        var verification = PdfSignatureVerifier.Verify(signedBytes);
        using var signed = PdfDocument.Open(signedBytes);
        using var before = PdfDocument.Open(unsigned);

        // Assert: the signature is intact over the whole file, which starts with the unsigned bytes
        Assert.True(signedBytes.AsSpan().StartsWith(unsigned));
        var signature = Assert.Single(verification.Signatures);
        Assert.True(signature.IsIntact);
        Assert.True(signature.CoversWholeFile);

        // Assert: both stores read back exactly from the signed file, and PDF/A is still checked clean
        Assert.Equal("A-42", signed.Info.FindText("SourceId"));
        Assert.Equal("sha256:9f2c", signed.FindXmpProperty("https://example.com/ns/report/1.0/", "Digest"));
        Assert.Equal("Jane & Partners", signed.FindXmpProperty("https://example.com/ns/audit/1.0/", "Approver"));
        Assert.Empty(PdfAChecker.Check(before));
        Assert.Empty(PdfAChecker.Check(signed));
    }

    /// <summary>
    ///     Proves that properties set on an opened document that is then signed become their own revision before the
    ///     signature, so the signature covers them: the file has three revisions, the values read back, and the
    ///     signature covers the whole file.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_PendingPropertyEditsOnOpenedDocument_BecomeOwnRevisionBeforeSignature()
    {
        // Arrange: an opened document with a pending Info entry and a pending XMP property
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        document.Info.SetCustomEntry("SourceId", "A-42");
        document.SetXmpProperty("https://example.com/ns/report/1.0/", "rep", "Digest", "pending");
        using var output = new MemoryStream();

        // Act
        await PdfDocumentSigner.SignAsync(document, output, TestCertificates.Signer(), null, TestContext.Current.CancellationToken);
        var verification = PdfSignatureVerifier.Verify(output.ToArray());
        using var signed = PdfDocument.Open(output.ToArray());

        // Assert: the edits are revision 2 and the signature revision 3, and the signature covers both
        Assert.Equal(3, signed.Revisions.Count);
        var signature = Assert.Single(verification.Signatures);
        Assert.Equal(2, signature.CoveredRevisionIndex);
        Assert.True(signature.IsIntact);
        Assert.True(signature.CoversWholeFile);
        Assert.Equal("A-42", signed.Info.FindText("SourceId"));
        Assert.Equal("pending", signed.FindXmpProperty("https://example.com/ns/report/1.0/", "Digest"));
    }

    /// <summary>
    ///     Proves what "write before signing" means: a property written after the signature becomes a later revision,
    ///     which the signature does not cover and which the change analysis classifies as another change that no
    ///     signature permits, so the signature no longer counts as intact (its digest and signature value still verify,
    ///     and the signed revision still holds the signed value), and the later value is readable.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfDocumentSigner_SignAsync_PropertyWrittenAfterSigning_IsLaterRevisionNotPermittedAndNotWholeFile()
    {
        // Arrange: a signed document that has one property
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4);
        built.SetXmpProperty("https://example.com/ns/report/1.0/", "rep", "Digest", "signed value");
        var signedBytes = await PdfDocumentSigner.SignAsync(built.ToArray(), TestCertificates.Signer(), null, TestContext.Current.CancellationToken);
        using var opened = PdfDocument.Open(signedBytes);

        // Act: change the property and save incrementally
        opened.SetXmpProperty("https://example.com/ns/report/1.0/", "rep", "Digest", "later value");
        var updated = opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        var verification = PdfSignatureVerifier.Verify(updated);
        var withoutAnalysis = PdfSignatureVerifier.Verify(updated, new PdfVerificationOptions { AnalyzeChanges = false });
        using var reopened = PdfDocument.Open(updated);
        using var original = PdfDocument.Open(signedBytes);

        // Assert: the signed bytes still verify, but one later revision follows that no signature permits, so the
        // signature is not intact unless the analysis of later changes is switched off
        var signature = Assert.Single(verification.Signatures);
        Assert.True(signature.IsDigestValid);
        Assert.True(signature.IsSignatureValid);
        Assert.False(signature.CoversWholeFile);
        Assert.Single(signature.LaterRevisions);
        Assert.Equal(PdfModificationLevel.Other, signature.Modifications);
        Assert.False(signature.AreChangesPermitted);
        Assert.False(signature.IsIntact);
        Assert.True(Assert.Single(withoutAnalysis.Signatures).IsIntact);

        // Assert: the later value is read from the update and the signed value from the signed revision
        Assert.Equal("later value", reopened.FindXmpProperty("https://example.com/ns/report/1.0/", "Digest"));
        Assert.Equal("signed value", original.FindXmpProperty("https://example.com/ns/report/1.0/", "Digest"));
    }

    /// <summary>
    ///     A signer that has a real certificate but whose signing call always times out (a cancellation exception that
    ///     the caller did not request).
    /// </summary>
    /// <param name="inner">The signer that supplies the certificate and algorithm.</param>
    private sealed class TimeoutSigner(IPdfSigner inner) : IPdfSigner
    {
        /// <inheritdoc />
        public X509Certificate2 Certificate => inner.Certificate;

        /// <inheritdoc />
        public IReadOnlyList<X509Certificate2> CertificateChain => inner.CertificateChain;

        /// <inheritdoc />
        public PdfSignatureAlgorithm SignatureAlgorithm => inner.SignatureAlgorithm;

        /// <inheritdoc />
        public Task<byte[]> SignHashAsync(
            ReadOnlyMemory<byte> hash,
            PdfDigestAlgorithm digestAlgorithm,
            CancellationToken cancellationToken) =>
            Task.FromException<byte[]>(new TaskCanceledException("The signing service timed out."));
    }
}
