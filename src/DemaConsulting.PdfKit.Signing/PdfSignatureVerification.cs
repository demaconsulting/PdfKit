namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     What verification found about the signatures of a document.
/// </summary>
/// <remarks>
///     Immutable and thread-safe.
/// </remarks>
public sealed class PdfSignatureVerification
{
    /// <summary>
    ///     Gets the signatures and document timestamps, in the order of their fields.
    /// </summary>
    public IReadOnlyList<PdfSignatureInfo> Signatures { get; internal init; } = [];

    /// <summary>
    ///     Gets the number of revisions of the file.
    /// </summary>
    public int RevisionCount { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the document is encrypted.
    /// </summary>
    public bool IsEncrypted { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether verification covered the whole document: false when the field tree was
    ///     read in part, the form or permissions could not be read, or more signatures were found than the limit.
    /// </summary>
    public bool IsComplete { get; internal init; } = true;

    /// <summary>
    ///     Gets the problems found outside individual signatures (for example a field tree that was too large).
    /// </summary>
    public IReadOnlyList<PdfSignatureIssue> Issues { get; internal init; } = [];

    /// <summary>
    ///     Gets the revocation mode the certificate chains were validated with; <see cref="PdfRevocationMode.None"/> when
    ///     no chain was evaluated (see <see cref="PdfSignatureInfo.Checks"/>, whose chain check is then not checked) or
    ///     revocation checking was off.
    /// </summary>
    /// <remarks>
    ///     It is the mode of the signer chain policy: the mode of <see cref="PdfVerificationOptions.RevocationMode"/>, or
    ///     that of <see cref="PdfVerificationOptions.ChainPolicy"/> as given. A
    ///     <see cref="PdfVerificationOptions.TimestampChainPolicy"/> is used as given and reports its own result in
    ///     <see cref="PdfChainValidation.Revocation"/>.
    /// </remarks>
    public PdfRevocationMode RevocationMode { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the document has at least one signature, verification was complete, and
    ///     every signature is intact.
    /// </summary>
    public bool AreAllIntact => IsComplete && Signatures.Count > 0 && Signatures.All(signature => signature.IsIntact);
}
