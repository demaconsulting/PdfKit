## CmsSignatureBuilder

### Verification Approach

`CmsSignatureBuilder` is verified with unit tests in `CmsSignatureBuilderTests.cs`. The signers are the
PdfCertificateSigner unit and an external test signer that holds the key apart from the certificate, completes
asynchronously, and can return DER or wrong values; the timestamp client is an in-process test authority that signs
tokens with a test certificate and can return garbage, a wrong imprint, or a tampered token. The results are decoded and
checked with System.Security.Cryptography.Pkcs, the documented OTS dependency.

### Test Environment

N/A - standard test environment; certificates are created in memory and no network is used.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The signed attributes, certificates, algorithms, and timestamp attribute are as specified, and the detached
  signature checks over the content for every algorithm.
- Wrong signature values and invalid tokens are refused; the estimate covers the actual size.

### Test Scenarios

**CmsSignatureBuilder_BuildAsync_NoSigningTime_PadesAttributesBindCertificate**: without a time the signed attributes
are exactly content type, message digest (equal to the given digest), and signing-certificate-v2 binding the signer
certificate. This scenario is tested by `CmsSignatureBuilder_BuildAsync_NoSigningTime_PadesAttributesBindCertificate`.

**CmsSignatureBuilder_BuildAsync_SigningTime_AddsSigningTimeAttribute**: a requested time is recorded as signing time.
This scenario is tested by `CmsSignatureBuilder_BuildAsync_SigningTime_AddsSigningTimeAttribute`.

**CmsSignatureBuilder_BuildAsync_DetachedContent_CheckSignatureSucceeds**: RSA PKCS #1 with SHA-256, RSA-PSS with
SHA-384, and ECDSA P-256 and P-521 with SHA-256 and SHA-512 from the asynchronous signer pass `CheckSignature` over the
content and record the digest algorithm. This scenario is tested by
`CmsSignatureBuilder_BuildAsync_DetachedContent_CheckSignatureSucceeds`.

**CmsSignatureBuilder_BuildAsync_EcdsaDerValue_Accepted**: a DER ECDSA value is accepted. This scenario is tested by
`CmsSignatureBuilder_BuildAsync_EcdsaDerValue_Accepted`.

**CmsSignatureBuilder_NormalizeSignature_DerValueOfP1363Length_UsedAsDer** (boundary): a valid P-256 signature
constructed so that its DER form is exactly 64 bytes (two coordinates) is used unchanged as DER rather than misread as
IEEE P1363, and a 63-byte value in neither form is refused. This scenario is tested by
`CmsSignatureBuilder_NormalizeSignature_DerValueOfP1363Length_UsedAsDer`.

**CmsSignatureBuilder_BuildAsync_WrongSignatureValue_Throws** (error path): random bytes from the signer are refused.
This scenario is tested by `CmsSignatureBuilder_BuildAsync_WrongSignatureValue_Throws`.

**CmsSignatureBuilder_EstimateSize_SignerWithChain_CoversActualSize** (boundary): with an RSA 3072 signer, its chain,
SHA-512, and a timestamp, the estimate is at least the built size, which embeds both certificates. This scenario is
tested by `CmsSignatureBuilder_EstimateSize_SignerWithChain_CoversActualSize`.

**CmsSignatureBuilder_BuildAsync_TimestampClient_AddsTokenAttribute**: the token is the one unsigned attribute, its
imprint is the digest of the signature value, and its time is returned. This scenario is tested by
`CmsSignatureBuilder_BuildAsync_TimestampClient_AddsTokenAttribute`.

**CmsSignatureBuilder_BuildAsync_InvalidToken_Throws** (error path): garbage, a wrong imprint, and a tampered token are
refused. This scenario is tested by `CmsSignatureBuilder_BuildAsync_InvalidToken_Throws`.

**CmsSignatureBuilder_BuildAsync_TokenOfOtherDigestAlgorithm_Throws** (error path): for a SHA-256 signature, a token
whose imprint is the SHA-1 digest of the signature value (computed by a client that knows the value) is refused, while a
SHA-256 token over the same value is embedded with its time. This scenario is tested by
`CmsSignatureBuilder_BuildAsync_TokenOfOtherDigestAlgorithm_Throws`.

**CmsSignatureBuilder_BuildAsync_TokenFromNonTimeStampingCertificate_Throws** (error path): a token with the right
SHA-256 imprint signed by an ordinary leaf certificate that has no time-stamping usage is refused. This scenario is
tested by `CmsSignatureBuilder_BuildAsync_TokenFromNonTimeStampingCertificate_Throws`.

**CmsSignatureBuilder_BuildAsync_TokenFromMixedPurposeCertificate_Throws** (error path): a token with the right SHA-256
imprint signed by a certificate whose critical extended key usage lists time stamping and code signing is refused. This
scenario is tested by `CmsSignatureBuilder_BuildAsync_TokenFromMixedPurposeCertificate_Throws`.

**CmsSignatureBuilder_BuildAsync_AuthorityFails_RaisesTimestampExceptionWithInnerCause** (error path): an authority that
fails with a transport exception, a cancellation exception while the caller did not cancel, an unrelated exception, or
a timestamp exception of its own is reported as a timestamp exception of kind unreachable, timed out, other, and the
client's own kind, with the cause as the inner exception (the client's exception itself for the last). This scenario is
tested by `CmsSignatureBuilder_BuildAsync_AuthorityFails_RaisesTimestampExceptionWithInnerCause`.

**CmsSignatureBuilder_BuildAsync_GarbageTokenOrCallerCancel_InvalidTokenOrCancellation** (error path): a token that is
garbage is a timestamp exception of kind invalid token; when the caller's token is canceled, the cancellation of the
authority stays a cancellation and is not a PdfKit exception. This scenario is tested by
`CmsSignatureBuilder_BuildAsync_GarbageTokenOrCallerCancel_InvalidTokenOrCancellation`.
