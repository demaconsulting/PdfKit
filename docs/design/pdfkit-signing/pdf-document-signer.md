## PdfDocumentSigner

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `PdfDocumentSigner` unit is the public signing facade: it signs a document, or adds a document timestamp, by one
incremental update whose `/Contents` is filled after the update is saved, so the signed bytes and every earlier
signature stay intact. It owns the signing options and the result; the field lock, certification level, and signing
exception types it uses belong to the PdfSigningTypes unit.

Source files: `src/DemaConsulting.PdfKit.Signing/PdfDocumentSigner.cs`, `PdfSignatureOptions.cs`,
`PdfDocumentTimestampOptions.cs`, `PdfSubFilter.cs`, and `PdfSigningResult.cs`.

### Data Model

`PdfSignatureOptions` (public sealed record, init-only): `FieldName`, `PageIndex` (0), `Appearance` (null for
invisible), `SubFilter` (`CadesDetached`), `DigestAlgorithm` (`Sha256`), `SignerName` (default the certificate's simple
name), `Reason`, `Location`, `ContactInfo`, `SigningTime` (default now), `Certification`, `FieldLock`,
`TimestampClient`, `ContentsSize` (null to estimate; 1024 to 4 194 304 when set), and
`AllowNewSignatureFieldsUnderFormFillCertification` (false). `PdfDocumentTimestampOptions` (public sealed record):
`FieldName`, `DigestAlgorithm`, and `ContentsSize`.

`PdfSubFilter`: `CadesDetached` (`/ETSI.CAdES.detached`) and `Pkcs7Detached` (`/adbe.pkcs7.detached`).

`PdfSigningResult` (public sealed class, immutable): `FieldName`, `ByteRange` (an `IReadOnlyList<PdfByteRange>` of the
two covered ranges, `(0, a)` and `(b, c)` as offset and length), `ContentsSize`, `SignatureSize`,
`Length`, `SigningTime`, and `TimestampTime`.

### Key Methods

**SignAsync(document, output, signer, options, cancellationToken)** and **SignAsync(pdf, signer, options,
cancellationToken)**: validate the arguments and options, then take a snapshot of the file to sign (an encrypted
document is refused, a repaired one too, a created document is saved in full, an opened one incrementally so its
pending edits become their own revision and the document object is not changed). This is why the custom document
properties of the document (entries of the information dictionary and XMP properties written with `SetXmpProperty`) that
were written before signing are inside the signed bytes, while a property written after signing is a later revision that
the signature does not cover (the verification classifies it as another change): properties are written before signing.
Then:

1. Open the snapshot; read the fields and the certification (the one recorded by the document's first signed revision:
   the revision a signature covers is opened and must name that signature in `/Perms /DocMDP` with a valid DocMDP level
   and no earlier signature, so an unsigned update that removes or redirects the latest catalog's claim does not lift
   it; the latest catalog is used only when no signature qualifies); refuse a new signature under `NoChanges` and a
   certification when a signature or certification exists (a signature field counts as signed when it has any non-null
   `/V`, even one that is not a readable dictionary). The output stream must be writable and, when seekable, at position
   0 (`ArgumentException`, like `PdfDocument.Save`).
2. Resolve the field (SignatureFieldBuilder); a visible signature needs an area. A new field in a document certified
   with `FormFilling` (`/P 2`) is refused with `PdfSigningException` before the signer is called, unless
   `AllowNewSignatureFieldsUnderFormFillCertification` is set, because the verifier treats it as a disallowed change;
   an existing empty field may be signed.
3. Add the signature dictionary `/Type /Sig /Filter /Adobe.PPKLite /SubFilter /M /Name` plus the reason, location, and
   contact information, the DocMDP and FieldMDP references, the appearance (SignatureAppearanceBuilder), and the
   field. The FieldMDP lock is the filled field's own `/Lock` whenever it has one, or else the requested lock; a
   requested lock that differs from the field's own (`PdfFieldLock.IsSameAs`) is refused with `PdfSigningException`
   before the signer is called.
4. Add the placeholders, save incrementally to memory with them tracked, patch the byte range, and digest the covered
   bytes (SignatureByteRange).
5. Build the CMS (CmsSignatureBuilder) with the signing time as attribute only for `Pkcs7Detached`; failures of the
   signer other than the caller's cancellation are wrapped in `PdfSigningException` (`ProduceAsync` receives the
   caller's token, so an `OperationCanceledException` is rethrown only when the caller canceled; a timeout of the
   signer is a signing failure), and failures of the authority are raised by the builder as `PdfTimestampException`.
6. When the CMS fits, write it and return; otherwise, with an estimated reservation, rebuild once from step 1 with the
   measured size plus a margin (calling the signer and authority again); with an explicit reservation, or after the
   retry, throw naming the size needed.
7. Write the finished file to the output. Cancellation is honored only before the first byte is written (the write
   itself is not canceled, so a canceled call never leaves a partial file), and a seekable stream is then truncated
   to the end of the file, so stale bytes of longer earlier content do not remain.

The reservation is the CMS estimate plus 10 percent, plus 512 bytes, rounded up to 1 KiB, between 1 KiB and 4 MiB.
The signing time is truncated to whole seconds (the resolution of a PDF date).

A field's own `/Lock` is the form author's statement of what signing that field locks (ISO 32000-2 §12.7.5.5), so it
is always applied and a different requested lock is refused rather than replacing it (which would let a signer weaken
the author's lock) or being merged with it. A merge was rejected because the union of two locks is not always one
`/Action` and `/Fields` pair (an include list and an exclude list over nested field names), and several FieldMDP
references in one signature are not applied consistently by validators; refusing keeps the recorded lock exactly the
author's and the failure visible to the caller. A requested lock equal to the field's own is accepted.

**AddEmptySignatureField(document, fieldName, pageIndex, rectangle, fieldLock)**: the preparation step of a multi-step
workflow. Under a form-filling certification (`/P 2`) a signature field created after the certification is a disallowed
change, so every field the later signers need must exist before the certifying signature. The method validates its
arguments before any edit (a null document or name, an encrypted document, a rectangle under one point wide or high, an
invalid lock), refuses a document whose catalog already names a certification at a level other than form filling and
annotations (a best-effort guard; the verifier remains the authority), reads the fields, and has SignatureFieldBuilder
add the empty field. The document is edited in memory only: nothing is signed or saved. A later `SignAsync` of the
document saves the new field as its own revision before the certifying signature's (pending edits of an opened
document, or the full save of a created one), and a later signer names the field in `FieldName`. The method lives on
the signing facade, next to the operations of the workflow it prepares, rather than in a unit of its own, because it
adds no state or cryptography and reuses the facade's refusals.

**AddDocumentTimestampAsync**: the same flow with `/Type /DocTimeStamp /Filter /Adobe.PPKLite /SubFilter
/ETSI.RFC3161`, an invisible field named `TimestampN` without an appearance (ISO 32000-2 recommends none, and
validators then classify the update as long-term validation data), the token of the time-stamping authority as the
contents after it is checked (decoded, imprint equal to the digest of the covered bytes, signature valid), and the
client's estimate as the reservation.

### Error Handling

`ArgumentNullException`, `ArgumentException`, and `ArgumentOutOfRangeException` for invalid arguments and options
(before any key operation); `PdfUnsupportedFeatureException` for encrypted documents; `InvalidOperationException` for
repaired documents; `PdfSigningException` for permissions, unusable fields (including a field name in use and a
certification that forbids a new field when adding an empty field), appearance text, insufficient space, and
failures of the signer (with the inner exception); `PdfTimestampException` (derived from `PdfSigningException`) for
failures of the time-stamping authority, including a timeout that the caller did not request, and for an unusable token;
`OperationCanceledException` only when the caller's token is canceled. Nothing
is written to the output unless signing succeeds; an I/O failure while writing is reported as `IOException` and may
leave a partial file on the stream.

### Dependencies

- **PdfCertificateSigner** — the `IPdfSigner` contract and digest algorithms.
- **CmsSignatureBuilder** — the CMS and its size estimate.
- **PdfHttpTimestampClient** — the `IPdfTimestampClient` contract and the token check.
- **SignatureByteRange** — placeholders, patching, and digests.
- **SignatureFieldReader** — fields and permissions.
- **SignatureFieldBuilder** — the field, certification, and lock structures.
- **SignatureAppearanceBuilder** — the appearance.
- **PdfSigningTypes** — the certification level and field lock options, the lock comparison, and the signing exception.
- PdfKitCore: `PdfDocument` (open, revisions, save), `PdfSaveOptions`, `PdfSaveResult`, `PdfDictionary`, `PdfString`,
  `PdfDate`, and `PdfException`.

### Callers

- Applications (for example ReviewCenter's attestation signing) and the system tests.
