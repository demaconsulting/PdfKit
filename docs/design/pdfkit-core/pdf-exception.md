## PdfException

![PdfKitCore Structure](PdfKitCoreView.svg)

### Purpose

The `PdfException` unit is the family of exception types through which PdfKitCore reports problems with a PDF file
or its use. Its single responsibility is to classify a failure so that consumers can react to it: one common base
type for "any PDF failure", and one derived type for each failure a consumer can act on differently.

The unit consists of four public classes in the root `DemaConsulting.PdfKit` namespace:

- `PdfException` — the base of every PDF-specific exception.
- `PdfFormatException` — malformed input that the library cannot recover from.
- `PdfPasswordException` — a wrong or missing password for an encrypted document.
- `PdfUnsupportedFeatureException` — a well-formed file that uses a feature the library does not support.

Programming errors such as a null argument are not part of this family; they keep the standard .NET argument
exceptions so that they are never mistaken for a problem with the file.

### Data Model

**Message** and **InnerException**: inherited from `System.Exception`; every constructor accepts a message and the
two-argument constructors accept the underlying cause.

**PdfFormatException.Offset**: `long?` — the zero-based byte offset of the defect in the PDF data, or `null` when the
defect has no single position (for example a reference cycle). Invariant: when present, it is not negative.

All instances are immutable once constructed and safe to share between threads.

### Key Methods

Each type has the three standard exception constructors (parameterless, message, and message with inner exception),
which satisfies the .NET design guidelines for exception types. The parameterless constructors supply a meaningful
default message.

**PdfFormatException(string? message, long offset)** and
**PdfFormatException(string? message, long offset, Exception? innerException)**: record the byte offset of the defect.

- *Preconditions*: `offset` is not negative.
- *Postconditions*: `Offset` equals `offset`.

### Error Handling

The offset constructors of `PdfFormatException` throw `ArgumentOutOfRangeException` for a negative offset, because a
negative value cannot identify a position in a file. No other member throws.

The intended handling by consumers is:

- catch `PdfPasswordException` to prompt for a password and retry;
- catch `PdfUnsupportedFeatureException` to fall back to another tool or report a missing capability;
- catch `PdfFormatException` to report a damaged file, optionally with its offset;
- catch `PdfException` to handle all of the above alike.

### Dependencies

N/A - the unit depends only on the .NET base class library (`System.Exception` and
`ArgumentOutOfRangeException`).

### Callers

- **Consumers** catch these types around calls into the library.
- **PdfObject** (Objects subsystem) throws `PdfFormatException` when it detects a reference cycle.
- Every other unit that detects a PDF-specific failure throws one of these types; PdfException is therefore a hub
  supplier and is omitted from the focused dependency views.
