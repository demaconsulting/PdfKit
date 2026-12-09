## PdfDocumentSigner

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `PdfDocumentSigner` unit is the public signing facade: it signs a document, or adds a document timestamp, by one
incremental update whose `/Contents` is filled after the update is saved, so the signed bytes and every earlier
signature stay intact. It owns the signing options, the result, the field lock and certification types, and the
signing exception.

Source files: `src/DemaConsulting.PdfKit.Signing/PdfDocumentSigner.cs`, `PdfSignatureOptions.cs`,
`PdfDocumentTimestampOptions.cs`, `PdfSubFilter.cs`, `PdfCertificationLevel.cs`, `PdfFieldLock.cs`,
`PdfFieldLockAction.cs`, `PdfSigningResult.cs`, and `PdfSigningException.cs`.

### Data Model

`PdfSignatureOptions` (public sealed class, init-only): `FieldName`, `PageIndex` (0), `Appearance` (null for
invisible), `SubFilter` (`CadesDetached`), `DigestAlgorithm` (`Sha256`), `SignerName` (default the certificate's simple
name), `Reason`, `Location`, `ContactInfo`, `SigningTime` (default now), `Certification`, `FieldLock`,
`TimestampClient`, and `ContentsSize` (null to estimate; 1024 to 4 194 304 when set). `PdfDocumentTimestampOptions`:
`FieldName`, `DigestAlgorithm`, and `ContentsSize`.

`PdfSubFilter`: `CadesDetached` (`/ETSI.CAdES.detached`) and `Pkcs7Detached` (`/adbe.pkcs7.detached`).
`PdfCertificationLevel`: `NoChanges` (1), `FormFilling` (2), `FormFillingAndAnnotations` (3). `PdfFieldLock`:
`Action` (`All`, `Include`, `Exclude`) and `Fields`, with `Locks(name)` (a listed field or any descendant).

`PdfSigningResult` (public sealed class, immutable): `FieldName`, `ByteRange`, `ContentsSize`, `SignatureSize`,
`Length`, `SigningTime`, and `TimestampTime`. `PdfSigningException` derives from `PdfException`.

### Key Methods

**SignAsync(document, output, signer, options, cancellationToken)** and **SignAsync(pdf, signer, options,
cancellationToken)**: validate the arguments and options, then take a snapshot of the file to sign (an encrypted
document is refused, a repaired one too, a created document is saved in full, an opened one incrementally so its
pending edits become their own revision and the document object is not changed). Then:

1. Open the snapshot; read the fields and the certification; refuse a new signature under `NoChanges` and a
   certification when a signature or certification exists.
2. Resolve the field (SignatureFieldBuilder); a visible signature needs an area.
3. Add the signature dictionary `/Type /Sig /Filter /Adobe.PPKLite /SubFilter /M /Name` plus the reason, location, and
   contact information, the DocMDP and FieldMDP references (the requested lock, or the field's own), the appearance
   (SignatureAppearanceBuilder), and the field.
4. Add the placeholders, save incrementally to memory with them tracked, patch the byte range, and digest the covered
   bytes (SignatureByteRange).
5. Build the CMS (CmsSignatureBuilder) with the signing time as attribute only for `Pkcs7Detached`; failures of the
   signer or authority other than cancellation are wrapped in `PdfSigningException`.
6. When the CMS fits, write it and return; otherwise, with an estimated reservation, rebuild once from step 1 with the
   measured size plus a margin (calling the signer and authority again); with an explicit reservation, or after the
   retry, throw naming the size needed.
7. Write the finished file to the output.

The reservation is the CMS estimate plus 10 percent, plus 512 bytes, rounded up to 1 KiB, between 1 KiB and 4 MiB.
The signing time is truncated to whole seconds (the resolution of a PDF date).

**AddDocumentTimestampAsync**: the same flow with `/Type /DocTimeStamp /Filter /Adobe.PPKLite /SubFilter
/ETSI.RFC3161`, an invisible field named `TimestampN` without an appearance (ISO 32000-2 recommends none, and
validators then classify the update as long-term validation data), the token of the time-stamping authority as the
contents after it is checked (decoded, imprint equal to the digest of the covered bytes, signature valid), and the
client's estimate as the reservation.

### Error Handling

`ArgumentNullException`, `ArgumentException`, and `ArgumentOutOfRangeException` for invalid arguments and options
(before any key operation); `PdfUnsupportedFeatureException` for encrypted documents; `InvalidOperationException` for
repaired documents; `PdfSigningException` for permissions, unusable fields, appearance text, insufficient space, and
failures of the signer or authority (with the inner exception); `OperationCanceledException` on cancellation. Nothing
is written to the output unless signing succeeds.

### Dependencies

- **PdfCertificateSigner** — the `IPdfSigner` contract and digest algorithms.
- **CmsSignatureBuilder** — the CMS and its size estimate.
- **PdfHttpTimestampClient** — the `IPdfTimestampClient` contract and the token check.
- **SignatureByteRange** — placeholders, patching, and digests.
- **SignatureFieldReader** — fields and permissions.
- **SignatureFieldBuilder** — the field, certification, and lock structures.
- **SignatureAppearanceBuilder** — the appearance.
- PdfKitCore: `PdfDocument` (open, revisions, save), `PdfSaveOptions`, `PdfSaveResult`, `PdfDictionary`, `PdfString`,
  `PdfDate`, and `PdfException`.

### Callers

- Applications (for example ReviewCenter's attestation signing) and the system tests.
