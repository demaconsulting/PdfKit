namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The source of RFC 3161 timestamp tokens: a time-stamping authority that certifies that a digest existed at a
///     point in time.
/// </summary>
/// <remarks>
///     <para>
///         Used for the signature timestamp of a PAdES B-T signature (the digest of the signature value) and for
///         document timestamps (the digest of the signed bytes of the document). <see cref="PdfHttpTimestampClient"/>
///         talks to an authority over HTTP; other implementations can add authentication, retries, or a different
///         transport. Every token is checked before it is embedded: it must decode, its imprint must be the
///         requested digest, and its signature must verify.
///     </para>
///     <para>
///         Implementations used concurrently by several signing operations must be thread-safe.
///     </para>
/// </remarks>
public interface IPdfTimestampClient
{
    /// <summary>
    ///     Gets the number of bytes to reserve in a signature for the token, including the authority's certificates;
    ///     a larger token makes the signer build the update again with more space.
    /// </summary>
    int EstimatedTokenSize { get; }

    /// <summary>
    ///     Obtains a timestamp token for a digest.
    /// </summary>
    /// <param name="hash">The digest to timestamp (the message imprint).</param>
    /// <param name="digestAlgorithm">The algorithm that produced <paramref name="hash"/>.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    ///     The DER-encoded TimeStampToken: a CMS ContentInfo holding the SignedData of a TSTInfo whose imprint is
    ///     <paramref name="hash"/>.
    /// </returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
    Task<byte[]> GetTimestampTokenAsync(
        ReadOnlyMemory<byte> hash,
        PdfDigestAlgorithm digestAlgorithm,
        CancellationToken cancellationToken);
}
