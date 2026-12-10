using System.Security.Cryptography;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The message digest algorithms a signature or timestamp can use.
/// </summary>
/// <remarks>
///     Only the SHA-2 family is offered for signing: SHA-1 and MD5 are broken for signatures and are refused by
///     PAdES (ETSI EN 319 142-1) and current validators.
/// </remarks>
public enum PdfDigestAlgorithm
{
    /// <summary>
    ///     SHA-256 (32-byte digest); the default and the most widely supported choice.
    /// </summary>
    Sha256,

    /// <summary>
    ///     SHA-384 (48-byte digest), the usual partner of ECDSA P-384 keys.
    /// </summary>
    Sha384,

    /// <summary>
    ///     SHA-512 (64-byte digest), the usual partner of ECDSA P-521 keys.
    /// </summary>
    Sha512,
}

/// <summary>
///     The properties of each <see cref="PdfDigestAlgorithm"/>: its .NET name, object identifier, and length.
/// </summary>
/// <remarks>
///     Kept in one place so that the signer, the CMS builder, the byte range digest, and the timestamp client
///     always agree on the mapping. Stateless and thread-safe.
/// </remarks>
internal static class PdfDigestAlgorithms
{
    /// <summary>
    ///     Checks that a digest algorithm value is one of the defined members.
    /// </summary>
    /// <param name="algorithm">The value to check.</param>
    /// <param name="parameterName">The name of the parameter or option that holds the value.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not defined.</exception>
    public static void Validate(PdfDigestAlgorithm algorithm, string parameterName)
    {
        if (!Enum.IsDefined(algorithm))
        {
            throw new ArgumentOutOfRangeException(parameterName, algorithm, "The digest algorithm is not defined.");
        }
    }

    /// <summary>
    ///     Gets the .NET hash algorithm name of a digest algorithm.
    /// </summary>
    /// <param name="algorithm">The digest algorithm; must be defined.</param>
    /// <returns>The hash algorithm name.</returns>
    public static HashAlgorithmName ToHashAlgorithmName(this PdfDigestAlgorithm algorithm) => algorithm switch
    {
        PdfDigestAlgorithm.Sha384 => HashAlgorithmName.SHA384,
        PdfDigestAlgorithm.Sha512 => HashAlgorithmName.SHA512,
        _ => HashAlgorithmName.SHA256,
    };

    /// <summary>
    ///     Gets the object identifier of a digest algorithm (NIST hash algorithm arc).
    /// </summary>
    /// <param name="algorithm">The digest algorithm; must be defined.</param>
    /// <returns>The dotted object identifier.</returns>
    public static string ToOid(this PdfDigestAlgorithm algorithm) => algorithm switch
    {
        PdfDigestAlgorithm.Sha384 => CmsObjectIdentifiers.Sha384,
        PdfDigestAlgorithm.Sha512 => CmsObjectIdentifiers.Sha512,
        _ => CmsObjectIdentifiers.Sha256,
    };

    /// <summary>
    ///     Gets the digest length of a digest algorithm in bytes.
    /// </summary>
    /// <param name="algorithm">The digest algorithm; must be defined.</param>
    /// <returns>32, 48, or 64.</returns>
    public static int ToLength(this PdfDigestAlgorithm algorithm) => algorithm switch
    {
        PdfDigestAlgorithm.Sha384 => 48,
        PdfDigestAlgorithm.Sha512 => 64,
        _ => 32,
    };

    /// <summary>
    ///     Computes the digest of data with a digest algorithm.
    /// </summary>
    /// <param name="algorithm">The digest algorithm; must be defined.</param>
    /// <param name="data">The data.</param>
    /// <returns>The digest.</returns>
    public static byte[] Hash(this PdfDigestAlgorithm algorithm, ReadOnlySpan<byte> data) => algorithm switch
    {
        PdfDigestAlgorithm.Sha384 => SHA384.HashData(data),
        PdfDigestAlgorithm.Sha512 => SHA512.HashData(data),
        _ => SHA256.HashData(data),
    };

    /// <summary>
    ///     Finds the hash algorithm name for a digest object identifier, accepting SHA-1 so that existing signatures
    ///     made with it can still be checked (and reported as weak).
    /// </summary>
    /// <param name="oid">The dotted object identifier; may be null.</param>
    /// <param name="name">The hash algorithm name when known.</param>
    /// <returns><see langword="true"/> for SHA-1, SHA-256, SHA-384, and SHA-512.</returns>
    public static bool TryGetHashAlgorithmName(string? oid, out HashAlgorithmName name)
    {
        name = oid switch
        {
            CmsObjectIdentifiers.Sha1 => HashAlgorithmName.SHA1,
            CmsObjectIdentifiers.Sha256 => HashAlgorithmName.SHA256,
            CmsObjectIdentifiers.Sha384 => HashAlgorithmName.SHA384,
            CmsObjectIdentifiers.Sha512 => HashAlgorithmName.SHA512,
            _ => default,
        };
        return name != default;
    }
}
