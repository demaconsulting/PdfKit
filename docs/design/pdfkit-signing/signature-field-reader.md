## SignatureFieldReader

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `SignatureFieldReader` unit reads the interactive form of a document: every terminal field with its fully qualified
name, inherited type and value, and widgets; the certification signature named by the catalog's permissions; and the
certification level and field lock recorded in a signature's transforms. It also holds the shared PDF names of forms
and signatures.

Source file: `src/DemaConsulting.PdfKit.Signing/SignatureFieldReader.cs` (with `SignatureNames` and
`SignatureFieldEntry`).

### Data Model

`SignatureFieldEntry` (internal sealed class, init-only): `FullName`, `Field`, `FieldId`, `FieldType` (inherited),
`Value` (raw, inherited), `ValueDictionary` (resolved, or null when absent, of another type, or unreadable), `ValueId`,
`Widgets`, `WidgetIds`, and `IsSignature` (`/FT /Sig`).

`SignatureNames` (internal static class): the `PdfName` constants of form fields, widgets, signature dictionaries,
transforms, and catalog entries.

Limits: `MaxDepth` 64 nesting levels and `MaxFields` 10 000 field dictionaries.

### Key Methods

**ReadFields(document, out isTruncated)**: a depth-first walk in tree order with an explicit stack and a
reference-identity visited set, starting at `/AcroForm /Fields`. Each node's partial name `/T` extends its parent's name
with a period; `/FT` and `/V` are inherited (ISO 32000-2 §12.7.4). Kids with `/T` are child fields; a node whose kids
have no `/T` (or that has no kids) is terminal, its unnamed kids (or itself) being its widgets. A value that cannot be
read leaves `ValueDictionary` null so the field is still reported. Every queued node (root `/Fields` entries and child
fields) counts against `MaxFields` as it is queued, and `/Kids` are iterated lazily up to the remaining capacity, so a
huge array is never queued whole; exceeding a limit sets `isTruncated`.

**GetDocMdpSignature(document, out id)**: the dictionary that `/Perms /DocMDP` refers to, with its identity (used by
the signer's permission checks).

**GetDocMdpId(document)**: only the identity that `/Perms /DocMDP` refers to, or null when absent or direct. The
verifier and the change analyzer compare this claim with a signature's identity in a given revision, without trusting
the named dictionary.

**GetCertificationLevel(document, signature)** and **GetFieldLock(document, signature)**: find the signature reference
(`/Reference` array) whose `/TransformMethod` is DocMDP or FieldMDP and read its `/TransformParams`: `/P` (1, 2, or
3; 2 when absent or invalid) or the lock.

**GetDeclaredCertificationLevel(document, signature)**: the strict form of the level read. It returns `/P` 1, 2, or 3,
2 when `/P` is absent, and null when there is no DocMDP transform or `/P` is present but is not one of those integers. A
signature with such a transform does not declare a certification, so the verifier and the analyzer do not treat it as
one.

**ReadLock(document, dictionary)**: `/Action` (`/Include`, `/Exclude`, otherwise all) and the text strings of
`/Fields`.

### Error Handling

Damaged entries are skipped; the walk never throws for malformed trees. A `PdfException` from loading an object
propagates except for unreadable field values.

### Dependencies

- PdfKitCore: `PdfDocument` (catalog and resolution), `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`,
  `PdfReference`, and `PdfInteger`.
- **PdfSigningTypes** — the field lock and certification level types it returns.

### Callers

- The SignatureFieldBuilder and PdfDocumentSigner units find fields to fill, existing signatures, and permissions.
- The RevisionChangeAnalyzer unit maps changed objects to fields and checks added permissions against the first
  certification.
- The PdfSignatureVerifier unit enumerates signatures and reads their permissions in each signature's covered revision.
