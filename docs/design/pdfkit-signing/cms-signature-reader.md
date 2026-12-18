## CmsSignatureReader

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `CmsSignatureReader` unit decodes the CMS SignedData of a PDF signature read from an untrusted file and checks it
against the bytes it signs: the message digest, the signature, and the signing-certificate binding. It reports every
finding without throwing for malformed content and without deciding trust.

Source file: `src/DemaConsulting.PdfKit.Signing/CmsSignatureReader.cs` (with `CmsSignatureContent`).

### Data Model

`CmsSignatureContent` (internal sealed class, init-only): `IsDecoded`, `Problem`, `SignerCertificate`,
`Certificates`, `DigestAlgorithmOid`, `SignatureAlgorithmOid`, `IsDigestSupported`, `IsDigestWeak` (SHA-1),
`IsDigestValid`, `IsSignatureValid`, `IsSigningCertificateBound` (true, false, or null when absent), `SigningTime`,
`SignatureValue`, and `TimestampToken`.

### Key Methods

**Read(encoded, signedBytes)**:

1. Decode with `SignedCms.Decode`; a `CryptographicException` or a signer count other than one is a problem. The
   encapsulated content type and, when the signer has signed attributes, the signed contentType attribute must both be
   id-data (1.2.840.113549.1.7.1); anything else is a problem.
2. Map the digest algorithm (SHA-1, SHA-256, SHA-384, SHA-512); compare the messageDigest attribute with the digest of
   the signed bytes (supplied by a callback, so they are only assembled when needed).
3. Check the signature with a `SignedCms` that holds the signed bytes as detached content:
   `SignerInfo.CheckSignature(verifySignatureOnly: true)`, which verifies the signature over the signed attributes and
   the message digest against the content, and implies no trust. Without signed attributes the signature is over the
   content digest itself, so the signature check is also the digest check.
4. Read the signing-time attribute, the signature value, and the signature-timestamp unsigned attribute.

**CheckSigningCertificate(attributes, certificate)**: reads the first ESSCertIDv2 (hash algorithm, default SHA-256) or
ESSCertID (SHA-1) and compares its hash with the hash of the signer certificate; malformed values are false.

### Error Handling

Malformed CMS, a wrong signer count, and malformed attributes are findings, never exceptions. What the platform's
cryptography throws for damaged data (`CryptographicException`, `ArgumentException`, or `FormatException`, which differ
between Windows, Linux, and macOS: a damaged certificate fails when the certificates are loaded on Linux and when the
extensions are read on Windows) is turned into a not-decoded or not-valid signature with the exception message as the
reason, by `CmsSignatureReader.IsPlatformFailure`; the same rule applies to `TimestampToken.Check` (a token that does
not decode) and to `PdfSignatureVerifier` (a malformed signature). An exception of the caller's own callback that
supplies the signed bytes is not caught. Size bounds are applied by the caller (the byte range check limits the contents
size before the reader runs).

### Dependencies

- **CmsSignatureBuilder** — the object identifiers.
- **PdfCertificateSigner** — the digest algorithm mapping.
- **CryptographyPkcs** (runtime OTS) — `SignedCms`, `SignerInfo`, and the PKCS #9 attributes.

### Callers

- The PdfSignatureVerifier unit reads the CMS of every approval and certification signature.
