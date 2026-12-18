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
`PdfChainValidation.cs`, and `PdfSignatureIssue.cs`.

### Data Model

`PdfVerificationOptions` (public sealed record, init-only): `Password`, `ChainPolicy` (null for no trust evaluation),
`TimestampChainPolicy` (null for `ChainPolicy`), `AnalyzeChanges` (true),
`AllowNewSignatureFieldsUnderFormFillCertification` (false), `MaxInputSize` (1 073 741 824, at least 1024; the most
bytes `Verify(Stream)` reads), `MaxSignatureContentsSize` (1 048 576, at least 1024),
`MaxRevisionsAnalyzed` (100), `MaxChangedObjects` (10 000), and `MaxSignatures` (1000).

`PdfSignatureVerification`: `Signatures`, `RevisionCount`, `IsEncrypted`, `IsComplete`, `Issues`, and `AreAllIntact`
(complete, at least one signature, and every signature intact). `IsComplete` is false when the field tree was read in
part, the form or permissions could not be read, or more signatures exist than `MaxSignatures`.
`PdfSignatureInfo`: `FieldName`, `Kind` (`Approval`, `Certification`, `DocumentTimestamp`), `Filter`, `SubFilter`,
`Name`, `Reason`, `Location`, `ContactInfo`, `SigningTime` (`/M`), `CmsSigningTime`, `SignerCertificate`,
`Certificates`, `DigestAlgorithmOid`, `SignatureAlgorithmOid`, `ByteRange` (the covered ranges as an
`IReadOnlyList<PdfByteRange>` of two entries, offset and length, empty when the `/ByteRange` is not usable),
`IsByteRangeValid`,
`CoveredRevisionIndex`, `CoversWholeFile`, `IsDigestValid`, `IsSignatureValid`, `IsSigningCertificateBound`,
`Timestamp`, `Chain`, `CertificationLevel`, `FieldLock`, `LaterRevisions`, `Modifications`, `AreChangesPermitted`,
`Issues`, `IsIntact`, and `IsTrusted` (intact and chain valid). `PdfTimestampInfo`: `Time`, `Authority`, `PolicyOid`,
`IsDecoded`, `IsImprintValid`, `IsSignatureValid`, `Chain`, and `IsValid`. `PdfChainValidation`: `IsValid`, `Elements`
(independent copies), and `Status`. `PdfSignatureIssue` (record): `Kind` (`PdfSignatureIssueKind`) and `Message`.
`PdfSignatureIssueKind` lists `MalformedSignature`, `InvalidByteRange`, `ContentsMismatch`, `MalformedCms`,
`Unsupported`, `WeakAlgorithm`, `DigestMismatch`, `InvalidSignature`, `SigningCertificateNotBound`, `InvalidTimestamp`,
`UntrustedCertificate`, `DisallowedChanges`, `ChangeAnalysisIncomplete`, `SignatureNotCovered`, and
`InvalidCertification` (appended last, so the earlier values are unchanged).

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
   timestamp is checked over the signature value; with `ChainPolicy` the signer chain is validated.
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
8. Intact: valid byte range, binding to the covered revision, matching contents, valid digest and signature, a valid
   certificate binding, a valid timestamp when present, and permitted changes.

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

**ValidateChain(certificate, extra, policy, verificationTime, applicationPolicy)**: builds an `X509Chain` with a clone
of the caller's policy whose extra store holds the embedded certificates, and returns copies of the elements with the
status; trust is never added. `verificationTime` (null keeps the policy's own) replaces the clone's verification time,
and `applicationPolicy` is added to the clone only when the caller's policy names none of its own. A time-stamping
authority's chain is built for id-kp-timeStamping, and at the time the token certifies (the token's `genTime`) unless
the caller gave `TimestampChainPolicy`, which is used as given including its verification time; the policy precedence is
`TimestampChainPolicy`, then `ChainPolicy` at the token's time. The authority certificate itself must carry the critical
time-stamping extended key usage, which the token decoder enforces before the verifier sees the token.

### Error Handling

Problems of a signature (`PdfException`, `CryptographicException`, `AsnContentException`, or
`InvalidOperationException` while reading it) become a malformed-signature issue; every check failure is an issue of
its kind. Only invalid options (`ArgumentException`), a null or unreadable stream, a stream longer than `MaxInputSize`
or an unreadable document (`PdfFormatException`), a wrong password (`PdfPasswordException`), or unsupported encryption
(`PdfUnsupportedFeatureException`) throw.

### Dependencies

- **SignatureFieldReader** — the fields, the certification claim and declared level, and the field locks.
- **SignatureByteRange** — byte range checks, digests, and signed bytes.
- **CmsSignatureReader** — the CMS checks.
- **PdfHttpTimestampClient** — the token check.
- **RevisionChangeAnalyzer** — the later revisions.
- **PdfSigningTypes** — the certification level and field lock types reported and applied.
- PdfKitCore: `PdfDocument` (open, revisions with their defined and freed objects, encryption) and `PdfDate` (`/M`).
- .NET `X509Chain` for chain validation.

### Callers

- Applications (for example ReviewCenter's attestation check) and the system tests.
