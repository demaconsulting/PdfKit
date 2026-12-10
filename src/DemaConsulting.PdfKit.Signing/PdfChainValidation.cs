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
    internal PdfChainValidation(bool isValid, IReadOnlyList<X509Certificate2> elements, IReadOnlyList<X509ChainStatus> status)
    {
        IsValid = isValid;
        Elements = elements;
        Status = status;
    }

    /// <summary>
    ///     Gets a value indicating whether the chain built to a trusted root and validated under the policy.
    /// </summary>
    public bool IsValid { get; }

    /// <summary>
    ///     Gets the certificates of the built chain, from the end certificate to the root.
    /// </summary>
    public IReadOnlyList<X509Certificate2> Elements { get; }

    /// <summary>
    ///     Gets the status flags of the chain (empty when valid).
    /// </summary>
    public IReadOnlyList<X509ChainStatus> Status { get; }
}
