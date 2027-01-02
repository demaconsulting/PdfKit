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
///         contents, which are taken from the raw file so encrypted documents verify too), the binding of the signature
///         to that revision (its signature dictionary written in or before it and never rewritten, the byte range gap
///         inside that dictionary's own object, and the field holding the signature in that revision), the digest of
///         the covered bytes, the CMS signature (System.Security.Cryptography.Pkcs, signature only), the PAdES
///         signing-certificate binding, the signature timestamp or document timestamp token, and, when the caller
///         supplies a chain policy, the certificate chains. The descriptive entries are read from the signature
///         dictionary as signed. The revisions after each signature are compared with the revision it covers and
///         classified (signatures, form filling, annotations, other), and the changes are judged against the
///         document's certification level and the signature's field lock. A signature is reported as the certification
///         signature, and its level applied, only as signed: the catalog of the revision it covers names it in
///         <c>/Perms /DocMDP</c>, its signed dictionary declares a DocMDP transform, and it is the first signature;
///         permissions a later revision added or changed never turn an approval signature into a certification.
///     </para>
///     <para>
///         Trust is never implied: chains are only evaluated under the caller's policy. Documents are untrusted input:
///         problems in a signature are reported as issues and never thrown, and the work is bounded by the limits of
///         <see cref="PdfVerificationOptions"/>. Only a document that cannot be opened at all (or a wrong password)
///         throws. Stateless and thread-safe.
///     </para>
/// </remarks>
/// <example>
///     Verify a file against a trusted root certificate and walk the findings the way a reviewer would, judging
///     trust, completeness, and later changes:
///     <code language="csharp">
///     using System.Security.Cryptography.X509Certificates;
///     using DemaConsulting.PdfKit.Signing;
///
///     // Trust only the organization's root certificate (for timestamp authorities too, unless TimestampChainPolicy is set)
///     using var root = X509CertificateLoader.LoadCertificateFromFile("root.cer");
///     var chainPolicy = new X509ChainPolicy
///     {
///         TrustMode = X509ChainTrustMode.CustomRootTrust,
///         RevocationMode = X509RevocationMode.NoCheck, // use Online when the CA publishes CRL or OCSP information
///     };
///     chainPolicy.CustomTrustStore.Add(root);
///
///     var verification = PdfSignatureVerifier.Verify(
///         await File.ReadAllBytesAsync("contract-approved.pdf"),
///         new PdfVerificationOptions { ChainPolicy = chainPolicy });
///
///     Console.WriteLine($"{verification.Signatures.Count} signature(s) in {verification.RevisionCount} revision(s)");
///     foreach (var issue in verification.Issues) // problems outside any one signature, such as a form too large to read
///     {
///         Console.WriteLine($"  Document issue {issue.Kind}: {issue.Message}");
///     }
///
///     foreach (var signature in verification.Signatures)
///     {
///         // Name, Reason and SigningTime are as signed; the signing time is only the signer's claim
///         Console.WriteLine(
///             $"{signature.FieldName} ({signature.Kind}) by {signature.Name}: {signature.Reason}, {signature.SigningTime:u}");
///
///         // Intact: unchanged since the key signed it, and only permitted changes were made later.
///         // Trusted: intact, and the signer certificate chains to the root above
///         Console.WriteLine($"  intact {signature.IsIntact}, trusted {signature.IsTrusted}");
///         if (signature.CertificationLevel is { } level)
///         {
///             Console.WriteLine($"  certifies the document, permitting changes up to {level}");
///         }
///
///         if (signature.Timestamp is { } timestamp) // unlike the claimed signing time, the authority's time is proven
///         {
///             Console.WriteLine(
///                 $"  timestamp {timestamp.Time:u}, valid {timestamp.IsValid}, authority trusted {timestamp.Chain?.IsValid}");
///         }
///
///         if (signature.CoversWholeFile)
///         {
///             Console.WriteLine("  covers the whole file");
///         }
///         else
///         {
///             // It covers an earlier revision; each later revision is classified and judged against the certification
///             // level and field locks (without a certification, changes up to annotations are permitted)
///             Console.WriteLine(
///                 $"  covers revision {signature.CoveredRevisionIndex} only; later changes: {signature.Modifications}, " +
///                 $"permitted {signature.AreChangesPermitted}");
///             foreach (var revision in signature.LaterRevisions)
///             {
///                 Console.WriteLine(
///                     $"    revision {revision.RevisionIndex}: {revision.Level}, signed [{string.Join(", ", revision.AddedSignatureFields)}], " +
///                     $"form fields changed [{string.Join(", ", revision.ChangedFields)}]");
///             }
///         }
///
///         foreach (var issue in signature.Issues)
///         {
///             Console.WriteLine($"  ISSUE {issue.Kind}: {issue.Message}");
///         }
///     }
///
///     // Workflow policy: AreAllIntact also requires that every signature field was read, and each signature's IsIntact
///     // judges the changes made after it against its certification level and field locks, so signatures that cover an
///     // earlier revision (a multi-step workflow) are fine as long as the later changes are permitted
///     var accept = verification.AreAllIntact
///         &amp;&amp; verification.Signatures.All(signature =&gt; signature.IsTrusted);
///
///     // Strict policy for a file that must end with a signature: also require that a signature covers the whole file,
///     // so that no bytes at all (not even permitted annotations or form filling) follow the last signature unsigned
///     var strict = accept &amp;&amp; verification.Signatures.Any(signature =&gt; signature.CoversWholeFile);
///     Console.WriteLine(accept ? "ACCEPTED" : "REJECTED");
///     </code>
/// </example>
public static class PdfSignatureVerifier
{
    /// <summary>
    ///     Verifies the signatures of a PDF file held in memory.
    /// </summary>
    /// <param name="pdf">The PDF file.</param>
    /// <param name="options">The verification options; null for the defaults (no trust evaluation).</param>
    /// <returns>The findings for every signature and document timestamp.</returns>
    /// <exception cref="PdfFormatException">Thrown when the data cannot be read as a PDF document.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static PdfSignatureVerification Verify(ReadOnlyMemory<byte> pdf, PdfVerificationOptions? options = null)
    {
        options ??= PdfVerificationOptions.Default;
        options.Validate();
        var chainPolicy = VerificationChainPolicy.Create(options);
        using var document = PdfDocument.Open(pdf, options.Password);

        // The signature fields; a damaged or oversized field tree is reported, not thrown. Any limit or failure leaves
        // the verification incomplete, so the document is not reported as having all signatures intact
        var issues = new List<PdfSignatureIssue>();
        var isComplete = true;
        IReadOnlyList<SignatureFieldEntry> fields;
        try
        {
            fields = SignatureFieldReader.ReadFields(document, out var isTruncated);
            if (isTruncated)
            {
                isComplete = false;
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.MalformedSignature, "The form field tree is too large or too deep; it was read in part."));
            }
        }
        catch (PdfException ex)
        {
            fields = [];
            isComplete = false;
            issues.Add(new PdfSignatureIssue(PdfSignatureIssueKind.MalformedSignature, "The form fields cannot be read: " + ex.Message));
        }

        // The signature the latest catalog names as the certification is only a claim: each signature's kind and the
        // certification level come from the revision the certification signature signed
        PdfObjectId? claimedCertification = null;
        try
        {
            claimedCertification = SignatureFieldReader.GetDocMdpId(document);
        }
        catch (PdfException ex)
        {
            isComplete = false;
            issues.Add(new PdfSignatureIssue(PdfSignatureIssueKind.MalformedSignature, "The permissions cannot be read: " + ex.Message));
        }

        // Each signed field, bounded
        // A signature field whose value exists but cannot be read as a dictionary is reported, not skipped
        var signed = fields.Where(field => field.IsSignature && field.Value is not null and not PdfNull).ToList();
        if (signed.Count > options.MaxSignatures)
        {
            isComplete = false;
            issues.Add(new PdfSignatureIssue(
                PdfSignatureIssueKind.MalformedSignature, $"Only the first {options.MaxSignatures} signatures were verified."));
        }

        var verified = signed.Take(options.MaxSignatures).ToList();
        using var context = new VerificationContext(pdf, document, options, chainPolicy, verified, claimedCertification);
        var signatures = verified.Select(context.VerifySignature).ToList();
        return new PdfSignatureVerification
        {
            Signatures = signatures.AsReadOnly(),
            RevisionCount = document.Revisions.Count,
            IsEncrypted = document.IsEncrypted,
            IsComplete = isComplete,
            Issues = issues.AsReadOnly(),
            RevocationMode = chainPolicy.RevocationMode,
        };
    }

    /// <summary>
    ///     Verifies the signatures of a PDF file read from a stream.
    /// </summary>
    /// <remarks>
    ///     The stream is read from its current position to its end into memory; it is not closed. At most
    ///     <see cref="PdfVerificationOptions.MaxInputSize"/> bytes are read: a stream that is longer is refused before
    ///     the memory it would need is allocated.
    /// </remarks>
    /// <param name="stream">The readable stream; must not be null.</param>
    /// <param name="options">The verification options; null for the defaults.</param>
    /// <returns>The findings.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the stream is not readable or the options are invalid.</exception>
    /// <exception cref="IOException">Thrown when reading the stream fails.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data cannot be read as a PDF document, or the stream is longer than
    ///     <see cref="PdfVerificationOptions.MaxInputSize"/>.
    /// </exception>
    /// <exception cref="PdfPasswordException">Thrown when the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static PdfSignatureVerification Verify(Stream stream, PdfVerificationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead)
        {
            throw new ArgumentException("The stream must be readable.", nameof(stream));
        }

        options ??= PdfVerificationOptions.Default;
        options.Validate();
        var limit = options.MaxInputSize;
        var message = $"The stream is longer than the maximum input size of {limit} bytes.";

        // A stream that tells its length is refused before anything is read
        if (stream.CanSeek && stream.Length - stream.Position > limit)
        {
            throw new PdfFormatException(message);
        }

        // Otherwise read one byte more than the limit at most, so a stream without an end cannot grow the buffer;
        // long arithmetic keeps the limit plus one from overflowing when the limit is int.MaxValue
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = stream.Read(chunk, 0, (int)Math.Min(chunk.Length, (long)limit + 1 - buffer.Length))) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > limit)
            {
                throw new PdfFormatException(message);
            }
        }

        return Verify(new ReadOnlyMemory<byte>(buffer.GetBuffer(), 0, (int)buffer.Length), options);
    }

    /// <summary>
    ///     Validates a certificate chain under a copy of the caller's policy, with the embedded certificates as extras.
    /// </summary>
    /// <remarks>
    ///     Unknown revocation fails closed here as well (see <see cref="VerificationChainPolicy"/>); the policy is used
    ///     as given, without the network lock of the verification options.
    /// </remarks>
    /// <param name="certificate">The end certificate.</param>
    /// <param name="extra">The certificates embedded in the signature or token.</param>
    /// <param name="policy">The caller's policy.</param>
    /// <param name="verificationTime">The time to validate the chain at, or null to keep the policy's own time.</param>
    /// <param name="applicationPolicy">
    ///     The extended key usage the chain must be valid for, or null for none; added to the copy only when the
    ///     caller's policy names no application policy of its own.
    /// </param>
    /// <returns>The chain result with independent certificate copies.</returns>
    internal static PdfChainValidation ValidateChain(
        X509Certificate2 certificate,
        IEnumerable<X509Certificate2> extra,
        X509ChainPolicy policy,
        DateTime? verificationTime = null,
        string? applicationPolicy = null) =>
        VerificationChainPolicy.Evaluate(certificate, extra, policy, verificationTime, applicationPolicy, acceptUnknown: false);

    /// <summary>
    ///     The state shared by the verification of the signatures of one document.
    /// </summary>
    /// <param name="data">The whole file.</param>
    /// <param name="document">The opened document.</param>
    /// <param name="options">The options.</param>
    /// <param name="chainPolicy">The effective chain policy.</param>
    /// <param name="fields">The signed fields verified.</param>
    /// <param name="claimedCertification">The identity of the signature dictionary the latest catalog names as the
    ///     certification signature, or null; only a claim.</param>
    private sealed class VerificationContext(
        ReadOnlyMemory<byte> data,
        PdfDocument document,
        PdfVerificationOptions options,
        VerificationChainPolicy chainPolicy,
        IReadOnlyList<SignatureFieldEntry> fields,
        PdfObjectId? claimedCertification) : IDisposable
    {
        /// <summary>
        ///     The analyzed revisions, shared between signatures.
        /// </summary>
        private readonly Dictionary<int, PdfRevisionChanges> _changes = [];

        /// <summary>
        ///     The byte range check of each signed field, shared between the certification search and the field's own
        ///     verification.
        /// </summary>
        private readonly Dictionary<SignatureFieldEntry, ByteRangeCheck> _ranges = [];

        /// <summary>
        ///     The document's certification signature as signed, once searched.
        /// </summary>
        private CertificationFinding? _certification;

        /// <summary>
        ///     Whether the certification signature was searched.
        /// </summary>
        private bool _isCertificationSearched;

        /// <summary>
        ///     The latest revision any signature covers, once searched.
        /// </summary>
        private int? _lastCoveredRevision;

        /// <summary>
        ///     Whether the latest covered revision was searched.
        /// </summary>
        private bool _isLastSearched;

        /// <summary>
        ///     The document as of each covered revision, opened once and shared between signatures; null when it
        ///     cannot be opened.
        /// </summary>
        private readonly Dictionary<int, CoveredRevision?> _covered = [];

        /// <summary>
        ///     The revisions that define or free each object number, built on first use.
        /// </summary>
        private Dictionary<int, List<ObjectEvent>>? _definitions;

        /// <summary>
        ///     Disposes the documents opened for the covered revisions.
        /// </summary>
        public void Dispose()
        {
            foreach (var covered in _covered.Values.OfType<CoveredRevision>().Where(item => item.IsOwned))
            {
                covered.Document.Dispose();
            }

            _covered.Clear();
        }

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
            catch (Exception ex) when (ex is PdfException or InvalidOperationException || CmsSignatureReader.IsPlatformFailure(ex))
            {
                return new PdfSignatureInfo
                {
                    FieldName = field.FullName,
                    Issues = [new PdfSignatureIssue(PdfSignatureIssueKind.MalformedSignature, "The signature cannot be read: " + ex.Message)],
                    Checks = Summarize(null, null, false, null),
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
                return new PdfSignatureInfo
                {
                    FieldName = field.FullName,
                    Issues = issues.AsReadOnly(),
                    Checks = Summarize(null, null, false, null),
                };
            }

            // The byte range, checked against the raw file, and the contents it excludes
            var range = RangeOf(field, signature);
            if (!range.IsValid)
            {
                issues.Add(new PdfSignatureIssue(PdfSignatureIssueKind.InvalidByteRange, range.Problem!));
            }

            // The signature dictionary as signed: everything shown is read from the covered revision, not a later one
            var binding = Bind(field, range, issues);
            var source = binding.Signed ?? signature;
            var sourceDocument = binding.Document ?? document;
            var subFilter = source.Get<PdfName>(SignatureNames.SubFilter, sourceDocument);
            var isTimestamp = IsDocumentTimestamp(source, sourceDocument);

            // The certification is the one the first signature signed; a claim the signed bytes do not support is reported
            var certification = Certification();
            var isCertification = !isTimestamp && certification is not null &&
                                  field.ValueId == certification.Id && field.FullName == certification.FieldName;
            if (!isCertification && IsClaimedCertification(field, binding))
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.InvalidCertification,
                    "The document names this signature as its certification signature, but the revision it signed does not " +
                    "name it, its signed dictionary declares no valid DocMDP permissions, or it is not the first signature; " +
                    "it is reported as an approval signature."));
            }

            var contentsMatch = CheckContents(source, range.Contents, issues);

            // The cryptographic checks for the encoding; the time the signer claims (/M) is what a timestamp is compared with
            var claimedTime = PdfDate.TryParse(Text(binding.Signed, SignatureNames.M, sourceDocument), out var claimed) ? claimed : (DateTimeOffset?)null;
            var crypto = new CryptoFindings();
            if (range.Contents is not null && range.Values.Count == 4)
            {
                crypto = isTimestamp ? VerifyDocumentTimestamp(subFilter, range, issues) : VerifyCms(subFilter, range, claimedTime, issues);
            }

            // The later revisions and whether the certification and lock permit them
            var fieldLock = SignatureFieldReader.GetFieldLock(sourceDocument, source);
            var later = range.CoveredRevisionIndex is { } covered && options.AnalyzeChanges
                ? RevisionChangeAnalyzer.Analyze(
                    data, document.Revisions, covered, options.Password, options.MaxRevisionsAnalyzed, options.MaxChangedObjects, _changes)
                : [];
            var modifications = later.Count == 0 ? PdfModificationLevel.None : later.Max(change => change.Level);
            var permitted = ArePermitted(later, modifications, certification?.Level, LocksOf(field, range, fieldLock), issues);

            // Strict coverage: the signature that reaches furthest must cover the whole file
            var coverageRequired = options.RequireWholeFileCoverage && !range.CoversWholeFile &&
                                   range.CoveredRevisionIndex is { } coveredIndex && coveredIndex == LastCoveredRevision();
            if (coverageRequired)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.IncompleteCoverage,
                    "The last signature does not cover the whole file, but whole-file coverage is required: bytes follow it."));
            }

            var intact = range.IsValid && binding.IsBound && contentsMatch && crypto.IsDigestValid && crypto.IsSignatureValid &&
                         crypto.IsBindingValid && (crypto.Timestamp?.IsValid ?? true) && permitted && !coverageRequired;

            // The signer's descriptive entries are shown only as signed; a dictionary missing from the covered revision has none
            var signed = binding.Signed;
            return new PdfSignatureInfo
            {
                FieldName = field.FullName,
                Kind = KindOf(isTimestamp, isCertification),
                Filter = source.Get<PdfName>(SignatureNames.Filter, sourceDocument)?.Value,
                SubFilter = subFilter?.Value,
                Name = Text(signed, SignatureNames.Name, sourceDocument),
                Reason = Text(signed, SignatureNames.Reason, sourceDocument),
                Location = Text(signed, SignatureNames.Location, sourceDocument),
                ContactInfo = Text(signed, SignatureNames.ContactInfo, sourceDocument),
                SigningTime = claimedTime,
                CmsSigningTime = crypto.CmsSigningTime,
                SignerCertificate = crypto.SignerCertificate,
                Certificates = crypto.Certificates,
                DigestAlgorithmOid = crypto.DigestAlgorithmOid,
                SignatureAlgorithmOid = crypto.SignatureAlgorithmOid,
                ByteRange = SignatureByteRange.ToRanges(range.Values),
                IsByteRangeValid = range.IsValid,
                CoveredRevisionIndex = range.CoveredRevisionIndex,
                CoversWholeFile = range.CoversWholeFile,
                IsDigestValid = crypto.IsDigestValid,
                IsSignatureValid = crypto.IsSignatureValid,
                IsSigningCertificateBound = crypto.IsBound,
                Timestamp = crypto.Timestamp,
                Chain = crypto.Chain,
                CertificationLevel = isCertification ? certification!.Level : null,
                FieldLock = fieldLock,
                LaterRevisions = later,
                Modifications = modifications,
                AreChangesPermitted = permitted,
                Issues = issues.AsReadOnly(),
                Checks = Summarize(crypto.Chain, crypto.Timestamp, range.CoversWholeFile, range.CoveredRevisionIndex),
                IsIntact = intact,
            };
        }

        /// <summary>
        ///     Finds, once, the latest revision any signature covers: the signature that covers it is the last one.
        /// </summary>
        /// <returns>The revision index, or null when no signature has a valid covered revision.</returns>
        private int? LastCoveredRevision()
        {
            if (!_isLastSearched)
            {
                _isLastSearched = true;
                foreach (var field in fields)
                {
                    if (field.ValueDictionary is { } signature &&
                        RangeOf(field, signature).CoveredRevisionIndex is { } index &&
                        (_lastCoveredRevision is null || index > _lastCoveredRevision))
                    {
                        _lastCoveredRevision = index;
                    }
                }
            }

            return _lastCoveredRevision;
        }

        /// <summary>
        ///     Builds the checked/not-checked summary of a signature: exactly one entry for each kind of check.
        /// </summary>
        /// <param name="chain">The chain validation of the signer (or the authority of a document timestamp), or null.</param>
        /// <param name="timestamp">The timestamp findings, or null.</param>
        /// <param name="coversWholeFile">Whether the signature covers the whole file.</param>
        /// <param name="coveredRevisionIndex">The revision the signature covers, or null.</param>
        /// <returns>The four checks, in the order of <see cref="PdfVerificationCheckKind"/>.</returns>
        private IReadOnlyList<PdfVerificationCheck> Summarize(
            PdfChainValidation? chain,
            PdfTimestampInfo? timestamp,
            bool coversWholeFile,
            int? coveredRevisionIndex)
        {
            // Chain: not checked without a policy, failed when the policy could not be applied to a certificate
            var chainCheck = chain switch
            {
                null when !chainPolicy.IsEvaluated =>
                    new PdfVerificationCheck(PdfVerificationCheckKind.Chain, PdfCheckResult.NotChecked, "No chain policy or trusted roots were given."),
                null => new PdfVerificationCheck(
                    PdfVerificationCheckKind.Chain, PdfCheckResult.Failed, "The certificate chain could not be evaluated: no certificate was read."),
                { IsValid: true } => new PdfVerificationCheck(
                    PdfVerificationCheckKind.Chain, PdfCheckResult.Passed, "The certificate chain validates under the trust settings."),
                _ => new PdfVerificationCheck(
                    PdfVerificationCheckKind.Chain, PdfCheckResult.Failed, "The certificate chain does not validate under the trust settings."),
            };

            // Revocation: only what the chain evaluation found
            var revocationCheck = chain is null
                ? new PdfVerificationCheck(PdfVerificationCheckKind.Revocation, PdfCheckResult.NotChecked, "No chain was evaluated.")
                : new PdfVerificationCheck(
                    PdfVerificationCheckKind.Revocation,
                    chain.Revocation,
                    chain.Revocation switch
                    {
                        PdfCheckResult.NotChecked => "Revocation checking is off (revocation mode None).",
                        PdfCheckResult.Passed => "No certificate of the chain is revoked.",
                        PdfCheckResult.Failed => "A certificate of the chain is revoked.",
                        _ => "The revocation status could not be determined.",
                    });

            // Timestamp
            var timestampCheck = SummarizeTimestamp(timestamp);

            // Coverage
            var coverageMessage = "The signature covers the whole file.";
            if (!coversWholeFile)
            {
                coverageMessage = coveredRevisionIndex is null
                    ? "The signature does not cover a revision of the file."
                    : "Later revisions follow the signature.";
            }

            var coverageCheck = new PdfVerificationCheck(
                PdfVerificationCheckKind.Coverage,
                coversWholeFile ? PdfCheckResult.Passed : PdfCheckResult.Failed,
                coverageMessage);

            return new List<PdfVerificationCheck> { chainCheck, revocationCheck, timestampCheck, coverageCheck }.AsReadOnly();
        }

        /// <summary>
        ///     Summarizes the timestamp of a signature.
        /// </summary>
        /// <param name="timestamp">The timestamp findings, or null.</param>
        /// <returns>The timestamp check.</returns>
        private static PdfVerificationCheck SummarizeTimestamp(PdfTimestampInfo? timestamp)
        {
            const PdfVerificationCheckKind Kind = PdfVerificationCheckKind.Timestamp;
            if (timestamp is null)
            {
                return new PdfVerificationCheck(Kind, PdfCheckResult.NotChecked, "The signature has no timestamp.");
            }

            if (!timestamp.IsValid)
            {
                return new PdfVerificationCheck(Kind, PdfCheckResult.Failed, "The timestamp is not valid.");
            }

            if (timestamp.IsTimeConsistent == false)
            {
                return new PdfVerificationCheck(Kind, PdfCheckResult.Failed, "The timestamp is earlier than the signing time the signature claims.");
            }

            if (timestamp.Chain is { IsValid: false })
            {
                return new PdfVerificationCheck(Kind, PdfCheckResult.Failed, "The time-stamping authority's chain does not validate.");
            }

            // Valid, but no policy to judge the authority, or trusted only because unknown revocation was accepted
            return timestamp.Chain is null || timestamp.Chain.Revocation == PdfCheckResult.Inconclusive
                ? new PdfVerificationCheck(Kind, PdfCheckResult.Inconclusive, "The timestamp is valid, but its authority was not fully judged.")
                : new PdfVerificationCheck(Kind, PdfCheckResult.Passed, "The timestamp is valid, consistent, and its authority is trusted.");
        }

        /// <summary>
        ///     Binds a signature to the bytes it signed: its signature dictionary must be in force in the covered
        ///     revision, unchanged since, and the byte range must exclude that dictionary's own <c>/Contents</c>; the
        ///     field must already have held the signature in the covered revision.
        /// </summary>
        /// <remarks>
        ///     Without these checks a later, unsigned revision could copy a signature's byte range and contents into a
        ///     new field, or rewrite the dictionary's reason, name, or time, and still present a valid signature.
        /// </remarks>
        /// <param name="field">The signed field, as in the whole file.</param>
        /// <param name="range">The checked byte range.</param>
        /// <param name="issues">The issues; extended.</param>
        /// <returns>The binding: whether it holds, and the signature dictionary as signed with its document, when readable.</returns>
        private SignatureBinding Bind(SignatureFieldEntry field, ByteRangeCheck range, List<PdfSignatureIssue> issues)
        {
            if (range.CoveredRevisionIndex is not { } coveredIndex || field.ValueId is not { } id)
            {
                ReportBindingFailure(field, range, issues);
                return new SignatureBinding(false, null, null);
            }

            var problems = new List<string>();
            CheckDictionaryInForce(id, coveredIndex, range, problems);

            // The dictionary and the field as they were in the covered revision
            var covered = OpenCovered(coveredIndex);
            var signed = CheckCoveredContents(covered, field, id, problems);

            issues.AddRange(problems.Select(problem => new PdfSignatureIssue(PdfSignatureIssueKind.SignatureNotCovered, problem)));
            return new SignatureBinding(problems.Count == 0, signed, signed is null ? null : covered!.Document);
        }

        /// <summary>
        ///     Reports that a signature cannot be bound to the bytes it signed, unless an invalid byte range already
        ///     explains it.
        /// </summary>
        /// <param name="field">The signed field.</param>
        /// <param name="range">The checked byte range.</param>
        /// <param name="issues">The issues; extended.</param>
        private static void ReportBindingFailure(SignatureFieldEntry field, ByteRangeCheck range, List<PdfSignatureIssue> issues)
        {
            // An invalid byte range is reported already; otherwise the revision or the dictionary cannot be identified
            if (!range.IsValid)
            {
                return;
            }

            issues.Add(new PdfSignatureIssue(
                PdfSignatureIssueKind.SignatureNotCovered,
                field.ValueId is null
                    ? "The signature field's value is not an indirect object, so it cannot be bound to the signed bytes."
                    : "The revision the signature covers cannot be determined, so the signature cannot be bound to it."));
        }

        /// <summary>
        ///     Checks that the signature dictionary was in force in the covered revision, was not changed or freed
        ///     later, and holds the excluded <c>/Contents</c> in the signed bytes.
        /// </summary>
        /// <param name="id">The identity of the signature dictionary.</param>
        /// <param name="coveredIndex">The index of the covered revision.</param>
        /// <param name="range">The checked byte range.</param>
        /// <param name="problems">The problems; extended.</param>
        private void CheckDictionaryInForce(PdfObjectId id, int coveredIndex, ByteRangeCheck range, List<string> problems)
        {
            // The dictionary was written in or before the covered revision, and no later revision rewrote or freed it
            var events = EventsOf(id.Number);
            var inForce = events.LastOrDefault(item => item.Revision <= coveredIndex);
            if (inForce is not { IsFreed: false } || inForce.Generation != id.Generation)
            {
                problems.Add("The signature dictionary was not written in or before the revision its byte range covers.");
            }

            if (events.Any(item => item.Revision > coveredIndex))
            {
                problems.Add("A later revision changed or removed the signature dictionary.");
            }

            // The excluded string is inside this dictionary's own object in the signed bytes
            var revisionEnd = (int)Math.Min(document.Revisions[coveredIndex].EndOffset, data.Length);
            if (!SignatureByteRange.IsInsideObject(data.Span[..revisionEnd], range.Values, id))
            {
                problems.Add("The /ByteRange does not exclude the /Contents of this signature dictionary.");
            }
        }

        /// <summary>
        ///     Reads the signature dictionary as of the covered revision and checks the field held it there.
        /// </summary>
        /// <param name="covered">The covered revision, or null when it cannot be read.</param>
        /// <param name="field">The signed field.</param>
        /// <param name="id">The identity of the signature dictionary.</param>
        /// <param name="problems">The problems; extended.</param>
        /// <returns>The signature dictionary as signed, or null when it cannot be read.</returns>
        private static PdfDictionary? CheckCoveredContents(
            CoveredRevision? covered,
            SignatureFieldEntry field,
            PdfObjectId id,
            List<string> problems)
        {
            if (covered is null)
            {
                problems.Add("The revision the signature covers cannot be read.");
                return null;
            }

            PdfDictionary? signed;
            try
            {
                signed = covered.Document.GetObject(id) as PdfDictionary;
            }
            catch (PdfException)
            {
                signed = null;
            }

            if (signed is null)
            {
                problems.Add("The signature dictionary cannot be read in the revision the signature covers.");
            }

            if (!covered.Fields.Any(item => item.FullName == field.FullName && item.ValueId == id))
            {
                problems.Add($"The field \"{field.FullName}\" did not hold this signature in the revision the signature covers.");
            }

            return signed;
        }

        /// <summary>
        ///     Opens the document as of a revision, once.
        /// </summary>
        /// <param name="index">The revision index.</param>
        /// <returns>The document and its signature fields, or null when the revision cannot be read.</returns>
        private CoveredRevision? OpenCovered(int index)
        {
            if (_covered.TryGetValue(index, out var covered))
            {
                return covered;
            }

            // The last revision is the document itself; earlier ones are opened from their bytes
            var end = document.Revisions[index].EndOffset;
            PdfDocument? opened = null;
            try
            {
                var isWhole = index == document.Revisions.Count - 1 && end >= data.Length;
                opened = isWhole ? document : PdfDocument.Open(data[..(int)end], options.Password);
                covered = new CoveredRevision(opened, SignatureFieldReader.ReadFields(opened, out _), !isWhole);
            }
            catch (PdfException)
            {
                if (!ReferenceEquals(opened, document))
                {
                    opened?.Dispose();
                }

                covered = null;
            }

            _covered[index] = covered;
            return covered;
        }

        /// <summary>
        ///     Checks the byte range of a signed field against the raw file, once.
        /// </summary>
        /// <param name="field">The signed field.</param>
        /// <param name="signature">Its value dictionary, as in the whole file.</param>
        /// <returns>The check.</returns>
        private ByteRangeCheck RangeOf(SignatureFieldEntry field, PdfDictionary signature)
        {
            if (!_ranges.TryGetValue(field, out var range))
            {
                range = SignatureByteRange.Check(
                    data.Span, document.Resolve(signature.Get(SignatureNames.ByteRange)), document.Revisions, options.MaxSignatureContentsSize);
                _ranges[field] = range;
            }

            return range;
        }

        /// <summary>
        ///     Finds, once, the document's certification signature as its own signed revision records it.
        /// </summary>
        /// <remarks>
        ///     The latest catalog is not trusted: an unsigned later revision could name any signature in
        ///     <c>/Perms /DocMDP</c>. A signature is the certification signature only when the revision it covers names
        ///     it there, its dictionary as of that revision declares a DocMDP transform with a valid level, and no other
        ///     signature field held a signature in that revision (ISO 32000-2 §12.8.2.2: the first signed field). The
        ///     level found is the one later changes are judged by, for every signature.
        /// </remarks>
        /// <returns>The certification as signed, or null when the document is not certified.</returns>
        private CertificationFinding? Certification()
        {
            if (_isCertificationSearched)
            {
                return _certification;
            }

            _isCertificationSearched = true;
            foreach (var field in fields)
            {
                CertificationFinding? found;
                try
                {
                    found = CertificationOf(field);
                }
                catch (Exception ex) when (ex is PdfException or InvalidOperationException)
                {
                    found = null;
                }

                // Only one signature can qualify in a well-formed file; the earliest wins otherwise
                if (found is not null && (_certification is null || found.CoveredRevisionIndex < _certification.CoveredRevisionIndex))
                {
                    _certification = found;
                }
            }

            return _certification;
        }

        /// <summary>
        ///     Checks whether a signed field is the certification signature as its covered revision records it.
        /// </summary>
        /// <param name="field">The signed field.</param>
        /// <returns>The certification, or null when the field's signature is not a certification signature.</returns>
        private CertificationFinding? CertificationOf(SignatureFieldEntry field)
        {
            if (field.ValueId is not { } id || field.ValueDictionary is not { } signature ||
                RangeOf(field, signature).CoveredRevisionIndex is not { } index ||
                OpenCovered(index) is not { } covered)
            {
                return null;
            }

            // The covered revision names this dictionary, which as signed is a signature with a DocMDP level
            var signedDocument = covered.Document;
            if (SignatureFieldReader.GetDocMdpId(signedDocument) != id ||
                signedDocument.GetObject(id) is not PdfDictionary signed ||
                IsDocumentTimestamp(signed, signedDocument) ||
                SignatureFieldReader.GetDeclaredCertificationLevel(signedDocument, signed) is not { } level)
            {
                return null;
            }

            // The field held it in that revision, and no other field held a signature: it is the first signature
            var isHeld = covered.Fields.Any(item => item.FullName == field.FullName && item.ValueId == id);
            var hasEarlier = covered.Fields.Any(item =>
                item.IsSignature && item.Value is not null and not PdfNull && item.ValueId != id);
            return isHeld && !hasEarlier ? new CertificationFinding(id, field.FullName, index, level) : null;
        }

        /// <summary>
        ///     Determines whether the latest catalog, or the catalog of the revision the signature covers, names a
        ///     signature as the certification signature.
        /// </summary>
        /// <param name="field">The signed field.</param>
        /// <param name="binding">The signature's binding to its covered revision.</param>
        /// <returns><see langword="true"/> when either catalog names the field's signature dictionary.</returns>
        private bool IsClaimedCertification(SignatureFieldEntry field, SignatureBinding binding)
        {
            if (field.ValueId is not { } id)
            {
                return false;
            }

            if (claimedCertification == id)
            {
                return true;
            }

            try
            {
                return binding.Document is { } signedDocument && SignatureFieldReader.GetDocMdpId(signedDocument) == id;
            }
            catch (PdfException)
            {
                return false;
            }
        }

        /// <summary>
        ///     Determines whether a signature dictionary is a document timestamp.
        /// </summary>
        /// <param name="signature">The signature dictionary.</param>
        /// <param name="owner">The document it belongs to.</param>
        /// <returns><see langword="true"/> for the <c>ETSI.RFC3161</c> encoding or the <c>/DocTimeStamp</c> type.</returns>
        private static bool IsDocumentTimestamp(PdfDictionary signature, PdfDocument owner) =>
            signature.Get<PdfName>(SignatureNames.SubFilter, owner) == SignatureNames.Rfc3161 ||
            signature.Get<PdfName>(SignatureNames.Type, owner) == SignatureNames.DocTimeStamp;

        /// <summary>
        ///     Lists the revisions that define or free an object number, oldest first.
        /// </summary>
        /// <param name="number">The object number.</param>
        /// <returns>The events; empty when no revision lists the number.</returns>
        private List<ObjectEvent> EventsOf(int number)
        {
            if (_definitions is null)
            {
                // One pass over the cross-reference sections, shared by every signature
                _definitions = [];
                foreach (var revision in document.Revisions)
                {
                    foreach (var defined in revision.DefinedObjects)
                    {
                        Add(defined.Number, new ObjectEvent(revision.Index, defined.Generation, false));
                    }

                    foreach (var freed in revision.FreedObjectNumbers)
                    {
                        Add(freed, new ObjectEvent(revision.Index, 0, true));
                    }
                }
            }

            return _definitions.TryGetValue(number, out var events) ? events : [];

            void Add(int key, ObjectEvent item)
            {
                if (!_definitions.TryGetValue(key, out var list))
                {
                    list = [];
                    _definitions[key] = list;
                }

                list.Add(item);
            }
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
        /// <remarks>
        ///     A <c>/Contents</c> that is not a direct string (an indirect reference, or absent) is not proven to be the
        ///     excluded gap, so it is reported as a mismatch.
        /// </remarks>
        /// <param name="signature">The signature dictionary.</param>
        /// <param name="gapContents">The contents read from the gap, or null.</param>
        /// <param name="issues">The issues; extended.</param>
        /// <returns><see langword="true"/> when the direct string matches the gap.</returns>
        private static bool CheckContents(PdfDictionary signature, byte[]? gapContents, List<PdfSignatureIssue> issues)
        {
            if (gapContents is null)
            {
                return true;
            }

            if (signature.Get(SignatureNames.Contents) is not PdfString direct)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.ContentsMismatch,
                    "The /Contents entry is not a direct string, so it is not proven to be the bytes the /ByteRange excludes."));
                return false;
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
        /// <param name="claimedTime">The signing time claimed in <c>/M</c>, or null.</param>
        /// <param name="issues">The issues; extended.</param>
        /// <returns>The findings.</returns>
        private CryptoFindings VerifyCms(PdfName? subFilter, ByteRangeCheck range, DateTimeOffset? claimedTime, List<PdfSignatureIssue> issues)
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

            // The signature timestamp certifies the signature value; it cannot be earlier than the time the signer claims
            // (the later of /M and the CMS signing-time attribute)
            PdfTimestampInfo? timestamp = null;
            if (cms.TimestampToken is not null)
            {
                var claim = LatestClaim(claimedTime, cms.SigningTime);
                (timestamp, _) = CheckTimestamp(cms.TimestampToken, name => HashOf(name, cms.SignatureValue), claim, issues);
            }

            var chain = cms.SignerCertificate is not null
                ? chainPolicy.ValidateSigner(cms.SignerCertificate, cms.Certificates)
                : null;
            if (chain is { IsValid: false })
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.UntrustedCertificate,
                    chain.Revocation switch
                    {
                        PdfCheckResult.Failed => "The signer certificate chain contains a revoked certificate.",
                        PdfCheckResult.Inconclusive when chain.Status.Any(item =>
                            item.Status.HasFlag(X509ChainStatusFlags.RevocationStatusUnknown) ||
                            item.Status.HasFlag(X509ChainStatusFlags.OfflineRevocation)) =>
                            "The signer certificate chain does not validate under the chain policy: the revocation status could not be determined.",
                        _ => "The signer certificate chain does not validate under the chain policy.",
                    }));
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
        ///     Chooses the signing time a timestamp is compared with: the later of the claims that exist.
        /// </summary>
        /// <param name="first">The <c>/M</c> time, or null.</param>
        /// <param name="second">The CMS signing time, or null.</param>
        /// <returns>The later time, or null when neither exists.</returns>
        private static DateTimeOffset? LatestClaim(DateTimeOffset? first, DateTimeOffset? second)
        {
            if (first is { } one && second is { } two)
            {
                return one > two ? one : two;
            }

            return first ?? second;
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
                range.Contents!, name => SignatureByteRange.Digest(data.Span, range.Values, name), null, issues);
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
        /// <param name="claimedTime">The signing time the signature claims, or null for none (a document timestamp).</param>
        /// <param name="issues">The issues; extended.</param>
        /// <returns>The timestamp findings and the certificates embedded in the token.</returns>
        private (PdfTimestampInfo Timestamp, IReadOnlyList<X509Certificate2> Certificates) CheckTimestamp(
            byte[] token,
            Func<HashAlgorithmName, byte[]> digestOf,
            DateTimeOffset? claimedTime,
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

            if (check.IsImprintWeak)
            {
                issues.Add(new PdfSignatureIssue(PdfSignatureIssueKind.WeakAlgorithm, "The timestamp token uses the weak SHA-1 digest."));
            }

            // The authority's chain must be valid for time stamping, and is judged at the time the token certifies: a
            // certificate that expired later still validates. A policy the caller gave for timestamps is used as given
            // (including its verification time); the signer policy it falls back to is evaluated at the token's time.
            var chain = check.Authority is not null
                ? chainPolicy.ValidateAuthority(check.Authority, check.Certificates, check.Time)
                : null;
            if (chain is { IsValid: false })
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.UntrustedCertificate, "The time-stamping authority's chain does not validate under the chain policy."));
            }

            // A timestamp cannot be earlier than the time the signer claims; a later one is the normal case
            bool? isConsistent = check.IsDecoded && check.Time is { } certified && claimedTime is { } claim
                ? certified >= claim - options.MaxTimestampClockSkew
                : null;
            if (isConsistent == false)
            {
                issues.Add(new PdfSignatureIssue(
                    PdfSignatureIssueKind.InconsistentTimestamp,
                    "The timestamp certifies a time earlier than the signing time the signature claims."));
            }

            var timestamp = new PdfTimestampInfo
            {
                Time = check.Time,
                Authority = check.Authority,
                PolicyOid = check.PolicyOid,
                ImprintAlgorithmOid = check.ImprintAlgorithmOid,
                SerialNumber = check.SerialNumber,
                IsTimeConsistent = isConsistent,
                IsDecoded = check.IsDecoded,
                IsImprintValid = check.IsImprintValid,
                IsSignatureValid = check.IsSignatureValid,
                Chain = chain,
            };
            return (timestamp, check.Certificates);
        }

        /// <summary>
        ///     Collects the field locks that bind the changes after a signature: its own lock and the locks of every
        ///     signature signed before it, as signed.
        /// </summary>
        /// <remarks>
        ///     A lock restricts everything that happens after its signature, so a change after a later signature still
        ///     breaks an earlier signature's lock; the later signature is then not intact either.
        /// </remarks>
        /// <param name="field">The signed field being verified.</param>
        /// <param name="range">Its checked byte range.</param>
        /// <param name="own">Its own field lock, or null.</param>
        /// <returns>The locks; empty when none apply.</returns>
        private List<PdfFieldLock> LocksOf(SignatureFieldEntry field, ByteRangeCheck range, PdfFieldLock? own)
        {
            var locks = new List<PdfFieldLock>();
            if (own is not null)
            {
                locks.Add(own);
            }

            if (range.CoveredRevisionIndex is not { } index)
            {
                return locks;
            }

            foreach (var other in fields)
            {
                if (ReferenceEquals(other, field) || other.ValueId is not { } id || other.ValueDictionary is not { } signature)
                {
                    continue;
                }

                try
                {
                    // Only signatures that covered an earlier revision, read from the revision they signed
                    if (RangeOf(other, signature).CoveredRevisionIndex is { } otherIndex && otherIndex < index &&
                        OpenCovered(otherIndex) is { } covered &&
                        covered.Document.GetObject(id) is PdfDictionary signed &&
                        SignatureFieldReader.GetFieldLock(covered.Document, signed) is { } earlier)
                    {
                        locks.Add(earlier);
                    }
                }
                catch (PdfException)
                {
                    // An unreadable earlier signature adds no lock; it is reported for its own field
                }
            }

            return locks;
        }

        /// <summary>
        ///     Decides whether the later changes are permitted and reports the ones that are not.
        /// </summary>
        /// <param name="later">The later revisions.</param>
        /// <param name="modifications">Their highest level.</param>
        /// <param name="certification">The document's certification level as signed, or null when not certified.</param>
        /// <param name="fieldLocks">The field locks of this and every earlier signature.</param>
        /// <param name="issues">The issues; extended.</param>
        /// <returns><see langword="true"/> when every change is permitted and the analysis is complete.</returns>
        private bool ArePermitted(
            IReadOnlyList<PdfRevisionChanges> later,
            PdfModificationLevel modifications,
            PdfCertificationLevel? certification,
            List<PdfFieldLock> fieldLocks,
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

            // Form filling and signing (DocMDP /P 2) covers existing signature fields only, not creating new ones
            if (certification == PdfCertificationLevel.FormFilling && !options.AllowNewSignatureFieldsUnderFormFillCertification)
            {
                var created = later.SelectMany(change => change.CreatedSignatureFields).Distinct().ToList();
                if (created.Count > 0)
                {
                    issues.Add(new PdfSignatureIssue(
                        PdfSignatureIssueKind.DisallowedChanges,
                        "A later revision created new signature fields (" + string.Join(", ", created) +
                        "), which a certification permitting only form filling and signing does not allow."));
                    permitted = false;
                }
            }

            // A field lock forbids later changes to the locked fields' values
            var locked = fieldLocks.Count == 0
                ? []
                : later.SelectMany(change => change.ChangedFields.Concat(change.AddedSignatureFields))
                    .Where(name => fieldLocks.Any(fieldLock => fieldLock.Locks(name)))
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
        /// <param name="dictionary">The dictionary, or null for none.</param>
        /// <param name="key">The entry name.</param>
        /// <param name="owner">The document the dictionary belongs to.</param>
        /// <returns>The text, or null.</returns>
        private static string? Text(PdfDictionary? dictionary, PdfName key, PdfDocument owner) =>
            dictionary?.Get<PdfString>(key, owner)?.ToText();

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
    ///     What binding a signature to its signed bytes found.
    /// </summary>
    /// <param name="IsBound">Whether the signature is bound to the bytes it signed.</param>
    /// <param name="Signed">The signature dictionary as of the covered revision, or null when unreadable.</param>
    /// <param name="Document">The document as of the covered revision, or null with <paramref name="Signed"/>.</param>
    private sealed record SignatureBinding(bool IsBound, PdfDictionary? Signed, PdfDocument? Document);

    /// <summary>
    ///     The document's certification signature as its covered revision records it.
    /// </summary>
    /// <param name="Id">The identity of the certification signature dictionary.</param>
    /// <param name="FieldName">The fully qualified name of the field that holds it.</param>
    /// <param name="CoveredRevisionIndex">The index of the revision it covers.</param>
    /// <param name="Level">The certification level its signed DocMDP transform declares.</param>
    private sealed record CertificationFinding(PdfObjectId Id, string FieldName, int CoveredRevisionIndex, PdfCertificationLevel Level);

    /// <summary>
    ///     A document opened as of a covered revision.
    /// </summary>
    /// <param name="Document">The document.</param>
    /// <param name="Fields">Its signature fields.</param>
    /// <param name="IsOwned">Whether the document was opened for the revision and must be disposed.</param>
    private sealed record CoveredRevision(PdfDocument Document, IReadOnlyList<SignatureFieldEntry> Fields, bool IsOwned);

    /// <summary>
    ///     A revision's cross-reference entry for an object number.
    /// </summary>
    /// <param name="Revision">The revision index.</param>
    /// <param name="Generation">The generation of a definition.</param>
    /// <param name="IsFreed">Whether the revision frees the number rather than defining it.</param>
    private sealed record ObjectEvent(int Revision, int Generation, bool IsFreed);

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
