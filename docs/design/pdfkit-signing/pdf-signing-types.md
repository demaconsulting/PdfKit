## PdfSigningTypes

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `PdfSigningTypes` unit holds the public types that the signing and verification units share: the signing exception,
the certification levels, and the field lock. They sit in their own unit below the facades so that the units that throw
the exception, write or read the permission transforms, or report them depend on these types rather than on the
signing facade, and the model has no dependency cycle.

Source files: `src/DemaConsulting.PdfKit.Signing/PdfSigningException.cs`, `PdfCertificationLevel.cs`,
`PdfFieldLock.cs`, and `PdfFieldLockAction.cs`.

### Data Model

`PdfSigningException` (public class, derives from `PdfException`): the failure of a signing operation rather than of the
caller's arguments, with the standard constructors (default message, message, message and inner exception).

`PdfCertificationLevel` (public enum): `NoChanges` (1), `FormFilling` (2), and `FormFillingAndAnnotations` (3), the
values written as `/P` of the DocMDP transform parameters (ISO 32000-2 §12.8.2.2).

`PdfFieldLockAction` (public enum): `All`, `Include`, and `Exclude`. `PdfFieldLock` (public sealed class, init-only):
`Action` (`All` by default) and `Fields` (fully qualified names; empty by default; a read-only copy of the list given,
taken when `Fields` is set, so later changes to the caller's list do not change the lock).

### Key Methods

**PdfFieldLock.Locks(fieldName)**: a name is listed when it equals a listed name or starts with a listed name followed
by a period (locking a field locks its kids); `Include` locks listed names, `Exclude` all others, and `All` every field.

**PdfFieldLock.IsSameAs(other)** (internal): the same action and, unless the action is `All`, the same set of listed
names compared by ordinal string comparison in any order. The signer uses it to accept a requested lock equal to a
field's own lock.

**PdfFieldLock.Validate(parameterName)** (internal): refuses an undefined action, a null field list or a null or empty
name, and an `Include` lock without names, naming the option that holds the lock.

### Error Handling

`ArgumentNullException` from `Locks` for a null name; `ArgumentException` from `Validate` for an invalid lock. The types
hold no resources.

### Dependencies

- PdfKitCore: `PdfException`, the base class of the signing exception.

### Callers

- The PdfDocumentSigner unit takes the certification level and field lock options, compares locks, and throws the
  exception.
- The SignatureFieldBuilder and SignatureFieldReader units write and read the certification level and field lock.
- The CmsSignatureBuilder, PdfHttpTimestampClient, SignatureByteRange, SignatureAppearanceBuilder, and
  SignatureFieldBuilder units throw the exception.
- The PdfSignatureVerifier unit reports the certification level and field lock and applies the lock to later changes.
