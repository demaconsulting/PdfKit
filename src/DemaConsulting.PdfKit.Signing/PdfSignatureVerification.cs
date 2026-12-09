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
    ///     Gets the problems found outside individual signatures (for example a field tree that was too large).
    /// </summary>
    public IReadOnlyList<PdfSignatureIssue> Issues { get; internal init; } = [];

    /// <summary>
    ///     Gets a value indicating whether the document has at least one signature and every signature is intact.
    /// </summary>
    public bool AreAllIntact => Signatures.Count > 0 && Signatures.All(signature => signature.IsIntact);
}
