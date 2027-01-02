# System Verification Design

This document describes the system-level verification strategy for PdfKitSigning, the
`DemaConsulting.PdfKit.Signing` library.

## Verification Approach

The PdfKitSigning system is verified through system-level tests that exercise the library as a whole from the
perspective of a consumer. Each test uses only the public API: it generates a PDF document with the public PdfKitCore
API, signs it with `PdfDocumentSigner` (with `PdfCertificateSigner` or an external asynchronous test signer), and checks
the signed file with `PdfSignatureVerifier`, and independently with PdfKitCore (the written field, widget, and
appearance) and System.Security.Cryptography.Pkcs (the CMS attributes). The whole integrated system (all twelve units)
runs as a real caller would use it; the only test doubles are the key holder of the external signer and an in-process
time-stamping authority, both at the system's external interfaces.

Two documents signed by an independent implementation (pyHanko) are embedded as fixtures: a plain one and an AES-256
encrypted one, with the public certificate of their root (see `Fixtures/README.md`). They are cross-implementation
evidence for verification.

System tests reside in the `DemaConsulting.PdfKit.Signing.Tests` project and are grouped by theme:

- `PdfKitSigningTests.cs`: signing (incremental update, encodings, keys, digests, external signers, properties, visible
  appearance, existing fields, reservation, refused and created documents)
- `PdfKitSigningTests.Workflow.cs`: sequential signers, certification, and field locks
- `PdfKitSigningTests.Verification.cs`: tampering, later changes, trust, encrypted and pyHanko-signed documents, and
  hostile signatures
- `PdfKitSigningTests.Timestamps.cs`: signature timestamps and document timestamps
- `PdfKitSigningTests.Trust.cs`: offline verification against supplied roots and the failure model of the
  time-stamping authority
- `PdfKitSigningTests.PublicSurface.cs`: the public types are all in the one signing namespace

The shared test support (`TestCertificates`, `TestTimestampAuthority`, `AsyncTestSigner`, `SigningTestDocuments`,
`Fixtures`, and for the offline tests `NetworkTouchGuard`, `OfflineTrustFixture`, and `FailingTimestampClient`) resides
in `TestSupport/`. Unit tests of each unit reside in `{UnitName}Tests.cs` of the same project.

Outside the suite, sample files signed by the library (PAdES and PKCS #7, RSA-PSS with SHA-512, visible ECDSA P-384,
certified workflows with three signers, field locks, PAdES B-T, and document timestamps) were validated with pyHanko and
checked with qpdf through pikepdf, trusting the sample root; the commands and results are recorded in the
implementation report.

## Test Environment

The tests run on the standard xUnit test runner with no external services or configuration: certificates and keys are
created in memory with `CertificateRequest` for each test run (never written to disk), documents are generated in
memory, the pyHanko fixtures are embedded resources, and no external network is used (the offline tests connect only to
a loopback listener that they start themselves). They run on every target framework
(`net10.0` and `net11.0`) and, in CI, on Windows, Linux, and macOS.

## Acceptance Criteria

- All system tests pass with zero failures on every target framework and operating system.
- Signing appends one revision after the unchanged original bytes, and every signature the library makes verifies,
  for every encoding, key, digest, and signer kind.
- Sequential signatures, certifications, and field locks behave as specified; permitted later changes keep signatures
  intact and other changes are reported.
- Changed bytes, untrusted chains, invalid timestamps, and hostile signatures are reported without throwing; signatures
  by an independent implementation, also in an encrypted document, verify.

## Test Scenarios

### Signing: Incremental Update

An unsigned document signed with the defaults keeps its bytes as a prefix, gains one revision, and has one intact
approval signature `Signature1` covering the whole file. This scenario is tested by
`PdfKitSigning_Sign_UnsignedDocument_OriginalBytesUnchangedAndSignatureValid`.

### Custom Properties

A created PDF/A-3b document with a custom Info entry and a custom XMP property is signed through its document overload;
the one signature is intact over the whole file, the Info entry and the XMP property read back from the signed file, and
the identification is still `PDF/A-3b`. This scenario is tested by
`PdfKitSigning_SignedDocument_CustomProperties_Preserved`.

### Signature Formats

The default signature is `ETSI.CAdES.detached` with `/Adobe.PPKLite`, a bound signer certificate, the
signing-certificate-v2 attribute, and no signing-time attribute; an `adbe.pkcs7.detached` signature records the time
both in `/M` and as a CMS attribute. This scenario is tested by `PdfKitSigning_Sign_CadesDefault_PadesBaselineStructure`
and `PdfKitSigning_Sign_Pkcs7Detached_IncludesSigningTime`.

### Keys and Digests

Signatures with RSA 2048 (PKCS #1 and PSS), RSA 3072, and ECDSA P-256, P-384, and P-521 are intact with the signer and
algorithm family; SHA-256, SHA-384, and SHA-512 signatures are intact with their digest identifiers. This scenario is
tested by `PdfKitSigning_Sign_KeyAlgorithms_AllVerify` and `PdfKitSigning_Sign_DigestAlgorithms_AllVerify`.

### External Signers

An asynchronous signer whose certificate has no private key signs with one key operation. This scenario is tested by
`PdfKitSigning_Sign_ExternalAsyncSigner_SignsWithoutPrivateKey`.

### Signature Properties

The signing time with its offset, the name from the certificate, the reason, location, contact information, signer
certificate, and embedded chain are reported. This scenario is tested by
`PdfKitSigning_Verify_SignedDocument_ReportsSignatureProperties`.

### Visible Appearance and Existing Fields

A visible signature on the second page has its widget rectangle and an appearance showing "Signed by", "Date", and
"Meaning"; signing an existing empty field fills it, keeps two fields, and sets the signature flags. This scenario is
tested by `PdfKitSigning_Sign_VisibleAppearance_ShowsNameDateAndMeaning` and
`PdfKitSigning_Sign_ExistingEmptyField_FillsField`.

### Reservation

A timestamp larger than its estimate makes the signer build the update twice and succeed; an explicit 1024-byte
reservation fails after one key operation, naming the size to reserve. This scenario is tested by
`PdfKitSigning_Sign_PlaceholderTooSmall_ExplicitSizeThrowsEstimateRetries`.

### Unsupported and Created Documents

An encrypted document is refused as unsupported and a repaired one as an invalid operation, with no key operation and
nothing written; a created document is saved in full and signed, and stays unsaved. This scenario is tested by
`PdfKitSigning_Sign_EncryptedOrRepairedDocument_Refused` and `PdfKitSigning_Sign_CreatedDocument_SavedThenSigned`.

### Workflow: Three Sequential Signers

Three signers with visible manifestations give four revisions and three trusted signatures covering revisions 1 to 3;
the first reports the later two signatures as signature changes. This scenario is tested by
`PdfKitSigning_Workflow_ThreeSequentialSigners_AllSignaturesValid`.

### Workflow: Certification

A certification permitting form filling stays intact through a filled field and an approval in the prepared field,
reporting the changed field and the signed field; a certification with no changes refuses another signature but accepts
a document timestamp as a document security change; an annotation after a certification is permitted only at level 3.
Under form filling (`/P 2`), signing an existing signature field is permitted, while creating a new signature field is a
disallowed change by default (the certification is then not intact) and is accepted only with
`AllowNewSignatureFieldsUnderFormFillCertification`; level 3 accepts it. This scenario is tested by
`PdfKitSigning_Workflow_CertifiedFormFillingThenApprovals_ChangesPermitted`,
`PdfKitSigning_Sign_CertifiedNoChanges_RefusesFurtherSignature`,
`PdfKitSigning_Verify_NewSignatureFieldAfterCertification_StrictUnlessLenient`, and
`PdfKitSigning_Verify_AnnotationAfterCertification_PermittedOnlyAtLevel3`.

### Workflow: Empty Signature Fields

A created document gets an empty signature field `Reviewer` before it is certified permitting form filling in the field
`Author`; the reviewer then signs the prepared field with a visible appearance. With the strict default verification
both signatures are intact and trusted, the certification reports the reviewer's field as the only added signature field
and no created one, and the second signature covers the whole file. This scenario is tested by
`PdfKitSigning_Workflow_CertifyWithPreCreatedField_SecondSignerFillsField_AllIntactStrict`.

### Workflow: Field Locks

A change to a locked field after the signature is not permitted, while the same change without a lock is. This scenario
is tested by `PdfKitSigning_Sign_FieldLock_LockedFieldChangeNotPermitted`.

### Verification: Integrity and Later Changes

One changed header byte gives a digest mismatch with a valid byte range; a later content change leaves the signature
valid over its revision but is a not-permitted other change in revision 2. This scenario is tested by
`PdfKitSigning_Verify_TamperedByte_ReportsDigestMismatch` and
`PdfKitSigning_Verify_LaterContentChange_ReportedAsOtherModification`.

### Verification: Trust

Without a policy no chain is evaluated; under the test root the chain is leaf, intermediate, root and trusted; under an
unrelated root it is untrusted with an issue. This scenario is tested by
`PdfKitSigning_Verify_ChainPolicy_TrustedRootValidatesUntrustedFails`.

### Verification: Independent and Encrypted Documents

The pyHanko-signed document is intact and trusted under its root with a bound certificate; the pyHanko-signed AES-256
document is reported encrypted with an intact PAdES signature and its reason. This scenario is tested by
`PdfKitSigning_Verify_PyHankoSignedFixture_VerifiesSignature` and
`PdfKitSigning_Verify_EncryptedSignedFixture_VerifiesSignature`.

### Verification: Hostile Signatures

A byte range that is a number, negative, overlapping, outside the file, or not around the contents string; an
unparsable signature dictionary; contents over the limit; malformed CMS; and a CMS with two signers are each reported
with their issue kind, the signature not intact, and nothing thrown. This scenario is tested by
`PdfKitSigning_Verify_HostileInputs_ReportsIssuesWithoutThrowing`.

### Verification: Spoofed Signature Dictionaries

After Alice signs with the reason "Reviewed", an unsigned update adds a field `FinalApproval` whose new dictionary
copies her byte range and contents with its own reason, name, and time; or adds a field that points at her dictionary;
or rewrites her dictionary's reason. With and without change analysis, the spoofed or rewritten signature is not intact
with a `SignatureNotCovered` issue and never shows the spoofed text (the rewritten and borrowed ones show "Reviewed");
Alice's own signature stays bound, and the copying update is a not-permitted other change when changes are analyzed.
This scenario is tested by `PdfKitSigning_Verify_SpoofedSignatureDictionary_ReportedNotCovered`.

### Verification: Forged Certifications

Alice signs the `Approval` field with the reason "Reviewed". An unsigned update then claims a certification in one of
three ways: it adds catalog permissions naming her signature; Bob approves and the update names his signature; or it
adds a signature field `Mallory` that names itself in new permissions after hers. With and without change analysis, no
signature is reported as a certification or with a level. The claimed signature is an approval with an
`InvalidCertification` issue. Alice's reason is still "Reviewed". With analysis, Alice's signature is not intact
because the update is a not-permitted other change; without it, she stays intact. This scenario is tested by
`PdfKitSigning_Verify_ForgedCertification_ReportedAsApproval`.

Alice certifies the `Approval` field permitting form filling. An unsigned update then removes the catalog permissions,
or Bob approves and the update points the permissions at his signature. With and without change analysis, Alice stays
the certification at form filling, read from the revision she signed. With analysis, she is not intact, with a
`DisallowedChanges` issue for the other change; without it, she is intact. A redirected Bob is an approval with an
`InvalidCertification` issue. This scenario is tested by
`PdfKitSigning_Verify_PermissionsChangedAfterCertification_NotPermitted`.

### Timestamps

A signature timestamp is requested once, reports the authority's time and policy, and chains to the test root; a
document timestamp `Timestamp1` is intact and the signature before it reports a document security change; a token with a
wrong imprint is refused when signing, and a document timestamp over changed bytes is reported invalid. This scenario is
tested by `PdfKitSigning_Sign_SignatureTimestamp_EmbedsValidToken`,
`PdfKitSigning_AddDocumentTimestamp_ValidDocTimeStamp`, and
`PdfKitSigning_Verify_TimestampWrongImprint_ReportsInvalidTimestamp`.

### Verification: Offline Trust and Revocation Mode

A file signed with a private hierarchy whose certificates name a loopback listener (which counts connections and would
serve the CRLs and the issuer) is verified against the supplied root and intermediate with revocation mode none: the
signature is trusted, the reported mode is none, and the revocation check is not checked. Verified with revocation
mode offline and nothing cached, it fails closed (not trusted, revocation inconclusive, reported mode offline). In both
cases the listener has no connection. This scenario is tested by
`PdfKitSigning_Verify_OfflineTrustedRoots_NoNetworkAndStatedRevocationMode`.

### Timestamp Failures

A client over a handler that answers HTTP 503, and one over a handler that cannot connect, each make signing fail with
an exception that a handler for the signing exception catches; the first is a timestamp exception of kind HTTP status
with the status 503 and transient, the second of kind unreachable with the transport exception as its cause, and both
have the code `signing.timestamp-failed`. This scenario is tested by
`PdfKitSigning_Sign_TimestampAuthorityDown_SinglePdfSigningExceptionBaseCatchable`.

### Public Namespace: Every Public Type Is in the Signing Namespace

A scan of the exported types of the assembly finds no public type outside `DemaConsulting.PdfKit.Signing`. This scenario
is tested by `PdfKitSigning_PublicNamespaces_AllPublicTypes_InTheSigningNamespace`.

### No Experimental Tier: No Public Member Carries a Tier Mark

A scan of the exported types of the assembly and of their public members finds none that carries the experimental or the
obsolete attribute. This scenario is tested by `PdfKitSigning_PublicApi_NoExperimentalOrObsoleteTier_Found`.

### Platform Support

The incremental signing and sequential workflow tests run on Windows, Linux, and macOS and on every target framework;
their results with source filters prove the platform requirements. This scenario is tested by
`PdfKitSigning_Sign_UnsignedDocument_OriginalBytesUnchangedAndSignatureValid` and
`PdfKitSigning_Workflow_ThreeSequentialSigners_AllSignaturesValid`.
