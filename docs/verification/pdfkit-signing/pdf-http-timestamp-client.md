## PdfHttpTimestampClient

### Verification Approach

`PdfHttpTimestampClient` is verified with unit tests in `PdfHttpTimestampClientTests.cs`. HTTP is replaced by a stub
`HttpMessageHandler` given to the caller-owned `HttpClient`, the documented injection point: it decodes the request and
answers with a granted response, an HTTP error, a rejection, an oversize body, or a token with another nonce, or it
fails like an unreachable host or never answers (for the timeout tests, which wait on the cancellation token and
assert the reported failure, never elapsed time). Tokens are
signed by the test time-stamping authority certificate. The token check is tested directly on tokens with each defect.

### Test Environment

N/A - standard test environment; no network is used.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Requests carry the content type, a nonce, a certificate request, and the policy; granted tokens are returned.
- Bad answers and invalid arguments are refused; token findings are reported separately.
- By default one request is sent; timeouts and retries follow the documented policy only when configured.

### Test Scenarios

**PdfHttpTimestampClient_GetTimestampTokenAsync_GrantedResponse_ReturnsToken**: the request has content type
`application/timestamp-query`, a nonce, a certificate request, and the policy, and the returned token's imprint is the
hash. This scenario is tested by `PdfHttpTimestampClient_GetTimestampTokenAsync_GrantedResponse_ReturnsToken`.

**PdfHttpTimestampClient_GetTimestampTokenAsync_BadResponse_Throws** (error path): HTTP 503, a rejection status, a body
past a 2048-byte limit, and a token with another nonce are refused with a `PdfTimestampException`. This scenario is
tested by
`PdfHttpTimestampClient_GetTimestampTokenAsync_BadResponse_Throws`.

**PdfHttpTimestampClient_GetTimestampTokenAsync_StreamedOversizeResponse_RefusedWithoutBuffering** (error path and
boundary): a 64 MiB body that counts the bytes read from it is refused against a 2048-byte limit; with its length
declared no byte is read, and without it at most one chunk past the limit is read, so the body is never buffered. This
scenario is tested by `PdfHttpTimestampClient_GetTimestampTokenAsync_StreamedOversizeResponse_RefusedWithoutBuffering`.

**PdfHttpTimestampClient_GetTimestampTokenAsync_HttpStatus_ReportsStatusCodeAndTransience** (error path): each failure
the client detects is reported as a `PdfTimestampException` (a `PdfSigningException`) with its kind: HTTP 503, 429, 408,
500, and 504 as `HttpStatus` with the status code and transient; 404 and 401 as `HttpStatus` and not transient; a
rejection and a token with another nonce as `Rejected`; an oversize body as `ResponseTooLarge`; none of the last two
transient. This scenario is tested by
`PdfHttpTimestampClient_GetTimestampTokenAsync_HttpStatus_ReportsStatusCodeAndTransience`.

**PdfHttpTimestampClient_GetTimestampTokenAsync_RequestTimeout_ThrowsTimedOutTimestampException** (error path): with a
50 ms request timeout against a handler that never answers and a caller that does not cancel, the call fails with a
timestamp exception of kind `TimedOut`, transient, the code `signing.timestamp-failed`, and the cancellation as its
cause. This scenario is tested by
`PdfHttpTimestampClient_GetTimestampTokenAsync_RequestTimeout_ThrowsTimedOutTimestampException`.

**PdfHttpTimestampClient_GetTimestampTokenAsync_HttpClientTimeout_StaysOperationCanceled** (error path): when the
caller's own `HttpClient.Timeout` expires the client, used directly, still throws an `OperationCanceledException` that
is not a PdfKit exception (the shipped contract). This scenario is tested by
`PdfHttpTimestampClient_GetTimestampTokenAsync_HttpClientTimeout_StaysOperationCanceled`.

**PdfHttpTimestampClient_GetTimestampTokenAsync_DefaultNoRetry_OneRequest** (boundary): with the defaults a transient
failure is reported after exactly one request, and `MaxRetries` 0, no request timeout, and a retry delay of one second
are reported. This scenario is tested by `PdfHttpTimestampClient_GetTimestampTokenAsync_DefaultNoRetry_OneRequest`.

**PdfHttpTimestampClient_GetTimestampTokenAsync_RetryTransientThenSuccess_ReturnsTokenWithFreshNonce**: with two
retries and no delay, a 503 and then a transport failure are retried and the third request, whose nonce differs from
the first two, gives the token. This scenario is tested by
`PdfHttpTimestampClient_GetTimestampTokenAsync_RetryTransientThenSuccess_ReturnsTokenWithFreshNonce`.

**PdfHttpTimestampClient_GetTimestampTokenAsync_RetriesExhausted_RethrowsLastFailureOfOriginalType** (error path,
boundary): with two retries and an authority that always fails, exactly three requests are sent and the last failure is
rethrown with its original type (a timestamp exception with the status code 502, or the `HttpRequestException`). This
scenario is tested by
`PdfHttpTimestampClient_GetTimestampTokenAsync_RetriesExhausted_RethrowsLastFailureOfOriginalType`.

**PdfHttpTimestampClient_GetTimestampTokenAsync_NonTransientStatusOrRejection_NotRetried** (error path): with three
retries configured, HTTP 404, HTTP 401, a rejection, and an oversize response are each refused after one request. This
scenario is tested by `PdfHttpTimestampClient_GetTimestampTokenAsync_NonTransientStatusOrRejection_NotRetried`.

**PdfHttpTimestampClient_GetTimestampTokenAsync_CancelDuringDelay_Canceled** (error path): when the caller cancels while
the client waits a minute before a retry, the call ends with a cancellation and no second request is sent. This scenario
is tested by `PdfHttpTimestampClient_GetTimestampTokenAsync_CancelDuringDelay_Canceled`.

**PdfHttpTimestampClient_Options_OutOfRange_Throw** (error path, boundary): a request timeout of zero or 11 minutes, a
retry count of -1 or 6, and a retry delay of -1 second or 2 minutes are refused when set, while the limits (10 minutes,
5 retries, 1 minute) are accepted. This scenario is tested by `PdfHttpTimestampClient_Options_OutOfRange_Throw`.

**PdfHttpTimestampClient_Constructor_InvalidArguments_Throw** (error path): relative and FTP addresses, a null client,
limits below their minimums, and a 5-byte digest are refused; the default estimate is 8192 bytes. This scenario is
tested by `PdfHttpTimestampClient_Constructor_InvalidArguments_Throw`.

**TimestampToken_Check_ValidToken_ReportsTimeAndAuthority**: a token for the data reports its time, the authority
certificate, the policy, the imprint algorithm and the serial number, and passing imprint and signature checks. This
scenario is tested by `TimestampToken_Check_ValidToken_ReportsTimeAndAuthority`.

**TimestampToken_Check_InvalidTokens_ReportsFindings** (error path): a token for other data verifies but fails its
imprint; a tampered token is not decoded or fails its signature; garbage and a token without a signing-certificate
attribute are not decoded. This scenario is tested by `TimestampToken_Check_InvalidTokens_ReportsFindings`.

**TimestampToken_Check_AuthorityCertificate_OnlyCriticalTimeStampingUsageAccepted** (error path): a token signed by the
time-stamping certificate is decoded and valid; tokens with a correct imprint and signature, signed by an ordinary leaf
certificate of the trusted test hierarchy, by one with a critical code-signing usage, by one with a time-stamping usage
that is not critical, and by one without the extension, are not decoded. This scenario is tested by
`TimestampToken_Check_AuthorityCertificate_OnlyCriticalTimeStampingUsageAccepted`.

**TimestampToken_Check_AuthorityCertificate_TimeStampingMixedWithOtherPurpose_SignatureNotValid** (error path): a token
signed by a certificate whose critical extended key usage lists time stamping and code signing is decoded and covers the
data, but its signature is not valid; the token of the dedicated time-stamping certificate is valid. This scenario is
tested by `TimestampToken_Check_AuthorityCertificate_TimeStampingMixedWithOtherPurpose_SignatureNotValid`.

**TimestampToken_Check_Sha1Imprint_ReportedWeak**: a valid token with a SHA-1 imprint is decoded, its imprint and
signature valid, and reported weak; a SHA-256 token is not weak. This scenario is tested by
`TimestampToken_Check_Sha1Imprint_ReportedWeak`.
