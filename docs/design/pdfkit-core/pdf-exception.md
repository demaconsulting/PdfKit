## PdfException

![PdfKitCore Structure](PdfKitCoreView.svg)

### Purpose

The `PdfException` unit is the family of exception types through which PdfKitCore reports problems with a PDF file
or its use. Its single responsibility is to classify a failure so that consumers can react to it: one common base
type for "any PDF failure", and one derived type for each failure a consumer can act on differently.

The unit consists of five public classes in the root `DemaConsulting.PdfKit` namespace:

- `PdfException` — the base of every PDF-specific exception.
- `PdfFormatException` — malformed input that the library cannot recover from.
- `PdfPasswordException` — a wrong or missing password for an encrypted document.
- `PdfUnsupportedFeatureException` — a well-formed file that uses a feature the library does not support.
- `PdfFontLicenseException` — a font whose embedding permissions do not allow the library to embed it.

Programming errors such as a null argument are not part of this family; they keep the standard .NET argument
exceptions so that they are never mistaken for a problem with the file.

### Data Model

**Message** and **InnerException**: inherited from `System.Exception`; every constructor accepts a message and the
two-argument constructors accept the underlying cause.

**PdfFormatException.Offset**: `long?` — the zero-based byte offset of the defect in the PDF data, or `null` when the
defect has no single position (for example a reference cycle). For malformed JPEG or PNG data passed to `PdfImage`, it
is the position in that image data. Invariant: when present, it is not negative.

**PdfFormatException.IsRefusal** (internal): `bool` — whether the exception reports a refusal rather than damage in
the file: an object needed while it is itself being loaded, loads nested beyond the library's limit, or too little
stack space left on the calling thread. A refusal depends on how the input was reached, so the object store never
remembers a failure caused by one. Set only by `Refusal`.

**PdfFontLicenseException.EmbeddingPermissions**: `int` — the font's raw `OS/2.fsType` value that caused the refusal,
so that callers can tell a restricted license (bit 1) from bitmap-only embedding (bit 9); 0 when constructed without
it.

All instances are immutable once constructed and safe to share between threads.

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

- catch `PdfPasswordException` to prompt for a password and retry;
- catch `PdfUnsupportedFeatureException` to fall back to another tool or report a missing capability;
- catch `PdfFormatException` to report a damaged file, optionally with its offset;
- catch `PdfFontLicenseException` to fall back to another font whose license allows embedding;
- catch `PdfException` to handle all of the above alike.

### Dependencies

N/A - the unit depends only on the .NET base class library (`System.Exception`, `ArgumentOutOfRangeException`, and
`RuntimeHelpers.TryEnsureSufficientExecutionStack`).

### Callers

- **Consumers** catch these types around calls into the library.
- **PdfObject** (Objects subsystem) throws `PdfFormatException` when it detects a reference cycle.
- **JpegReader** and **PngReader** (Images subsystem) throw `PdfFormatException` with the position in the image data
  for malformed images, and `PdfUnsupportedFeatureException` for image variants the library does not support,
  including PNG images that would need their pixels decoded (an alpha channel, interlacing, or palette alpha).
- **PdfEmbeddedFont** (Fonts subsystem) throws `PdfFontLicenseException` with the font's permissions when a font's
  license forbids embedding, and the other types for malformed and unsupported fonts.
- **ObjectParser**, **ObjectStore**, **PageTree**, and **StandardSecurityHandler** call `EnsureSufficientStack` at
  each level of their recursive walks, and the ObjectStore creates and recognizes refusals.
- Every other unit that detects a PDF-specific failure throws one of these types; PdfException is therefore a hub
  supplier and is omitted from the focused dependency views.
