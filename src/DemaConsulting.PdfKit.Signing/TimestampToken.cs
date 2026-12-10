using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     What checking a timestamp token found: its time, authority, policy, and whether its imprint and signature
///     are valid.
/// </summary>
/// <param name="IsDecoded">Whether the token decoded as an RFC 3161 TimeStampToken.</param>
/// <param name="Time">The time the authority certified, or null when not decoded.</param>
/// <param name="IsImprintValid">Whether the token's message imprint is the digest of the timestamped data.</param>
/// <param name="IsSignatureValid">Whether the token's signature verifies with its signer certificate.</param>
/// <param name="Authority">The authority's signer certificate, or null when not found.</param>
/// <param name="PolicyOid">The authority's policy object identifier, or null when not decoded.</param>
/// <param name="Certificates">The certificates embedded in the token.</param>
/// <param name="Encoded">The token in DER form (normalized), or the input when not decoded.</param>
/// <param name="IsImprintWeak">Whether the token's message imprint uses the weak SHA-1 hash.</param>
internal sealed record TimestampTokenCheck(
    bool IsDecoded,
    DateTimeOffset? Time,
    bool IsImprintValid,
    bool IsSignatureValid,
    X509Certificate2? Authority,
    string? PolicyOid,
    IReadOnlyList<X509Certificate2> Certificates,
    byte[] Encoded,
    bool IsImprintWeak = false);

/// <summary>
///     Decodes and checks RFC 3161 timestamp tokens for the signer (before embedding a token) and the verifier
///     (when reporting one).
/// </summary>
/// <remarks>
///     The token's signature is verified over the token's own imprint, separately from comparing that imprint with
///     the digest of the timestamped data, so that a token for other data is reported as an imprint mismatch rather
///     than as a broken signature. Decoding and verification use System.Security.Cryptography.Pkcs
///     (<see cref="Rfc3161TimestampToken"/>), which also requires the token to bind its signer certificate with a
///     signing-certificate attribute. A SHA-1 imprint is still checked, so that existing tokens can be verified, and
///     reported as weak. Stateless and thread-safe.
/// </remarks>
internal static class TimestampToken
{
    /// <summary>
    ///     Checks a timestamp token against the data it should timestamp.
    /// </summary>
    /// <param name="token">The encoded token; any content is accepted (malformed tokens are reported, not thrown).</param>
    /// <param name="digestOf">
    ///     Computes the digest of the timestamped data with the token's hash algorithm; called at most once.
    /// </param>
    /// <returns>The findings.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="digestOf"/> is null.</exception>
    public static TimestampTokenCheck Check(ReadOnlyMemory<byte> token, Func<HashAlgorithmName, byte[]> digestOf)
    {
        ArgumentNullException.ThrowIfNull(digestOf);

        // Decode the token; trailing bytes after the token are not accepted
        Rfc3161TimestampToken? decoded;
        try
        {
            if (!Rfc3161TimestampToken.TryDecode(token, out decoded, out var consumed) || consumed != token.Length)
            {
                return NotDecoded(token);
            }
        }
        catch (CryptographicException)
        {
            return NotDecoded(token);
        }

        // The imprint must use a known hash and equal the digest of the data
        var info = decoded.TokenInfo;
        var imprint = info.GetMessageHash();
        var cms = decoded.AsSignedCms();
        var certificates = cms.Certificates.Cast<X509Certificate2>().ToList().AsReadOnly();
        if (!PdfDigestAlgorithms.TryGetHashAlgorithmName(info.HashAlgorithmId.Value, out var hashName))
        {
            return new TimestampTokenCheck(
                true, info.Timestamp, false, false, null, info.PolicyId.Value, certificates, cms.Encode());
        }

        var isImprintValid = imprint.Span.SequenceEqual(digestOf(hashName));

        // The signature is verified over the token's own imprint, so it is judged independently of the data
        X509Certificate2? authority = null;
        bool isSignatureValid;
        try
        {
            isSignatureValid = decoded.VerifySignatureForHash(
                imprint.Span,
                hashName,
                out authority,
                new X509Certificate2Collection(certificates.ToArray()));
        }
        catch (CryptographicException)
        {
            isSignatureValid = false;
        }

        return new TimestampTokenCheck(
            true,
            info.Timestamp,
            isImprintValid,
            isSignatureValid,
            authority,
            info.PolicyId.Value,
            certificates,
            cms.Encode(),
            hashName == HashAlgorithmName.SHA1);
    }

    /// <summary>
    ///     Creates the findings for a token that does not decode.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <returns>The findings.</returns>
    private static TimestampTokenCheck NotDecoded(ReadOnlyMemory<byte> token) =>
        new(false, null, false, false, null, null, [], token.ToArray());
}
