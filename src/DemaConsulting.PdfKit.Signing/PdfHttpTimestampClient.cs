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
///         The caller supplies and owns the <see cref="HttpClient"/>, so authentication headers, proxies, and handler
///         lifetime follow the application's own HTTP policy; the client never disposes it. Only the
///         response headers are read before the size is checked: a declared length above
///         <see cref="MaxResponseSize"/> is refused before the body is read, and an undeclared body is streamed and
///         abandoned as soon as it passes the limit, so at most that many bytes are ever held. The client keeps no
///         per-request state and is thread-safe as long as the <see cref="HttpClient"/> is (which it is for concurrent
///         requests).
///     </para>
///     <para>
///         <b>Timeouts.</b> The <see cref="HttpClient.Timeout"/> of the caller's client (100 seconds by default) applies
///         to every attempt. <see cref="RequestTimeout"/> optionally sets a shorter or longer limit for one attempt,
///         covering the request and the reading of the response; it is off by default.
///         <b>Retries.</b> By default one request is sent and a failure is reported at once, so the client makes no
///         network request beyond the one the caller asked for. <see cref="MaxRetries"/> opts into repeating a request
///         that failed for a transient reason (the authority could not be reached, an attempt timed out, or it answered
///         with HTTP status 408, 429, 500, 502, 503, or 504) after <see cref="RetryDelay"/>, doubled for every further
///         retry and never more than one minute. Every attempt is a new request with a fresh nonce. A rejection, an
///         invalid or oversized response, any other HTTP error status, and cancellation are never retried, and
///         <c>Retry-After</c> headers are not honored. The work is bounded: at most <c>MaxRetries + 1</c> requests, so
///         the longest the call can take is <c>(MaxRetries + 1)</c> times the per-attempt timeout plus the delays.
///     </para>
///     <para>
///         <b>Failures.</b> Called directly, the client reports the failures it detects as a
///         <see cref="PdfTimestampException"/> (which is a <see cref="PdfSigningException"/>) with a
///         <see cref="PdfTimestampException.Kind"/>; it lets the transport's own <see cref="HttpRequestException"/>
///         and the <see cref="OperationCanceledException"/> of an expired <see cref="HttpClient.Timeout"/> pass
///         through unchanged, and after the retries are exhausted it rethrows the last failure with its original type.
///         <see cref="PdfDocumentSigner"/> converts all of them to <see cref="PdfTimestampException"/>.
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
    ///     The longest wait between two attempts.
    /// </summary>
    private static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(1);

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
    ///     The per-attempt timeout, or null for none of this client's own.
    /// </summary>
    private readonly TimeSpan? _requestTimeout;

    /// <summary>
    ///     The number of retries.
    /// </summary>
    private readonly int _maxRetries;

    /// <summary>
    ///     The wait before the first retry.
    /// </summary>
    private readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(1);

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
    ///     Gets the longest time one attempt (the request and the reading of its response) may take before the client
    ///     gives up on it, or <see langword="null"/> (the default) to leave the timeout to the caller's
    ///     <see cref="HttpClient.Timeout"/>. Must be between 1 millisecond and 10 minutes.
    /// </summary>
    /// <remarks>
    ///     When this limit expires (and the caller did not cancel) the attempt fails with a
    ///     <see cref="PdfTimestampException"/> of kind <see cref="PdfTimestampFailureKind.TimedOut"/>; the
    ///     <see cref="HttpClient.Timeout"/> still applies as well, and whichever is shorter ends the attempt first.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is outside the range.</exception>
    public TimeSpan? RequestTimeout
    {
        get => _requestTimeout;
        init => _requestTimeout = value is null || (value.Value >= TimeSpan.FromMilliseconds(1) && value.Value <= TimeSpan.FromMinutes(10))
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The request timeout must be between 1 millisecond and 10 minutes.");
    }

    /// <summary>
    ///     Gets the number of times a request that failed for a transient reason is repeated; 0 (the default) sends one
    ///     request and never retries. Must be between 0 and 5.
    /// </summary>
    /// <remarks>
    ///     A request is repeated only when the authority could not be reached, an attempt timed out, or the authority
    ///     answered with HTTP status 408, 429, 500, 502, 503, or 504. See <see cref="RetryDelay"/> for the wait.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is outside the range.</exception>
    public int MaxRetries
    {
        get => _maxRetries;
        init => _maxRetries = value is >= 0 and <= 5
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The maximum number of retries must be between 0 and 5.");
    }

    /// <summary>
    ///     Gets the wait before the first retry; 1 second by default, doubled for every further retry and never more
    ///     than 1 minute. Must be between 0 and 1 minute.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is outside the range.</exception>
    public TimeSpan RetryDelay
    {
        get => _retryDelay;
        init => _retryDelay = value >= TimeSpan.Zero && value <= MaxDelay
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The retry delay must be between 0 and 1 minute.");
    }

    /// <summary>
    ///     Requests a timestamp token for a digest from the authority.
    /// </summary>
    /// <remarks>
    ///     Sends one HTTP POST request, and up to <see cref="MaxRetries"/> more when the failure is transient. The
    ///     token is checked against the request (imprint and nonce) before it is returned; the caller checks it again
    ///     before embedding it.
    /// </remarks>
    /// <param name="hash">The digest to timestamp; its length must match <paramref name="digestAlgorithm"/>.</param>
    /// <param name="digestAlgorithm">The algorithm that produced <paramref name="hash"/>.</param>
    /// <param name="cancellationToken">Cancels the request, including the wait between retries.</param>
    /// <returns>The DER-encoded timestamp token.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="digestAlgorithm"/> is not defined.</exception>
    /// <exception cref="ArgumentException">Thrown when the digest length does not match the algorithm.</exception>
    /// <exception cref="HttpRequestException">Thrown when the request cannot be sent or the connection fails.</exception>
    /// <exception cref="PdfTimestampException">
    ///     Thrown when the authority answers with an HTTP error status, a response larger than
    ///     <see cref="MaxResponseSize"/>, a rejection, a response that does not answer the request, or when
    ///     <see cref="RequestTimeout"/> expires.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    ///     Thrown when <paramref name="cancellationToken"/> is canceled, or when the <see cref="HttpClient.Timeout"/>
    ///     of the caller's client expires.
    /// </exception>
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

        // One attempt, and a bounded number of retries for transient failures; the last failure keeps its own type
        var retries = 0;
        while (true)
        {
            try
            {
                return await AttemptAsync(hash, digestAlgorithm, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (retries < MaxRetries && IsRetryable(ex, cancellationToken))
            {
                retries++;
                await Task.Delay(DelayBeforeRetry(retries), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    ///     Determines whether a failed attempt is repeated.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <returns><see langword="true"/> for a transient failure that the caller did not cancel.</returns>
    private static bool IsRetryable(Exception failure, CancellationToken cancellationToken) =>
        !cancellationToken.IsCancellationRequested && failure switch
        {
            PdfTimestampException timestamp => timestamp.IsTransient,
            HttpRequestException => true,
            OperationCanceledException => true,
            _ => false,
        };

    /// <summary>
    ///     Computes the wait before a retry: the delay doubled for every earlier retry, and at most one minute.
    /// </summary>
    /// <param name="retry">The number of the retry, from 1.</param>
    /// <returns>The wait.</returns>
    private TimeSpan DelayBeforeRetry(int retry) =>
        TimeSpan.FromTicks(Math.Min(RetryDelay.Ticks * (1L << (retry - 1)), MaxDelay.Ticks));

    /// <summary>
    ///     Makes one request, under this client's own timeout when there is one.
    /// </summary>
    /// <param name="hash">The digest to timestamp.</param>
    /// <param name="digestAlgorithm">The algorithm that produced <paramref name="hash"/>.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <returns>The DER-encoded token.</returns>
    private async Task<byte[]> AttemptAsync(
        ReadOnlyMemory<byte> hash,
        PdfDigestAlgorithm digestAlgorithm,
        CancellationToken cancellationToken)
    {
        if (RequestTimeout is not { } timeout)
        {
            return await SendAsync(hash, digestAlgorithm, cancellationToken).ConfigureAwait(false);
        }

        // Only this client's own limit expiring (the caller did not cancel) is a timeout of the attempt
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            return await SendAsync(hash, digestAlgorithm, limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new PdfTimestampException(
                $"The time-stamping authority did not answer within the request timeout of {timeout}.", ex)
            {
                Kind = PdfTimestampFailureKind.TimedOut,
            };
        }
    }

    /// <summary>
    ///     Sends one request and checks the response.
    /// </summary>
    /// <param name="hash">The digest to timestamp.</param>
    /// <param name="digestAlgorithm">The algorithm that produced <paramref name="hash"/>.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The DER-encoded token.</returns>
    private async Task<byte[]> SendAsync(
        ReadOnlyMemory<byte> hash,
        PdfDigestAlgorithm digestAlgorithm,
        CancellationToken cancellationToken)
    {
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
            throw new PdfTimestampException(
                $"The time-stamping authority answered with HTTP status {(int)response.StatusCode} ({response.ReasonPhrase}).")
            {
                Kind = PdfTimestampFailureKind.HttpStatus,
                StatusCode = response.StatusCode,
            };
        }

        var body = await ReadBoundedAsync(response.Content, cancellationToken).ConfigureAwait(false);

        // The response must grant a token that answers this request
        try
        {
            var token = request.ProcessResponse(body, out var consumed);
            if (consumed != body.Length)
            {
                throw new PdfTimestampException("The time-stamping authority's response has trailing data.")
                {
                    Kind = PdfTimestampFailureKind.InvalidToken,
                };
            }

            return token.AsSignedCms().Encode();
        }
        catch (CryptographicException ex)
        {
            throw new PdfTimestampException(
                "The time-stamping authority rejected the request or answered with an invalid response: " + ex.Message, ex)
            {
                Kind = PdfTimestampFailureKind.Rejected,
            };
        }
    }

    /// <summary>
    ///     Reads a response body, refusing one larger than <see cref="MaxResponseSize"/>.
    /// </summary>
    /// <param name="content">The response content.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The body bytes.</returns>
    /// <exception cref="PdfTimestampException">Thrown when the body is larger than the limit.</exception>
    private async Task<byte[]> ReadBoundedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        // A declared length past the limit is refused before reading
        if (content.Headers.ContentLength is { } declared && declared > MaxResponseSize)
        {
            throw TooLarge();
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
                throw TooLarge();
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        return buffer.ToArray();
    }

    /// <summary>
    ///     Creates the exception for a response past the size limit.
    /// </summary>
    /// <returns>The exception.</returns>
    private static PdfTimestampException TooLarge() =>
        new("The time-stamping authority's response is larger than the maximum response size.")
        {
            Kind = PdfTimestampFailureKind.ResponseTooLarge,
        };
}
