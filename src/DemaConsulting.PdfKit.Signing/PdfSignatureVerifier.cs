using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     Verifies the signatures and document timestamps of a PDF document.
/// </summary>
/// <remarks>
///     <para>
///         Every signature field with a value is checked: its byte range (exactly one revision except the signature
///         contents, which are taken from the raw file so encrypted documents verify too), the digest of the covered
///         bytes, the CMS signature (System.Security.Cryptography.Pkcs, signature only), the PAdES signing-certificate
///         binding, the signature timestamp or document timestamp token, and, when the caller supplies a chain policy,
///         the certificate chains. The revisions after each signature are compared with the revision it covers and
///         classified (signatures, form filling, annotations, other), and the changes are judged against the
///         document's certification level and the signature's field lock.
///     </para>
///     <para>
///         Trust is never implied: chains are only evaluated under the caller's policy. Documents are untrusted input:
///         problems in a signature are reported as issues and never thrown, and the work is bounded by the limits of
///         <see cref="PdfVerificationOptions"/>. Only a document that cannot be opened at all (or a wrong password)
///         throws. Stateless and thread-safe.
///     </para>
/// </remarks>
public static class PdfSignatureVerifier
{
    /// <summary>
    ///     Verifies the signatures of a PDF file held in memory.
    /// </summary>
    /// <param name="pdf">The PDF file.</param>
    /// <param name="options">The verification options; null for the defaults (no trust evaluation).</param>
    /// <returns>The findings for every signature and document timestamp.</returns>
    /// <exception cref="ArgumentException">Thrown when the options' limits are invalid.</exception>
    /// <exception cref="PdfFormatException">Thrown when the data cannot be read as a PDF document.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static PdfSignatureVerification Verify(ReadOnlyMemory<byte> pdf, PdfVerificationOptions? options = null)
    {
        options ??= new PdfVerificationOptions();
        options.Validate();
        using var document = PdfDocument.Open(pdf, options.Password);

        // The signature fields; a damaged or oversized field tree is reported, not thrown
        var issues = new List<PdfSignatureIssue>();
        IReadOnlyList<SignatureFieldEntry> fields;
        try
        {
            fields = SignatureFieldReader.ReadFields(document, out var isTruncated);
            if (isTruncated)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.MalformedSignature, "The form field tree is too large or too deep; it was read in part."));
            }
        }
        catch (PdfException ex)
        {
            fields = [];
            issues.Add(new PdfSignatureIssue(PdfSignatureIssueKind.MalformedSignature, "The form fields cannot be read: " + ex.Message));
        }

        // The certification signature and level apply to every signature
        PdfDictionary? docMdp = null;
        PdfObjectId? docMdpId = null;
        PdfCertificationLevel? certification = null;
        try
        {
            docMdp = SignatureFieldReader.GetDocMdpSignature(document, out docMdpId);
            certification = docMdp is null
                ? null
                : SignatureFieldReader.GetCertificationLevel(document, docMdp) ?? PdfCertificationLevel.FormFilling;
        }
        catch (PdfException ex)
        {
            issues.Add(new PdfSignatureIssue(PdfSignatureIssueKind.MalformedSignature, "The permissions cannot be read: " + ex.Message));
        }

        // Each signed field, bounded
        // A signature field whose value exists but cannot be read as a dictionary is reported, not skipped
        var signed = fields.Where(field => field.IsSignature && field.Value is not null and not PdfNull).ToList();
        if (signed.Count > options.MaxSignatures)
        {
            issues.Add(new PdfSignatureIssue(
                PdfSignatureIssueKind.MalformedSignature, $"Only the first {options.MaxSignatures} signatures were verified."));
        }

        var context = new VerificationContext(pdf, document, options, docMdp, docMdpId, certification);
        var signatures = signed.Take(options.MaxSignatures).Select(context.VerifySignature).ToList();
        return new PdfSignatureVerification
        {
            Signatures = signatures.AsReadOnly(),
            RevisionCount = document.Revisions.Count,
            IsEncrypted = document.IsEncrypted,
            Issues = issues.AsReadOnly(),
        };
    }

    /// <summary>
    ///     Verifies the signatures of a PDF file read from a stream.
    /// </summary>
    /// <remarks>
    ///     The stream is read from its current position to its end into memory; it is not closed.
    /// </remarks>
    /// <param name="stream">The readable stream; must not be null.</param>
    /// <param name="options">The verification options; null for the defaults.</param>
    /// <returns>The findings.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the stream is not readable or the options are invalid.</exception>
    /// <exception cref="IOException">Thrown when reading the stream fails.</exception>
    /// <exception cref="PdfFormatException">Thrown when the data cannot be read as a PDF document.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static PdfSignatureVerification Verify(Stream stream, PdfVerificationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead)
        {
            throw new ArgumentException("The stream must be readable.", nameof(stream));
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return Verify(buffer.ToArray(), options);
    }

    /// <summary>
    ///     Validates a certificate chain under a copy of the caller's policy, with the embedded certificates as extras.
    /// </summary>
    /// <param name="certificate">The end certificate.</param>
    /// <param name="extra">The certificates embedded in the signature or token.</param>
    /// <param name="policy">The caller's policy.</param>
    /// <returns>The chain result with independent certificate copies.</returns>
    internal static PdfChainValidation ValidateChain(
        X509Certificate2 certificate,
        IEnumerable<X509Certificate2> extra,
        X509ChainPolicy policy)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy = policy.Clone();
        chain.ChainPolicy.ExtraStore.AddRange(extra.ToArray());
        var isValid = chain.Build(certificate);

        // Copy the elements, so the result outlives the chain
        var elements = new List<X509Certificate2>();
        foreach (var elementCertificate in chain.ChainElements.Select(element => element.Certificate))
        {
            elements.Add(X509CertificateLoader.LoadCertificate(elementCertificate.RawData));
            elementCertificate.Dispose();
        }

        return new PdfChainValidation(isValid, elements.AsReadOnly(), chain.ChainStatus.ToList().AsReadOnly());
    }

    /// <summary>
    ///     The state shared by the verification of the signatures of one document.
    /// </summary>
    /// <param name="data">The whole file.</param>
    /// <param name="document">The opened document.</param>
    /// <param name="options">The options.</param>
    /// <param name="docMdp">The certification signature dictionary, or null.</param>
    /// <param name="docMdpId">The identity of the certification signature dictionary, or null.</param>
    /// <param name="certification">The certification level, or null.</param>
    private sealed class VerificationContext(
        ReadOnlyMemory<byte> data,
        PdfDocument document,
        PdfVerificationOptions options,
        PdfDictionary? docMdp,
        PdfObjectId? docMdpId,
        PdfCertificationLevel? certification)
    {
        /// <summary>
        ///     The analyzed revisions, shared between signatures.
        /// </summary>
        private readonly Dictionary<int, PdfRevisionChanges> _changes = [];

        /// <summary>
        ///     Verifies one signature field, reporting every problem as an issue.
        /// </summary>
        /// <param name="field">The signed field.</param>
        /// <returns>The findings.</returns>
        public PdfSignatureInfo VerifySignature(SignatureFieldEntry field)
        {
            try
            {
                return VerifyField(field);
            }
            catch (Exception ex) when (ex is PdfException or CryptographicException or AsnContentException or InvalidOperationException)
            {
                return new PdfSignatureInfo
                {
                    FieldName = field.FullName,
                    Issues = [new PdfSignatureIssue(PdfSignatureIssueKind.MalformedSignature, "The signature cannot be read: " + ex.Message)],
                };
            }
        }

        /// <summary>
        ///     Verifies one signature field.
        /// </summary>
        /// <param name="field">The signed field.</param>
        /// <returns>The findings.</returns>
        private PdfSignatureInfo VerifyField(SignatureFieldEntry field)
        {
            var issues = new List<PdfSignatureIssue>();
            if (field.ValueDictionary is not { } signature)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.MalformedSignature, "The signature field's value is not a readable signature dictionary."));
                return new PdfSignatureInfo { FieldName = field.FullName, Issues = issues.AsReadOnly() };
            }

            var subFilter = signature.Get<PdfName>(SignatureNames.SubFilter, document);
            var isTimestamp = subFilter == SignatureNames.Rfc3161 ||
                              signature.Get<PdfName>(PdfName.Type, document) == SignatureNames.DocTimeStamp;
            var isCertification = !isTimestamp && docMdp is not null &&
                                  (ReferenceEquals(signature, docMdp) || (docMdpId is not null && field.ValueId == docMdpId));

            // The byte range, checked against the raw file, and the contents it excludes
            var range = SignatureByteRange.Check(
                data.Span, document.Resolve(signature.Get(SignatureNames.ByteRange)), document.Revisions, options.MaxSignatureContentsSize);
            if (!range.IsValid)
            {
                issues.Add(new PdfSignatureIssue(PdfSignatureIssueKind.InvalidByteRange, range.Problem!));
            }

            var contentsMatch = CheckContents(signature, range.Contents, issues);

            // The cryptographic checks for the encoding
            var crypto = new CryptoFindings();
            if (range.Contents is not null && range.Values.Count == 4)
            {
                crypto = isTimestamp ? VerifyDocumentTimestamp(subFilter, range, issues) : VerifyCms(subFilter, range, issues);
            }

            // The later revisions and whether the certification and lock permit them
            var fieldLock = SignatureFieldReader.GetFieldLock(document, signature);
            var later = range.CoveredRevisionIndex is { } covered && options.AnalyzeChanges
                ? RevisionChangeAnalyzer.Analyze(
                    data, document.Revisions, covered, options.Password, options.MaxRevisionsAnalyzed, options.MaxChangedObjects, _changes)
                : [];
            var modifications = later.Count == 0 ? PdfModificationLevel.None : later.Max(change => change.Level);
            var permitted = ArePermitted(later, modifications, fieldLock, issues);

            var intact = range.IsValid && contentsMatch && crypto.IsDigestValid && crypto.IsSignatureValid &&
                         crypto.IsBindingValid && (crypto.Timestamp?.IsValid ?? true) && permitted;
            return new PdfSignatureInfo
            {
                FieldName = field.FullName,
                Kind = KindOf(isTimestamp, isCertification),
                Filter = signature.Get<PdfName>(SignatureNames.Filter, document)?.Value,
                SubFilter = subFilter?.Value,
                Name = Text(signature, SignatureNames.Name),
                Reason = Text(signature, SignatureNames.Reason),
                Location = Text(signature, SignatureNames.Location),
                ContactInfo = Text(signature, SignatureNames.ContactInfo),
                SigningTime = PdfDate.TryParse(Text(signature, SignatureNames.M), out var time) ? time : null,
                CmsSigningTime = crypto.CmsSigningTime,
                SignerCertificate = crypto.SignerCertificate,
                Certificates = crypto.Certificates,
                DigestAlgorithmOid = crypto.DigestAlgorithmOid,
                SignatureAlgorithmOid = crypto.SignatureAlgorithmOid,
                ByteRange = range.Values,
                IsByteRangeValid = range.IsValid,
                CoveredRevisionIndex = range.CoveredRevisionIndex,
                CoversWholeFile = range.CoversWholeFile,
                IsDigestValid = crypto.IsDigestValid,
                IsSignatureValid = crypto.IsSignatureValid,
                IsSigningCertificateBound = crypto.IsBound,
                Timestamp = crypto.Timestamp,
                Chain = crypto.Chain,
                CertificationLevel = isCertification ? certification : null,
                FieldLock = fieldLock,
                LaterRevisions = later,
                Modifications = modifications,
                AreChangesPermitted = permitted,
                Issues = issues.AsReadOnly(),
                IsIntact = intact,
            };
        }

        /// <summary>
        ///     Chooses the kind of a signature.
        /// </summary>
        /// <param name="isTimestamp">Whether it is a document timestamp.</param>
        /// <param name="isCertification">Whether it is the certification signature.</param>
        /// <returns>The kind.</returns>
        private static PdfSignatureKind KindOf(bool isTimestamp, bool isCertification)
        {
            if (isTimestamp)
            {
                return PdfSignatureKind.DocumentTimestamp;
            }

            return isCertification ? PdfSignatureKind.Certification : PdfSignatureKind.Approval;
        }

        /// <summary>
        ///     Checks that a direct <c>/Contents</c> string holds the bytes the byte range excludes.
        /// </summary>
        /// <param name="signature">The signature dictionary.</param>
        /// <param name="gapContents">The contents read from the gap, or null.</param>
        /// <param name="issues">The issues; extended.</param>
        /// <returns><see langword="true"/> when they match or the string is indirect (and possibly decrypted).</returns>
        private static bool CheckContents(PdfDictionary signature, byte[]? gapContents, List<PdfSignatureIssue> issues)
        {
            if (gapContents is null || signature.Get(PdfName.Contents) is not PdfString direct)
            {
                return true;
            }

            // The string holds the encoded value followed by zero padding
            var bytes = direct.Bytes.Span;
            var matches = bytes.Length >= gapContents.Length &&
                          bytes[..gapContents.Length].SequenceEqual(gapContents) &&
                          !bytes[gapContents.Length..].ContainsAnyExcept((byte)0);
            if (!matches)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.ContentsMismatch, "The /Contents string differs from the bytes the /ByteRange excludes."));
            }

            return matches;
        }

        /// <summary>
        ///     Verifies the CMS signature of an approval or certification signature.
        /// </summary>
        /// <param name="subFilter">The encoding.</param>
        /// <param name="range">The checked byte range.</param>
        /// <param name="issues">The issues; extended.</param>
        /// <returns>The findings.</returns>
        private CryptoFindings VerifyCms(PdfName? subFilter, ByteRangeCheck range, List<PdfSignatureIssue> issues)
        {
            var isCades = subFilter == SignatureNames.CadesDetached;
            if (!isCades && subFilter != SignatureNames.Pkcs7Detached)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.Unsupported, $"The signature encoding {subFilter?.Value ?? "(none)"} is not supported."));
                return new CryptoFindings();
            }

            var cms = CmsSignatureReader.Read(range.Contents, () => SignatureByteRange.GetSignedBytes(data.Span, range.Values));
            if (!cms.IsDecoded)
            {
                issues.Add(new PdfSignatureIssue(PdfSignatureIssueKind.MalformedCms, cms.Problem!));
                return new CryptoFindings();
            }

            ReportCmsIssues(cms, isCades, issues);

            // The signature timestamp certifies the signature value
            PdfTimestampInfo? timestamp = null;
            if (cms.TimestampToken is not null)
            {
                (timestamp, _) = CheckTimestamp(cms.TimestampToken, name => HashOf(name, cms.SignatureValue), issues);
            }

            var chain = options.ChainPolicy is not null && cms.SignerCertificate is not null
                ? ValidateChain(cms.SignerCertificate, cms.Certificates, options.ChainPolicy)
                : null;
            if (chain is { IsValid: false })
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.UntrustedCertificate, "The signer certificate chain does not validate under the chain policy."));
            }

            return new CryptoFindings
            {
                IsDigestValid = cms.IsDigestValid,
                IsSignatureValid = cms.IsSignatureValid,
                IsBound = cms.IsSigningCertificateBound,
                IsBindingValid = isCades ? cms.IsSigningCertificateBound == true : cms.IsSigningCertificateBound != false,
                SignerCertificate = cms.SignerCertificate,
                Certificates = cms.Certificates,
                DigestAlgorithmOid = cms.DigestAlgorithmOid,
                SignatureAlgorithmOid = cms.SignatureAlgorithmOid,
                CmsSigningTime = cms.SigningTime,
                Timestamp = timestamp,
                Chain = chain,
            };
        }

        /// <summary>
        ///     Verifies a document timestamp token over the covered bytes.
        /// </summary>
        /// <param name="subFilter">The encoding.</param>
        /// <param name="range">The checked byte range.</param>
        /// <param name="issues">The issues; extended.</param>
        /// <returns>The findings.</returns>
        private CryptoFindings VerifyDocumentTimestamp(PdfName? subFilter, ByteRangeCheck range, List<PdfSignatureIssue> issues)
        {
            if (subFilter != SignatureNames.Rfc3161)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.Unsupported, $"The document timestamp encoding {subFilter?.Value ?? "(none)"} is not supported."));
                return new CryptoFindings();
            }

            var (timestamp, certificates) = CheckTimestamp(
                range.Contents!, name => SignatureByteRange.Digest(data.Span, range.Values, name), issues);
            if (timestamp.IsDecoded && !timestamp.IsImprintValid)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.DigestMismatch, "The document timestamp does not cover the document's bytes."));
            }

            return new CryptoFindings
            {
                IsDigestValid = timestamp.IsImprintValid,
                IsSignatureValid = timestamp.IsSignatureValid,
                IsBindingValid = true,
                SignerCertificate = timestamp.Authority,
                Certificates = certificates,
                Timestamp = timestamp,
                Chain = timestamp.Chain,
            };
        }

        /// <summary>
        ///     Checks a timestamp token and, with a policy, its authority's chain.
        /// </summary>
        /// <param name="token">The encoded token.</param>
        /// <param name="digestOf">Computes the digest of the timestamped data.</param>
        /// <param name="issues">The issues; extended.</param>
        /// <returns>The timestamp findings and the certificates embedded in the token.</returns>
        private (PdfTimestampInfo Timestamp, IReadOnlyList<X509Certificate2> Certificates) CheckTimestamp(
            byte[] token,
            Func<HashAlgorithmName, byte[]> digestOf,
            List<PdfSignatureIssue> issues)
        {
            var check = TimestampToken.Check(token, digestOf);
            if (!check.IsDecoded)
            {
                issues.Add(new PdfSignatureIssue(PdfSignatureIssueKind.MalformedCms, "The timestamp token does not decode."));
            }
            else if (!check.IsImprintValid || !check.IsSignatureValid)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.InvalidTimestamp, "The timestamp token does not cover what it timestamps or does not verify."));
            }

            var policy = options.TimestampChainPolicy ?? options.ChainPolicy;
            var chain = policy is not null && check.Authority is not null
                ? ValidateChain(check.Authority, check.Certificates, policy)
                : null;
            if (chain is { IsValid: false })
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.UntrustedCertificate, "The time-stamping authority's chain does not validate under the chain policy."));
            }

            var timestamp = new PdfTimestampInfo
            {
                Time = check.Time,
                Authority = check.Authority,
                PolicyOid = check.PolicyOid,
                IsDecoded = check.IsDecoded,
                IsImprintValid = check.IsImprintValid,
                IsSignatureValid = check.IsSignatureValid,
                Chain = chain,
            };
            return (timestamp, check.Certificates);
        }

        /// <summary>
        ///     Decides whether the later changes are permitted and reports the ones that are not.
        /// </summary>
        /// <param name="later">The later revisions.</param>
        /// <param name="modifications">Their highest level.</param>
        /// <param name="fieldLock">The signature's field lock, or null.</param>
        /// <param name="issues">The issues; extended.</param>
        /// <returns><see langword="true"/> when every change is permitted and the analysis is complete.</returns>
        private bool ArePermitted(
            IReadOnlyList<PdfRevisionChanges> later,
            PdfModificationLevel modifications,
            PdfFieldLock? fieldLock,
            List<PdfSignatureIssue> issues)
        {
            if (later.Any(change => change.IsTruncated))
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.ChangeAnalysisIncomplete, "The later revisions could not be analyzed completely."));
            }

            // The certification level bounds the changes; without certification, annotations are the most permitted
            var allowed = certification switch
            {
                PdfCertificationLevel.NoChanges => PdfModificationLevel.DocumentSecurity,
                PdfCertificationLevel.FormFilling => PdfModificationLevel.FormFilling,
                _ => PdfModificationLevel.Annotations,
            };
            var permitted = modifications <= allowed;
            if (!permitted)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.DisallowedChanges, $"A later revision made changes of kind {modifications}, beyond the permitted {allowed}."));
            }

            // A field lock forbids later changes to the locked fields' values
            var locked = fieldLock is null
                ? []
                : later.SelectMany(change => change.ChangedFields.Concat(change.AddedSignatureFields))
                    .Where(fieldLock.Locks)
                    .Distinct()
                    .ToList();
            if (locked.Count > 0)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.DisallowedChanges, "A later revision changed locked fields: " + string.Join(", ", locked) + "."));
                permitted = false;
            }

            return permitted;
        }

        /// <summary>
        ///     Reports the problems of a decoded CMS signature.
        /// </summary>
        /// <param name="cms">The CMS findings.</param>
        /// <param name="isCades">Whether the encoding is PAdES.</param>
        /// <param name="issues">The issues; extended.</param>
        private static void ReportCmsIssues(CmsSignatureContent cms, bool isCades, List<PdfSignatureIssue> issues)
        {
            if (!cms.IsDigestSupported)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.Unsupported, $"The digest algorithm {cms.DigestAlgorithmOid} is not supported."));
            }
            else if (!cms.IsDigestValid)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.DigestMismatch, "The signed bytes were changed after signing (digest mismatch)."));
            }

            if (cms.IsDigestWeak)
            {
                issues.Add(new PdfSignatureIssue(PdfSignatureIssueKind.WeakAlgorithm, "The signature uses the weak SHA-1 digest."));
            }

            if (cms.SignerCertificate is null || !cms.IsSignatureValid)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.InvalidSignature,
                    cms.SignerCertificate is null
                        ? "The signature does not embed its signer certificate."
                        : "The CMS signature does not verify with the signer certificate."));
            }

            if (cms.IsSigningCertificateBound == false || (isCades && cms.IsSigningCertificateBound is null))
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.SigningCertificateNotBound, "The signature does not bind its signer certificate."));
            }
        }

        /// <summary>
        ///     Reads a text entry.
        /// </summary>
        /// <param name="dictionary">The dictionary.</param>
        /// <param name="key">The entry name.</param>
        /// <returns>The text, or null.</returns>
        private string? Text(PdfDictionary dictionary, PdfName key) =>
            dictionary.Get<PdfString>(key, document)?.ToText();

        /// <summary>
        ///     Computes a digest.
        /// </summary>
        /// <param name="name">The hash algorithm.</param>
        /// <param name="value">The data.</param>
        /// <returns>The digest.</returns>
        private static byte[] HashOf(HashAlgorithmName name, byte[] value)
        {
            using var hash = IncrementalHash.CreateHash(name);
            hash.AppendData(value);
            return hash.GetHashAndReset();
        }
    }

    /// <summary>
    ///     The cryptographic findings of one signature.
    /// </summary>
    private sealed class CryptoFindings
    {
        /// <summary>Gets a value indicating whether the digest matches.</summary>
        public bool IsDigestValid { get; init; }

        /// <summary>Gets a value indicating whether the signature verifies.</summary>
        public bool IsSignatureValid { get; init; }

        /// <summary>Gets the signing-certificate binding finding.</summary>
        public bool? IsBound { get; init; }

        /// <summary>Gets a value indicating whether the binding satisfies the encoding.</summary>
        public bool IsBindingValid { get; init; }

        /// <summary>Gets the signer certificate.</summary>
        public X509Certificate2? SignerCertificate { get; init; }

        /// <summary>Gets the embedded certificates.</summary>
        public IReadOnlyList<X509Certificate2> Certificates { get; init; } = [];

        /// <summary>Gets the digest algorithm identifier.</summary>
        public string? DigestAlgorithmOid { get; init; }

        /// <summary>Gets the signature algorithm identifier.</summary>
        public string? SignatureAlgorithmOid { get; init; }

        /// <summary>Gets the CMS signing time.</summary>
        public DateTimeOffset? CmsSigningTime { get; init; }

        /// <summary>Gets the timestamp findings.</summary>
        public PdfTimestampInfo? Timestamp { get; init; }

        /// <summary>Gets the chain validation.</summary>
        public PdfChainValidation? Chain { get; init; }
    }
}
