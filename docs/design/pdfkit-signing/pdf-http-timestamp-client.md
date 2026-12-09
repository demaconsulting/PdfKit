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
`Authority`, `PolicyOid`, `Certificates`, and `Encoded` (normalized DER).

### Key Methods

**GetTimestampTokenAsync**: checks the digest; creates the request with `Rfc3161TimestampRequest.CreateFromHash`, a
fresh 16-byte positive random nonce, `requestSignerCertificates: true`, and the policy; posts it with content type
`application/timestamp-query`; refuses a non-success status; reads the body up to `MaxResponseSize` (refusing a larger
declared length before reading, and stopping one chunk past the limit otherwise); and processes it with
`ProcessResponse`, which checks the status, the imprint, the nonce, and the certificate request. Returns
`AsSignedCms().Encode()`.

**TimestampToken.Check(token, digestOf)**: decodes with `Rfc3161TimestampToken.TryDecode` (which requires the
signing-certificate attribute) and refuses trailing bytes; compares the imprint with the digest of the timestamped data
computed with the token's own hash algorithm; verifies the signature with `VerifySignatureForHash` over the token's own
imprint, so a token for other data is an imprint mismatch rather than a broken signature; reports the time, policy,
authority, and embedded certificates.

### Error Handling

`ArgumentNullException` and `ArgumentException` for invalid construction or a wrong digest length;
`ArgumentOutOfRangeException` for limits out of range or an undefined digest algorithm; `PdfSigningException` for an
HTTP error status, an oversize response, a rejection, or a response that does not answer the request (the
`CryptographicException` is the inner exception); `HttpRequestException` and `OperationCanceledException` propagate.
The token check never throws for malformed tokens.

### Dependencies

- **PdfCertificateSigner** — the digest algorithm mapping.
- **CryptographyPkcs** (runtime OTS) — `Rfc3161TimestampRequest`, `Rfc3161TimestampToken`, and `SignedCms`.
- `System.Net.Http`, part of the framework.

### Callers

- The CmsSignatureBuilder unit requests and checks signature timestamps.
- The PdfDocumentSigner unit requests and checks document timestamps.
- The PdfSignatureVerifier unit checks signature and document timestamp tokens.
