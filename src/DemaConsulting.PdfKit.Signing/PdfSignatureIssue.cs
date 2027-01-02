using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The kinds of problem signature verification reports.
/// </summary>
public enum PdfSignatureIssueKind
{
    /// <summary>
    ///     A signature field or signature dictionary is malformed (for example a missing or invalid entry).
    /// </summary>
    MalformedSignature,

    /// <summary>
    ///     The <c>/ByteRange</c> is malformed, does not cover exactly the file except the <c>/Contents</c> string, or does
    ///     not end at a revision boundary.
    /// </summary>
    InvalidByteRange,

    /// <summary>
    ///     The <c>/Contents</c> of the signature dictionary differs from the bytes the byte range excludes.
    /// </summary>
    ContentsMismatch,

    /// <summary>
    ///     The signature contents are not a decodable CMS SignedData with exactly one signer, or the timestamp token
    ///     does not decode.
    /// </summary>
    MalformedCms,

    /// <summary>
    ///     The signature encoding (<c>/SubFilter</c>) or an algorithm is not supported, so the signature cannot be
    ///     checked.
    /// </summary>
    Unsupported,

    /// <summary>
    ///     The signature, its timestamp, or a document timestamp uses a weak algorithm (SHA-1).
    /// </summary>
    WeakAlgorithm,

    /// <summary>
    ///     The digest of the signed bytes differs from the signed message digest: the document was changed.
    /// </summary>
    DigestMismatch,

    /// <summary>
    ///     The CMS signature does not verify with the signer certificate, or the signer certificate is missing.
    /// </summary>
    InvalidSignature,

    /// <summary>
    ///     A PAdES signature does not bind its signer certificate with a signing-certificate attribute, or the attribute
    ///     names another certificate.
    /// </summary>
    SigningCertificateNotBound,

    /// <summary>
    ///     A timestamp does not cover the signature or document, or its signature does not verify.
    /// </summary>
    InvalidTimestamp,

    /// <summary>
    ///     The certificate chain does not validate under the caller's chain policy.
    /// </summary>
    UntrustedCertificate,

    /// <summary>
    ///     A later revision made changes that the certification or a field lock does not permit.
    /// </summary>
    DisallowedChanges,

    /// <summary>
    ///     The later revisions could not be analyzed completely (a limit was reached or a revision could not be read).
    /// </summary>
    ChangeAnalysisIncomplete,

    /// <summary>
    ///     The signature is not bound to what it signed: its signature dictionary was not written in or before the
    ///     revision its byte range covers, a later revision changed or removed that dictionary, the byte range does not
    ///     exclude that dictionary's own <c>/Contents</c>, or the field did not hold the signature in the covered
    ///     revision. Copying another signature's byte range and contents into a new or edited field is reported so.
    /// </summary>
    SignatureNotCovered,

    /// <summary>
    ///     The document names the signature as its certification (DocMDP) signature, but the signature is not one: the
    ///     catalog of the revision the signature covers does not name it in <c>/Perms /DocMDP</c>, its signature
    ///     dictionary as signed has no DocMDP transform with a permission level of 1, 2, or 3 (or none, meaning 2), or
    ///     another signature field already held a signature in that revision (a certification must be the first
    ///     signature). The signature is reported as an approval signature without a certification level, and later
    ///     changes are not judged by the claimed level. This issue does not by itself make the signature not intact:
    ///     what the signer signed is unchanged, and the permissions an unsigned later revision added are judged as a
    ///     later change when changes are analyzed.
    /// </summary>
    InvalidCertification,

    /// <summary>
    ///     The caller required the last signature to cover the whole file
    ///     (<see cref="PdfVerificationOptions.RequireWholeFileCoverage"/>), but bytes follow it. The signature is then
    ///     not intact.
    /// </summary>
    IncompleteCoverage,

    /// <summary>
    ///     The time a timestamp certifies is earlier than the signing time the signature claims, beyond the tolerance
    ///     <see cref="PdfVerificationOptions.MaxTimestampClockSkew"/>: a timestamp cannot precede what it timestamps.
    ///     This does not by itself make the signature not intact.
    /// </summary>
    InconsistentTimestamp,
}

/// <summary>
///     A problem found while verifying a signature or reading the signatures of a document.
/// </summary>
/// <remarks>
///     Immutable and thread-safe. The issue implements <see cref="IPdfIssue"/>: <see cref="Code"/> is the stable code
///     of the <see cref="Kind"/> (one of the <c>PdfErrorCodes.Signature*</c> constants), and <see cref="Severity"/> is
///     <see cref="PdfIssueSeverity.Error"/> for a signature that does not verify and
///     <see cref="PdfIssueSeverity.Warning"/> for a signature that could not be checked completely or is weak or not
///     trusted. A signature issue has no page or object location, so <see cref="IPdfIssue.PageIndex"/> and
///     <see cref="IPdfIssue.ObjectId"/> are null.
/// </remarks>
/// <param name="Kind">The kind of problem.</param>
/// <param name="Message">A description for people.</param>
public sealed record PdfSignatureIssue(PdfSignatureIssueKind Kind, string Message) : IPdfIssue
{
    /// <summary>
    ///     Gets the stable, machine-readable code of the <see cref="Kind"/>, one of the
    ///     <c>PdfErrorCodes.Signature*</c> constants; a kind that a later version adds and this version does not know
    ///     has <see cref="PdfErrorCodes.IssueOther"/>.
    /// </summary>
    public string Code => Kind switch
    {
        PdfSignatureIssueKind.MalformedSignature => PdfErrorCodes.SignatureMalformed,
        PdfSignatureIssueKind.InvalidByteRange => PdfErrorCodes.SignatureInvalidByteRange,
        PdfSignatureIssueKind.ContentsMismatch => PdfErrorCodes.SignatureContentsMismatch,
        PdfSignatureIssueKind.MalformedCms => PdfErrorCodes.SignatureMalformedCms,
        PdfSignatureIssueKind.Unsupported => PdfErrorCodes.SignatureUnsupported,
        PdfSignatureIssueKind.WeakAlgorithm => PdfErrorCodes.SignatureWeakAlgorithm,
        PdfSignatureIssueKind.DigestMismatch => PdfErrorCodes.SignatureDigestMismatch,
        PdfSignatureIssueKind.InvalidSignature => PdfErrorCodes.SignatureInvalid,
        PdfSignatureIssueKind.SigningCertificateNotBound => PdfErrorCodes.SignatureCertificateNotBound,
        PdfSignatureIssueKind.InvalidTimestamp => PdfErrorCodes.SignatureInvalidTimestamp,
        PdfSignatureIssueKind.UntrustedCertificate => PdfErrorCodes.SignatureUntrustedCertificate,
        PdfSignatureIssueKind.DisallowedChanges => PdfErrorCodes.SignatureDisallowedChanges,
        PdfSignatureIssueKind.ChangeAnalysisIncomplete => PdfErrorCodes.SignatureChangeAnalysisIncomplete,
        PdfSignatureIssueKind.SignatureNotCovered => PdfErrorCodes.SignatureNotCovered,
        PdfSignatureIssueKind.InvalidCertification => PdfErrorCodes.SignatureInvalidCertification,
        PdfSignatureIssueKind.IncompleteCoverage => PdfErrorCodes.SignatureIncompleteCoverage,
        PdfSignatureIssueKind.InconsistentTimestamp => PdfErrorCodes.SignatureInconsistentTimestamp,
        _ => PdfErrorCodes.IssueOther,
    };

    /// <summary>
    ///     Gets how much the issue matters: <see cref="PdfIssueSeverity.Warning"/> for
    ///     <see cref="PdfSignatureIssueKind.Unsupported"/>, <see cref="PdfSignatureIssueKind.WeakAlgorithm"/>,
    ///     <see cref="PdfSignatureIssueKind.UntrustedCertificate"/>,
    ///     <see cref="PdfSignatureIssueKind.ChangeAnalysisIncomplete"/>, and
    ///     <see cref="PdfSignatureIssueKind.InconsistentTimestamp"/>, which do not prove the signature wrong, and
    ///     <see cref="PdfIssueSeverity.Error"/> for every other kind.
    /// </summary>
    public PdfIssueSeverity Severity => Kind is PdfSignatureIssueKind.Unsupported
        or PdfSignatureIssueKind.WeakAlgorithm
        or PdfSignatureIssueKind.UntrustedCertificate
        or PdfSignatureIssueKind.ChangeAnalysisIncomplete
        or PdfSignatureIssueKind.InconsistentTimestamp
        ? PdfIssueSeverity.Warning
        : PdfIssueSeverity.Error;

    /// <inheritdoc/>
    int? IPdfIssue.PageIndex => null;

    /// <inheritdoc/>
    PdfObjectId? IPdfIssue.ObjectId => null;
}
