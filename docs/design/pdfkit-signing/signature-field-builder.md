## SignatureFieldBuilder

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `SignatureFieldBuilder` unit adds the form structure of a signature to a document opened for an incremental update:
it chooses the field (an existing empty signature field or a new one), adds the merged field and widget or fills the
existing field, extends the interactive form and the page's annotation list, sets the signature flags, and records
certification and field lock transforms.

Source file: `src/DemaConsulting.PdfKit.Signing/SignatureFieldBuilder.cs` (with `SignatureFieldTarget`).

### Data Model

`SignatureFieldTarget` (internal sealed class): `FullName`, `Existing` (the field to fill, or null), `Widget`,
`Page`, `Rectangle` (page space; empty for an invisible signature), `FieldLock` (the existing field's lock), and
`Rotation` (the page rotation).

Constants: `AnnotationFlags` 132 (Print 4 and Locked 128) and the signature flags 3 (SignaturesExist and AppendOnly).

### Key Methods

**Resolve(document, fields, fieldName, defaultPrefix, pageIndex, rectangle)**: a name that matches an existing field
must be an empty signature field with a widget, and no rectangle may be given (the widget's `/Rect`, normalized, and its
page from `/P` or the pages' `/Annots` are used, with its `/Lock`). Otherwise the field is new: the name (default the
prefix with the first free number among top-level names) must be non-empty, contain no period, and not be the parent of
existing fields; the page index must be inside the document.

**Apply(document, target, value, appearance, fieldLock)**: an existing field receives `/V` and, when there is an
appearance, its widget `/AP /N`. A new field is the dictionary `/Type /Annot /Subtype /Widget /FT /Sig /T /V /F 132
/P /Rect` plus `/AP /N` (and `/Lock` when a lock is given), added as an object, appended to `/AcroForm /Fields` and the
page `/Annots` (resolved when indirect, created when missing). The interactive form is created as an indirect object
when missing, and `/SigFlags` gains bits 1 and 2.

**AddEmpty(document, fields, fieldName, pageIndex, rectangle, fieldLock)**: adds an empty signature field for a later
signer. A name that matches an existing field is refused (`PdfSigningException`); otherwise the field is resolved as a
new one (the same name, hierarchy, and page rules as `Resolve`, with an absent rectangle meaning an invisible field) and
added exactly like a signed new field, without `/V` and `/AP` (the widget construction is shared with `Apply`). Signing
the field later fills it through `Resolve` and `Apply`, which add the value and the appearance in the field's own
rectangle, and the field's `/Lock` (when given) is applied by that signature.

**Certify(document, signature, reference, level)**: appends `<< /Type /SigRef /TransformMethod /DocMDP
/TransformParams << /Type /TransformParams /P level /V /1.2 >> >>` to the signature's `/Reference` and sets the
catalog's `/Perms /DocMDP` (in an existing permissions dictionary or a new one). The deprecated `/Data` and
`/DigestMethod` entries are not written.

**AddFieldLock(signature, lock)**: appends a FieldMDP reference with `/Action`, `/Fields` (unless all), and `/V /1.2`.

### Error Handling

`ArgumentException` for an invalid new name or a rectangle for an existing field; `ArgumentOutOfRangeException` for a
page outside the document; `PdfSigningException` for a field that is not a signature field, already signed, without a
widget, the parent of other fields, a name already used by a field (empty fields), a page that is not an indirect
object, or no free default name.

### Dependencies

- **SignatureFieldReader** — the form, the fields, the names, and the lock decoding.
- **PdfSigningTypes** — the field lock and certification level types, and the signing exception.
- PdfKitCore: `PdfDocument` (catalog, pages, `AddObject`), `PdfPage`, `PdfDictionary`, `PdfArray`, `PdfString`,
  `PdfReference`, `PdfInteger`, `PdfReal`, and `PdfRectangle`.

### Callers

- The PdfDocumentSigner unit places every signature and document timestamp.
