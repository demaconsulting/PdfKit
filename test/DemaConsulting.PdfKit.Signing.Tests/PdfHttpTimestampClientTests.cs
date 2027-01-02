using System.Formats.Asn1;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the PdfHttpTimestampClient unit: the RFC 3161 HTTP client and timestamp token checks.
/// </summary>
/// <remarks>
///     HTTP is replaced by a stub message handler that answers like a time-stamping authority (or misbehaves), so no
///     network is used; tokens are signed by the test TSA certificate.
/// </remarks>
public class PdfHttpTimestampClientTests
{
    /// <summary>
    ///     The address of the stubbed authority.
    /// </summary>
    private static readonly Uri ServiceUri = new("https://tsa.example.test/rfc3161");

    /// <summary>
    ///     Proves that a request is posted as an RFC 3161 query with a nonce and a certificate request, and that the
    ///     granted token is returned.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfHttpTimestampClient_GetTimestampTokenAsync_GrantedResponse_ReturnsToken()
    {
        // Arrange: a stub authority that echoes the request's imprint and nonce
        Rfc3161TimestampRequest? received = null;
        string? contentType = null;
        using var handler = new StubHandler(async request =>
        {
            var parsed = await ParseAsync(request);
            contentType = request.Content?.Headers.ContentType?.MediaType;
            received = parsed;
            return Response(Granted(parsed));
        });
        using var http = new HttpClient(handler);
        var client = new PdfHttpTimestampClient(ServiceUri, http) { PolicyOid = TestTimestampAuthority.PolicyOid };
        var hash = SHA256.HashData("signature value"u8);

        // Act: request a token
        var token = await client.GetTimestampTokenAsync(hash, PdfDigestAlgorithm.Sha256, TestContext.Current.CancellationToken);

        // Assert: the request, and a token for the hash
        Assert.Equal("application/timestamp-query", contentType);
        Assert.NotNull(received!.GetNonce());
        Assert.True(received.RequestSignerCertificate);
        Assert.Equal(TestTimestampAuthority.PolicyOid, received.RequestedPolicyId!.Value);
        Assert.True(Rfc3161TimestampToken.TryDecode(token, out var decoded, out _));
        Assert.True(decoded.TokenInfo.GetMessageHash().Span.SequenceEqual(hash));
    }

    /// <summary>
    ///     Proves that HTTP errors, rejections, oversize responses, and tokens that answer another request are refused.
    /// </summary>
    /// <param name="fault">The kind of bad answer.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("HttpError")]
    [InlineData("Rejected")]
    [InlineData("Oversize")]
    [InlineData("WrongNonce")]
    public async Task PdfHttpTimestampClient_GetTimestampTokenAsync_BadResponse_Throws(string fault)
    {
        // Arrange: a stub authority answering badly
        using var handler = new StubHandler(async request =>
        {
            var parsed = await ParseAsync(request);
            return fault switch
            {
                "HttpError" => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
                "Rejected" => Response(Rejected()),
                "Oversize" => Response(new byte[4096]),
                _ => Response(Granted(parsed, wrongNonce: true)),
            };
        });
        using var http = new HttpClient(handler);
        var client = new PdfHttpTimestampClient(ServiceUri, http) { MaxResponseSize = 2048 };

        // Act / Assert: the answer is refused
        await Assert.ThrowsAsync<PdfTimestampException>(() => client.GetTimestampTokenAsync(
            SHA256.HashData("value"u8), PdfDigestAlgorithm.Sha256, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that an oversize response is refused without being buffered: a declared length past the limit before
    ///     any of the body is read, and an undeclared streamed body as soon as it passes the limit.
    /// </summary>
    /// <param name="declareLength">Whether the response declares its length.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PdfHttpTimestampClient_GetTimestampTokenAsync_StreamedOversizeResponse_RefusedWithoutBuffering(bool declareLength)
    {
        // Arrange: a 64 MiB body that counts the bytes read from it
        var body = new CountingContent(64 * 1024 * 1024, declareLength);
        using var handler = new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = body }));
        using var http = new HttpClient(handler);
        var client = new PdfHttpTimestampClient(ServiceUri, http) { MaxResponseSize = 2048 };

        // Act: request a token
        var exception = await Assert.ThrowsAsync<PdfTimestampException>(() => client.GetTimestampTokenAsync(
            SHA256.HashData("value"u8), PdfDigestAlgorithm.Sha256, TestContext.Current.CancellationToken));

        // Assert: refused as oversize after reading nothing (declared) or at most one read past the limit (undeclared)
        Assert.Contains("maximum response size", exception.Message, StringComparison.Ordinal);
        Assert.True(body.BytesRead <= (declareLength ? 0 : 2048 + 65_536), $"{body.BytesRead} bytes were read.");
    }

    /// <summary>
    ///     Proves that invalid construction arguments and request arguments are refused.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfHttpTimestampClient_Constructor_InvalidArguments_Throw()
    {
        // Arrange: an HTTP client that is never used
        using var http = new HttpClient();
        var client = new PdfHttpTimestampClient(ServiceUri, http);

        // Act / Assert: relative and non-HTTP addresses, null arguments, bad limits, and wrong digests are refused
        Assert.Throws<ArgumentException>(() => new PdfHttpTimestampClient(new Uri("/tsa", UriKind.Relative), http));
        Assert.Throws<ArgumentException>(() => new PdfHttpTimestampClient(new Uri("ftp://tsa.example.test"), http));
        Assert.Throws<ArgumentNullException>(() => new PdfHttpTimestampClient(ServiceUri, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfHttpTimestampClient(ServiceUri, http) { EstimatedTokenSize = 10 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfHttpTimestampClient(ServiceUri, http) { MaxResponseSize = 10 });
        await Assert.ThrowsAsync<ArgumentException>(() => client.GetTimestampTokenAsync(new byte[5], PdfDigestAlgorithm.Sha256, CancellationToken.None));
        Assert.Equal(8192, client.EstimatedTokenSize);
    }

    /// <summary>
    ///     Proves that a request that does not answer within the client's own timeout fails with a timestamp exception
    ///     of kind timed out, that is transient, and that is not a cancellation.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfHttpTimestampClient_GetTimestampTokenAsync_RequestTimeout_ThrowsTimedOutTimestampException()
    {
        // Arrange: an authority that never answers, and a short request timeout
        using var handler = new TokenHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var http = new HttpClient(handler);
        var client = new PdfHttpTimestampClient(ServiceUri, http) { RequestTimeout = TimeSpan.FromMilliseconds(50) };

        // Act: request a token without canceling
        var exception = await Assert.ThrowsAsync<PdfTimestampException>(() => client.GetTimestampTokenAsync(
            SHA256.HashData("value"u8), PdfDigestAlgorithm.Sha256, TestContext.Current.CancellationToken));

        // Assert: a timeout of the attempt, not a cancellation, with the cause kept
        Assert.Equal(PdfTimestampFailureKind.TimedOut, exception.Kind);
        Assert.True(exception.IsTransient);
        Assert.IsAssignableFrom<OperationCanceledException>(exception.InnerException);
        Assert.Equal(PdfErrorCodes.SigningTimestampFailed, exception.Code);
    }

    /// <summary>
    ///     Proves that the timeout of the caller's own <see cref="HttpClient"/> keeps its shipped contract when the client
    ///     is called directly: a cancellation exception, not a timestamp exception.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfHttpTimestampClient_GetTimestampTokenAsync_HttpClientTimeout_StaysOperationCanceled()
    {
        // Arrange: an authority that never answers and an HTTP client with a short timeout
        using var handler = new TokenHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(50) };
        var client = new PdfHttpTimestampClient(ServiceUri, http);

        // Act / Assert: the HTTP client's timeout surfaces as it always did
        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetTimestampTokenAsync(
            SHA256.HashData("value"u8), PdfDigestAlgorithm.Sha256, TestContext.Current.CancellationToken));
        Assert.IsNotAssignableFrom<PdfException>(exception);
    }

    /// <summary>
    ///     Proves that with retries enabled a transient failure is repeated with a new request (a fresh nonce) until the
    ///     authority grants a token.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfHttpTimestampClient_GetTimestampTokenAsync_RetryTransientThenSuccess_ReturnsTokenWithFreshNonce()
    {
        // Arrange: an authority that is unavailable twice (once as a status, once as a transport failure) and then grants
        var nonces = new List<string>();
        var calls = 0;
        using var handler = new StubHandler(async request =>
        {
            var parsed = await ParseAsync(request);
            nonces.Add(Convert.ToHexString(parsed.GetNonce()!.Value.Span));
            return Interlocked.Increment(ref calls) switch
            {
                1 => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
                2 => throw new HttpRequestException("connection refused"),
                _ => Response(Granted(parsed)),
            };
        });
        using var http = new HttpClient(handler);
        var client = new PdfHttpTimestampClient(ServiceUri, http) { MaxRetries = 2, RetryDelay = TimeSpan.Zero };

        // Act: request a token
        var token = await client.GetTimestampTokenAsync(
            SHA256.HashData("value"u8), PdfDigestAlgorithm.Sha256, TestContext.Current.CancellationToken);

        // Assert: three requests, each with its own nonce, and a token at the end
        Assert.Equal(3, calls);
        Assert.Equal(3, nonces.Distinct().Count());
        Assert.True(Rfc3161TimestampToken.TryDecode(token, out _, out _));
    }

    /// <summary>
    ///     Proves that when the retries are exhausted the last failure is rethrown with its original type and that at
    ///     most one request more than the retries is sent.
    /// </summary>
    /// <param name="useStatus">Whether the failure is an HTTP status rather than a transport failure.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PdfHttpTimestampClient_GetTimestampTokenAsync_RetriesExhausted_RethrowsLastFailureOfOriginalType(bool useStatus)
    {
        // Arrange: an authority that always fails transiently
        var calls = 0;
        using var handler = new StubHandler(_ =>
        {
            Interlocked.Increment(ref calls);
            return useStatus
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway))
                : throw new HttpRequestException("connection refused");
        });
        using var http = new HttpClient(handler);
        var client = new PdfHttpTimestampClient(ServiceUri, http) { MaxRetries = 2, RetryDelay = TimeSpan.Zero };

        // Act: request a token
        Exception failure = await Assert.ThrowsAnyAsync<Exception>(() => client.GetTimestampTokenAsync(
            SHA256.HashData("value"u8), PdfDigestAlgorithm.Sha256, TestContext.Current.CancellationToken));

        // Assert: one request plus two retries, and the failure of the last one with its own type
        Assert.Equal(3, calls);
        if (useStatus)
        {
            var timestamp = Assert.IsType<PdfTimestampException>(failure);
            Assert.Equal(HttpStatusCode.BadGateway, timestamp.StatusCode);
        }
        else
        {
            Assert.IsType<HttpRequestException>(failure);
        }
    }

    /// <summary>
    ///     Proves that failures that a repeated request would not fix are never retried: other HTTP error statuses and a
    ///     rejection.
    /// </summary>
    /// <param name="fault">The failure.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("NotFound")]
    [InlineData("Unauthorized")]
    [InlineData("Rejected")]
    [InlineData("Oversize")]
    public async Task PdfHttpTimestampClient_GetTimestampTokenAsync_NonTransientStatusOrRejection_NotRetried(string fault)
    {
        // Arrange: an authority that answers with a permanent failure
        var calls = 0;
        using var handler = new StubHandler(_ =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult(fault switch
            {
                "NotFound" => new HttpResponseMessage(HttpStatusCode.NotFound),
                "Unauthorized" => new HttpResponseMessage(HttpStatusCode.Unauthorized),
                "Rejected" => Response(Rejected()),
                _ => Response(new byte[4096]),
            });
        });
        using var http = new HttpClient(handler);
        var client = new PdfHttpTimestampClient(ServiceUri, http) { MaxRetries = 3, RetryDelay = TimeSpan.Zero, MaxResponseSize = 2048 };

        // Act / Assert: refused after one request
        await Assert.ThrowsAsync<PdfTimestampException>(() => client.GetTimestampTokenAsync(
            SHA256.HashData("value"u8), PdfDigestAlgorithm.Sha256, TestContext.Current.CancellationToken));
        Assert.Equal(1, calls);
    }

    /// <summary>
    ///     Proves that by default the client sends exactly one request and does not retry, so it makes no network
    ///     request beyond the one asked for.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfHttpTimestampClient_GetTimestampTokenAsync_DefaultNoRetry_OneRequest()
    {
        // Arrange: a transiently failing authority and a client with the default policy
        var calls = 0;
        using var handler = new StubHandler(_ =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        });
        using var http = new HttpClient(handler);
        var client = new PdfHttpTimestampClient(ServiceUri, http);

        // Act / Assert: one request, the defaults are as documented
        await Assert.ThrowsAsync<PdfTimestampException>(() => client.GetTimestampTokenAsync(
            SHA256.HashData("value"u8), PdfDigestAlgorithm.Sha256, TestContext.Current.CancellationToken));
        Assert.Equal(1, calls);
        Assert.Equal(0, client.MaxRetries);
        Assert.Null(client.RequestTimeout);
        Assert.Equal(TimeSpan.FromSeconds(1), client.RetryDelay);
    }

    /// <summary>
    ///     Proves that canceling while the client waits before a retry cancels the request, and that no further request
    ///     is sent.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfHttpTimestampClient_GetTimestampTokenAsync_CancelDuringDelay_Canceled()
    {
        // Arrange: an authority that fails once; the caller cancels shortly after that request while the client waits a minute
        using var source = new CancellationTokenSource();
        var calls = 0;
        using var handler = new StubHandler(_ =>
        {
            Interlocked.Increment(ref calls);
            source.CancelAfter(TimeSpan.FromMilliseconds(500));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        });
        using var http = new HttpClient(handler);
        var client = new PdfHttpTimestampClient(ServiceUri, http) { MaxRetries = 1, RetryDelay = TimeSpan.FromMinutes(1) };

        // Act / Assert: the wait is canceled by the caller
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetTimestampTokenAsync(
            SHA256.HashData("value"u8), PdfDigestAlgorithm.Sha256, source.Token));
        Assert.Equal(1, calls);
    }

    /// <summary>
    ///     Proves that the timeout and retry options are validated on init, at their limits.
    /// </summary>
    [Fact]
    public void PdfHttpTimestampClient_Options_OutOfRange_Throw()
    {
        // Arrange: an HTTP client that is never used
        using var http = new HttpClient();

        // Act / Assert: values outside the documented ranges are refused
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfHttpTimestampClient(ServiceUri, http) { RequestTimeout = TimeSpan.Zero });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfHttpTimestampClient(ServiceUri, http) { RequestTimeout = TimeSpan.FromMinutes(11) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfHttpTimestampClient(ServiceUri, http) { MaxRetries = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfHttpTimestampClient(ServiceUri, http) { MaxRetries = 6 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfHttpTimestampClient(ServiceUri, http) { RetryDelay = TimeSpan.FromSeconds(-1) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfHttpTimestampClient(ServiceUri, http) { RetryDelay = TimeSpan.FromMinutes(2) });

        // And the limits themselves are accepted
        var limits = new PdfHttpTimestampClient(ServiceUri, http)
        {
            RequestTimeout = TimeSpan.FromMinutes(10),
            MaxRetries = 5,
            RetryDelay = TimeSpan.FromMinutes(1),
        };
        Assert.Equal(5, limits.MaxRetries);
    }

    /// <summary>
    ///     Proves that each kind of failure the client detects is reported with its kind, and that an HTTP status is
    ///     reported with its code and whether it is transient.
    /// </summary>
    /// <param name="fault">The failure.</param>
    /// <param name="kind">The expected kind.</param>
    /// <param name="status">The expected HTTP status, or 0 for none.</param>
    /// <param name="isTransient">The expected transience.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("503", PdfTimestampFailureKind.HttpStatus, 503, true)]
    [InlineData("429", PdfTimestampFailureKind.HttpStatus, 429, true)]
    [InlineData("408", PdfTimestampFailureKind.HttpStatus, 408, true)]
    [InlineData("500", PdfTimestampFailureKind.HttpStatus, 500, true)]
    [InlineData("504", PdfTimestampFailureKind.HttpStatus, 504, true)]
    [InlineData("404", PdfTimestampFailureKind.HttpStatus, 404, false)]
    [InlineData("401", PdfTimestampFailureKind.HttpStatus, 401, false)]
    [InlineData("Rejected", PdfTimestampFailureKind.Rejected, 0, false)]
    [InlineData("WrongNonce", PdfTimestampFailureKind.Rejected, 0, false)]
    [InlineData("Oversize", PdfTimestampFailureKind.ResponseTooLarge, 0, false)]
    public async Task PdfHttpTimestampClient_GetTimestampTokenAsync_HttpStatus_ReportsStatusCodeAndTransience(
        string fault,
        PdfTimestampFailureKind kind,
        int status,
        bool isTransient)
    {
        // Arrange: an authority answering with the failure
        using var handler = new StubHandler(async request =>
        {
            var parsed = await ParseAsync(request);
            return fault switch
            {
                "Rejected" => Response(Rejected()),
                "WrongNonce" => Response(Granted(parsed, wrongNonce: true)),
                "Oversize" => Response(new byte[4096]),
                _ => new HttpResponseMessage((HttpStatusCode)int.Parse(fault, System.Globalization.CultureInfo.InvariantCulture)),
            };
        });
        using var http = new HttpClient(handler);
        var client = new PdfHttpTimestampClient(ServiceUri, http) { MaxResponseSize = 2048 };

        // Act: request a token
        var exception = await Assert.ThrowsAsync<PdfTimestampException>(() => client.GetTimestampTokenAsync(
            SHA256.HashData("value"u8), PdfDigestAlgorithm.Sha256, TestContext.Current.CancellationToken));

        // Assert: the kind, the status, and the transience
        Assert.Equal(kind, exception.Kind);
        Assert.Equal(status == 0 ? null : (HttpStatusCode?)status, exception.StatusCode);
        Assert.Equal(isTransient, exception.IsTransient);
        Assert.IsAssignableFrom<PdfSigningException>(exception);
    }

    /// <summary>
    ///     Proves that a valid token reports its time, authority, policy, and passing checks.
    /// </summary>
    [Fact]
    public void TimestampToken_Check_ValidToken_ReportsTimeAndAuthority()
    {
        // Arrange: a token for some data
        var data = "data"u8.ToArray();
        var time = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var token = TestTimestampAuthority.CreateToken(SHA256.HashData(data), TestTimestampAuthority.HashOid(PdfDigestAlgorithm.Sha256), null, time);

        // Act: check it against the data
        var check = TimestampToken.Check(token, name => Hash(name, data));

        // Assert: every finding
        Assert.True(check.IsDecoded);
        Assert.True(check.IsImprintValid);
        Assert.True(check.IsSignatureValid);
        Assert.Equal(time, check.Time);
        Assert.Equal(TestCertificates.Tsa.Thumbprint, check.Authority!.Thumbprint);
        Assert.Equal(TestTimestampAuthority.PolicyOid, check.PolicyOid);
        Assert.Equal(TestTimestampAuthority.HashOid(PdfDigestAlgorithm.Sha256), check.ImprintAlgorithmOid);
        Assert.False(string.IsNullOrEmpty(check.SerialNumber));
    }

    /// <summary>
    ///     Proves that a token for other data, a tampered token, garbage, and a token without a signing-certificate
    ///     attribute are reported as such.
    /// </summary>
    [Fact]
    public void TimestampToken_Check_InvalidTokens_ReportsFindings()
    {
        // Arrange: tokens with each defect
        var data = "data"u8.ToArray();
        var oid = TestTimestampAuthority.HashOid(PdfDigestAlgorithm.Sha256);
        var otherData = TestTimestampAuthority.CreateToken(SHA256.HashData("other"u8), oid, null, DateTimeOffset.UtcNow);
        var tampered = TestTimestampAuthority.CreateToken(SHA256.HashData(data), oid, null, DateTimeOffset.UtcNow);
        tampered[^5] ^= 0x01;
        var unbound = TestTimestampAuthority.CreateToken(SHA256.HashData(data), oid, null, DateTimeOffset.UtcNow, includeSigningCertificate: false);

        // Act: check each
        var imprint = TimestampToken.Check(otherData, name => Hash(name, data));
        var signature = TimestampToken.Check(tampered, name => Hash(name, data));
        var garbage = TimestampToken.Check(new byte[] { 1, 2, 3 }, name => Hash(name, data));
        var noBinding = TimestampToken.Check(unbound, name => Hash(name, data));

        // Assert: a token for other data decodes and verifies but its imprint fails; a tampered token is refused by the
        // OTS decoder or fails its signature check; garbage and unbound tokens do not decode
        Assert.True(imprint.IsDecoded && !imprint.IsImprintValid && imprint.IsSignatureValid);
        Assert.False(signature.IsDecoded && signature.IsSignatureValid);
        Assert.False(garbage.IsDecoded);
        Assert.False(noBinding.IsDecoded);
    }

    /// <summary>
    ///     Proves that a token is accepted only when its authority certificate has a critical extended key usage that
    ///     lists id-kp-timeStamping: tokens signed by a certificate that a trusted root issued for another purpose, by
    ///     one without the extension, and by one whose extension is not critical do not decode, although their
    ///     signatures are correct.
    /// </summary>
    [Fact]
    public void TimestampToken_Check_AuthorityCertificate_OnlyCriticalTimeStampingUsageAccepted()
    {
        // Arrange: tokens for the same data signed by a time-stamping certificate and by certificates of other kinds
        var data = "data"u8.ToArray();
        var oid = TestTimestampAuthority.HashOid(PdfDigestAlgorithm.Sha256);
        byte[] TokenFrom(X509Certificate2? authority) =>
            TestTimestampAuthority.CreateToken(SHA256.HashData(data), oid, null, DateTimeOffset.UtcNow, authority: authority);
        using var codeSigning = TestCertificates.CreateAuthority("CN=Code Signer", "1.3.6.1.5.5.7.3.3", true);
        using var notCritical = TestCertificates.CreateAuthority("CN=Lax TSA", "1.3.6.1.5.5.7.3.8", false);
        using var noUsage = TestCertificates.CreateAuthority("CN=Any Purpose", null, false);

        // Act: check each token
        var accepted = TimestampToken.Check(TokenFrom(null), name => Hash(name, data));
        var refused = new[] { TestCertificates.EcP256, codeSigning, notCritical, noUsage }
            .Select(certificate => TimestampToken.Check(TokenFrom(certificate), name => Hash(name, data)))
            .ToList();

        // Assert: only the time-stamping certificate gives a token that is decoded and valid
        Assert.True(accepted.IsDecoded && accepted.IsImprintValid && accepted.IsSignatureValid);
        Assert.All(refused, check => Assert.False(check.IsDecoded || check.IsSignatureValid));
    }

    /// <summary>
    ///     Proves that the extended key usage of the authority certificate must list id-kp-timeStamping alone
    ///     (RFC 3161 §2.3: a key reserved for that purpose): a certificate whose critical extended key usage also
    ///     lists another purpose gives a token whose imprint is right but whose signature is not accepted, while a
    ///     certificate with the one purpose is.
    /// </summary>
    [Fact]
    public void TimestampToken_Check_AuthorityCertificate_TimeStampingMixedWithOtherPurpose_SignatureNotValid()
    {
        // Arrange: tokens for the same data signed by a certificate for time stamping alone and by one that also lists code signing
        var data = "data"u8.ToArray();
        var oid = TestTimestampAuthority.HashOid(PdfDigestAlgorithm.Sha256);
        byte[] TokenFrom(X509Certificate2? authority) =>
            TestTimestampAuthority.CreateToken(SHA256.HashData(data), oid, null, DateTimeOffset.UtcNow, authority: authority);
        using var mixed = TestCertificates.CreateAuthorityWithUsages("CN=Mixed TSA", ["1.3.6.1.5.5.7.3.8", "1.3.6.1.5.5.7.3.3"], true);

        // Act: check both tokens
        var alone = TimestampToken.Check(TokenFrom(null), name => Hash(name, data));
        var withOther = TimestampToken.Check(TokenFrom(mixed), name => Hash(name, data));

        // Assert: the token of the dedicated certificate is valid; the other one decodes and covers the data but does not verify
        Assert.True(alone.IsDecoded && alone.IsImprintValid && alone.IsSignatureValid);
        Assert.True(withOther.IsDecoded);
        Assert.True(withOther.IsImprintValid);
        Assert.False(withOther.IsSignatureValid);
    }

    /// <summary>
    ///     Proves that a token with a SHA-1 message imprint is still checked but reported as weak, and a SHA-256 one is not.
    /// </summary>
    [Fact]
    public void TimestampToken_Check_Sha1Imprint_ReportedWeak()
    {
        // Arrange: tokens for the same data with SHA-1 and SHA-256 imprints
        var data = "data"u8.ToArray();
        var sha1 = TestTimestampAuthority.CreateToken(SHA1.HashData(data), "1.3.14.3.2.26", null, DateTimeOffset.UtcNow);
        var sha256 = TestTimestampAuthority.CreateToken(
            SHA256.HashData(data), TestTimestampAuthority.HashOid(PdfDigestAlgorithm.Sha256), null, DateTimeOffset.UtcNow);

        // Act: check both
        var weak = TimestampToken.Check(sha1, name => Hash(name, data));
        var strong = TimestampToken.Check(sha256, name => Hash(name, data));

        // Assert: both valid; only the SHA-1 token is weak
        Assert.True(weak.IsDecoded && weak.IsImprintValid && weak.IsSignatureValid);
        Assert.True(weak.IsImprintWeak);
        Assert.True(strong.IsImprintValid);
        Assert.False(strong.IsImprintWeak);
    }

    /// <summary>
    ///     Reads the RFC 3161 request a stub authority received.
    /// </summary>
    /// <param name="request">The HTTP request.</param>
    /// <returns>The decoded request.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the body is not a request.</exception>
    private static async Task<Rfc3161TimestampRequest> ParseAsync(HttpRequestMessage request)
    {
        var body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync();
        return Rfc3161TimestampRequest.TryDecode(body, out var parsed, out _)
            ? parsed
            : throw new InvalidOperationException("The body is not an RFC 3161 request.");
    }

    /// <summary>
    ///     Creates a response with a body.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <returns>The response.</returns>
    private static HttpResponseMessage Response(byte[] body) =>
        new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };

    /// <summary>
    ///     Encodes a granted TimeStampResp answering a request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="wrongNonce">Whether to put another nonce in the token.</param>
    /// <returns>The DER response.</returns>
    private static byte[] Granted(Rfc3161TimestampRequest request, bool wrongNonce = false)
    {
        var nonce = wrongNonce ? new byte[] { 0x01, 0x02 } : request.GetNonce()!.Value.ToArray();
        var token = TestTimestampAuthority.CreateToken(
            request.GetMessageHash().ToArray(), request.HashAlgorithmId.Value!, nonce, DateTimeOffset.UtcNow);
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            using (writer.PushSequence())
            {
                writer.WriteInteger(0);
            }

            writer.WriteEncodedValue(token);
        }

        return writer.Encode();
    }

    /// <summary>
    ///     Encodes a rejection TimeStampResp.
    /// </summary>
    /// <returns>The DER response.</returns>
    private static byte[] Rejected()
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        using (writer.PushSequence())
        {
            writer.WriteInteger(2);
        }

        return writer.Encode();
    }

    /// <summary>
    ///     Computes a digest.
    /// </summary>
    /// <param name="name">The hash algorithm.</param>
    /// <param name="data">The data.</param>
    /// <returns>The digest.</returns>
    private static byte[] Hash(HashAlgorithmName name, byte[] data)
    {
        using var hash = IncrementalHash.CreateHash(name);
        hash.AppendData(data);
        return hash.GetHashAndReset();
    }

    /// <summary>
    ///     A message handler that answers every request with a callback that also receives the cancellation token.
    /// </summary>
    /// <param name="answer">The callback.</param>
    private sealed class TokenHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        /// <inheritdoc />
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            answer(request, cancellationToken);
    }

    /// <summary>
    ///     A message handler that answers every request with a callback.
    /// </summary>
    /// <param name="answer">The callback.</param>
    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        /// <inheritdoc />
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            answer(request);
    }

    /// <summary>
    ///     A response body of zero bytes, produced on demand, that counts how many bytes were read from it.
    /// </summary>
    /// <param name="size">The body length.</param>
    /// <param name="declareSize">Whether the length is declared in the headers.</param>
    private sealed class CountingContent(long size, bool declareSize) : HttpContent
    {
        /// <summary>
        ///     The number of bytes read.
        /// </summary>
        private long _bytesRead;

        /// <summary>
        ///     Gets the number of bytes read from the body so far, by streaming or buffering.
        /// </summary>
        public long BytesRead => Interlocked.Read(ref _bytesRead);

        /// <summary>
        ///     Produces up to a number of bytes, counting them.
        /// </summary>
        /// <param name="count">The bytes wanted.</param>
        /// <returns>The bytes produced; 0 at the end of the body.</returns>
        public int Take(int count)
        {
            var produced = (int)Math.Min(count, size - BytesRead);
            Interlocked.Add(ref _bytesRead, produced);
            return produced;
        }

        /// <inheritdoc />
        protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
        {
            var chunk = new byte[16384];
            int produced;
            while ((produced = Take(chunk.Length)) > 0)
            {
                await stream.WriteAsync(chunk.AsMemory(0, produced));
            }
        }

        /// <inheritdoc />
        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(new CountingStream(this));

        /// <inheritdoc />
        protected override bool TryComputeLength(out long length)
        {
            length = size;
            return declareSize;
        }
    }

    /// <summary>
    ///     A read-only stream over a <see cref="CountingContent"/>.
    /// </summary>
    /// <param name="content">The content that produces and counts the bytes.</param>
    private sealed class CountingStream(CountingContent content) : Stream
    {
        /// <inheritdoc />
        public override bool CanRead => true;

        /// <inheritdoc />
        public override bool CanSeek => false;

        /// <inheritdoc />
        public override bool CanWrite => false;

        /// <inheritdoc />
        public override long Length => throw new NotSupportedException();

        /// <inheritdoc />
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <inheritdoc />
        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        /// <inheritdoc />
        public override int Read(Span<byte> buffer)
        {
            var produced = content.Take(buffer.Length);
            buffer[..produced].Clear();
            return produced;
        }

        /// <inheritdoc />
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Read(buffer.Span));

        /// <inheritdoc />
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Task.FromResult(Read(buffer.AsSpan(offset, count)));

        /// <inheritdoc />
        public override void Flush()
        {
            // Read-only: nothing to flush
        }

        /// <inheritdoc />
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
