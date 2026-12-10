## CmsSignatureReader

### Verification Approach

`CmsSignatureReader` is verified with unit tests in `CmsSignatureReaderTests.cs`. Signatures are built with the
CmsSignatureBuilder unit (a documented dependency) or directly with `SignedCms` and `CmsSigner` of the OTS item for
shapes the builder never produces: no signing-certificate attribute, an attribute naming another certificate, two
signers, and SHA-1. Certificates are created in memory. Nothing is mocked.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Valid signatures report their signer, certificates, algorithms, attributes, and passing checks; changed content fails
  both checks; malformed input is a reported problem.
- The binding is reported as true, false, or absent; SHA-1 is reported as weak.

### Test Scenarios

**CmsSignatureReader_Read_ValidSignature_ReportsSignerAndChecks**: a PAdES ECDSA signature reports its signer, two
certificates, SHA-256 and ecdsa-with-SHA256, a valid digest and signature, a bound certificate, and no time or token.
This scenario is tested by `CmsSignatureReader_Read_ValidSignature_ReportsSignerAndChecks`.

**CmsSignatureReader_Read_ChangedContent_DigestAndSignatureInvalid** (error path): one changed byte fails both checks.
This scenario is tested by `CmsSignatureReader_Read_ChangedContent_DigestAndSignatureInvalid`.

**CmsSignatureReader_Read_MalformedOrTwoSigners_ReportsProblem** (error path): garbage and a CMS with two signers are
not decoded and carry a problem. This scenario is tested by
`CmsSignatureReader_Read_MalformedOrTwoSigners_ReportsProblem`.

**CmsSignatureReader_Read_SigningCertificateAttribute_ReportsBinding**: no attribute gives null, an attribute naming
another certificate gives false; both signatures still verify. This scenario is tested by
`CmsSignatureReader_Read_SigningCertificateAttribute_ReportsBinding`.

**CmsSignatureReader_Read_SigningTimeAndTimestamp_Reported**: the signing time, the token, and the signature value it
covers are reported. This scenario is tested by `CmsSignatureReader_Read_SigningTimeAndTimestamp_Reported`.

**CmsSignatureReader_Read_Sha1Digest_ReportedWeak** (boundary): a SHA-1 signature without signed attributes is
supported, valid through its signature check, and weak. This scenario is tested by
`CmsSignatureReader_Read_Sha1Digest_ReportedWeak`.

**CmsSignatureReader_Read_NonDataContentType_ReportsProblem** (error path): a signature over content typed as a
timestamp TSTInfo instead of id-data is not decoded and carries a problem naming id-data. This scenario is tested by
`CmsSignatureReader_Read_NonDataContentType_ReportsProblem`.

**CmsSignatureReader_Read_NonDataContentTypeAttribute_ReportsProblem** (error path): a signature whose signed
contentType attribute is changed to another identifier is not decoded and carries a problem naming the attribute. This
scenario is tested by `CmsSignatureReader_Read_NonDataContentTypeAttribute_ReportsProblem`.
