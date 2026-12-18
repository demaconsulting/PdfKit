## PdfCertificateSigner

### Verification Approach

`PdfCertificateSigner` is verified with unit tests in `PdfCertificateSignerTests.cs`. The tests use throwaway
certificates created in memory with `CertificateRequest` (RSA 2048 and 3072, ECDSA P-256, P-384, and P-521 leaves of a
test hierarchy, and a self-signed RSA 1024 certificate), and check the returned values with the certificates' public
keys through .NET cryptography. Nothing is mocked.

### Test Environment

N/A - standard test environment; the certificates and keys exist only in memory.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every supported algorithm produces a value that verifies with the public key, with the key in the certificate or a
  separate key object.
- Unusable certificates, keys, algorithms, digests, and canceled requests are refused.

### Test Scenarios

**PdfCertificateSigner_Constructor_KeyDefaults_ChoosesAlgorithmAndKeepsChain**: an RSA certificate defaults to PKCS #1
v1.5 and keeps its chain; an EC certificate defaults to ECDSA with an empty chain. This scenario is tested by
`PdfCertificateSigner_Constructor_KeyDefaults_ChoosesAlgorithmAndKeepsChain`.

**PdfCertificateSigner_Constructor_UnusableKeyOrAlgorithm_Throws** (error path): a certificate without its key, an RSA
1024 key, PSS with an EC key, ECDSA with an RSA key, a null chain entry, a key of another certificate, and a null
certificate are refused. This scenario is tested by `PdfCertificateSigner_Constructor_UnusableKeyOrAlgorithm_Throws`.

**PdfCertificateSigner_SignHashAsync_EachAlgorithm_VerifiesWithPublicKey**: RSA PKCS #1 v1.5, RSA-PSS, and ECDSA on the
three curves sign a SHA-256, a SHA-384, and a SHA-512 digest each, with values that verify with the public key and the
matching hash algorithm. This scenario is tested by
`PdfCertificateSigner_SignHashAsync_EachAlgorithm_VerifiesWithPublicKey`.

**PdfCertificateSigner_SignHashAsync_SeparateKeyHandle_Verifies**: a certificate without its key signs with a separate
ECDSA key object. This scenario is tested by `PdfCertificateSigner_SignHashAsync_SeparateKeyHandle_Verifies`.

**PdfCertificateSigner_SignHashAsync_InvalidRequest_Throws** (error path): a 20-byte digest for SHA-256, an undefined
digest algorithm, and a canceled token are refused. This scenario is tested by
`PdfCertificateSigner_SignHashAsync_InvalidRequest_Throws`.

**PdfCertificateSigner_Constructor_NonNistCurveOf256Bits_Throws** (error path): a certificate whose key is on
brainpoolP256r1, which is 256 bits like P-256, is refused with the supported curve identifiers named. This scenario is
tested by `PdfCertificateSigner_Constructor_NonNistCurveOf256Bits_Throws`.

**PdfCertificateSigner_Constructor_SameModulusOtherExponent_Throws** (error path): a public RSA key object with the
certificate's modulus and the exponent 3 is refused naming the key, and the certificate's own key is accepted. This
scenario is tested by `PdfCertificateSigner_Constructor_SameModulusOtherExponent_Throws`.
