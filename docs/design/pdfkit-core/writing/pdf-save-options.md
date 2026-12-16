### PdfSaveOptions

![Writing Structure](WritingView.svg)

#### Purpose

The `PdfSaveOptions` unit holds the public choices that control how a document is saved. Its single responsibility
is to carry those choices with safe defaults and to reject combinations that cannot be honored.

Source file: `src/DemaConsulting.PdfKit.Core/Writing/PdfSaveOptions.cs` (namespace `DemaConsulting.PdfKit`), which
also declares the `PdfSaveMode` and `PdfCrossReferenceFormat` enumerations.

#### Data Model

**PdfSaveMode**: `Full` (a complete new file) or `Incremental` (an update appended to the original).

**PdfCrossReferenceFormat**: `Table` (a classic table) or `Stream` (a cross-reference stream, PDF 1.5).

**PdfSaveOptions** (sealed record with `init`-only properties and a shared `Default`; immutable once initialized; each
property is validated when it is set):

- **Mode**: `PdfSaveMode`, default `Full`.
- **CrossReferenceFormat**: `PdfCrossReferenceFormat`, default `Table`; full saves only.
- **UseObjectStreams**: `bool`, default `false`; full saves with `Stream` only.
- **CompressStreams**: `bool`, default `true` — compress unfiltered streams (not XMP metadata), object streams, and
  cross-reference streams on output.
- **RemoveEncryption**: `bool`, default `false`; full saves only — write a decrypted copy of an encrypted document.
- **Encryption**: `PdfEncryptionOptions?`, default `null` (not encrypted); full saves only — encrypt the written file
  (the options type is part of the *StandardEncryptionWriter* unit of *Security*, to keep the dependency between Writing
  and Security one-way).
- **TrackedObjects**: `IReadOnlyCollection<PdfObject>`, default empty — values whose written positions are reported,
  compared by reference identity.

The defaults produce a file every reader understands, at a reasonable size, and never remove protection by accident.

#### Key Methods

**Validate()** (internal): called by both save operations before writing.

- *Algorithm*: refuse (the `init` accessors already refuse an undefined `Mode` or `CrossReferenceFormat`, and a null
  `TrackedObjects` or one holding null, with `ArgumentOutOfRangeException`, `ArgumentNullException`, or
  `ArgumentException`) `UseObjectStreams` without `Stream`; and, for `Incremental`, any full-save choice changed from
  its default (`Stream`, `UseObjectStreams`, `RemoveEncryption`, or `Encryption`), because an update follows the
  original file and those choices would be silently ignored; also `RemoveEncryption` together with `Encryption`; and,
  last, `Encryption.Validate()` (metadata in the clear only with an AES scheme, and passwords of the schemes before
  AES-256 that PDFDocEncoding can represent).
- *Postconditions*: returns normally for a valid combination; the options are not changed.

#### Error Handling

`Validate` throws `ArgumentException` naming the problem; the caller fixes the options. No other member throws.

#### Dependencies

- **PdfObject** — the type of tracked values.
- **PdfEncryptionOptions** (Security subsystem) — the type of `Encryption`, validated by `Validate`.

#### Callers

- **DocumentWriter** and **IncrementalWriter** — validate and read the options.
- **Applications** — create options for `PdfDocument` saves.
