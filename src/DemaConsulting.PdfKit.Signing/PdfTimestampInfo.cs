using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     What verification found about a timestamp: a signature timestamp or a document timestamp.
/// </summary>
/// <remarks>
///     Immutable and thread-safe.
/// </remarks>
public sealed class PdfTimestampInfo
{
    /// <summary>
    ///     Gets the time certified by the authority, or null when the token does not decode.
    /// </summary>
    public DateTimeOffset? Time { get; internal init; }

    /// <summary>
    ///     Gets the authority's signer certificate, or null when it is not found.
    /// </summary>
    public X509Certificate2? Authority { get; internal init; }

    /// <summary>
    ///     Gets the object identifier of the authority's policy, or null.
    /// </summary>
    public string? PolicyOid { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the token decoded.
    /// </summary>
    public bool IsDecoded { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the token's imprint is the digest of what it timestamps (the signature value,
    ///     or the document bytes of a document timestamp).
    /// </summary>
    public bool IsImprintValid { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the token's signature verifies with the authority's certificate.
    /// </summary>
    public bool IsSignatureValid { get; internal init; }

    /// <summary>
    ///     Gets the validation of the authority's certificate chain, or null when no chain policy was given.
    /// </summary>
    public PdfChainValidation? Chain { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the token decoded, covers what it timestamps, and verifies (trust is
    ///     reported separately in <see cref="Chain"/>).
    /// </summary>
    public bool IsValid => IsDecoded && IsImprintValid && IsSignatureValid;
}
