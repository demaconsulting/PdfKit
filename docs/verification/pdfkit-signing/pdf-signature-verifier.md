## PdfSignatureVerifier

### Verification Approach

`PdfSignatureVerifier` is verified with unit tests in `PdfSignatureVerifierTests.cs`. Inputs are files signed by the
library (the signer is test infrastructure, not a dependency of the unit), the encrypted pyHanko fixture, and copies
changed in place to carry a defect; timestamps come from the in-process test authority, and trust from a chain policy
with the test root. The other verification units run for real, as the facade's documented dependencies.

### Test Environment

N/A - standard test environment; certificates are created in memory, the fixtures are embedded, and no network is used.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Signatures and timestamps are enumerated and reported as specified; only caller problems throw.
- Unsupported encodings, contents mismatches, and incomplete analyses are reported and not intact.

### Test Scenarios

**PdfSignatureVerifier_Verify_UnsignedDocument_NoSignatures**: a form with an empty signature field has no signatures,
one revision, no encryption, and no issues. This scenario is tested by
`PdfSignatureVerifier_Verify_UnsignedDocument_NoSignatures`.

**PdfSignatureVerifier_Verify_StreamAndArguments_SameResultOrThrows** (error path): a stream gives one intact signature;
a 10-byte contents limit, a null stream, text that is not a PDF, and a wrong password throw. This scenario is tested by
`PdfSignatureVerifier_Verify_StreamAndArguments_SameResultOrThrows`.

**PdfSignatureVerifier_Verify_StreamLongerThanMaxInputSize_RefusedBounded** (error path, boundary): a stream without an
end and without a length is refused with a `PdfFormatException` after a bounded read (just past a 4096-byte limit, not
without end); a seekable stream longer than the limit is refused before it is read; a stream of exactly the limit is
verified; a limit below 1024 is refused and the default is 1 073 741 824. This scenario is tested by
`PdfSignatureVerifier_Verify_StreamLongerThanMaxInputSize_RefusedBounded`.

**PdfSignatureVerifier_Verify_UnsupportedSubFilter_Reported** (error path): an encoding renamed to an unsupported name
is reported unsupported and not intact. This scenario is tested by
`PdfSignatureVerifier_Verify_UnsupportedSubFilter_Reported`.

**PdfSignatureVerifier_Verify_ByteRangeOfOtherSignature_ContentsMismatch** (error path): a second signature whose byte
range is replaced by the first one's is reported with a contents mismatch. This scenario is tested by
`PdfSignatureVerifier_Verify_ByteRangeOfOtherSignature_ContentsMismatch`.

**PdfSignatureVerifier_Verify_ChangeAnalysisOptions_OffOrIncomplete** (boundary): without analysis there are no later
revisions and the signature is intact; with a limit of one revision the analysis is incomplete and the signature not
intact. This scenario is tested by `PdfSignatureVerifier_Verify_ChangeAnalysisOptions_OffOrIncomplete`.

**PdfSignatureVerifier_Verify_RewrittenOrBorrowedDictionary_NotCovered** (error path): without change analysis, a
signature whose location a later update rewrote is not intact with a `SignatureNotCovered` issue and reports the signed
location and reason; a later field that points at the signature's dictionary is not intact with the same issue, while
the original signature stays intact. This scenario is tested by
`PdfSignatureVerifier_Verify_RewrittenOrBorrowedDictionary_NotCovered`.

**PdfSignatureVerifier_Verify_Timestamps_ReportAuthorityAndChain**: a signature timestamp and a document timestamp
report the authority and a valid chain under the timestamp chain policy, while the signer chain is not evaluated; the
document timestamp is intact with the authority as signer. This scenario is tested by
`PdfSignatureVerifier_Verify_Timestamps_ReportAuthorityAndChain`.

**PdfSignatureVerifier_Verify_TimestampChain_EvaluatedAtTokenTime**: for a signature timestamp whose token certifies a
time inside the validity of the certificates, a signer chain policy whose verification time is after their expiry still
gives a valid authority chain (judged at the token's time) while the signer's own chain is invalid; the same policy
given as the timestamp chain policy is used as given and the authority chain is invalid as not time valid. This scenario
is tested by `PdfSignatureVerifier_Verify_TimestampChain_EvaluatedAtTokenTime`.

**PdfSignatureVerifier_Verify_TimestampAuthorityNotForTimeStamping_NotAccepted** (error path): a document timestamp
whose token is replaced in place by one signed by an ordinary leaf certificate is not a valid timestamp and not intact,
with a malformed or invalid timestamp issue; a chain for a certificate with a code-signing usage fails for the
time-stamping purpose with `NotValidForUsage` and passes without the purpose, and the time-stamping certificate's chain
passes. This scenario is tested by `PdfSignatureVerifier_Verify_TimestampAuthorityNotForTimeStamping_NotAccepted`.

**PdfSignatureVerifier_Verify_TimestampAuthorityWithOtherPurposes_NotAccepted** (error path): a document timestamp whose
token is replaced in place by one signed by a certificate whose critical extended key usage lists time stamping and code
signing covers the document but is not a valid timestamp, with an invalid timestamp issue. This scenario is tested by
`PdfSignatureVerifier_Verify_TimestampAuthorityWithOtherPurposes_NotAccepted`.

**PdfSignatureVerifier_Verify_Sha1DocumentTimestamp_ReportedWeak**: a document timestamp whose token is replaced in
place by a SHA-1 token over the same covered bytes is valid and intact, with a `WeakAlgorithm` issue. This scenario is
tested by `PdfSignatureVerifier_Verify_Sha1DocumentTimestamp_ReportedWeak`.

**PdfSignatureVerifier_Verify_CertificationClaims_OnlySignedFirstCertification** (error path): without change analysis
and without cryptography, a first signature whose own revision names it in `/Perms /DocMDP` with `/P` 2 or 1 is
reported as `Certification` at form filling or no changes. It stays so when a later update removes the permissions.
These are reported as `Approval` with no level and an `InvalidCertification` issue: permissions added by a later update
naming an approval signature, a certification after another signature, a certification without a DocMDP transform, and
one with `/P 7`. No other signature is ever reported as a certification. This scenario is tested by
`PdfSignatureVerifier_Verify_CertificationClaims_OnlySignedFirstCertification`.

**PdfSignatureVerifier_Verify_SignatureLimit_IncompleteNotAllIntact** (boundary): with two intact signatures, a run with
`MaxSignatures` of 1 verifies one intact signature but reports the verification incomplete (`IsComplete` false, a
document issue) and `AreAllIntact` false, while the unlimited run is complete and intact. This scenario is tested by
`PdfSignatureVerifier_Verify_SignatureLimit_IncompleteNotAllIntact`.

**PdfSignatureVerifier_Verify_EarlierSignatureLock_AppliesToLaterSignature** (error path): Alice signs locking
`Comment`, Bob signs another field without a lock, and the comment is then changed. Before the change both are intact;
after it Bob's signature has no lock of its own but is not intact, with a `DisallowedChanges` issue naming `Comment`,
and Alice's is not intact either. This scenario is tested by
`PdfSignatureVerifier_Verify_EarlierSignatureLock_AppliesToLaterSignature`.

**PdfSignatureVerifier_Verify_IndirectContents_ContentsMismatch** (error path): without change analysis, a signature
whose `/Contents` string is an indirect object is reported with a `ContentsMismatch` issue and is not intact. This
scenario is tested by `PdfSignatureVerifier_Verify_IndirectContents_ContentsMismatch`.
