## PdfHttpTimestampClient

### Verification Approach

`PdfHttpTimestampClient` is verified with unit tests in `PdfHttpTimestampClientTests.cs`. HTTP is replaced by a stub
`HttpMessageHandler` given to the caller-owned `HttpClient`, the documented injection point: it decodes the request and
answers with a granted response, an HTTP error, a rejection, an oversize body, or a token with another nonce. Tokens are
signed by the test time-stamping authority certificate. The token check is tested directly on tokens with each defect.

### Test Environment

N/A - standard test environment; no network is used.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Requests carry the content type, a nonce, a certificate request, and the policy; granted tokens are returned.
- Bad answers and invalid arguments are refused; token findings are reported separately.

### Test Scenarios

**PdfHttpTimestampClient_GetTimestampTokenAsync_GrantedResponse_ReturnsToken**: the request has content type
`application/timestamp-query`, a nonce, a certificate request, and the policy, and the returned token's imprint is the
hash. This scenario is tested by `PdfHttpTimestampClient_GetTimestampTokenAsync_GrantedResponse_ReturnsToken`.

**PdfHttpTimestampClient_GetTimestampTokenAsync_BadResponse_Throws** (error path): HTTP 503, a rejection status, a body
past a 2048-byte limit, and a token with another nonce are refused. This scenario is tested by
`PdfHttpTimestampClient_GetTimestampTokenAsync_BadResponse_Throws`.

**PdfHttpTimestampClient_GetTimestampTokenAsync_StreamedOversizeResponse_RefusedWithoutBuffering** (error path and
boundary): a 64 MiB body that counts the bytes read from it is refused against a 2048-byte limit; with its length
declared no byte is read, and without it at most one chunk past the limit is read, so the body is never buffered. This
scenario is tested by `PdfHttpTimestampClient_GetTimestampTokenAsync_StreamedOversizeResponse_RefusedWithoutBuffering`.

**PdfHttpTimestampClient_Constructor_InvalidArguments_Throw** (error path): relative and FTP addresses, a null client,
limits below their minimums, and a 5-byte digest are refused; the default estimate is 8192 bytes. This scenario is
tested by `PdfHttpTimestampClient_Constructor_InvalidArguments_Throw`.

**TimestampToken_Check_ValidToken_ReportsTimeAndAuthority**: a token for the data reports its time, the authority
certificate, the policy, and passing imprint and signature checks. This scenario is tested by
`TimestampToken_Check_ValidToken_ReportsTimeAndAuthority`.

**TimestampToken_Check_InvalidTokens_ReportsFindings** (error path): a token for other data verifies but fails its
imprint; a tampered token is not decoded or fails its signature; garbage and a token without a signing-certificate
attribute are not decoded. This scenario is tested by `TimestampToken_Check_InvalidTokens_ReportsFindings`.

**TimestampToken_Check_AuthorityCertificate_OnlyCriticalTimeStampingUsageAccepted** (error path): a token signed by the
time-stamping certificate is decoded and valid; tokens with a correct imprint and signature, signed by an ordinary leaf
certificate of the trusted test hierarchy, by one with a critical code-signing usage, by one with a time-stamping usage
that is not critical, and by one without the extension, are not decoded. This scenario is tested by
`TimestampToken_Check_AuthorityCertificate_OnlyCriticalTimeStampingUsageAccepted`.

**TimestampToken_Check_AuthorityCertificate_TimeStampingMixedWithOtherPurpose_SignatureNotValid** (error path): a token
signed by a certificate whose critical extended key usage lists time stamping and code signing is decoded and covers
the data, but its signature is not valid; the token of the dedicated time-stamping certificate is valid. This scenario is
tested by `TimestampToken_Check_AuthorityCertificate_TimeStampingMixedWithOtherPurpose_SignatureNotValid`.

**TimestampToken_Check_Sha1Imprint_ReportedWeak**: a valid token with a SHA-1 imprint is decoded, its imprint and
signature valid, and reported weak; a SHA-256 token is not weak. This scenario is tested by
`TimestampToken_Check_Sha1Imprint_ReportedWeak`.
