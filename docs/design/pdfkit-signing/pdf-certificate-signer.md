## PdfCertificateSigner

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `PdfCertificateSigner` unit separates the private-key operation of a signature from everything else. It defines
the `IPdfSigner` contract that every signer implements (the signer certificate, the chain certificates to embed, the
signature algorithm, and an asynchronous signature over a digest) and provides `PdfCertificateSigner`, the signer for
certificates whose private key the process can use. Keys in Azure Key Vault, a hardware security module, or a hardware
token are used through other implementations of the contract.

Source files: `src/DemaConsulting.PdfKit.Signing/IPdfSigner.cs`, `PdfCertificateSigner.cs`, `PdfSignatureAlgorithm.cs`,
and `PdfDigestAlgorithm.cs`.

### Data Model

`PdfDigestAlgorithm` (public enum): `Sha256`, `Sha384`, `Sha512`. The internal static class `PdfDigestAlgorithms` maps
each value to its .NET hash name, object identifier, digest length, and hash function, and maps the object identifiers
of SHA-1 and the SHA-2 family back to hash names for verification.

`PdfSignatureAlgorithm` (public enum): `RsaPkcs1`, `RsaPss`, `Ecdsa`.

`IPdfSigner` (public interface): `Certificate` (`X509Certificate2`, no private key needed), `CertificateChain`
(`IReadOnlyList<X509Certificate2>`, may be empty), `SignatureAlgorithm`, and `SignHashAsync(hash, digestAlgorithm,
cancellationToken)` returning `Task<byte[]>`.

`PdfCertificateSigner` (public sealed class): the certificate, a read-only copy of the chain, the algorithm, an optional
separate key object (`AsymmetricAlgorithm`, owned by the caller), and a lock object. Invariants: the certificate key is
RSA of at least 2048 bits or ECDSA on the NIST P-256 (1.2.840.10045.3.1.7), P-384 (1.3.132.0.34), or P-521
(1.3.132.0.35) curve, identified by the curve object identifier rather than the key size (other 256-, 384-, or 521-bit
curves are refused with an `ArgumentException`); the algorithm matches the key; a separate key holds the
certificate's public key.

### Key Methods

**Constructors**: the first takes a certificate with its private key, the second a certificate and a separate `RSA` or
`ECDsa` key object; both take an optional chain and algorithm. The algorithm defaults to `RsaPkcs1` for RSA keys and
`Ecdsa` for EC keys; `RsaPss` must be requested. The key type and size are read from the certificate's public key; a
separate key must have the same modulus and public exponent (RSA) or public point (EC).

**SignHashAsync(hash, digestAlgorithm, cancellationToken)**: checks the digest algorithm and length, honors
cancellation, and signs with `RSA.SignHash` (PKCS #1 v1.5 or PSS padding, whose salt is the digest length) or
`ECDsa.SignHash` (IEEE P1363 form). A certificate key object is obtained for each call and disposed; a separate key
object is used under the lock. The returned task is already complete.

### Error Handling

`ArgumentNullException` for null arguments; `ArgumentException` for a missing private key, an unsupported or weak key, a
mismatched algorithm, a foreign key, a null chain entry, or a digest of the wrong length; `ArgumentOutOfRangeException`
for an undefined digest algorithm; `OperationCanceledException` on cancellation; `CryptographicException` from the
platform propagates. The document signer wraps signer failures in `PdfSigningException`.

### Dependencies

- .NET cryptography (`RSA`, `ECDsa`, `X509Certificate2`), part of the framework.
- No other unit.

### Callers

- The CmsSignatureBuilder unit awaits `SignHashAsync` and checks the value with the certificate's public key.
- The PdfDocumentSigner unit takes any `IPdfSigner` and reads its certificate for the signer name and appearance.
