using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Text;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     System tests for PdfKitSigning: signing documents and reading the signatures back.
/// </summary>
/// <remarks>
///     The tests drive the public API only (<see cref="PdfDocumentSigner"/>, <see cref="PdfSignatureVerifier"/>, the
///     signers, and the options) on documents generated with PdfKitCore, signed with throwaway certificates created in
///     memory. The signed files are checked with the library's verifier and, independently, with PdfKitCore and
///     System.Security.Cryptography.Pkcs.
/// </remarks>
public partial class PdfKitSigningTests
{
    /// <summary>
    ///     Proves that signing appends an incremental update after the unchanged original bytes, and that the signature
    ///     covers the whole new file and verifies.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Sign_UnsignedDocument_OriginalBytesUnchangedAndSignatureValid()
    {
        // Arrange: an unsigned document
        var original = SigningTestDocuments.SimpleDocument();

        // Act: sign it and verify the result
        var signed = await PdfDocumentSigner.SignAsync(
            original, TestCertificates.Signer(), cancellationToken: TestContext.Current.CancellationToken);
        var verification = PdfSignatureVerifier.Verify(signed);

        // Assert: the original bytes are a prefix, one revision was added, and the signature is intact
        Assert.Equal(original, signed[..original.Length]);
        Assert.Equal(2, verification.RevisionCount);
        var signature = Assert.Single(verification.Signatures);
        Assert.True(signature.IsIntact, string.Join("; ", signature.Issues.Select(issue => issue.Message)));
        Assert.True(signature.CoversWholeFile);
        Assert.Equal(1, signature.CoveredRevisionIndex);
        Assert.Equal("Signature1", signature.FieldName);
        Assert.Equal(PdfSignatureKind.Approval, signature.Kind);
    }

    /// <summary>
    ///     Proves that the default signature is a PAdES baseline signature: ETSI.CAdES.detached with the signer
    ///     certificate bound by signing-certificate-v2 and no CMS signing-time attribute.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Sign_CadesDefault_PadesBaselineStructure()
    {
        // Arrange: an unsigned document
        var original = SigningTestDocuments.SimpleDocument();

        // Act: sign with the defaults
        var signed = await PdfDocumentSigner.SignAsync(
            original, TestCertificates.Signer(), cancellationToken: TestContext.Current.CancellationToken);
        var signature = Assert.Single(PdfSignatureVerifier.Verify(signed).Signatures);
        var cms = DecodeCms(signed, signature);

        // Assert: the PAdES encoding and attributes
        Assert.Equal("ETSI.CAdES.detached", signature.SubFilter);
        Assert.Equal("Adobe.PPKLite", signature.Filter);
        Assert.True(signature.IsSigningCertificateBound);
        Assert.Null(signature.CmsSigningTime);
        var attributes = cms.SignerInfos[0].SignedAttributes.Cast<CryptographicAttributeObject>().Select(item => item.Oid.Value).ToList();
        Assert.Contains("1.2.840.113549.1.9.16.2.47", attributes);
        Assert.DoesNotContain("1.2.840.113549.1.9.5", attributes);
        Assert.True(signature.IsIntact);
    }

    /// <summary>
    ///     Proves that an adbe.pkcs7.detached signature records the signing time also as a CMS attribute.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Sign_Pkcs7Detached_IncludesSigningTime()
    {
        // Arrange: a fixed signing time
        var time = new DateTimeOffset(2026, 2, 3, 4, 5, 6, TimeSpan.Zero);
        var options = new PdfSignatureOptions { SubFilter = PdfSubFilter.Pkcs7Detached, SigningTime = time };

        // Act: sign with the PKCS #7 encoding
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), options, TestContext.Current.CancellationToken);
        var signature = Assert.Single(PdfSignatureVerifier.Verify(signed).Signatures);

        // Assert: the encoding and both times
        Assert.Equal("adbe.pkcs7.detached", signature.SubFilter);
        Assert.Equal(time, signature.CmsSigningTime);
        Assert.Equal(time, signature.SigningTime);
        Assert.True(signature.IsIntact);
    }

    /// <summary>
    ///     Proves that signatures made with every supported key and padding verify.
    /// </summary>
    /// <param name="key">The test key: RSA2048, RSA3072, P256, P384, or P521.</param>
    /// <param name="pss">Whether to use RSA-PSS padding.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("RSA2048", false)]
    [InlineData("RSA2048", true)]
    [InlineData("RSA3072", false)]
    [InlineData("P256", false)]
    [InlineData("P384", false)]
    [InlineData("P521", false)]
    public async Task PdfKitSigning_Sign_KeyAlgorithms_AllVerify(string key, bool pss)
    {
        // Arrange: a signer for the key
        var certificate = TestCertificates.ByName(key);
        var signer = TestCertificates.Signer(certificate, pss ? PdfSignatureAlgorithm.RsaPss : null);

        // Act: sign and verify
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), signer, cancellationToken: TestContext.Current.CancellationToken);
        var signature = Assert.Single(PdfSignatureVerifier.Verify(signed).Signatures);

        // Assert: intact, with the signer certificate and the expected signature algorithm family
        Assert.True(signature.IsIntact, string.Join("; ", signature.Issues.Select(issue => issue.Message)));
        Assert.Equal(certificate.Thumbprint, signature.SignerCertificate!.Thumbprint);
        var expected = "1.2.840.113549.1.1.1";
        if (pss)
        {
            expected = "1.2.840.113549.1.1.10";
        }
        else if (key.StartsWith('P'))
        {
            expected = "1.2.840.10045.4.3.";
        }

        Assert.StartsWith(expected, signature.SignatureAlgorithmOid, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that signatures with every supported digest algorithm verify and record their algorithm.
    /// </summary>
    /// <param name="algorithm">The digest algorithm.</param>
    /// <param name="oid">The expected digest object identifier.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(PdfDigestAlgorithm.Sha256, "2.16.840.1.101.3.4.2.1")]
    [InlineData(PdfDigestAlgorithm.Sha384, "2.16.840.1.101.3.4.2.2")]
    [InlineData(PdfDigestAlgorithm.Sha512, "2.16.840.1.101.3.4.2.3")]
    public async Task PdfKitSigning_Sign_DigestAlgorithms_AllVerify(PdfDigestAlgorithm algorithm, string oid)
    {
        // Arrange: options with the digest algorithm
        var options = new PdfSignatureOptions { DigestAlgorithm = algorithm };

        // Act: sign with an ECDSA key and verify
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(TestCertificates.EcP384), options, TestContext.Current.CancellationToken);
        var signature = Assert.Single(PdfSignatureVerifier.Verify(signed).Signatures);

        // Assert: intact with the digest algorithm
        Assert.True(signature.IsIntact);
        Assert.Equal(oid, signature.DigestAlgorithmOid);
    }

    /// <summary>
    ///     Proves that an external asynchronous signer whose certificate has no private key signs a document.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Sign_ExternalAsyncSigner_SignsWithoutPrivateKey()
    {
        // Arrange: an external signer holding the key apart from the certificate
        var signer = new AsyncTestSigner(TestCertificates.EcP256);

        // Act: sign and verify
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), signer, cancellationToken: TestContext.Current.CancellationToken);
        var signature = Assert.Single(PdfSignatureVerifier.Verify(signed).Signatures);

        // Assert: one key operation, no private key in the certificate, and an intact signature
        Assert.False(signer.Certificate.HasPrivateKey);
        Assert.Equal(1, signer.Calls);
        Assert.True(signature.IsIntact);
    }

    /// <summary>
    ///     Proves that the signature dictionary records the signing time, signer name, reason, location, and contact
    ///     information, and that verification reports them.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Verify_SignedDocument_ReportsSignatureProperties()
    {
        // Arrange: descriptive options
        var time = new DateTimeOffset(2026, 5, 6, 7, 8, 9, TimeSpan.FromHours(-5));
        var options = new PdfSignatureOptions
        {
            SigningTime = time,
            Reason = "Approved",
            Location = "Boston",
            ContactInfo = "alice@example.com",
        };

        // Act: sign and verify
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), options, TestContext.Current.CancellationToken);
        var signature = Assert.Single(PdfSignatureVerifier.Verify(signed).Signatures);

        // Assert: every entry, with the certificate's name as the signer name
        Assert.Equal(time, signature.SigningTime);
        Assert.Equal("Alice Approver", signature.Name);
        Assert.Equal("Approved", signature.Reason);
        Assert.Equal("Boston", signature.Location);
        Assert.Equal("alice@example.com", signature.ContactInfo);
        Assert.Equal("CN=Alice Approver", signature.SignerCertificate!.Subject);
        Assert.Equal(2, signature.Certificates.Count);
    }

    /// <summary>
    ///     Proves that a visible signature has a widget on the chosen page with an appearance that shows the signer
    ///     name, the date and time, and the meaning.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Sign_VisibleAppearance_ShowsNameDateAndMeaning()
    {
        // Arrange: a two-page document and a visible appearance on the second page
        var rectangle = new PdfRectangle(300, 72, 560, 142);
        var options = new PdfSignatureOptions
        {
            PageIndex = 1,
            Reason = "Approved",
            SigningTime = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
            Appearance = new PdfSignatureAppearance { Rectangle = rectangle },
        };

        // Act: sign, then read the widget back with PdfKitCore
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(pages: 2), TestCertificates.Signer(), options, TestContext.Current.CancellationToken);
        using var document = PdfDocument.Open(signed);
        var widget = document.Pages[1].Dictionary.Get<PdfArray>(SignatureNames.Annots, document)!
            .Select(item => document.Resolve<PdfDictionary>(item)!)
            .Single();
        var appearance = document.Resolve<PdfStream>(widget.Get<PdfDictionary>("AP", document)![SignatureNames.N])!;
        var content = Encoding.Latin1.GetString(appearance.GetDecodedData(document));

        // Assert: the widget rectangle and the manifestation text
        Assert.Equal(
            [300.0, 72.0, 560.0, 142.0],
            widget.Get<PdfArray>("Rect", document)!.Select(item => ((PdfNumber)item).ToDouble()));
        Assert.Contains("Signed by: Alice Approver", content, StringComparison.Ordinal);
        Assert.Contains("Date: 2026-01-02 03:04:05 +00:00", content, StringComparison.Ordinal);
        Assert.Contains("Meaning: Approved", content, StringComparison.Ordinal);
        Assert.True(Assert.Single(PdfSignatureVerifier.Verify(signed).Signatures).IsIntact);
    }

    /// <summary>
    ///     Proves that an existing empty signature field is filled rather than a new field added.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Sign_ExistingEmptyField_FillsField()
    {
        // Arrange: a form with an empty signature field
        var options = new PdfSignatureOptions { FieldName = "Approval", Appearance = new PdfSignatureAppearance() };

        // Act: sign into the field
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.FormDocument(), TestCertificates.Signer(), options, TestContext.Current.CancellationToken);
        var verification = PdfSignatureVerifier.Verify(signed);
        using var document = PdfDocument.Open(signed);
        var form = document.Resolve<PdfDictionary>(document.Catalog["AcroForm"])!;

        // Assert: the one signature is in the existing field, and the form still has two fields
        var signature = Assert.Single(verification.Signatures);
        Assert.Equal("Approval", signature.FieldName);
        Assert.True(signature.IsIntact);
        Assert.Equal(2, form.Get<PdfArray>("Fields", document)!.Count);
        Assert.Equal(3, form.Get<PdfInteger>("SigFlags", document)!.Value);
    }

    /// <summary>
    ///     Proves that the reserved space is estimated and retried once when too small, while an explicit reservation that
    ///     is too small fails without a second key operation.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Sign_PlaceholderTooSmall_ExplicitSizeThrowsEstimateRetries()
    {
        // Arrange: a timestamp client that underestimates its token, and a signer that counts its calls
        var original = SigningTestDocuments.SimpleDocument();
        var underestimated = new TestTimestampAuthority { EstimatedTokenSize = 1024, PaddingSize = 16384 };
        var retrying = new AsyncTestSigner(TestCertificates.Rsa3072);
        var explicitSigner = new AsyncTestSigner(TestCertificates.Rsa3072);
        var token = TestContext.Current.CancellationToken;

        // Act: sign once with the estimate and once with an explicit reservation that is too small
        var signed = await PdfDocumentSigner.SignAsync(
            original, retrying, new PdfSignatureOptions { TimestampClient = underestimated }, token);
        var exception = await Assert.ThrowsAsync<PdfSigningException>(() => PdfDocumentSigner.SignAsync(
            original, explicitSigner, new PdfSignatureOptions { ContentsSize = 1024 }, token));

        // Assert: the estimate path signed twice and succeeded; the explicit path signed once and named the size
        Assert.Equal(2, retrying.Calls);
        Assert.True(Assert.Single(PdfSignatureVerifier.Verify(signed).Signatures).IsIntact);
        Assert.Equal(1, explicitSigner.Calls);
        Assert.Contains("reserve at least", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that encrypted and repaired documents are refused before any key operation.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Sign_EncryptedOrRepairedDocument_Refused()
    {
        // Arrange: an encrypted fixture and a document whose cross-reference offset is broken
        var signer = new AsyncTestSigner(TestCertificates.Rsa2048);
        var encrypted = Fixtures.Load("pyhanko-encrypted-signed.pdf");
        var damaged = SigningTestDocuments.SimpleDocument();
        var marker = Encoding.ASCII.GetBytes("startxref\n");
        var position = damaged.AsSpan().LastIndexOf(marker) + marker.Length;
        damaged[position] = (byte)'9';
        using var repaired = PdfDocument.Open(damaged);
        using var stream = new MemoryStream();
        var token = TestContext.Current.CancellationToken;

        // Act / Assert: the encrypted file is unsupported and the repaired one is an invalid operation
        await Assert.ThrowsAsync<PdfUnsupportedFeatureException>(
            () => PdfDocumentSigner.SignAsync(encrypted, signer, new PdfSignatureOptions(), token));
        Assert.True(repaired.IsRepaired);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => PdfDocumentSigner.SignAsync(repaired, stream, signer, cancellationToken: token));
        Assert.Equal(0, signer.Calls);
        Assert.Equal(0, stream.Length);
    }

    /// <summary>
    ///     Proves that a created document is saved in full and then signed, leaving the document unchanged.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Sign_CreatedDocument_SavedThenSigned()
    {
        // Arrange: a created document that was never saved
        using var document = PdfDocument.Create();
        document.AddPage(SigningTestDocuments.PageSize);
        using var output = new MemoryStream();

        // Act: sign it to a stream
        var result = await PdfDocumentSigner.SignAsync(
            document, output, TestCertificates.Signer(), cancellationToken: TestContext.Current.CancellationToken);
        var verification = PdfSignatureVerifier.Verify(output.ToArray());

        // Assert: the full save and the signature revision, an intact signature, and the document still unsaved
        Assert.Equal(2, verification.RevisionCount);
        Assert.True(Assert.Single(verification.Signatures).IsIntact);
        Assert.Equal(output.Length, result.Length);
        Assert.Empty(document.Revisions);
    }

    /// <summary>
    ///     Decodes the CMS signature of a signed file.
    /// </summary>
    /// <param name="signed">The signed file.</param>
    /// <param name="signature">The signature found by the verifier.</param>
    /// <returns>The decoded CMS.</returns>
    internal static SignedCms DecodeCms(byte[] signed, PdfSignatureInfo signature)
    {
        var values = signature.ByteRange.ToValues();
        var start = (int)values[1] + 1;
        var end = (int)values[2] - 1;
        var bytes = Convert.FromHexString(Encoding.ASCII.GetString(signed, start, end - start));
        System.Formats.Asn1.AsnDecoder.ReadEncodedValue(
            bytes, System.Formats.Asn1.AsnEncodingRules.BER, out _, out _, out var consumed);
        var cms = new SignedCms();
        cms.Decode(bytes.AsSpan(0, consumed));
        return cms;
    }
}
