## PdfException

![PdfKitCore Structure](PdfKitCoreView.svg)

### Purpose

The `PdfException` unit is the family of exception types through which PdfKitCore reports problems with a PDF file
or its use. Its single responsibility is to classify a failure so that consumers can react to it: one common base
type for "any PDF failure", and one derived type for each failure a consumer can act on differently.

The unit consists of eight public types in the root `DemaConsulting.PdfKit` namespace (the signing library adds
`PdfSigningException` and its subtype `PdfTimestampException`, derived from `PdfException`) and one internal class:

- `PdfException` — the base of every PDF-specific exception.
- `PdfFormatException` — malformed input that the library cannot recover from.
- `PdfPasswordException` — a wrong or missing password for an encrypted document.
- `PdfUnsupportedFeatureException` — a well-formed file that uses a feature the library does not support.
- `PdfFontLicenseException` — a font whose embedding permissions do not allow the library to embed it.
- `PdfErrorCodes` — the static catalog of the stable, machine-readable codes (`const string`) that say why an exception
  was thrown or an issue was recorded.
- `IPdfIssue` — the common shape of every diagnostic of the libraries (`Code`, `Severity`, `Message`, `PageIndex`,
  `ObjectId`), implemented by `PdfIssue`, `PdfContentIssue`, `PdfUaIssue`, `PdfAIssue`, and the signing library's
  `PdfSignatureIssue`.
- `PdfReadResult<TValue, TIssue>` — the record (`Value`, `Issues`) that a tolerant `Read...` method returns instead of
  an `out` issues parameter.

Programming errors such as a null argument are not part of this family; they keep the standard .NET argument
exceptions so that they are never mistaken for a problem with the file.

### Data Model

**Message** and **InnerException**: inherited from `System.Exception`; every constructor accepts a message and the
two-argument constructors accept the underlying cause.

**PdfException.Code**: `string` — the stable code of the failure, one of the `PdfErrorCodes` constants; never null or
empty. It is an `init` property, so that every existing constructor keeps its signature (no overload takes a code, so no
overload can be confused with a message and a cause) and a throw site writes
`new PdfFormatException(message, offset) { Code = PdfErrorCodes.FormatXrefInvalid }`. The getter returns the code that
was set, else the protected virtual **DefaultCode** of the type: `pdf.failure` for `PdfException`, `format.malformed`
for `PdfFormatException`, `encryption.password-required` for `PdfPasswordException`, `feature.unsupported` for
`PdfUnsupportedFeatureException`, `font.license-restricted` for `PdfFontLicenseException`, `signing.failed` for
`PdfSigningException`, and `signing.timestamp-failed` for `PdfTimestampException`. Setting an empty code throws
`ArgumentException`.

**PdfPasswordException.Filter**, **SubFilter**, **Version**, **Revision**: the `/Filter`, `/SubFilter`, `/V`, and `/R`
of the encryption dictionary, set by `StandardSecurityHandler` (whose `CreatePasswordException` also chooses between
`encryption.password-required` for an empty password and `encryption.password-incorrect`); null when constructed without
them.

**PdfUnsupportedFeatureException.Feature**: `string?` — the name of the unsupported feature where the file names it (a
filter such as `JBIG2Decode`, a security handler such as `Adobe.PubSec`, a crypt filter method, `V6R7`), or a short
description; its text comes from the file and is not part of the catalog.

**PdfFormatException.Offset**: `long?` — the zero-based byte offset of the defect in the PDF data, or `null` when the
defect has no single position (for example a reference cycle). For malformed JPEG, JPEG 2000, PNG, or TIFF data passed
to `PdfImage`, it is the position in that image data. Invariant: when present, it is not negative.

**PdfFormatException.IsRefusal** (internal): `bool` — whether the exception reports a refusal rather than damage in
the file: an object needed while it is itself being loaded, loads nested beyond the library's limit, or too little
stack space left on the calling thread. A refusal depends on how the input was reached, so the object store never
remembers a failure caused by one. Set only by `Refusal`, which also gives it the code `limit.nesting-depth`.

**PdfFontLicenseException.EmbeddingPermissions**: `int` — the font's raw `OS/2.fsType` value that caused the refusal,
so that callers can tell a restricted license (bit 1) from bitmap-only embedding (bit 9); 0 when constructed without
it.

All instances are immutable once constructed and safe to share between threads.

### Issue Model

`IPdfIssue` is the one contract of the diagnostics that PdfKit records instead of throwing (the user guide describes it
as *The Issue Model*). `Code` is a constant of `PdfErrorCodes` and never null; `Severity` is a `PdfIssueSeverity`;
`Message` is English text; `PageIndex` and `ObjectId` are null when the family has no such location. Each family keeps
its own `Kind` enumeration as the coarse category, and **each kind maps to exactly one code** through a `Code` switch of
the family (`PdfIssue.Code` and `PdfContentIssue.Code` allow a finer code to be set by the creator, the others derive it
from the kind alone); a kind the version does not know maps to `issue.other`. The severity of the families that derive
it is fixed by the kind: `PdfContentIssue` is an error for unreadable content and a spent operation limit and a warning
otherwise, `PdfUaIssue` a warning for `UnreliableStructure` and `NotdefGlyph` and an error otherwise, `PdfAIssue` always
an error, and `PdfSignatureIssue` a warning for `Unsupported`, `WeakAlgorithm`, `UntrustedCertificate`, and
`ChangeAnalysisIncomplete` and an error otherwise. The families that have no page or object location implement
`PageIndex` and `ObjectId` explicitly as null.

`PdfReadResult<TValue, TIssue>` constrains `TIssue` to `IPdfIssue`, is immutable, and deconstructs into
`(Value, Issues)`.

### Code Catalog

`PdfErrorCodes` holds one `public const string` per code. A code is lowercase and dot-separated (a family and a reason
in kebab case); the text of a constant is never changed or reused. The catalog groups the codes by family, with where
they come from (the user guide lists every code with its meaning):

- **pdf**: `pdf.failure`, the default of `PdfException`.
- **format**: `format.malformed` (the default of `PdfFormatException`), `format.syntax`, `format.xref-invalid`,
  `format.object-stream-invalid`, `format.stream-invalid`, `format.predictor-row-size`, `format.image-invalid`,
  `format.page-tree-invalid`, `format.conflicting-trailers`, `format.replaced-object`, `format.structure-repaired`
  (the general code of `FileStructureRepaired`), and its finer codes `format.header-missing`,
  `format.header-version-invalid`, `format.generation-clamped`, and `format.root-fallback`; set by the lexer, the object
  parser, the cross-reference reader and repair, the object stream reader, the filters, the JPEG, JPEG 2000, PNG, and
  TIFF readers, and the page tree; the conflicting-trailers, replaced-object, and structure-repaired codes are document
  issues.
- **limit**: `limit.exceeded` (a count or work budget), `limit.decoded-size` (the decoded size of a stream or the
  decoding budget; the same code as an exception and as an issue), `limit.nesting-depth`, and `limit.issues-exceeded`.
  **Rule: a `limit.*` code means a budget was exhausted.** A bound on the shape of one input that costs nothing to
  refuse is a malformed input with a `format.*` code (`format.predictor-row-size`, and `format.xref-invalid` and
  `format.stream-invalid` for too many declared entries and filters).
- **encryption**: `encryption.password-required` (the default of `PdfPasswordException`),
  `encryption.password-incorrect`, `encryption.invalid`, `encryption.unsupported-handler`,
  `encryption.unsupported-version`, `encryption.unsupported-method`, `encryption.unsupported-write`,
  `encryption.pdfa-forbidden` (a save with encryption of a PDF/A document), and `encryption.unreadable` (the general
  code of `EncryptionUnreadable`, and the code of the exception for a stream that cannot be decrypted because the
  encryption dictionary cannot be read); set by the
  standard security handler, the key derivation, the writers, the signer, and the object store.
- **feature**: `feature.unsupported` (the default of `PdfUnsupportedFeatureException`), `filter.unsupported`,
  `image.unsupported`, `image.png-alpha`, `image.png-interlaced`, `image.png-palette-transparency`,
  `image.tiff-unsupported`, `image.jpeg2000-unsupported`,
  `font.unsupported`, and `page-tree.unsupported`; set by the filter pipeline and `PdfStream`, the
  JPEG, JPEG 2000, TIFF, and PNG readers, the sfnt reader, and the page editor.
- **export**: `export.image-mask`, `export.soft-mask`, `export.mask`, `export.decode-array`,
  `export.unsupported-color-space`, `export.unsupported-bit-depth`, `export.filter-chain`, `export.needs-decode`,
  `export.parameter-mismatch`, `export.unknown-size`, `export.unsupported-ccitt`, `export.invalid-data`,
  `export.corrupt-data`, and `export.length-mismatch`; the reasons `PdfPageImage.TryExportFile` gives when an image
  cannot be written as a file unchanged. They are never exception codes: `TryExportFile` does not throw for data.
- **font**: `font.program-invalid`, `font.invalid`, `font.defect`, `font.license-restricted` (the default of
  `PdfFontLicenseException`), and `font.license-bitmap-only`; set by the CFF, sfnt, and AFM readers, the standard font
  data, the encodings, the embedded font loader, and the interpreter's font issues.
- **signing**: `signing.failed`, the default of `PdfSigningException`, which also wraps the `CryptographicException` of
  a private key the platform cannot use, and `signing.timestamp-failed`, the default of its subtype
  `PdfTimestampException` (a failure of a time-stamping authority). The `signature.*` codes include
  `signature.incomplete-coverage` and `signature.inconsistent-timestamp`.
- **structure, pdfua, pdfa, signature**: `structure.cyclic-element`, `structure.shared-element`,
  `structure.invalid-kid`, `structure.missing-type`, `structure.role-map-cycle`, `structure.missing-page`,
  `structure.invalid-attribute`, `structure.unresolved-object` (the defects of the structure tree), one `pdfua.*` code
  for each `PdfUaIssueKind`, one `pdfa.*` code for each `PdfAIssueKind`, and one `signature.*` code for each
  `PdfSignatureIssueKind`.
- **annotation and font issues**: `annotation.defect` and `font.cmap-unavailable`.
- **resource**: `resource.missing`, `resource.invalid`, and `resource.unreadable`; set by the interpreter's resource
  lookups (`ResourceLookup.Entry.Code`).
- **content**: `content.syntax-error`, `content.unexpected-token`, `content.operands-without-operator`,
  `content.too-many-operands`, `content.operator-too-long`, `content.inline-image-end-not-found`,
  `content.unknown-operator`, `content.operand-mismatch`, `content.operator-out-of-context`,
  `content.color-operator-space`, `content.no-current-point`, `content.unbalanced-restore`,
  `content.unbalanced-marked-content`, `content.recursive-form`, and `content.unreadable`; set by the content parser and
  the interpreter.
- **text**: `text.no-font`, `text.unmapped-glyphs`, `text.hidden`, and `text.private-use`; set by the interpreter and
  the text extractor.
- **extraction issue kinds with no content-issue counterpart**: `issue.other`, `page.invalid-contents`,
  `page.access-failure`, `page-tree.cycle`, `page-tree.skipped-node`, `pages.none-recoverable`, `structure.defect`,
  `optional-content.defect`, `form.defect`, `annotation.appearance`, `embedded-file.defect`, `metadata.defect`, and
  `image.defect`.

**Where the codes are set.** An exception gets its code at its throw site (`{ Code = … }`); a throw site that has no
finer code keeps the default of its type, so every exception has one. The sites that set a code are the cross-reference,
object, object stream, and lexer sites (`format.xref-invalid`, `format.object-stream-invalid`, `format.syntax`), the
filters (`format.stream-invalid`, `format.predictor-row-size`, `filter.unsupported`, `limit.decoded-size`), the image
readers (`format.image-invalid`, `image.unsupported`), the font readers (`font.program-invalid`, `font.unsupported`, the
license codes), the security handler (all `encryption.*` codes), the page tree and editor, the writers, and the limit
checks. A wrapper that repeats a failure (`ObjectStore.Repeat`, the font stream cache) keeps the code of the original.
`PdfContentIssue.Code`, `PdfIssue.Code`, `PdfUaIssue.Code`, `PdfAIssue.Code`, and `PdfSignatureIssue.Code` are derived
from the kind unless a code is set (only the first two allow it) (a private `GetDefaultCode` of each type maps every
kind, and a kind this version does not know to `issue.other`); an extraction issue made from a content issue copies its
code.

### Key Methods

Each type has the three standard exception constructors (parameterless, message, and message with inner exception),
which satisfies the .NET design guidelines for exception types. The parameterless constructors supply a meaningful
default message.

**PdfFormatException(string? message, long offset)** and
**PdfFormatException(string? message, long offset, Exception? innerException)**: record the byte offset of the defect.

- *Preconditions*: `offset` is not negative.
- *Postconditions*: `Offset` equals `offset`.

**PdfFontLicenseException(string? message, int embeddingPermissions)**: records the permissions in addition to the
three standard constructors, which leave `EmbeddingPermissions` at 0.

**PdfFormatException.Refusal(message)** (internal): creates a `PdfFormatException` with `IsRefusal` set and no
offset.

**PdfFormatException.EnsureSufficientStack()** (internal): the stack check every recursive walk of the library makes
at each level, in addition to its fixed depth limit. When `RuntimeHelpers.TryEnsureSufficientExecutionStack` reports
that the calling thread is running out of stack, it throws a refusal. The runtime reports this while a safety margin
(128 KB on 64-bit platforms) is still free, which leaves room for the exception dispatch, so a walk that makes the
check at each level cannot overflow the stack on any thread. A stack overflow would terminate the process and cannot
be caught in .NET.

### Error Handling

The offset constructors of `PdfFormatException` throw `ArgumentOutOfRangeException` for a negative offset, because a
negative value cannot identify a position in a file. `EnsureSufficientStack` throws a `PdfFormatException` refusal
when the stack runs low. No other member throws.

The intended handling by consumers is:

- catch `PdfPasswordException` to prompt for a password and retry (`Code` tells a missing from an incorrect password);
- catch `PdfUnsupportedFeatureException` to fall back to another tool or report a missing capability (`Code` and
  `Feature` say which);
- catch `PdfFormatException` to report a damaged file, optionally with its offset;
- catch `PdfFontLicenseException` to fall back to another font whose license allows embedding;
- catch `PdfException` to handle all of the above alike, and switch on `Code` to map a failure onto an error contract of
  the consumer's own.

### Dependencies

N/A - the unit depends only on the .NET base class library (`System.Exception`, `ArgumentOutOfRangeException`, and
`RuntimeHelpers.TryEnsureSufficientExecutionStack`).

### Callers

- **Consumers** catch these types around calls into the library.
- **PdfObject** (Objects subsystem) throws `PdfFormatException` when it detects a reference cycle.
- **JpegReader**, **Jpeg2000Reader**, **PngReader**, and **TiffReader** (Images subsystem) throw `PdfFormatException`
  with the position in the image data
  for malformed images, and `PdfUnsupportedFeatureException` for image variants the library does not support,
  including PNG images that would need their pixels decoded (an alpha channel, interlacing, or palette alpha) and TIFF
  files that are not single-page CCITT fax data.
- **PdfEmbeddedFont** (Fonts subsystem) throws `PdfFontLicenseException` with the font's permissions when a font's
  license forbids embedding, and the other types for malformed and unsupported fonts.
- **ObjectParser**, **ObjectStore**, **PageTree**, and **StandardSecurityHandler** call `EnsureSufficientStack` at
  each level of their recursive walks, and the ObjectStore creates and recognizes refusals.
- Every other unit that detects a PDF-specific failure throws one of these types; PdfException is therefore a hub
  supplier and is omitted from the focused dependency views.
