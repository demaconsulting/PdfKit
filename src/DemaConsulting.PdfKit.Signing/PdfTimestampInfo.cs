using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     What verification found about a timestamp: a signature timestamp or a document timestamp.
/// </summary>
/// <remarks>
///     <para>
///         Two kinds of timestamp reach this type, which differ in what they timestamp and in what creates them:
///     </para>
///     <list type="table">
///         <listheader>
///             <term>Kind</term>
///             <description>What it timestamps, where it is, and how it is made</description>
///         </listheader>
///         <item>
///             <term>Signature timestamp</term>
///             <description>
///                 The signature value of one signature (PAdES B-T); inside that signature, reported as its
///                 <see cref="PdfSignatureInfo.Timestamp"/>. Made while signing, by setting
///                 <see cref="PdfSignatureOptions.TimestampClient"/>.
///             </description>
///         </item>
///         <item>
///             <term>Document timestamp</term>
///             <description>
///                 The whole file up to its revision, with no signer; a signature entry of
///                 <see cref="PdfSignatureInfo.Kind"/> <see cref="PdfSignatureKind.DocumentTimestamp"/> whose
///                 <see cref="PdfSignatureInfo.Timestamp"/> is the token itself. Added to a finished file by
///                 <see cref="PdfDocumentSigner.AddDocumentTimestampAsync(ReadOnlyMemory{byte}, IPdfTimestampClient, PdfDocumentTimestampOptions, CancellationToken)"/>.
///             </description>
///         </item>
///     </list>
///     <para>
///         Immutable and thread-safe.
///     </para>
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
    ///     Gets the object identifier of the hash algorithm of the token's message imprint, or null when the token does
    ///     not decode.
    /// </summary>
    public string? ImprintAlgorithmOid { get; internal init; }

    /// <summary>
    ///     Gets the serial number the authority gave the token, in hexadecimal without separators, or null when the
    ///     token does not decode.
    /// </summary>
    public string? SerialNumber { get; internal init; }

    /// <summary>
    ///     Gets whether the time the token certifies is consistent with the signing time the signature claims: true
    ///     when <see cref="Time"/> is not earlier than the claim (the later of <see cref="PdfSignatureInfo.SigningTime"/>
    ///     and <see cref="PdfSignatureInfo.CmsSigningTime"/>) by more than
    ///     <see cref="PdfVerificationOptions.MaxTimestampClockSkew"/>, false when it is; null when there is nothing to
    ///     compare (a document timestamp, a token that does not decode, or a signature that claims no time).
    /// </summary>
    /// <remarks>
    ///     A timestamp proves that the signature existed at its time, so it cannot precede the time the signer claims.
    ///     Only that direction is checked: a timestamp later than the claim is the normal case, and a timestamp in the
    ///     future of the verifier is not judged, because verification has no trusted clock. An inconsistency is
    ///     reported as an issue of kind <see cref="PdfSignatureIssueKind.InconsistentTimestamp"/>.
    /// </remarks>
    public bool? IsTimeConsistent { get; internal init; }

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
    /// <remarks>
    ///     The chain is built for the time-stamping purpose (the extended key usage id-kp-timeStamping, unless the
    ///     policy names its own application policy) and, when it comes from <see cref="PdfVerificationOptions.ChainPolicy"/>,
    ///     evaluated at <see cref="Time"/>, the time the token certifies, rather than at the policy's verification time. A
    ///     <see cref="PdfVerificationOptions.TimestampChainPolicy"/> is used as given, including its verification time.
    /// </remarks>
    public PdfChainValidation? Chain { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the token decoded, covers what it timestamps, and verifies (trust is
    ///     reported separately in <see cref="Chain"/>).
    /// </summary>
    public bool IsValid => IsDecoded && IsImprintValid && IsSignatureValid;
}
