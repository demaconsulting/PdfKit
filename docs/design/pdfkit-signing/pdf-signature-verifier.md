## PdfSignatureVerifier

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `PdfSignatureVerifier` unit is the public verification facade: it finds every signature and document timestamp of a
document and reports, for each, its descriptive entries as signed, certificates, byte range, covered revision, binding
to that revision, digest and signature validity, certificate binding, timestamp, trust under the caller's chain policy,
and the changes made after it with the verdict of the certification level and field lock. It owns the verification
options and result model.

Source files: `src/DemaConsulting.PdfKit.Signing/PdfSignatureVerifier.cs`, `PdfVerificationOptions.cs`,
`PdfSignatureVerification.cs`, `PdfSignatureInfo.cs`, `PdfSignatureKind.cs`, `PdfTimestampInfo.cs`,
`PdfChainValidation.cs`, `PdfSignatureIssue.cs`, `VerificationChainPolicy.cs`, `PdfRevocationMode.cs`,
`PdfCheckResult.cs`, `PdfVerificationCheckKind.cs`, and `PdfVerificationCheck.cs`.

### Data Model

`PdfVerificationOptions` (public sealed record, init-only): `Password`, `ChainPolicy` (null for no trust evaluation
through a policy), `TrustedRoots` and `IntermediateCertificates` (lists, copied when set, null items refused),
`RevocationMode` (`PdfRevocationMode?`, null for the policy's own mode, and none with trusted roots),
`AcceptUnknownRevocation` (false), `RequireWholeFileCoverage` (false), `MaxTimestampClockSkew` (5 minutes, 0 to 1 day),
`TimestampChainPolicy` (null for the signer policy), `AnalyzeChanges` (true),
`AllowNewSignatureFieldsUnderFormFillCertification` (false), `MaxInputSize` (1 073 741 824, at least 1024; the most
bytes `Verify(Stream)` reads), `MaxSignatureContentsSize` (1 048 576, at least 1024),
`MaxRevisionsAnalyzed` (100), `MaxChangedObjects` (10 000), and `MaxSignatures` (1000). The internal `Validate()`
checks the combinations when the options are used (see *Effective chain policy*).

`PdfSignatureVerification`: `Signatures`, `RevisionCount`, `IsEncrypted`, `IsComplete`, `Issues`, `RevocationMode`
(the effective mode of the signer policy, `None` when no chain is evaluated), and `AreAllIntact`
(complete, at least one signature, and every signature intact). `IsComplete` is false when the field tree was read in
part, the form or permissions could not be read, or more signatures exist than `MaxSignatures`.
`PdfSignatureInfo`: `FieldName`, `Kind` (`Approval`, `Certification`, `DocumentTimestamp`), `Filter`, `SubFilter`,
`Name`, `Reason`, `Location`, `ContactInfo`, `SigningTime` (`/M`), `CmsSigningTime`, `SignerCertificate`,
`Certificates`, `DigestAlgorithmOid`, `SignatureAlgorithmOid`, `ByteRange` (the covered ranges as an
`IReadOnlyList<PdfByteRange>` of two entries, offset and length, empty when the `/ByteRange` is not usable),
`IsByteRangeValid`,
`CoveredRevisionIndex`, `CoversWholeFile`, `IsDigestValid`, `IsSignatureValid`, `IsSigningCertificateBound`,
`Timestamp`, `Chain`, `CertificationLevel`, `FieldLock`, `LaterRevisions`, `Modifications`, `AreChangesPermitted`,
`Issues`, `Checks` (always four `PdfVerificationCheck` entries in the order chain, revocation, timestamp, coverage),
`IsIntact`, and `IsTrusted` (intact and chain valid). `PdfVerificationCheck` (sealed record): `Kind`
(`PdfVerificationCheckKind`), `Result` (`PdfCheckResult`: `NotChecked`, `Passed`, `Failed`, `Inconclusive`), and
`Message` (text for people). `PdfTimestampInfo`: `Time`, `Authority`, `PolicyOid`, `ImprintAlgorithmOid`,
`SerialNumber` (hexadecimal), `IsTimeConsistent` (`bool?`), `IsDecoded`, `IsImprintValid`, `IsSignatureValid`, `Chain`,
and `IsValid`. `PdfChainValidation`: `IsValid`, `Elements` (independent copies), `Status`, and `Revocation`
(`PdfCheckResult`). `PdfRevocationMode` (public enum, values only appended): `None`, `Offline`, `Online`.
`PdfSignatureIssue` (record): `Kind` (`PdfSignatureIssueKind`) and `Message`.
`PdfSignatureIssueKind` lists `MalformedSignature`, `InvalidByteRange`, `ContentsMismatch`, `MalformedCms`,
`Unsupported`, `WeakAlgorithm`, `DigestMismatch`, `InvalidSignature`, `SigningCertificateNotBound`, `InvalidTimestamp`,
`UntrustedCertificate`, `DisallowedChanges`, `ChangeAnalysisIncomplete`, `SignatureNotCovered`,
`InvalidCertification`, `IncompleteCoverage` (an error), and `InconsistentTimestamp` (a warning), the last two appended
so the earlier values are unchanged.

### Key Methods

**Verify(pdf, options)**: validates the options and opens the document with the password (format and password errors
propagate). Reads the fields (a truncated or unreadable tree is a document issue) and the identity the latest catalog
names in `/Perms /DocMDP` (only a claim), and verifies each signature field whose value exists, up to `MaxSignatures`,
through a context that shares the revision analysis, the byte range checks, and the covered-revision documents. Per
signature:

1. A value that is not a readable dictionary is a malformed signature.
2. Check the byte range against the raw file (SignatureByteRange).
3. Bind the signature to the covered revision (issue `SignatureNotCovered` for each failure, whatever
   `AnalyzeChanges` says): the field's `/V` must be an indirect object; the last cross-reference entry for its number
   at or before the covered revision must define it with the same generation, and no later revision may define or free
   that number (`PdfRevision.DefinedObjects` and `FreedObjectNumbers`, indexed once per document); the byte range gap
   must lie inside that object's written definition in the covered revision's bytes
   (`SignatureByteRange.IsInsideObject`); and in the document as of the covered revision (opened once per revision;
   the last revision reuses the document itself) the field of the same name must hold that object. The signature
   dictionary as of the covered revision is then the source of every entry read: kind and encoding, the `/Contents`
   comparison, the field lock, and the descriptive entries `/Name`, `/Reason`, `/Location`, `/ContactInfo`, and `/M`.
   When the dictionary is not part of the covered revision the descriptive entries are null; the other entries fall
   back to the current dictionary only for diagnostics.
4. Kind: a document timestamp for `/ETSI.RFC3161` or `/Type /DocTimeStamp`; the certification signature only when it is
   the document's certification as signed (below); otherwise an approval. A `/Contents` must be a direct string equal to
   the gap bytes followed only by zeros; an indirect or missing `/Contents` is not proven to be the excluded gap and is
   reported as `ContentsMismatch`. This comparison, against the dictionary as parsed from its real place in the covered
   revision, is the structural proof that the gap is that dictionary's own `/Contents`; `IsInsideObject` (a keyword scan
   that does not tokenize strings or comments) is a bounded cross-check on top of it, and text in a signed string that
   imitates an object header cannot make another dictionary own the gap, because that dictionary's `/Contents` would
   have to contain the signature itself.
5. Approval and certification: only `adbe.pkcs7.detached` and `ETSI.CAdES.detached` are supported; the CMS is read and
   checked (CmsSignatureReader; its encapsulated content type and signed contentType attribute must be id-data); a PAdES
   signature must bind its certificate; SHA-1 is reported weak; a signature
   timestamp is checked over the signature value and against the signing time the signature claims (below); with a
   chain policy or trusted roots the signer chain is validated (`VerificationChainPolicy`).
6. Document timestamp: only `ETSI.RFC3161`; the token is checked over the digest of the covered bytes with its own hash
   algorithm; the authority is the signer certificate. A signature or document timestamp token with a SHA-1 imprint
   is reported as `WeakAlgorithm`, like a SHA-1 CMS digest, without making the signature not intact.
7. With `AnalyzeChanges` and a covered revision, the later revisions are analyzed (RevisionChangeAnalyzer). The changes
   are permitted when their level is at most document security for `NoChanges`, form filling for `FormFilling`, and
   annotations otherwise (also without certification), when no field locked by this signature or by any earlier
   signature (each read as signed) was changed or signed after it, under `FormFilling` when no new signature field was
   created (signing existing fields is permitted; creating one is a disallowed change unless
   `AllowNewSignatureFieldsUnderFormFillCertification` is set), and when the analysis is complete. The certification
   level is the one the certification signature signed, never one claimed by a later catalog. Without `AnalyzeChanges`,
   later revisions are not judged and `IsIntact` covers the signed revision and the signature's own binding only
   (documented on `IsIntact` and `AnalyzeChanges`).
8. Strict coverage: with `RequireWholeFileCoverage`, the signature whose covered revision is the highest of all
   signatures (found once per document, `LastCoveredRevision`) and that does not cover the whole file gets an
   `IncompleteCoverage` issue and is not intact. Earlier signatures are not affected, because a signature followed by a
   second signature or a document timestamp is the normal workflow; nothing is thrown, and the change analysis still
   ran.
9. Intact: valid byte range, binding to the covered revision, matching contents, valid digest and signature, a valid
   certificate binding, a valid timestamp when present, permitted changes, and (with `RequireWholeFileCoverage`) the
   coverage rule. A timestamp inconsistency is a warning and is not part of it.
10. Checks: `Summarize` builds the four checks. Chain: `NotChecked` without a chain policy or trusted roots, `Passed`
    or `Failed` from the chain validation (`Failed` also when a policy exists but no certificate could be read).
    Revocation: the chain's `Revocation` (`NotChecked` without a chain). Timestamp: `NotChecked` without a timestamp;
    `Failed` when the token is not valid, its time is inconsistent, or its authority chain is not valid; `Inconclusive`
    when it is valid and consistent but the authority chain was not judged or was accepted only with unknown
    revocation; otherwise `Passed`. Coverage: `Passed` when the signature covers the whole file, otherwise `Failed`.
    Messages are text for people; applications act on `Kind` and `Result`.

The binding closes the signature duplication attack: an unsigned later revision that adds a field whose value copies
another signature's `/ByteRange` and `/Contents` with its own `/Reason`, `/Name`, and `/M` fails because that
dictionary is not in the covered revision and the gap lies in another object; a field that points at the genuine
dictionary fails because the field did not hold it in the covered revision; and an update that rewrites the genuine
dictionary's entries fails because the dictionary was redefined after the covered revision, while the entries shown
remain the signed ones.

**Certification as signed.** The document's certification signature is searched once per document (`Certification`)
among the verified fields. A field's signature qualifies only when all of these hold in the document as of the revision
its byte range covers:

- The catalog's `/Perms /DocMDP` refers to the field's value identity (`SignatureFieldReader.GetDocMdpId`).
- The dictionary in force there is not a document timestamp and declares a DocMDP transform with a valid level
  (`SignatureFieldReader.GetDeclaredCertificationLevel`: `/P` 1, 2, or 3, or absent for 2).
- The field of the same name holds it.
- No other signature field holds a signature: it is the first signed field (ISO 32000-2 §12.8.2.2).

If several qualify in a malformed file, the one covering the earliest revision is chosen. Its level is applied to the
later changes of every signature. A signature is reported as `Certification`, with `CertificationLevel`, only when it is
this signature and its field.

A signature that the latest catalog or its covered revision's catalog names in `/Perms /DocMDP` but that does not
qualify is reported as an approval, with no level and an `InvalidCertification` issue. Examples are an approval
signature named by permissions an unsigned later revision added, a signature that is not the first, and a signed
dictionary without a valid DocMDP transform. The issue does not by itself make the signature not intact, because what
the signer signed is unchanged. With `AnalyzeChanges`, the update that added or changed the permissions is another
change (RevisionChangeAnalyzer) and makes the earlier signatures not intact. A legitimate certification whose
permissions a later revision removed or redirected stays the certification at its signed level, and that later
revision is reported as a change that is not permitted.

**Verify(stream, options)**: reads the stream to its end, at most `MaxInputSize` bytes (a longer stream is refused with
a `PdfFormatException`, before reading when the stream tells its length, otherwise after at most one byte more than the
limit was read), and verifies the bytes.

**Effective chain policy** (`VerificationChainPolicy.Create`, once per `Verify`). `PdfVerificationOptions.Validate()`
first refuses `ChainPolicy` together with `TrustedRoots`, `IntermediateCertificates` without `TrustedRoots`, and
`RevocationMode` without either (`ArgumentException`: a security setting must not be ignored silently). Then:

- **Neither option**: no chain is evaluated and there is no network use.
- **`ChainPolicy` only**: a clone, used as given (a default `X509ChainPolicy` is online with downloads enabled); the
  effective mode is read from it, and the network use is whatever the policy allows.
- **`ChainPolicy` and `RevocationMode`**: the clone with the mode replaced and, for `None` and `Offline`,
  `DisableCertificateDownloads = true`; no network use unless `Online`.
- **`TrustedRoots`** (with `IntermediateCertificates` and `RevocationMode`): a policy built here with `CustomRootTrust`,
  only those roots, the intermediates in the extra store, `ExcludeRoot`, the mode (none by default), and
  `DisableCertificateDownloads` unless `Online`; no network use unless `Online`.

`TimestampChainPolicy` is cloned and used as given, except that, whenever the signer policy is locked (`TrustedRoots`,
or `ChainPolicy` with an explicit `RevocationMode`), the same effective mode and, for `None` and `Offline`,
`DisableCertificateDownloads = true` are applied to the clone as well (`ApplyMode`), so a default (online) timestamp
policy cannot reach the network; its trust anchors and verification time stay the caller's, and a timestamp policy next
to a `ChainPolicy` without an explicit mode is used entirely as given (the same rule as the chain policy itself).
Otherwise the authority's chain uses the signer policy (roots, intermediates, mode, and lock included) at the time
the token certifies. The platform retrieves certificates (authority information access) only when downloads are enabled,
and CRLs and OCSP responses only in the online mode, so with the locks above verification, for signer and
time-stamping authority chains alike, never touches the network.
`PdfRevocationMode.Offline` means only revocation data the platform already holds (its per-address CRL cache; its
content depends on the machine); the revocation data embedded in the PDF (the `/DSS` dictionary or CMS revocation
attributes) is not read, which is a design decision of this version: the platform chain engine cannot be given CRL or
OCSP data, so using embedded data needs a CRL/OCSP parser and evaluator and a `/DSS` reader (the long-term validation
work listed as out of scope in the system design), and is added later as a new mode.

**Chain evaluation** (`VerificationChainPolicy.Evaluate`, also behind the internal `ValidateChain`): builds an
`X509Chain` with a clone of the policy whose extra store holds the embedded certificates, and returns copies of the
elements with the status; trust is never added. `verificationTime` (null keeps the policy's own) replaces the clone's
verification time, and `applicationPolicy` is added to the clone only when the caller's policy names none of its own.
Unknown revocation fails closed: when `Build` is false, the chain is not valid; a chain with a revoked certificate is
never valid; only with `AcceptUnknownRevocation`, and only when the combined status flags are a subset of
`RevocationStatusUnknown | OfflineRevocation` (computed from `ChainStatus`, not by adding `Ignore*` flags, so the
unknown stays visible), is the chain valid, still with `Revocation` inconclusive and the statuses kept. `Revocation` is
`NotChecked` for the mode none, `Failed` for a revoked certificate, `Passed` for a built chain, and `Inconclusive`
otherwise (including a chain that did not build, and one that the caller's own flags let pass with unknown revocation
ignored). The same evaluation, including the fail-closed rule and `AcceptUnknownRevocation`, applies to the
time-stamping authority's chain. **Decision: a chain policy's own `Ignore*RevocationUnknown` flags are honored.** They
are an explicit opt-in of the caller, expressed on a policy the caller controls, so PdfKit neither clears them nor
treats them as `AcceptUnknownRevocation`; the chain is then valid without the option, `Revocation` is `Inconclusive`
(never `Passed`), and the behavior is documented on `PdfVerificationOptions` and in the user guide and pinned by a
test. The alternative (clearing the flags whenever `RevocationMode` is set) was rejected because it would silently
change a policy the caller wrote. A time-stamping
authority's chain is built for id-kp-timeStamping, and at the time the token certifies (the token's `genTime`) unless
the caller gave `TimestampChainPolicy`, which is used as given including its verification time; the policy precedence is
`TimestampChainPolicy`, then the signer policy at the token's time. The authority certificate itself must carry the
critical time-stamping extended key usage, which the token decoder enforces before the verifier sees the token.

**Timestamp consistency.** For a signature timestamp the claim is the later of `/M` and the CMS signing-time
attribute; `IsTimeConsistent` is `genTime >= claim - MaxTimestampClockSkew`, null for a document timestamp, a token that
does not decode, and a signature that claims no time. An inconsistency adds an `InconsistentTimestamp` warning and
turns the timestamp check to `Failed`, but does not change `IsIntact` (behavior-preserving). A timestamp in the future
of the verifier is not judged: verification has no trusted clock.

### Error Handling

Problems of a signature (`PdfException`, `CryptographicException`, `AsnContentException`, or
`InvalidOperationException` while reading it) become a malformed-signature issue; every check failure is an issue of
its kind. Only invalid options (`ArgumentException`, including the trust option combinations above), a null or
unreadable stream, a stream longer than `MaxInputSize`
or an unreadable document (`PdfFormatException`), a wrong password (`PdfPasswordException`), or unsupported encryption
(`PdfUnsupportedFeatureException`) throw.

### Dependencies

- **SignatureFieldReader** — the fields, the certification claim and declared level, and the field locks.
- **SignatureByteRange** — byte range checks, digests, and signed bytes.
- **CmsSignatureReader** — the CMS checks.
- **PdfHttpTimestampClient** — the token check.
- **RevisionChangeAnalyzer** — the later revisions.
- **PdfSigningTypes** — the certification level and field lock types reported and applied.
- PdfKitCore: `PdfDocument` (open, revisions with their defined and freed objects, encryption), `PdfDate` (`/M`), and
  `PdfErrorCodes`.
- .NET `X509Chain` for chain validation.

### Callers

- Applications (for example ReviewCenter's attestation check) and the system tests.
