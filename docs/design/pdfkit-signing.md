# System Design

This document provides the system-level design for PdfKitSigning, the `DemaConsulting.PdfKit.Signing` library.

![PdfKitSigning Structure](PdfKitSigningView.svg)

## Architecture

PdfKitSigning is the digital signature library of PdfKit. It signs PDF documents by incremental update, so the signed
bytes and every earlier signature stay intact, and verifies the signatures and timestamps of a document. It serves
regulated record workflows such as ReviewCenter's 21 CFR Part 11 attestations, in which several signers sign the same
record in sequence with local certificates or keys held in Azure Key Vault or hardware tokens. The system is built on
the public API of PdfKitCore and the System.Security.Cryptography.Pkcs runtime OTS item, and consists of twelve units,
all directly under the system:

- **PdfSigningTypes**: the public types shared by the other units: the signing exception, the certification levels,
  and the field lock
- **PdfCertificateSigner**: the `IPdfSigner` contract of the key operation and the signer for certificates whose
  private key the process can use (RSA PKCS #1 v1.5 and PSS, ECDSA P-256, P-384, and P-521)
- **CmsSignatureBuilder**: builds the detached CMS SignedData around a signature value awaited from the signer, with the
  PAdES signed attributes and an optional signature timestamp
- **CmsSignatureReader**: decodes and checks the CMS of an untrusted signature
- **PdfHttpTimestampClient**: the `IPdfTimestampClient` contract, the RFC 3161 HTTP client, and the token check
- **SignatureByteRange**: the `/ByteRange` and `/Contents` placeholders, their patching, digests, and checks
- **SignatureFieldReader**: the bounded field walk and the reading of certification and field locks
- **SignatureFieldBuilder**: the signature field and widget, the interactive form, and the permission transforms
- **SignatureAppearanceBuilder**: the appearance of signature widgets, including the 21 CFR 11.50 manifestation
- **RevisionChangeAnalyzer**: what the revisions after a signature changed, and how the changes are classified
- **PdfSignatureVerifier**: the public verification facade and result model
- **PdfDocumentSigner**: the public signing facade with its options and result

Signing and verification are two flows through the units:

```mermaid
flowchart TD
    subgraph Signing
        S1[PdfDocumentSigner] --> S2[SignatureFieldReader: fields and permissions]
        S2 --> S3[SignatureFieldBuilder: field, widget, DocMDP and FieldMDP]
        S3 --> S4[SignatureAppearanceBuilder: appearance form]
        S4 --> S5[PdfKitCore incremental save with tracked placeholders]
        S5 --> S6[SignatureByteRange: patch byte range, digest]
        S6 --> S7[CmsSignatureBuilder: await IPdfSigner, optional timestamp]
        S7 --> S8[SignatureByteRange: write contents]
    end
    subgraph Verification
        V1[PdfSignatureVerifier] --> V2[SignatureFieldReader: signed fields]
        V2 --> V3[SignatureByteRange: check against raw file]
        V3 --> V3B[Binding: dictionary and field as in the covered revision]
        V3B --> V4[CmsSignatureReader or timestamp token check]
        V4 --> V5[RevisionChangeAnalyzer: later revisions]
        V5 --> V6[PdfSignatureVerification]
    end
```

## External Interfaces

The system exposes the following public API to external consumers (namespace `DemaConsulting.PdfKit.Signing`):

- **Signing**: `PdfDocumentSigner.SignAsync(PdfDocument, Stream, IPdfSigner, PdfSignatureOptions?, CancellationToken)`,
  `SignAsync(ReadOnlyMemory<byte>, IPdfSigner, ...)`, and `AddDocumentTimestampAsync` with the same two input forms
- **Signers**: `IPdfSigner` (`Certificate`, `CertificateChain`, `SignatureAlgorithm`, `SignHashAsync`),
  `PdfCertificateSigner`, `PdfSignatureAlgorithm` (`RsaPkcs1`, `RsaPss`, `Ecdsa`), and `PdfDigestAlgorithm`
  (`Sha256`, `Sha384`, `Sha512`)
- **Timestamps**: `IPdfTimestampClient` (`EstimatedTokenSize`, `GetTimestampTokenAsync`) and `PdfHttpTimestampClient`
  (`ServiceUri`, `EstimatedTokenSize`, `MaxResponseSize`, `PolicyOid`, `RequestTimeout`, `MaxRetries`, `RetryDelay`)
- **Signing options and results**: `PdfSignatureOptions`, `PdfDocumentTimestampOptions`, `PdfSubFilter`,
  `PdfCertificationLevel`, `PdfFieldLock`, `PdfFieldLockAction`, `PdfSignatureAppearance`,
  `PdfSignatureAppearanceContext`, `PdfSigningResult`, `PdfSigningException`, `PdfTimestampException`, and
  `PdfTimestampFailureKind`
- **Verification**: `PdfSignatureVerifier.Verify(ReadOnlyMemory<byte>, PdfVerificationOptions?)` and `Verify(Stream,
  ...)`, `PdfVerificationOptions`, `PdfSignatureVerification`, `PdfSignatureInfo`, `PdfSignatureKind`,
  `PdfTimestampInfo`, `PdfChainValidation`, `PdfRevocationMode`, `PdfCheckResult`, `PdfVerificationCheck`,
  `PdfVerificationCheckKind`, `PdfRevisionChanges`, `PdfModificationLevel`, `PdfSignatureIssue`, and
  `PdfSignatureIssueKind`

| Interface | Direction | Format | Constraints |
| --- | --- | --- | --- |
| `PdfDocumentSigner` | Inbound | Document or bytes, signer, options | Not encrypted or repaired |
| `IPdfSigner.SignHashAsync` | Outbound | A digest of the DER signed attributes | RSA or ECDSA (P1363 or DER) value |
| `IPdfTimestampClient` | Outbound | A digest (message imprint) | A DER RFC 3161 TimeStampToken |
| HTTP RFC 3161 | Outbound | `application/timestamp-query` POST | Caller's `HttpClient`; bounded; one request |
| Signed PDF | Outbound | Original bytes plus one update | ISO 32000-2 §12.8, ETSI EN 319 142-1 |
| `PdfSignatureVerifier` | Inbound | PDF bytes or a stream, options | Untrusted; bounded; offline by default |
| Results | Outbound | Immutable result models | Thread-safe to read |
| Exceptions | Outbound | Signing and timestamp exceptions, argument exceptions | Documented per member |

The signature dictionary is `/Type /Sig /Filter /Adobe.PPKLite /SubFilter /ETSI.CAdES.detached` (or
`/adbe.pkcs7.detached`) with `/ByteRange`, `/Contents`, `/M`, `/Name`, and optional `/Reason`, `/Location`,
`/ContactInfo`, and `/Reference`; a document timestamp is `/Type /DocTimeStamp /SubFilter /ETSI.RFC3161`.

## Dependencies

PdfKitSigning uses the public API of the PdfKitCore system of this repository (documents, revisions with the objects
each defines, incremental saves with tracked value positions, the object model, form XObjects, the content builder,
fonts, and dates), through a project reference that becomes a NuGet dependency on `DemaConsulting.PdfKit.Core` of the
same version. PdfKitCore is a sibling system, not an OTS item or a Shared Package; each unit's design names the
PdfKitCore units it uses, and the SysML2 model shows them as dependencies, never as parts.

PdfKitSigning has one runtime OTS item, **CryptographyPkcs** (System.Security.Cryptography.Pkcs), used by the
CmsSignatureBuilder, CmsSignatureReader, and PdfHttpTimestampClient units for CMS decoding and checking and RFC 3161
requests and tokens (see *CryptographyPkcs* in *OTS Integration Design*). It has no Shared Packages. Its other package
references (analyzers, SourceLink, SBOM generation, and API documentation) are private build-time assets. The ASN.1
writer and the X.509 and hash APIs are part of the .NET Base Class Library.

The design was informed by ReviewCenter's hand-written attestation signer (same owner, MIT), whose behavior it
replaces; no code of other PDF signing libraries was copied.

## Risk Control Measures

N/A - PdfKitSigning is a general-purpose library with no safety-critical behavior requiring segregation for risk control
(IEC 62304 §5.3.3). Its security-relevant behavior is designed in: signed bytes are never rewritten; every signature
value and timestamp token is checked before it is embedded; verification treats documents as hostile (bounded work,
issues instead of exceptions); and trust is only decided under the caller's chain policy. These are design measures
within the library, not segregated items.

## Data Flow

**Signing (`PdfDocumentSigner`):**

1. **Input**: a document (saved as is: incrementally when opened, in full when created) or PDF bytes, a signer, options
2. **Checks**: encryption and repair refused; certification and field rules from the existing signatures
3. **Update**: signature dictionary, permissions, appearance, and field added to a fresh document object
4. **Save**: incremental save to memory with the `/Contents` and `/ByteRange` placeholders tracked
5. **Patch**: byte range written around the `/Contents` string; covered bytes digested
6. **Sign**: CMS built around the awaited signature value (and timestamp token), or the document timestamp token checked
7. **Fill**: the value written into the placeholder, or the update rebuilt once with more space
8. **Output**: the complete file written to the output, and a `PdfSigningResult`

**Verification (`PdfSignatureVerifier`):**

1. **Input**: PDF bytes (with a password when encrypted) and options
2. **Fields**: the signed signature fields, and the certification signature and level as the first signature signed
   them (not as the latest catalog claims)
3. **Byte range**: checked against the raw file; contents taken from the gap and compared with a direct `/Contents`
4. **Binding**: the signature dictionary must be in force in the covered revision and never rewritten later, the gap
   must lie inside that dictionary's own object, and the field must hold it in the covered revision; the descriptive
   entries are read from that revision
5. **Cryptography**: CMS digest, signature, binding, and signature timestamp; or the document timestamp token
6. **Trust**: chains under the caller's policies, when given
7. **Changes**: the revisions after the covered one analyzed and judged against the certification and field lock
8. **Output**: a `PdfSignatureVerification` with one `PdfSignatureInfo` per signature

## Design Constraints

- **Integrity**: Original bytes are never changed; a signature covers exactly one revision except its value
- **Robustness**: Untrusted input must never hang, exhaust memory, or raise undocumented exceptions
- **No implicit trust**: Certificates are trusted only under the caller's chain policy
- **Asynchronous operation**: Key operations and timestamp requests are awaited, never blocked on
- **Compliance**: All functionality must be traceable to requirements
- **Quality**: Zero warnings, full test coverage, complete documentation
- **Portability**: Compatible across supported .NET platforms

### Design Decisions

- **Hand-built CMS.** `CmsSigner` calls the private key synchronously; a remote signer would have to block on
  asynchronous work. The SignedData is therefore written with `AsnWriter` around an awaited value, checked with the
  certificate's public key, and decoded with `SignedCms` as a self-check (see *CmsSignatureBuilder*).
- **PAdES by default.** `ETSI.CAdES.detached` with signing-certificate-v2 binds the signer certificate, is the baseline
  of ETSI EN 319 142-1, and is the path to long-term validation; PAdES forbids the CMS signing-time attribute, so the
  time is in `/M` (proved by a signature timestamp for B-T). `adbe.pkcs7.detached` remains available.
- **Placeholder sizing.** The reservation is estimated from the certificates, key, and timestamp reservation, with a
  margin; when the result is larger, the update is built once more (the signer and authority are called again), because
  the signed digest depends on the reservation.
- **No changes to the caller's document.** An opened document is saved incrementally first (pending edits become their
  own revision) and a created one in full; signing works on a fresh document opened from those bytes.
- **Verification from raw bytes.** The signature contents are read from the byte range gap, so encrypted documents
  verify even where the parser decrypted an indirect `/Contents`.
- **Signature bound to its signed revision.** A valid byte range and CMS prove only that some bytes were signed; they
  do not prove that the dictionary claiming them is the one that was signed. The verifier therefore requires the
  signature dictionary to be in force in the covered revision and unchanged since (from the cross-reference entries of
  each revision), the byte range gap to lie inside that dictionary's own written object, and the field to hold the
  dictionary in the covered revision, and it reads every descriptive entry from that revision. This defeats the
  signature duplication and attribute spoofing attacks (a later unsigned field copying a genuine signature with its own
  reason, name, or time, or a later rewrite of the genuine dictionary) independently of `AnalyzeChanges`; the change
  analyzer also counts such a copy as another change rather than a signature.
- **Certification bound to its signed revision.** The catalog's `/Perms /DocMDP` names the certification signature,
  but the latest catalog is part of no signature when an unsigned revision changed it. Reading the kind from it would
  let such a revision turn an approval into a certification, changing the meaning of a signature that 21 CFR Part 11
  records. A signature is therefore the certification signature, and its level is what later changes are judged by,
  only when the catalog of the revision it covers names it, its dictionary as of that revision declares a DocMDP
  transform with a valid `/P`, and no other field held a signature in that revision (ISO 32000-2 §12.8.2.2: the
  first signed field). A signature the document names without meeting these conditions is reported as an approval
  with an `InvalidCertification` issue. The change analyzer treats permissions added by anything but the first
  certification's own revision, and any later change to or removal of the permissions, as another change. A
  certification whose permissions were later removed stays a certification, and the removal is reported as a change
  that is not permitted.
- **Shared types in their own unit.** The exceptions, certification level, and field lock are used by most units; they
  form the PdfSigningTypes unit below the facades so that no unit depends on the signing facade for them.
- **Offline trust and revocation that fails closed.** A chain policy made with the defaults of `X509ChainPolicy` is
  online: it checks revocation over the network and downloads missing certificates, so "trust this root" silently
  reached the network. `PdfVerificationOptions.TrustedRoots` (with intermediates and a `PdfRevocationMode`) makes the
  verifier build a network-locked policy itself (custom root trust, downloads disabled unless online), and an explicit
  `RevocationMode` does the same for a caller's policy and for a caller's timestamp chain policy (the network lock
  covers the chains of time-stamping authorities too); only `Online` can cause traffic. Revocation that cannot be
  determined is a failure (the chain is not valid, revocation is inconclusive) unless the caller sets
  `AcceptUnknownRevocation`, which applies only when that is the chain's sole problem, keeps the unknown visible, and
  never overrides a revocation. A caller's own `Ignore*RevocationUnknown` flags on a chain policy are honored (an
  explicit opt-in on a policy the caller controls) and reported as inconclusive. `Offline` means the platform's own
  cache, not the PDF's embedded revocation data: the platform chain engine cannot be given CRL or OCSP data, so using
  embedded data needs a parser and an evaluator and is the long-term validation work. The default of a chain policy
  given alone is unchanged (it may reach the network and the result reports that), because changing it would break
  callers; hardening it is left for a breaking release. A loopback listener that counts connections proves the absence
  of requests, with an online positive control, because the proof must be able to fail.
- **One failure type for the authority.** `PdfSigningException` already was the base of seal failures; the missing part
  was to tell an authority failure from a signer failure and from the caller's cancellation, and to say whether a retry
  is worthwhile. `PdfTimestampException` derives from it (so every existing handler keeps working) and carries the kind,
  the HTTP status, and the transience. The signer converts every failure of the authority, including a timeout the
  caller did not request (which is no cancellation), while the HTTP client, used directly, keeps its shipped
  `HttpRequestException` and `OperationCanceledException`. Caller-state errors (`InvalidOperationException` for a
  repaired document, `PdfUnsupportedFeatureException` for an encrypted one, argument exceptions) keep their types.
- **Timeout and retry are opt-in.** The defaults send one request and add no traffic; retries are bounded (5), delayed
  with a doubling, capped wait, and limited to transient failures.
- **Change classification.** Each later revision is compared object by object with the previous one through
  `PdfRevision.DefinedObjects`; changes are classified by role, and added objects inherit the class of what refers to
  them (see *RevisionChangeAnalyzer*). Without certification, changes up to annotations are permitted.
- **Certification structure.** The DocMDP reference omits the `/Data` and `/DigestMethod` entries deprecated in PDF 2.0.
  Document timestamps have no appearance, as ISO 32000-2 recommends, so validators classify them as long-term
  validation updates.

Alternatives considered: an `AsymmetricAlgorithm` adapter around remote keys for `CmsSigner` was rejected because it
forces synchronous waiting; a fixed 32 KiB reservation (ReviewCenter's former signer) wastes space and still fails for
large chains or tokens; parsing the cross-reference sections again in the Signing library was rejected in favor of the
small PdfKitCore addition of the objects each revision defines.

**Out of scope (future):** long-term validation (the document security store with certificates, CRLs, and OCSP
responses, and PAdES B-LT and B-LTA, including evaluating revocation data embedded in the PDF, which would add a value
to `PdfRevocationMode`), seed values (`/SV`), signing encrypted documents (needs encryption writing in
PdfKitCore), a deferred two-phase signing API, and `pdfkit` tool
commands for signing and verification.

**Interoperability note.** pyHanko by default rejects new visible signature fields added after a certification signature
(it documents this as stricter than Acrobat); invisible approvals, or signing fields prepared before certification, are
accepted by it. PdfKitSigning's own verifier permits new signature fields after a certification that permits form
filling.

### Limits

| Limit | Default | Effect when reached |
| --- | --- | --- |
| `PdfSignatureOptions.ContentsSize` | Estimate, one retry | `PdfSigningException` naming the size needed |
| Reservation | 1 KiB to 4 MiB | Options refused, or the signature fails |
| `PdfHttpTimestampClient.MaxResponseSize` | 1 MiB | `PdfTimestampException`; never buffered past it |
| `PdfHttpTimestampClient.RequestTimeout` | None; 1 ms to 10 min | `PdfTimestampException` (timed out) |
| `PdfHttpTimestampClient.MaxRetries` | 0; at most 5 | Last failure rethrown; at most `MaxRetries + 1` requests |
| `PdfHttpTimestampClient.RetryDelay` | 1 s, doubled, at most 1 min | The wait ends when the caller cancels |
| `PdfVerificationOptions.MaxSignatureContentsSize` | 1 MiB | Invalid byte range issue |
| `PdfVerificationOptions.MaxRevisionsAnalyzed` | 100 | Truncated analysis; not intact |
| `PdfVerificationOptions.MaxChangedObjects` | 10 000 | Truncated revision; not intact |
| `PdfVerificationOptions.MaxSignatures` | 1000 | Further signatures not verified; document issue |
| Field tree (SignatureFieldReader) | 64 levels, 10 000 fields | Partial field list; document issue |
| Object scan around a gap (SignatureByteRange) | 1 MiB each way | Gap not inside its object; not intact |

Tests assert completion and the reported findings, never wall-clock time.

### Platform Support

The library targets the following frameworks, covering the supported modern .NET runtimes:

| Target Framework | Runtime / Environment |
| --- | --- |
| `net10.0` | .NET 10 LTS |
| `net11.0` | .NET 11 |

The library is supported on Windows, Linux, and macOS. Portability is achieved by restricting the implementation to Base
Class Library APIs, the public API of PdfKitCore, and the cross-platform CryptographyPkcs package; RSA-PSS and ECDSA are
provided by the platform cryptography of each operating system.

### Integration Patterns

- **NuGet Packaging**: `DemaConsulting.PdfKit.Signing`, depending on `DemaConsulting.PdfKit.Core` of the same version
  and on `System.Security.Cryptography.Pkcs`
- **Thread Safety**: The facades are stateless; options and results are immutable; a `PdfDocument` must not be used by
  another thread during a call
- **Requirements Traceability**: All features linked to passing tests
- **Review Management**: Systematic file review using ReviewMark patterns
