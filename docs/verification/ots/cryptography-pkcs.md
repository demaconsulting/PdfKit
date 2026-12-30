## CryptographyPkcs Verification

This document provides the verification evidence for the CryptographyPkcs OTS software item. Requirements for this OTS
item are defined in the CryptographyPkcs OTS Software Requirements document.

### Required Functionality

CryptographyPkcs (`PdfKit-OTS-CryptographyPkcs-VerifyCms`, `PdfKit-OTS-CryptographyPkcs-SignerInfo`,
`PdfKit-OTS-CryptographyPkcs-TimestampRequest`, and `PdfKit-OTS-CryptographyPkcs-TimestampToken`) shall decode and
check detached CMS signatures, report the contents of their signers, and build, process, decode, and verify RFC 3161
timestamp requests and tokens.

### Verification Approach

CryptographyPkcs is a runtime library with no self-validation mode, so it is verified by integration tests in
`test/OtsSoftwareTests/CryptographyPkcsTests.cs`, the repository-level project for runtime OTS evidence. The project
references the package directly with the versions the Signing library references, not through the library, so the
evidence stays separate from the tests of PdfKitSigning. Certificates and keys are created in memory for each run (RSA
2048 and ECDSA P-256, and a time-stamping authority certificate with the critical timeStamping usage); responses of an
authority are built in the tests, so nothing uses the network. The package is not mocked.

The tests of PdfKitSigning separately verify the signatures and timestamps the library builds and checks; they are
evidence for the PdfKitSigning requirements, not for this item.

### Test Scenarios

**CMS Verification**: Detached signatures by RSA PKCS #1 v1.5, RSA-PSS, and ECDSA signers decode and pass
`CheckSignature` with `verifySignatureOnly` over their content, reporting the signer certificate; the check throws when
the content changed. This scenario is tested by `CryptographyPkcs_SignedCms_DetachedRsaEcdsaPss_CheckSignature` and
`CryptographyPkcs_SignedCms_TamperedContent_Throws`.

**Signer Contents**: A decoded signer reports its message digest and signing-time attributes, an unsigned attribute
added after signing, its digest and signature algorithms, its signature value, and the embedded certificate. This
scenario is tested by `CryptographyPkcs_SignerInfo_Attributes_ReadSignedAndUnsigned`.

**Timestamp Requests**: A request made from a hash with a nonce and a certificate request round-trips through its
encoding, and a granted response that answers it is processed into a token with the request's imprint and nonce. This
scenario is tested by `CryptographyPkcs_Rfc3161TimestampRequest_CreateFromHash_ProcessesGrantedResponse`.

**Timestamp Tokens**: A token verifies for its own hash with the authority's certificate and not for another hash; a
token without a signing-certificate attribute is not decoded. This scenario is tested by
`CryptographyPkcs_Rfc3161TimestampToken_VerifySignatureForHash_Valid` and
`CryptographyPkcs_Rfc3161TimestampToken_MissingSigningCertificateAttribute_NotDecoded`.
