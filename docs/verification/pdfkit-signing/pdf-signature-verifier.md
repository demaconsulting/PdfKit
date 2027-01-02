## PdfSignatureVerifier

### Verification Approach

`PdfSignatureVerifier` is verified with unit tests in `PdfSignatureVerifierTests.cs` and
`PdfSignatureVerifierTests.Trust.cs` (a partial class). Inputs are files signed by the library (the signer is test
infrastructure, not a dependency of the unit), the encrypted pyHanko fixture, and copies changed in place to carry a
defect; timestamps come from the in-process test authority, and trust from a chain policy with the test root or from
trusted roots. The other verification units run for real, as the facade's documented dependencies.

**Network-touch guard.** The offline and revocation scenarios use a private certificate hierarchy (root, intermediate,
signer) whose certificates name a loopback HTTP listener (`NetworkTouchGuard`) as their CRL distribution point and
certificate issuer (`OfflineTrustFixture`). The listener binds the loopback address only, counts every connection,
serves the CRLs and the issuer certificate when a scenario asks it to, and has its own port and random path per
fixture, because the platform caches CRLs by address (and keeps them between runs). Every offline assertion is a
connection count of zero. The online scenarios are the positive control: they assert at least one connection, which
proves the guard can see a touch (a guard that could never fire would make the zero counts worthless), and one scenario
shows that a certificate download is seen by the guard when a policy allows downloads. The offline hierarchy also has a
time-stamping authority certificate that names the same addresses, so the chains of authorities are guarded too. No
external network is used.

### Test Environment

N/A - standard test environment; certificates are created in memory, the fixtures are embedded, and no external network
is used (only loopback). The result of an offline revocation check depends on the platform's CRL cache; the scenario
that reads the cache after an online check does not run on macOS, and all others are independent of it.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Signatures and timestamps are enumerated and reported as specified; only caller problems throw.
- Unsupported encodings, contents mismatches, and incomplete analyses are reported and not intact.
- With trusted roots or an explicit offline or none revocation mode the listener is never connected to; unknown
  revocation fails closed; a revocation is never accepted; the checks state what was not examined.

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

**PdfSignatureVerifier_Verify_TrustedRootsOffline_ChainValidNoNetwork**: a file signed without the intermediate is
verified with the root and the intermediate supplied; the signature is trusted, the revocation mode is none, the chain
check passes, the revocation check is not checked, and the listener (which would serve the issuer and the CRLs) has zero
connections. This scenario is tested by `PdfSignatureVerifier_Verify_TrustedRootsOffline_ChainValidNoNetwork`.

**PdfSignatureVerifier_Verify_TrustedRoots_MissingIntermediate_PartialChainNoDownload** (error path, positive control):
verified with the root only, the chain stays incomplete, the signature is not trusted with an untrusted-certificate
issue, and the listener, which serves the intermediate at the issuer address, has zero connections; a policy that allows
downloads then validates the same file and the listener sees at least one connection. This scenario is tested by
`PdfSignatureVerifier_Verify_TrustedRoots_MissingIntermediate_PartialChainNoDownload`.

**PdfSignatureVerifier_Verify_RevocationModeNone_NotCheckedAndNoNetwork**: with revocation mode none and served CRLs,
the signature is trusted, revocation is not checked, and there is no connection. This scenario is tested by
`PdfSignatureVerifier_Verify_RevocationModeNone_NotCheckedAndNoNetwork`.

**PdfSignatureVerifier_Verify_RevocationModeOffline_NothingCached_FailsClosedNoNetwork** (error path): with offline
revocation and nothing cached, the chain is not valid, revocation is inconclusive with an unknown-revocation status, the
signature is not trusted with an issue that names revocation, the reported mode is offline, and there is no connection
even though the CRLs are served. This scenario is tested by
`PdfSignatureVerifier_Verify_RevocationModeOffline_NothingCached_FailsClosedNoNetwork`.

**PdfSignatureVerifier_Verify_RevocationModeOffline_AcceptUnknown_ChainValidButInconclusive**: with the explicit weaker
policy, the same situation gives a valid chain and a trusted signature, but revocation stays inconclusive, the statuses
are kept, and there is no connection. This scenario is tested by
`PdfSignatureVerifier_Verify_RevocationModeOffline_AcceptUnknown_ChainValidButInconclusive`.

**PdfSignatureVerifier_Verify_RevocationModeOnline_FetchesCrl_GoodAndRevoked** (positive control, error path): online,
the listener sees connections; a chain whose CRLs list nothing is trusted with revocation passed; a chain whose CRL
lists the signer as revoked is not trusted with revocation failed and a revoked status, also when the explicit weaker
policy is set. This scenario is tested by `PdfSignatureVerifier_Verify_RevocationModeOnline_FetchesCrl_GoodAndRevoked`.

**PdfSignatureVerifier_Verify_RevocationModeOffline_AfterOnline_UsesCacheNoNetwork**: after an online verification
fetched the CRLs, an offline verification of the same file is trusted with revocation passed and the connection count
does not change; the test documents that offline means the platform cache, and is skipped on macOS. This scenario is
tested by `PdfSignatureVerifier_Verify_RevocationModeOffline_AfterOnline_UsesCacheNoNetwork`.

**PdfSignatureVerifier_Verify_LegacyChainPolicy_UsedAsGiven_ModeReported**: a chain policy alone is used as given: a
no-check policy reports mode none and has no connection, an offline policy reports offline and fails closed with no
connection, and an online policy reports online, is trusted, and the listener sees a connection. This scenario is tested
by `PdfSignatureVerifier_Verify_LegacyChainPolicy_UsedAsGiven_ModeReported`.

**PdfSignatureVerifier_Verify_RevocationModeOverridesLegacyPolicy_DownloadsDisabled**: a default (online, downloading)
policy with the offline override and a missing intermediate that the issuer address would serve has no connection and
fails closed; with the none override it validates with no connection; the caller's policy object is not changed. This
scenario is tested by `PdfSignatureVerifier_Verify_RevocationModeOverridesLegacyPolicy_DownloadsDisabled`.

**PdfSignatureVerifier_Verify_TrustedRoots_TimestampFallback_UsesRootsNoNetwork**: with trusted roots and the
intermediate, and no timestamp policy, the chain of a time-stamping authority whose certificate names the listener is
valid through the supplied certificates, with no connection.

**PdfSignatureVerifier_Verify_TrustedRoots_DefaultTimestampPolicy_LockedNoNetwork**: a timestamp chain policy made with
the platform network defaults, used with trusted roots, is locked: the authority chain is valid, revocation is not
checked, the listener has zero connections although everything is served, and the caller's policy object is not changed.

**PdfSignatureVerifier_Verify_LegacyChainPolicyMode_DefaultTimestampPolicy_LockedNoNetwork** (two modes): an explicit
revocation mode none or offline on a chain policy also locks a default timestamp chain policy: the missing intermediate
is not downloaded, the authority chain is incomplete, the listener has zero connections, and the caller's policies are
not changed.

**PdfSignatureVerifier_Verify_OfflineMode_TimestampChain_FailsClosedUnlessAccepted** (error path): with offline
revocation and nothing cached, the authority chain is not valid with revocation inconclusive; with the explicit weaker
policy it is valid and still inconclusive; no connection in either case.

**PdfSignatureVerifier_Verify_LegacyPolicies_WithoutMode_TimestampChainGoesOnline** (positive control): a chain policy
without an explicit mode, with a default timestamp chain policy, is used as given: the authority chain downloads the
intermediate and fetches the CRL (the listener sees connections) and validates with revocation passed, which proves that
the guard sees an authority chain touch.

**PdfSignatureVerifier_Verify_AcceptUnknownRevocation_OtherStatus_StaysInvalid** (error path): with the explicit weaker
policy and offline revocation, a chain to another root and a chain with a missing intermediate stay invalid and
untrusted, with a status other than unknown revocation; a revoked certificate is covered by the online scenario above.

**PdfSignatureVerifier_Verify_LegacyPolicyIgnoresUnknownRevocation_HonoredAndInconclusive**: a chain policy whose own
flags ignore unknown revocation is honored (decision: an explicit opt-in of the caller): the chain is valid and trusted
without `AcceptUnknownRevocation`, revocation is inconclusive, and the same policy without the flags fails closed.

**PdfSignatureVerifier_Verify_InvalidTrustOptions_Throw** (error path): a chain policy together with trusted roots,
intermediates without roots, and a revocation mode without either are refused when verifying (memory and stream); null
list items, an undefined revocation mode, and a clock skew below zero or above a day are refused when set; a list
changed by the caller afterwards does not change the options. This scenario is tested by
`PdfSignatureVerifier_Verify_InvalidTrustOptions_Throw`.

**PdfSignatureVerifier_Verify_TimestampChainUnderTrustedRoots_OfflineAtTokenTime**: with trusted roots the time-stamping
authority's chain is built from the same roots, is valid, its revocation is not checked, and the timestamp check passes.
This scenario is tested by `PdfSignatureVerifier_Verify_TimestampChainUnderTrustedRoots_OfflineAtTokenTime`.

**PdfSignatureVerifier_Verify_Checks_ReportsChainRevocationTimestampCoverage**: for each of six situations (no policy,
trusted, untrusted under the offline mode, a timestamp without a policy, a trusted timestamp, and a later revision) the
signature lists exactly the chain, revocation, timestamp, and coverage checks in that order with the expected results
(not checked, passed, failed, inconclusive) and a message each. This scenario is tested by
`PdfSignatureVerifier_Verify_Checks_ReportsChainRevocationTimestampCoverage`.

**PdfSignatureVerifier_Verify_RequireWholeFileCoverage_LastSignatureFollowedByChange_NotIntact** (error path): a
signature followed by a permitted annotation is intact by default (without covering the whole file, and without the
issue); with whole-file coverage required it is not intact, not all signatures are intact, and it has an
incomplete-coverage error issue, while its later revisions are still analyzed and permitted. This scenario is tested by
`PdfSignatureVerifier_Verify_RequireWholeFileCoverage_LastSignatureFollowedByChange_NotIntact`.

**PdfSignatureVerifier_Verify_RequireWholeFileCoverage_SignatureFollowedByDocTimestamp_StillIntact**: with whole-file
coverage required, a signature followed by a document timestamp stays intact and the timestamp, which covers the whole
file, is intact. This scenario is tested by
`PdfSignatureVerifier_Verify_RequireWholeFileCoverage_SignatureFollowedByDocTimestamp_StillIntact`.

**PdfSignatureVerifier_Verify_TimestampBeforeClaimedSigningTime_InconsistentWarningIntactUnchanged** (error path,
boundary): a timestamp an hour before the signing time is inconsistent, with a warning issue, a failed timestamp check,
and an unchanged intact signature; a timestamp a minute before is within the default tolerance and one an hour after
is consistent; with no tolerance the minute is inconsistent. This scenario is tested by
`PdfSignatureVerifier_Verify_TimestampBeforeClaimedSigningTime_InconsistentWarningIntactUnchanged`.

**PdfSignatureVerifier_Verify_TimestampBeforeClaimedSigningTime_DocumentTimestamp_NoConsistencyClaim**: a document
timestamp is valid and reports no consistency claim. This scenario is tested by
`PdfSignatureVerifier_Verify_TimestampBeforeClaimedSigningTime_DocumentTimestamp_NoConsistencyClaim`.

**PdfSignatureVerifier_Verify_TimestampDetails_ReportsImprintAlgorithmSerialGenTimeAuthorityChain**: a timestamp
reports its time, policy, imprint algorithm, hexadecimal serial number, authority, valid chain, and consistency. This
scenario is tested by `PdfSignatureVerifier_Verify_TimestampDetails_ReportsImprintAlgorithmSerialGenTimeAuthorityChain`.
