namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The <see cref="DemaConsulting.PdfKit.Signing"/> namespace signs PDF documents and verifies their signatures.
///     <see cref="PdfDocumentSigner"/> adds a signature by incremental update, so the original bytes never change and
///     earlier signatures stay valid; the key comes from an <see cref="IPdfSigner"/> such as
///     <see cref="PdfCertificateSigner"/> (a local <see cref="System.Security.Cryptography.X509Certificates.X509Certificate2"/>),
///     and <see cref="PdfSignatureOptions"/> chooses the sub-filter (PAdES <see cref="PdfSubFilter.CadesDetached"/> or
///     <see cref="PdfSubFilter.Pkcs7Detached"/>), the digest, the visible appearance, certification, field locks, and
///     an RFC 3161 timestamp. <see cref="PdfSignatureVerifier"/> checks every signature and document timestamp.
/// </summary>
/// <remarks>
///     <para>
///         To sign with a key that never leaves a key store (a hardware token or a cloud key vault), implement
///         <see cref="IPdfSigner"/>; its <see cref="IPdfSigner.SignHashAsync"/> is awaited, so a remote call never
///         blocks a thread. A signature timestamp comes from an <see cref="IPdfTimestampClient"/>, for example
///         <see cref="PdfHttpTimestampClient"/>, and <see cref="PdfDocumentSigner"/> can also add a document timestamp
///         (<see cref="PdfDocumentTimestampOptions"/>). Failures are reported as <see cref="PdfSigningException"/>, and
///         a failure of the time-stamping authority (unreachable, timed out, an HTTP status, a rejection) as its subtype
///         <see cref="PdfTimestampException"/>, so one handler for the base catches every seal failure. Write the
///         document's custom properties (information entries and XMP properties) before signing: what was written before is
///         covered by the signature, and a property written after signing is a later revision that the signature does not
///         cover.
///     </para>
///     <para>
///         <see cref="PdfSignatureVerifier.Verify(ReadOnlyMemory{byte}, PdfVerificationOptions)"/> never throws for a bad
///         signature: it returns a <see cref="PdfSignatureVerification"/> with one <see cref="PdfSignatureInfo"/> per
///         signature, reporting the byte range, digest, CMS signature, signer certificate, timestamp
///         (<see cref="PdfTimestampInfo"/>), and what later revisions changed (<see cref="PdfRevisionChanges"/> and
///         <see cref="PdfModificationLevel"/>) judged against the certification (<see cref="PdfCertificationLevel"/>)
///         and field locks (<see cref="PdfFieldLock"/>). Problems are listed as <see cref="PdfSignatureIssue"/> items.
///         <see cref="PdfSignatureInfo.IsIntact"/> says that the signed revision, the signature, and everything done after
///         it check out: it does not mean that no bytes follow the signature, because a later signature or other change
///         the certification permits keeps it intact (<see cref="PdfSignatureInfo.CoversWholeFile"/> and
///         <see cref="PdfSignatureInfo.Modifications"/> tell what followed). It does not say whose key it was either:
///         supply trust roots in <see cref="PdfVerificationOptions"/> and read
///         <see cref="PdfSignatureInfo.IsTrusted"/> to check the signer.
///     </para>
///     <para>
///         <b>Trust and the network.</b> Verification is offline by default: <see cref="PdfVerificationOptions.TrustedRoots"/>
///         (with <see cref="PdfVerificationOptions.IntermediateCertificates"/>) trusts only the roots you give it and
///         trusts only the roots you give it and never downloads a certificate, and
///         <see cref="PdfVerificationOptions.RevocationMode"/>
///         (<see cref="PdfRevocationMode"/>) is <see cref="PdfRevocationMode.None"/> unless you choose otherwise; only
///         <see cref="PdfRevocationMode.Online"/> can reach the network, for the chains of time-stamping authorities as
///         well (a <see cref="PdfVerificationOptions.TimestampChainPolicy"/> you give is locked the same way). A chain
///         policy you give without a revocation mode is used as given and can go online. Revocation that cannot be
///         determined fails
///         closed unless <see cref="PdfVerificationOptions.AcceptUnknownRevocation"/> is set. Each signature lists what
///         was checked, not checked, or inconclusive in <see cref="PdfSignatureInfo.Checks"/>
///         (<see cref="PdfVerificationCheck"/>, <see cref="PdfCheckResult"/>), and
///         <see cref="PdfVerificationOptions.RequireWholeFileCoverage"/> requires that nothing follows the last signature.
///     </para>
///     <para>
///         <b>How do I...?</b> Start from these members; each page has the details.
///     </para>
///     <list type="bullet">
///         <item>
///             <description>
///                 Sign with a local certificate: <see cref="PdfDocumentSigner.SignAsync(ReadOnlyMemory{byte}, IPdfSigner, PdfSignatureOptions, CancellationToken)"/>
///                 with a <see cref="PdfCertificateSigner"/>; the reason, location, and signer name are in
///                 <see cref="PdfSignatureOptions"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Sign with a key in a hardware token, key vault, or remote service: implement
///                 <see cref="IPdfSigner"/> (the example shows an adapter; it receives a digest it must not hash again).
///             </description>
///         </item>
///         <item>
///             <description>
///                 Draw a visible signature: <see cref="PdfSignatureOptions.Appearance"/>
///                 (<see cref="PdfSignatureAppearance"/>, with <see cref="PdfSignatureOptions.PageIndex"/>).
///             </description>
///         </item>
///         <item>
///             <description>
///                 Prepare a field for a later signer: <see cref="PdfDocumentSigner.AddEmptySignatureField">PdfDocumentSigner.AddEmptySignatureField</see>, then sign
///                 it by <see cref="PdfSignatureOptions.FieldName"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Certify the document or lock fields: <see cref="PdfSignatureOptions.Certification"/>
///                 (<see cref="PdfCertificationLevel"/>) and <see cref="PdfSignatureOptions.FieldLock"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Timestamp: set <see cref="PdfSignatureOptions.TimestampClient"/> for a signature timestamp, or call
///                 <see cref="PdfDocumentSigner.AddDocumentTimestampAsync(ReadOnlyMemory{byte}, IPdfTimestampClient, PdfDocumentTimestampOptions, CancellationToken)"/>
///                 for a document timestamp; the client is a <see cref="PdfHttpTimestampClient"/>, or a test authority as
///                 in the example of <see cref="IPdfTimestampClient"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Verify: <see cref="PdfSignatureVerifier.Verify(ReadOnlyMemory{byte}, PdfVerificationOptions)"/>; trust
///                 roots go in <see cref="PdfVerificationOptions.TrustedRoots"/> (offline) or
///                 <see cref="PdfVerificationOptions.ChainPolicy"/>, and the findings are in
///                 <see cref="PdfSignatureInfo"/> and <see cref="PdfSignatureIssue"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 See what changed after a signature: <see cref="PdfSignatureInfo.LaterRevisions"/>
///                 (<see cref="PdfRevisionChanges"/>) and <see cref="PdfSignatureInfo.Modifications"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Get the document as it was signed: <see cref="PdfSignatureInfo.CoveredRevisionIndex"/> picks the
///                 <see cref="PdfRevision"/> of <see cref="PdfDocument.Revisions"/>, and its
///                 <see cref="PdfRevision.EndOffset"/> cuts the file.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Add a page or other content to an unsigned or signed file without changing its bytes: Core
///                 <see cref="PdfDocument.Open(ReadOnlyMemory{byte}, string, PdfOpenOptions)"/>,
///                 <see cref="PdfDocument.AddPage(PdfRectangle)"/>, and <see cref="PdfDocument.ToArray"/> with
///                 <see cref="PdfSaveMode.Incremental"/> in <see cref="PdfSaveOptions"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Handle failures: signing throws <see cref="PdfSigningException"/> (<see cref="PdfTimestampException"/> for the time-stamping authority); verification returns
///                 <see cref="PdfSignatureIssue"/> items, each with a stable code from <see cref="PdfErrorCodes"/>.
///             </description>
///         </item>
///     </list>
///     <para>
///         This package builds on the Core package (<see cref="DemaConsulting.PdfKit"/> namespace): it takes and
///         opens <see cref="PdfDocument"/> instances and relies on <c>System.Security.Cryptography.Pkcs</c> for CMS
///         and timestamp tokens. The Core types that appear in this package's signatures, such as
///         <see cref="PdfDocument"/>, <see cref="PdfRectangle"/> (the signature widget's
///         <see cref="PdfSignatureAppearance.Rectangle"/>), <see cref="PdfFont"/>, and <see cref="PdfContentBuilder"/>,
///         are not in the <c>DemaConsulting.PdfKit.Signing</c> namespace: add <c>using DemaConsulting.PdfKit;</c>
///         next to <c>using DemaConsulting.PdfKit.Signing;</c>. Encrypted documents cannot be signed, because
///         signing appends an incremental update and the Core package does not update encrypted documents incrementally, but
///         they can be verified. Embedding revocation data for
///         long-term validation is not supported.
///     </para>
/// </remarks>
/// <example>
///     Sign a one-page document with a certificate and verify the result (a self-signed certificate is used here
///     only to keep the example self-contained; use a certificate from your certificate authority):
///     <code language="csharp">
///     using System.Security.Cryptography;
///     using System.Security.Cryptography.X509Certificates;
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Signing;
///
///     using var rsa = RSA.Create(2048);
///     var request = new CertificateRequest("CN=Example Signer", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
///     using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
///
///     using var document = PdfDocument.Create();
///     document.AddPage(PdfPageSize.A4);
///
///     var signer = new PdfCertificateSigner(certificate);
///     var signed = await PdfDocumentSigner.SignAsync(
///         document.ToArray(),
///         signer,
///         new PdfSignatureOptions { Reason = "Approved", Location = "Ottawa" });
///
///     var verification = PdfSignatureVerifier.Verify(signed);
///     foreach (var signature in verification.Signatures)
///     {
///         Console.WriteLine($"{signature.FieldName}: {signature.Name}, intact {signature.IsIntact}");
///     }
///     </code>
/// </example>
/// <example>
///     A record with an attestation page, certified by its author and then approved by a second signer, verified, and
///     cut back to the document as the author signed it (an incremental update leaves every earlier byte unchanged):
///     <code language="csharp">
///     using System.Security.Cryptography;
///     using System.Security.Cryptography.X509Certificates;
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Signing;
///
///     // Self-signed certificates keep the example self-contained; use certificates from your certificate authority
///     static X509Certificate2 SelfSigned(string subject)
///     {
///         using var key = RSA.Create(2048);
///         var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
///         using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
///         return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
///     }
///
///     using var authorCertificate = SelfSigned("CN=Alice Author");
///     using var approverCertificate = SelfSigned("CN=Ann Approver");
///
///     // The unsigned record, as the application has it
///     using var draft = PdfDocument.Create();
///     draft.AddPage(PdfPageSize.Letter).BeginContent()
///         .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 720).ShowText("Batch record 42").EndText().Finish();
///     var original = draft.ToArray();
///
///     // 1. Append an attestation page by incremental update (the original bytes stay an unchanged prefix) and create the field
///     //    the approver will sign now: after a FormFilling certification a new signature field is a disallowed change
///     byte[] prepared;
///     using (var document = PdfDocument.Open(original))
///     {
///         var attestation = document.AddPage(PdfPageSize.Letter);
///         attestation.BeginContent()
///             .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 720)
///             .ShowText("I attest that this record is accurate.").EndText().Finish();
///         PdfDocumentSigner.AddEmptySignatureField(document, "Approval", pageIndex: 1, new PdfRectangle(72, 520, 272, 580));
///         prepared = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
///     }
///
///     Console.WriteLine($"Original bytes kept: {prepared.AsSpan(0, original.Length).SequenceEqual(original)}");
///
///     // 2. The author certifies the record: FormFilling permits later signatures. The visible block is drawn on the attestation page
///     var authored = await PdfDocumentSigner.SignAsync(prepared, new PdfCertificateSigner(authorCertificate), new PdfSignatureOptions
///     {
///         FieldName = "Author",
///         Reason = "Authored",
///         Certification = PdfCertificationLevel.FormFilling,
///         PageIndex = 1,
///         Appearance = new PdfSignatureAppearance { Rectangle = new PdfRectangle(72, 400, 272, 460) },
///     });
///
///     // 3. The approver signs the field that already exists, in a later revision
///     var approved = await PdfDocumentSigner.SignAsync(authored, new PdfCertificateSigner(approverCertificate), new PdfSignatureOptions
///     {
///         FieldName = "Approval",
///         Reason = "Approved",
///     });
///
///     // 4. Verify. IsIntact is not "no bytes were added after this signature": it says the signed revision, the signature, and
///     //    the later changes (the permitted second signature) all check out. CoversWholeFile tells whether anything follows.
///     //    Signatures lists the signatures in the order of their fields: sort by CoveredRevisionIndex for the signing order
///     var verification = PdfSignatureVerifier.Verify(approved);
///     foreach (var signature in verification.Signatures.OrderBy(signature =&gt; signature.CoveredRevisionIndex))
///     {
///         Console.WriteLine($"{signature.FieldName} ({signature.Kind}): intact {signature.IsIntact}, covers whole file " +
///             $"{signature.CoversWholeFile}, later changes {signature.Modifications}, trusted {signature.IsTrusted}");
///     }
///
///     // 5. The document as the author signed it: the bytes up to the end of the revision the signature covers
///     using var signedDocument = PdfDocument.Open(approved);
///     var authorSignature = verification.Signatures.Single(signature =&gt; signature.FieldName == "Author");
///     var coveredRevision = signedDocument.Revisions[authorSignature.CoveredRevisionIndex!.Value];
///     var asSigned = approved.AsMemory(0, (int)coveredRevision.EndOffset);
///     Console.WriteLine($"As signed by the author: {asSigned.Length} of {approved.Length} bytes");
///
///     // 6. Changing a signed byte is reported, not thrown
///     var tampered = (byte[])approved.Clone();
///     tampered[10] ^= 0xFF;
///     foreach (var signature in PdfSignatureVerifier.Verify(tampered).Signatures)
///     {
///         Console.WriteLine($"{signature.FieldName}: intact {signature.IsIntact}, issues {string.Join(", ", signature.Issues.Select(issue =&gt; issue.Kind))}");
///     }
///     </code>
/// </example>
internal static class NamespaceDoc
{
}
