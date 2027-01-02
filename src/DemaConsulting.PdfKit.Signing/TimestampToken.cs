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
/// <param name="ImprintAlgorithmOid">The object identifier of the imprint's hash algorithm, or null when not decoded.</param>
/// <param name="SerialNumber">The token's serial number in hexadecimal, or null when not decoded.</param>
internal sealed record TimestampTokenCheck(
    bool IsDecoded,
    DateTimeOffset? Time,
    bool IsImprintValid,
    bool IsSignatureValid,
    X509Certificate2? Authority,
    string? PolicyOid,
    IReadOnlyList<X509Certificate2> Certificates,
    byte[] Encoded,
    bool IsImprintWeak = false,
    string? ImprintAlgorithmOid = null,
    string? SerialNumber = null);

/// <summary>
///     Decodes and checks RFC 3161 timestamp tokens for the signer (before embedding a token) and the verifier
///     (when reporting one).
/// </summary>
/// <remarks>
///     The token's signature is verified over the token's own imprint, separately from comparing that imprint with
///     the digest of the timestamped data, so that a token for other data is reported as an imprint mismatch rather
///     than as a broken signature. Decoding and verification use System.Security.Cryptography.Pkcs
///     (<see cref="Rfc3161TimestampToken"/>), which also requires the token to bind its signer certificate with a
///     signing-certificate attribute and the signer certificate to have one critical extended key usage that lists
///     id-kp-timeStamping; the signature is accepted only when that usage lists no other purpose (RFC 3161 §2.3).
///     A SHA-1 imprint is still checked, so that existing tokens can be verified, and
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
    /// <returns>
    ///     The findings; whatever the platform's cryptography reports for a damaged token (see
    ///     <see cref="CmsSignatureReader.IsPlatformFailure"/>) is reported as a token that does not decode.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="digestOf"/> is null.</exception>
    public static TimestampTokenCheck Check(ReadOnlyMemory<byte> token, Func<HashAlgorithmName, byte[]> digestOf)
    {
        ArgumentNullException.ThrowIfNull(digestOf);

        // An exception of the caller's own callback is not a platform failure
        Exception? callbackFailure = null;
        byte[] GuardedDigestOf(HashAlgorithmName name)
        {
            try
            {
                return digestOf(name);
            }
            catch (Exception ex)
            {
                callbackFailure = ex;
                throw;
            }
        }

        try
        {
            return CheckCore(token, GuardedDigestOf);
        }
        catch (Exception ex) when (callbackFailure is null && CmsSignatureReader.IsPlatformFailure(ex))
        {
            return NotDecoded(token);
        }
    }

    private static TimestampTokenCheck CheckCore(ReadOnlyMemory<byte> token, Func<HashAlgorithmName, byte[]> digestOf)
    {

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
        var imprintOid = info.HashAlgorithmId.Value;
        var serial = Convert.ToHexString(info.GetSerialNumber().Span);
        if (!PdfDigestAlgorithms.TryGetHashAlgorithmName(info.HashAlgorithmId.Value, out var hashName))
        {
            return new TimestampTokenCheck(
                true, info.Timestamp, false, false, null, info.PolicyId.Value, certificates, cms.Encode(),
                ImprintAlgorithmOid: imprintOid, SerialNumber: serial);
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
                [.. certificates]);
        }
        catch (Exception ex) when (CmsSignatureReader.IsPlatformFailure(ex))
        {
            isSignatureValid = false;
        }

        // RFC 3161 §2.3: the authority's key is reserved for time stamping. System.Security.Cryptography.Pkcs requires
        // exactly one extended key usage extension that is critical and lists id-kp-timeStamping, but accepts further
        // purposes beside it, so the certificate that signed the token must also list that purpose alone
        if (isSignatureValid && (authority is null || !HasOnlyTimeStampingUsage(authority)))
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
            hashName == HashAlgorithmName.SHA1,
            imprintOid,
            serial);
    }

    /// <summary>
    ///     Determines whether a certificate has the extended key usage of a time-stamping authority and nothing else:
    ///     one critical extension that lists id-kp-timeStamping alone (RFC 3161 §2.3).
    /// </summary>
    /// <param name="certificate">The certificate that signed the token.</param>
    /// <returns><see langword="true"/> when the usage is exactly that.</returns>
    private static bool HasOnlyTimeStampingUsage(X509Certificate2 certificate)
    {
        // Exactly one extended key usage extension
        X509EnhancedKeyUsageExtension? usage = null;
        foreach (var extension in certificate.Extensions)
        {
            if (extension is not X509EnhancedKeyUsageExtension found)
            {
                continue;
            }

            if (usage is not null)
            {
                return false;
            }

            usage = found;
        }

        // It is critical and lists id-kp-timeStamping alone
        return usage is { Critical: true, EnhancedKeyUsages: [{ Value: CmsObjectIdentifiers.TimeStamping }] };
    }

    /// <summary>
    ///     Creates the findings for a token that does not decode.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <returns>The findings.</returns>
    private static TimestampTokenCheck NotDecoded(ReadOnlyMemory<byte> token) =>
        new(false, null, false, false, null, null, [], token.ToArray());
}
