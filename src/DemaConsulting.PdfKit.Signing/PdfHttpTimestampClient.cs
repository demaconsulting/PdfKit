using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The timestamp client for an RFC 3161 time-stamping authority reached over HTTP or HTTPS.
/// </summary>
/// <remarks>
///     <para>
///         Each request is an RFC 3161 TimeStampReq (content type <c>application/timestamp-query</c>) posted to the
///         service address, with a fresh random nonce and a request for the authority's certificate, and optionally a
///         policy. The response must be a granted TimeStampResp whose token answers this request (same imprint and
///         nonce, checked by System.Security.Cryptography.Pkcs); the token is returned in DER form.
///     </para>
///     <para>
///         The caller supplies and owns the <see cref="HttpClient"/>, so authentication headers, proxies, timeouts,
///         and handler lifetime follow the application's own HTTP policy; the client never disposes it. Only the
///         response headers are read before the size is checked: a declared length above
///         <see cref="MaxResponseSize"/> is refused before the body is read, and an undeclared body is streamed and
///         abandoned as soon as it passes the limit, so at most that many bytes are ever held. The client keeps no
///         per-request state and is thread-safe as long as the <see cref="HttpClient"/> is (which it is for concurrent
///         requests).
///     </para>
/// </remarks>
public sealed class PdfHttpTimestampClient : IPdfTimestampClient
{
    /// <summary>
    ///     The media type of an RFC 3161 request (RFC 3161 §3.4).
    /// </summary>
    private const string RequestMediaType = "application/timestamp-query";

    /// <summary>
    ///     The number of random bytes in a request nonce.
    /// </summary>
    private const int NonceLength = 16;

    /// <summary>
    ///     The HTTP client used for requests; owned by the caller.
    /// </summary>
    private readonly HttpClient _httpClient;

    /// <summary>
    ///     The number of bytes to reserve for a token.
    /// </summary>
    private readonly int _estimatedTokenSize = 8192;

    /// <summary>
    ///     The largest response accepted, in bytes.
    /// </summary>
    private readonly int _maxResponseSize = 1_048_576;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfHttpTimestampClient"/> class.
    /// </summary>
    /// <param name="serviceUri">The absolute HTTP or HTTPS address of the authority; must not be null.</param>
    /// <param name="httpClient">The HTTP client to send requests with; must not be null; not disposed by this client.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="serviceUri"/> or <paramref name="httpClient"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="serviceUri"/> is not an absolute HTTP or HTTPS address.</exception>
    public PdfHttpTimestampClient(Uri serviceUri, HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(serviceUri);
        ArgumentNullException.ThrowIfNull(httpClient);
        if (!serviceUri.IsAbsoluteUri || (serviceUri.Scheme != Uri.UriSchemeHttp && serviceUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("The service address must be an absolute HTTP or HTTPS address.", nameof(serviceUri));
        }

        ServiceUri = serviceUri;
        _httpClient = httpClient;
    }

    /// <summary>
    ///     Gets the address of the time-stamping authority.
    /// </summary>
    public Uri ServiceUri { get; }

    /// <summary>
    ///     Gets the number of bytes to reserve for a token; 8192 by default, which fits the tokens of common public
    ///     authorities including their certificates. Must be between 1024 and 1 048 576.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is outside the range.</exception>
    public int EstimatedTokenSize
    {
        get => _estimatedTokenSize;
        init => _estimatedTokenSize = value is >= 1024 and <= 1_048_576
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The estimated token size must be between 1024 and 1048576 bytes.");
    }

    /// <summary>
    ///     Gets the largest response accepted, in bytes; 1 048 576 by default. Must be between 1024 and 16 777 216.
    ///     The response body is never buffered beyond this size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is outside the range.</exception>
    public int MaxResponseSize
    {
        get => _maxResponseSize;
        init => _maxResponseSize = value is >= 1024 and <= 16_777_216
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The maximum response size must be between 1024 and 16777216 bytes.");
    }

    /// <summary>
    ///     Gets the object identifier of the timestamp policy to request, or <see langword="null"/> (the default) to
    ///     let the authority use its default policy.
    /// </summary>
    public string? PolicyOid { get; init; }

    /// <summary>
    ///     Requests a timestamp token for a digest from the authority.
    /// </summary>
    /// <remarks>
    ///     Sends one HTTP POST request. The token is checked against the request (imprint and nonce) before it is
    ///     returned; the caller checks it again before embedding it.
    /// </remarks>
    /// <param name="hash">The digest to timestamp; its length must match <paramref name="digestAlgorithm"/>.</param>
    /// <param name="digestAlgorithm">The algorithm that produced <paramref name="hash"/>.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The DER-encoded timestamp token.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="digestAlgorithm"/> is not defined.</exception>
    /// <exception cref="ArgumentException">Thrown when the digest length does not match the algorithm.</exception>
    /// <exception cref="HttpRequestException">Thrown when the request cannot be sent or the connection fails.</exception>
    /// <exception cref="PdfSigningException">
    ///     Thrown when the authority answers with an HTTP error status, a response larger than
    ///     <see cref="MaxResponseSize"/>, a rejection, or a response that does not answer the request.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
    public async Task<byte[]> GetTimestampTokenAsync(
        ReadOnlyMemory<byte> hash,
        PdfDigestAlgorithm digestAlgorithm,
        CancellationToken cancellationToken)
    {
        PdfDigestAlgorithms.Validate(digestAlgorithm, nameof(digestAlgorithm));
        if (hash.Length != digestAlgorithm.ToLength())
        {
            throw new ArgumentException("The digest length does not match the digest algorithm.", nameof(hash));
        }

        // Build the request with a fresh positive nonce, asking for the authority's certificate
        var nonce = RandomNumberGenerator.GetBytes(NonceLength);
        nonce[0] &= 0x7F;
        nonce[0] |= 0x01;
        var request = Rfc3161TimestampRequest.CreateFromHash(
            hash,
            digestAlgorithm.ToHashAlgorithmName(),
            PolicyOid is null ? null : new Oid(PolicyOid),
            nonce,
            requestSignerCertificates: true);

        // Post it and read a bounded response; only the headers are read before the size is checked
        using var content = new ByteArrayContent(request.Encode());
        content.Headers.ContentType = new MediaTypeHeaderValue(RequestMediaType);
        using var message = new HttpRequestMessage(HttpMethod.Post, ServiceUri) { Content = content };
        using var response = await _httpClient
            .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new PdfSigningException(
                $"The time-stamping authority answered with HTTP status {(int)response.StatusCode} ({response.ReasonPhrase}).");
        }

        var body = await ReadBoundedAsync(response.Content, cancellationToken).ConfigureAwait(false);

        // The response must grant a token that answers this request
        try
        {
            var token = request.ProcessResponse(body, out var consumed);
            if (consumed != body.Length)
            {
                throw new PdfSigningException("The time-stamping authority's response has trailing data.");
            }

            return token.AsSignedCms().Encode();
        }
        catch (CryptographicException ex)
        {
            throw new PdfSigningException(
                "The time-stamping authority rejected the request or answered with an invalid response: " + ex.Message, ex);
        }
    }

    /// <summary>
    ///     Reads a response body, refusing one larger than <see cref="MaxResponseSize"/>.
    /// </summary>
    /// <param name="content">The response content.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The body bytes.</returns>
    /// <exception cref="PdfSigningException">Thrown when the body is larger than the limit.</exception>
    private async Task<byte[]> ReadBoundedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        // A declared length past the limit is refused before reading
        if (content.Headers.ContentLength is { } declared && declared > MaxResponseSize)
        {
            throw new PdfSigningException("The time-stamping authority's response is larger than the maximum response size.");
        }

        // Copy at most one byte past the limit, so an undeclared oversize body is detected without reading it all
        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[16384];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MaxResponseSize)
            {
                throw new PdfSigningException("The time-stamping authority's response is larger than the maximum response size.");
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        return buffer.ToArray();
    }
}
