## CmsSignatureBuilder

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `CmsSignatureBuilder` unit builds the detached CMS SignedData (RFC 5652) that a PDF signature carries in its
`/Contents`, around a signature value obtained asynchronously from an `IPdfSigner`. `CmsSigner` of
System.Security.Cryptography.Pkcs calls the private key synchronously, which would force a remote signer into blocking
on asynchronous work; the structure is therefore assembled here with `AsnWriter` and only decoded with the OTS item.

Source files: `src/DemaConsulting.PdfKit.Signing/CmsSignatureBuilder.cs` and `CmsObjectIdentifiers.cs`.

### Data Model

`CmsSignature` (internal sealed record): `Encoded` (the DER ContentInfo) and `TimestampTime` (the time of an embedded
signature timestamp, or null).

`CmsObjectIdentifiers` (internal static class): the object identifiers of id-data, id-signedData, the PKCS #9 and ESS
attributes, the signature-timestamp attribute, TSTInfo, the hash algorithms, rsaEncryption, RSASSA-PSS, MGF1, and
ecdsa-with-SHA2, each with its defining specification.

The builder is a static class. Its size estimate uses a fixed overhead of 400 bytes, 150 bytes of attribute overhead,
and 32 bytes for the timestamp attribute wrapper.

### Key Methods

**BuildAsync(signer, digestAlgorithm, contentDigest, signingTime, timestampClient, cancellationToken)**:

1. Encode the signed attributes as a DER SET OF (sorted by `AsnWriter`): content type id-data, message digest of the
   signed PDF bytes, signing-certificate-v2 (RFC 5035; the SHA-256 hash of the signer certificate with its issuer and
   serial number), and signing time (UTCTime, or GeneralizedTime outside 1950 to 2049) only when a time is given.
2. Digest the encoding and await `SignHashAsync`.
3. Normalize and verify the value with the certificate's public key (PKCS #1 v1.5, PSS, or ECDSA DER): an RSA value is
   used as given; an ECDSA value that is a complete DER Ecdsa-Sig-Value (a SEQUENCE of two INTEGERs and nothing else)
   is used when it verifies; otherwise a value of exactly two coordinates is read as IEEE P1363, converted to DER
   (leading zeros trimmed), and used when it verifies. A DER value can be exactly two coordinates long (about once in
   2²⁴ P-256 signatures), so the length alone never decides the form.
4. A value in neither form, or one with no reading that verifies, is refused.
5. With a timestamp client, request a token over the digest of the signature value with `RequestTimestampAsync`, which
   calls the client and checks the token with the PdfHttpTimestampClient unit's token check (decoded, imprint,
   signature). The imprint is compared
   with the digest that was requested, only when the token uses the requested digest algorithm: a token of another
   algorithm (SHA-1 for example) has no digest to be compared with and is refused. Keep its normalized DER and time.
6. Encode ContentInfo/SignedData version 1: the digest algorithm, detached id-data content, the certificates
   `[0] IMPLICIT` (signer certificate and chain, each once), and one SignerInfo version 1 identified by issuer and
   serial number, with the signed attributes (the SET OF with its tag replaced by `[0]`), the signature algorithm
   (rsaEncryption with NULL parameters, RSASSA-PSS with its hash, MGF1, and salt length parameters, or
   ecdsa-with-SHA256/384/512), the signature value, and the timestamp token as unsigned attribute `[1]`.
7. Decode the result with `SignedCms` as a self-check.

**EstimateSize(signer, digestAlgorithm, timestampTokenSize)**: the fixed overhead, the DER sizes of the certificate and
chain, the attribute overhead with two digests, the issuer name, and the serial number, the largest signature value of
the key (modulus length for RSA, two coordinates plus 9 bytes for ECDSA DER), and the timestamp reservation.

**RequestTimestampAsync(client, digest, digestAlgorithm, subject, cancellationToken)** (internal, also used by the
document timestamp path of `PdfDocumentSigner`): calls the client and classifies every failure of the authority as a
`PdfTimestampException` with the cause as the inner exception: a `PdfTimestampException` of the client passes through
unchanged (it already states its kind); an `OperationCanceledException` while the caller's token is not canceled is a
timeout (`TimedOut`); an `HttpRequestException` is `Unreachable`; any other exception is `Other`. A cancellation through
the caller's token propagates as a cancellation. It then checks the token (decoded, imprint of the requested digest and
algorithm, signature) and refuses an unusable one as `InvalidToken`.

### Error Handling

`PdfSigningException` for a null value, an ECDSA value in neither form, a value that does not verify, or a result that
does not decode; `PdfTimestampException` (a `PdfSigningException`) for every failure of the timestamp authority and for
an invalid token. Exceptions of the signer propagate; the document signer wraps them. Cancellation propagates as
`OperationCanceledException`.

### Dependencies

- **PdfCertificateSigner** — the `IPdfSigner` contract and the digest algorithm mapping.
- **PdfHttpTimestampClient** — the `IPdfTimestampClient` contract and the token check.
- **PdfSigningTypes** — the signing exception.
- **CryptographyPkcs** (runtime OTS) — `SignedCms` decodes the result as a self-check.
- `System.Formats.Asn1` and .NET cryptography, part of the framework.

### Callers

- The PdfDocumentSigner unit builds the CMS of every signature and uses the estimate to reserve space.
- The CmsSignatureReader unit shares the object identifiers.
