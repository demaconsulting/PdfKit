using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     What verification found about one signature or document timestamp of a document.
/// </summary>
/// <remarks>
///     <para>
///         The individual findings (byte range, digest, signature, certificate binding, timestamp, permitted changes,
///         chain) are reported separately so that an application can show exactly what holds;
///         <see cref="IsIntact"/> combines the integrity findings and <see cref="IsTrusted"/> adds trust under the
///         caller's chain policy. A signature can be intact even when later revisions exist: it then covers an earlier
///         revision (<see cref="CoversWholeFile"/> is false) and <see cref="LaterRevisions"/> lists what they changed.
///     </para>
///     <para>
///         The descriptive entries (<see cref="Name"/>, <see cref="Reason"/>, <see cref="Location"/>,
///         <see cref="ContactInfo"/>, and <see cref="SigningTime"/>) are read from the signature dictionary as it was in
///         the revision the signature covers, so a later revision cannot change what is shown; they are null when the
///         dictionary is not part of the covered revision (an issue of kind
///         <see cref="PdfSignatureIssueKind.SignatureNotCovered"/> or <see cref="PdfSignatureIssueKind.InvalidByteRange"/>
///         says why).
///     </para>
///     <para>
///         Immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class PdfSignatureInfo
{
    /// <summary>
    ///     Gets the fully qualified name of the signature field.
    /// </summary>
    public string FieldName { get; internal init; } = string.Empty;

    /// <summary>
    ///     Gets the kind of signature.
    /// </summary>
    public PdfSignatureKind Kind { get; internal init; }

    /// <summary>
    ///     Gets the signature handler (<c>/Filter</c>), or null.
    /// </summary>
    public string? Filter { get; internal init; }

    /// <summary>
    ///     Gets the signature encoding (<c>/SubFilter</c>), or null.
    /// </summary>
    public string? SubFilter { get; internal init; }

    /// <summary>
    ///     Gets the signer name recorded in <c>/Name</c>, or null.
    /// </summary>
    public string? Name { get; internal init; }

    /// <summary>
    ///     Gets the reason recorded in <c>/Reason</c>, or null.
    /// </summary>
    public string? Reason { get; internal init; }

    /// <summary>
    ///     Gets the location recorded in <c>/Location</c>, or null.
    /// </summary>
    public string? Location { get; internal init; }

    /// <summary>
    ///     Gets the contact information recorded in <c>/ContactInfo</c>, or null.
    /// </summary>
    public string? ContactInfo { get; internal init; }

    /// <summary>
    ///     Gets the signing time claimed in <c>/M</c>, or null. It is the signer's claim; a signature timestamp
    ///     (<see cref="Timestamp"/>) is the proof of the time. The CMS attribute is <see cref="CmsSigningTime"/>.
    /// </summary>
    public DateTimeOffset? SigningTime { get; internal init; }

    /// <summary>
    ///     Gets the signing time claimed by the CMS signing-time attribute, or null (PAdES signatures have none, so for
    ///     them the claim is <see cref="SigningTime"/> alone). Not the <c>/M</c> entry: that is <see cref="SigningTime"/>.
    /// </summary>
    public DateTimeOffset? CmsSigningTime { get; internal init; }

    /// <summary>
    ///     Gets the signer certificate, or null when the signature does not embed it.
    /// </summary>
    public X509Certificate2? SignerCertificate { get; internal init; }

    /// <summary>
    ///     Gets the certificates embedded in the signature.
    /// </summary>
    public IReadOnlyList<X509Certificate2> Certificates { get; internal init; } = [];

    /// <summary>
    ///     Gets the object identifier of the digest algorithm, or null.
    /// </summary>
    public string? DigestAlgorithmOid { get; internal init; }

    /// <summary>
    ///     Gets the object identifier of the signature algorithm, or null.
    /// </summary>
    public string? SignatureAlgorithmOid { get; internal init; }

    /// <summary>
    ///     Gets the byte ranges of the file that the signature covers (the two ranges of <c>/ByteRange</c>: the bytes
    ///     before and after the <c>/Contents</c> string); empty when the entry is malformed.
    /// </summary>
    public IReadOnlyList<PdfByteRange> ByteRange { get; internal init; } = [];

    /// <summary>
    ///     Gets a value indicating whether the byte range covers exactly one revision except the signature contents.
    /// </summary>
    public bool IsByteRangeValid { get; internal init; }

    /// <summary>
    ///     Gets the index of the revision the signature covers, or null when it does not end at a revision boundary.
    /// </summary>
    public int? CoveredRevisionIndex { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the signature covers the whole file (no later revisions).
    /// </summary>
    public bool CoversWholeFile { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the signed digest equals the digest of the covered bytes.
    /// </summary>
    public bool IsDigestValid { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the signature verifies with the signer certificate (for a document
    ///     timestamp: whether the token's signature verifies).
    /// </summary>
    public bool IsSignatureValid { get; internal init; }

    /// <summary>
    ///     Gets whether a signing-certificate attribute binds the signer certificate: null when absent, which PAdES
    ///     (<c>ETSI.CAdES.detached</c>) does not allow.
    /// </summary>
    public bool? IsSigningCertificateBound { get; internal init; }

    /// <summary>
    ///     Gets the signature timestamp (or, for a document timestamp, the token itself), or null.
    /// </summary>
    public PdfTimestampInfo? Timestamp { get; internal init; }

    /// <summary>
    ///     Gets the validation of the signer certificate chain, or null when no chain policy was given.
    /// </summary>
    public PdfChainValidation? Chain { get; internal init; }

    /// <summary>
    ///     Gets the certification level of a certification signature, or null.
    /// </summary>
    public PdfCertificationLevel? CertificationLevel { get; internal init; }

    /// <summary>
    ///     Gets the field lock the signature records, or null.
    /// </summary>
    public PdfFieldLock? FieldLock { get; internal init; }

    /// <summary>
    ///     Gets what each later revision changed (empty when the signature covers the whole file or analysis is off).
    /// </summary>
    public IReadOnlyList<PdfRevisionChanges> LaterRevisions { get; internal init; } = [];

    /// <summary>
    ///     Gets the highest classification of the later revisions; <see cref="PdfModificationLevel.None"/> when there
    ///     are none.
    /// </summary>
    public PdfModificationLevel Modifications { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the later changes are permitted: by the document's certification level, the
    ///     field locks of this and earlier signatures, and, without certification, up to annotations.
    /// </summary>
    public bool AreChangesPermitted { get; internal init; }

    /// <summary>
    ///     Gets the problems found.
    /// </summary>
    public IReadOnlyList<PdfSignatureIssue> Issues { get; internal init; } = [];

    /// <summary>
    ///     Gets the checked/not-checked summary: always four entries, in the order of
    ///     <see cref="PdfVerificationCheckKind"/> (chain, revocation, timestamp, coverage), each stating whether that
    ///     property passed, failed, was inconclusive, or was not checked.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The summary separates "good" from "not looked at", so that an application does not read the absence of a
    ///         failure as a pass: without a chain policy the chain and revocation entries are
    ///         <see cref="PdfCheckResult.NotChecked"/>, and a signature without a timestamp has a timestamp entry
    ///         that is <see cref="PdfCheckResult.NotChecked"/>. An application that requires a property requires
    ///         <see cref="PdfCheckResult.Passed"/>. The coverage entry is <see cref="PdfCheckResult.Failed"/> when later
    ///         revisions follow the signature, which for a signature that is followed by permitted changes does not make
    ///         <see cref="IsIntact"/> false (see <see cref="PdfVerificationOptions.RequireWholeFileCoverage"/>).
    ///     </para>
    ///     <para>
    ///         The messages are text for people; act on <see cref="PdfVerificationCheck.Kind"/> and
    ///         <see cref="PdfVerificationCheck.Result"/>.
    ///     </para>
    /// </remarks>
    public IReadOnlyList<PdfVerificationCheck> Checks { get; internal init; } = [];

    /// <summary>
    ///     Gets a value indicating whether the signature is intact: valid byte range, digest, and signature, a signature
    ///     dictionary and field bound to the signed revision (written in or before it, unchanged since, and excluded by
    ///     the byte range as its own <c>/Contents</c>), a bound signer certificate for PAdES, a valid timestamp when
    ///     present, and only permitted later changes.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <b>It does not mean that nothing follows the signature.</b> A signature stays intact when later revisions
    ///         only do what it permits (a second signature, form filling, annotations, as its certification level and
    ///         field lock allow); <see cref="CoversWholeFile"/> and <see cref="Modifications"/> say whether and what
    ///         followed. Check <see cref="CoversWholeFile"/> as well when no bytes at all may follow the last signature,
    ///         or set <see cref="PdfVerificationOptions.RequireWholeFileCoverage"/> to have the verifier report the
    ///         last signature that leaves bytes after it as not intact.
    ///         The value says nothing about whose key signed: <see cref="IsTrusted"/> adds the chain check.
    ///     </para>
    ///     <para>
    ///         With <see cref="PdfVerificationOptions.AnalyzeChanges"/> off, later revisions are not judged: the value
    ///         then says only that the covered revision is intact and that the signature itself was not changed
    ///         afterwards; whether later revisions changed the document in permitted ways is not known.
    ///     </para>
    /// </remarks>
    public bool IsIntact { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the signature is intact and its signer certificate chain validated under the
    ///     caller's chain policy (which, unless <see cref="PdfVerificationOptions.AcceptUnknownRevocation"/> was set,
    ///     includes that revocation is not unknown or revoked when revocation checking is on).
    /// </summary>
    public bool IsTrusted => IsIntact && Chain?.IsValid == true;
}
