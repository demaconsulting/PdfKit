## PdfSignatureVerifier

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `PdfSignatureVerifier` unit is the public verification facade: it finds every signature and document timestamp of a
document and reports, for each, its descriptive entries, certificates, byte range, covered revision, digest and
signature validity, certificate binding, timestamp, trust under the caller's chain policy, and the changes made after
it with the verdict of the certification level and field lock. It owns the verification options and result model.

Source files: `src/DemaConsulting.PdfKit.Signing/PdfSignatureVerifier.cs`, `PdfVerificationOptions.cs`,
`PdfSignatureVerification.cs`, `PdfSignatureInfo.cs`, `PdfSignatureKind.cs`, `PdfTimestampInfo.cs`,
`PdfChainValidation.cs`, and `PdfSignatureIssue.cs`.

### Data Model

`PdfVerificationOptions` (public sealed class, init-only): `Password`, `ChainPolicy` (null for no trust evaluation),
`TimestampChainPolicy` (null for `ChainPolicy`), `AnalyzeChanges` (true), `MaxSignatureContentsSize` (1 048 576, at
least 1024), `MaxRevisionsAnalyzed` (100), `MaxChangedObjects` (10 000), and `MaxSignatures` (1000).

`PdfSignatureVerification`: `Signatures`, `RevisionCount`, `IsEncrypted`, `Issues`, and `AreAllIntact`.
`PdfSignatureInfo`: `FieldName`, `Kind` (`Approval`, `Certification`, `DocumentTimestamp`), `Filter`, `SubFilter`,
`Name`, `Reason`, `Location`, `ContactInfo`, `SigningTime` (`/M`), `CmsSigningTime`, `SignerCertificate`,
`Certificates`, `DigestAlgorithmOid`, `SignatureAlgorithmOid`, `ByteRange`, `IsByteRangeValid`,
`CoveredRevisionIndex`, `CoversWholeFile`, `IsDigestValid`, `IsSignatureValid`, `IsSigningCertificateBound`,
`Timestamp`, `Chain`, `CertificationLevel`, `FieldLock`, `LaterRevisions`, `Modifications`, `AreChangesPermitted`,
`Issues`, `IsIntact`, and `IsTrusted` (intact and chain valid). `PdfTimestampInfo`: `Time`, `Authority`, `PolicyOid`,
`IsDecoded`, `IsImprintValid`, `IsSignatureValid`, `Chain`, and `IsValid`. `PdfChainValidation`: `IsValid`, `Elements`
(independent copies), and `Status`. `PdfSignatureIssue` (record): `Kind` (`PdfSignatureIssueKind`) and `Message`.

### Key Methods

**Verify(pdf, options)**: validates the options and opens the document with the password (format and password errors
propagate). Reads the fields (a truncated or unreadable tree is a document issue) and the certification signature and
level, and verifies each signature field whose value exists, up to `MaxSignatures`, through a context that shares the
revision analysis. Per signature:

1. A value that is not a readable dictionary is a malformed signature.
2. Kind: a document timestamp for `/ETSI.RFC3161` or `/Type /DocTimeStamp`; the certification signature when the value
   is the catalog's DocMDP signature; otherwise an approval.
3. Check the byte range against the raw file (SignatureByteRange) and, for a direct `/Contents`, that it equals the gap
   bytes followed only by zeros (an indirect `/Contents` may have been decrypted, so the raw gap is authoritative).
4. Approval and certification: only `adbe.pkcs7.detached` and `ETSI.CAdES.detached` are supported; the CMS is read and
   checked (CmsSignatureReader); a PAdES signature must bind its certificate; SHA-1 is reported weak; a signature
   timestamp is checked over the signature value; with `ChainPolicy` the signer chain is validated.
5. Document timestamp: only `ETSI.RFC3161`; the token is checked over the digest of the covered bytes with its own hash
   algorithm; the authority is the signer certificate.
6. With `AnalyzeChanges` and a covered revision, the later revisions are analyzed (RevisionChangeAnalyzer). The changes
   are permitted when their level is at most document security for `NoChanges`, form filling for `FormFilling`, and
   annotations otherwise (also without certification), when no field the signature locks was changed or signed, and
   when the analysis is complete.
7. Intact: valid byte range, matching contents, valid digest and signature, a valid binding, a valid timestamp when
   present, and permitted changes.

**Verify(stream, options)**: reads the stream to its end and verifies the bytes.

**ValidateChain(certificate, extra, policy)**: builds an `X509Chain` with a clone of the caller's policy whose extra
store holds the embedded certificates, and returns copies of the elements with the status; trust is never added.

### Error Handling

Problems of a signature (`PdfException`, `CryptographicException`, `AsnContentException`, or
`InvalidOperationException` while reading it) become a malformed-signature issue; every check failure is an issue of
its kind. Only invalid options (`ArgumentException`), a null or unreadable stream, an unreadable document
(`PdfFormatException`), a wrong password (`PdfPasswordException`), or unsupported encryption
(`PdfUnsupportedFeatureException`) throw.

### Dependencies

- **SignatureFieldReader** — the fields, the certification, and the field locks.
- **SignatureByteRange** — byte range checks, digests, and signed bytes.
- **CmsSignatureReader** — the CMS checks.
- **PdfHttpTimestampClient** — the token check.
- **RevisionChangeAnalyzer** — the later revisions.
- PdfKitCore: `PdfDocument` (open, revisions, encryption) and `PdfDate` (`/M`).
- .NET `X509Chain` for chain validation.

### Callers

- Applications (for example ReviewCenter's attestation check) and the system tests.
