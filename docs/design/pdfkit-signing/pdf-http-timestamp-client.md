## PdfHttpTimestampClient

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `PdfHttpTimestampClient` unit provides RFC 3161 timestamps: the `IPdfTimestampClient` contract of a time-stamping
authority, `PdfHttpTimestampClient` for authorities reached over HTTP or HTTPS, and the token check that the signer uses
before embedding a token and the verifier uses to report one.

Source files: `src/DemaConsulting.PdfKit.Signing/IPdfTimestampClient.cs`, `PdfHttpTimestampClient.cs`, and
`TimestampToken.cs`.

### Data Model

`IPdfTimestampClient` (public interface): `EstimatedTokenSize` and `GetTimestampTokenAsync(hash, digestAlgorithm,
cancellationToken)` returning the DER TimeStampToken.

`PdfHttpTimestampClient` (public sealed class): `ServiceUri` (absolute HTTP or HTTPS), the caller's `HttpClient` (never
disposed by the client), `EstimatedTokenSize` (8192, 1024 to 1 048 576), `MaxResponseSize` (1 048 576, 1024 to
16 777 216), and `PolicyOid` (null for the authority's default).

`TimestampTokenCheck` (internal sealed record): `IsDecoded`, `Time`, `IsImprintValid`, `IsSignatureValid`,
`Authority`, `PolicyOid`, `Certificates`, `Encoded` (normalized DER), and `IsImprintWeak` (a SHA-1 imprint).

### Key Methods

**GetTimestampTokenAsync**: checks the digest; creates the request with `Rfc3161TimestampRequest.CreateFromHash`, a
fresh 16-byte positive random nonce, `requestSignerCertificates: true`, and the policy; posts it with content type
`application/timestamp-query` with `SendAsync` and `HttpCompletionOption.ResponseHeadersRead`, so only the headers are
read before the size is known; refuses a non-success status; reads the body up to `MaxResponseSize` (refusing a larger
declared length before reading any of it, and otherwise streaming it in 16 KiB chunks and stopping as soon as the
limit is passed, so the body is never buffered beyond the limit); and processes it with
`ProcessResponse`, which checks the status, the imprint, the nonce, and the certificate request. Returns
`AsSignedCms().Encode()`.

**TimestampToken.Check(token, digestOf)**: decodes with `Rfc3161TimestampToken.TryDecode` (which requires the
signing-certificate attribute) and refuses trailing bytes; compares the imprint with the digest of the timestamped data
computed with the token's own hash algorithm; verifies the signature with `VerifySignatureForHash` over the token's own
imprint, so a token for other data is an imprint mismatch rather than a broken signature; reports the time, policy,
authority, and embedded certificates. A SHA-1 imprint is still checked, so existing tokens can be verified, and is
reported as weak (`IsImprintWeak`). The time-stamping purpose of the authority certificate is enforced twice. The decoder
itself, `Rfc3161TimestampToken.TryDecode` (and `VerifySignatureForHash` when the certificate is found among the
candidates), refuses a token whose signer certificate does not carry exactly one extended key usage extension that is
critical and lists id-kp-timeStamping (1.3.6.1.5.5.7.3.8, RFC 3161 §2.3), so a token signed by a certificate
issued for another purpose (even one that is trusted) is not decoded and is reported as malformed. The decoder accepts
further purposes beside id-kp-timeStamping, so `Check` additionally requires the signer certificate that verified the
signature to list that purpose alone (`HasOnlyTimeStampingUsage`); a token signed by a certificate that also lists
another purpose is decoded with a valid imprint but `IsSignatureValid` false. All three users of `Check` (the signature
timestamp of `CmsSignatureBuilder`, the document timestamp of `PdfDocumentSigner`, and `PdfSignatureVerifier`) rely on
`IsSignatureValid`, so the rule holds when a token is embedded and when one is verified. The verifier also
builds the authority's chain for that purpose (see `ValidateChain`).

### Error Handling

`ArgumentNullException` and `ArgumentException` for invalid construction or a wrong digest length;
`ArgumentOutOfRangeException` for limits out of range or an undefined digest algorithm; `PdfSigningException` for an
HTTP error status, an oversize response, a rejection, or a response that does not answer the request (the
`CryptographicException` is the inner exception); `HttpRequestException` and `OperationCanceledException` propagate.
The token check never throws for malformed tokens.

### Dependencies

- **PdfCertificateSigner** — the digest algorithm mapping.
- **PdfSigningTypes** — the signing exception.
- **CryptographyPkcs** (runtime OTS) — `Rfc3161TimestampRequest`, `Rfc3161TimestampToken`, and `SignedCms`.
- `System.Net.Http`, part of the framework.

### Callers

- The CmsSignatureBuilder unit requests and checks signature timestamps.
- The PdfDocumentSigner unit requests and checks document timestamps.
- The PdfSignatureVerifier unit checks signature and document timestamp tokens.
