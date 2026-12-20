### PdfEncryptionInfo

![Security Structure](SecurityView.svg)

#### Purpose

The `PdfEncryptionInfo` unit is the public description of an opened document's encryption. It reports what the
Standard security handler parsed from the `/Encrypt` dictionary (ISO 32000-2 §7.6.2 and §7.6.4) and which credential
opened the document, so that applications and the `pdfkit info` command can show how a document is protected and what
its permissions allow. It also contains the four public enumerations it uses. New in PdfKit.

Source files: `src/DemaConsulting.PdfKit.Core/Security/PdfEncryptionInfo.cs` and
`src/DemaConsulting.PdfKit.Core/Security/PdfEncryptionEnums.cs`. Unlike the other units of the Security subsystem, the
types are public and live in the `DemaConsulting.PdfKit` namespace, like `PdfSaveResult`.

#### Data Model

`PdfEncryptionInfo` is a sealed, immutable class with an internal constructor and these read-only properties:
`Filter` (`string`, the handler name without the slash), `SubFilter` (`string?`), `Version` (`/V`), `Revision` (`/R`),
`KeyLengthBits`, `Algorithm`, `StringMethod`, `StreamMethod`, `EmbeddedFileMethod`, `EncryptMetadata`, `Permissions`,
`RawPermissions` (`int`), and `Credential`. The enumerations:

- `PdfEncryptionAlgorithm` — `None`, `Rc4`, `Aes128`, `Aes256`. The RC4 key length (40 to 128 bits) is in
  `KeyLengthBits`, so one value covers every RC4 form.
- `PdfCryptMethod` — `None`, `Rc4`, `AesV2`, `AesV3`: the cipher of a crypt filter, with `/Identity` and `/None`
  reported as `None`.
- `PdfPermissions` — a `[Flags]` enumeration whose values are the `/P` bit masks of ISO 32000-2 Table 22: `Print`
  (bit 3), `Modify` (4), `Copy` (5), `Annotate` (6), `FillForms` (9), `AccessibilityExtract` (10), `Assemble` (11), and
  `HighQualityPrint` (12), plus `None`.
- `PdfEncryptionCredential` — `EmptyUserPassword`, `UserPassword`, `OwnerPassword`, `NotAuthenticated` (no password
  was accepted: only the embedded files are encrypted, with a crypt filter whose `/AuthEvent` is `/EFOpen`).

Invariants: `Permissions` equals `RawPermissions` masked to the eight known bits; `Algorithm` follows the three methods.
No key or password data is held.

#### Key Methods

**PdfEncryptionInfo(...)** (internal): stores the values, rejects a null `filter`, computes `Permissions` as
`(PdfPermissions)(rawPermissions & KnownPermissionBits)`, so the reserved bits that writers set (the high bits that make
`/P` negative) and the unassigned bits are not reported as permissions, and computes `Algorithm` with
`SummarizeAlgorithm`.

**SummarizeAlgorithm** (private): returns `Aes256` when any of the three methods is `AesV3`, else `Aes128` when any is
`AesV2`, else `Rc4` when any is `Rc4`, else `None`; the strongest cipher wins when the filters differ.

#### Error Handling

`ArgumentNullException` for a null handler name. The type does not validate the other values: the security handler
passes values it has already validated.

#### Dependencies

None beyond the .NET base class library.

#### Callers

- **StandardSecurityHandler** — creates the instance once, when it authenticates, from its parsed settings and the
  authentication result.
- **ObjectStore** and **PdfDocument** — pass it on through `Encryption`.
- **InfoCommand** (PdfKitTool) — prints it.
