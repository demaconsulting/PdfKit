using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The result of validating a certificate chain under the caller's chain policy.
/// </summary>
/// <remarks>
///     Immutable and thread-safe; the certificates are independent copies.
/// </remarks>
public sealed class PdfChainValidation
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfChainValidation"/> class.
    /// </summary>
    /// <param name="isValid">Whether the chain built and validated.</param>
    /// <param name="elements">The chain from the end certificate to the root.</param>
    /// <param name="status">The chain status flags of the whole chain.</param>
    /// <param name="revocation">What the revocation check found.</param>
    internal PdfChainValidation(
        bool isValid,
        IReadOnlyList<X509Certificate2> elements,
        IReadOnlyList<X509ChainStatus> status,
        PdfCheckResult revocation)
    {
        IsValid = isValid;
        Elements = elements;
        Status = status;
        Revocation = revocation;
    }

    /// <summary>
    ///     Gets a value indicating whether the chain built to a trusted root and validated under the policy.
    /// </summary>
    /// <remarks>
    ///     A chain whose revocation status is unknown is not valid, unless
    ///     <see cref="PdfVerificationOptions.AcceptUnknownRevocation"/> was set; <see cref="Revocation"/> then still
    ///     reports <see cref="PdfCheckResult.Inconclusive"/>.
    /// </remarks>
    public bool IsValid { get; }

    /// <summary>
    ///     Gets the certificates of the built chain, from the end certificate to the root.
    /// </summary>
    public IReadOnlyList<X509Certificate2> Elements { get; }

    /// <summary>
    ///     Gets the status flags of the chain (empty when valid; with
    ///     <see cref="PdfVerificationOptions.AcceptUnknownRevocation"/> the unknown-revocation flags are kept even
    ///     though the chain is valid).
    /// </summary>
    public IReadOnlyList<X509ChainStatus> Status { get; }

    /// <summary>
    ///     Gets what the revocation check found: <see cref="PdfCheckResult.NotChecked"/> when revocation checking is
    ///     off, <see cref="PdfCheckResult.Passed"/> when no certificate is revoked and every status was determined,
    ///     <see cref="PdfCheckResult.Failed"/> when a certificate is revoked, and
    ///     <see cref="PdfCheckResult.Inconclusive"/> when the status could not be determined (or the chain did not
    ///     build far enough to check it).
    /// </summary>
    public PdfCheckResult Revocation { get; }
}
