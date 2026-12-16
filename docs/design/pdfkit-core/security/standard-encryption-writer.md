### StandardEncryptionWriter

![Security Structure](SecurityView.svg)

#### Purpose

The `StandardEncryptionWriter` unit builds the encryption dictionary of a document that a full save encrypts with the
PDF Standard security handler, and holds the public choices that select it: `PdfEncryptionOptions` and its
`PdfEncryptionScheme`. It is the writing counterpart of the authentication in `StandardSecurityHandler`: the password
algorithms of `StandardKeyDerivation` run in the direction that produces `/O`, `/U`, `/OE`, `/UE`, and `/Perms`. Its
single responsibility is the dictionary; the encryption of the strings and streams is the handler's (`Encrypt*`
methods) and is driven by the serializer.

Source files: `src/DemaConsulting.PdfKit.Core/Security/StandardEncryptionWriter.cs` and
`src/DemaConsulting.PdfKit.Core/Security/PdfEncryptionOptions.cs` (the public options, with the
`PdfEncryptionScheme` and `PdfPermissions.All` of `PdfEncryptionEnums.cs`).

#### Data Model

- **PdfEncryptionOptions** (public sealed record): `Scheme` (`PdfEncryptionScheme`, default `Aes256`), `UserPassword`
  (default empty), `OwnerPassword` (null or empty means the user password), `Permissions` (`PdfPermissions`, default
  `All`), and `EncryptMetadata` (default true). The properties are validated when they are set; the factories `Aes256`,
  `Aes128`, `LegacyRc4Key128`, and `LegacyRc4Key40` create the options for a scheme, and `Validate` (internal, called
  when the save options are validated) checks that metadata is left in the clear only with an AES scheme and that the
  passwords of the schemes before AES-256 have only characters PDFDocEncoding can represent. `ToString` omits the
  passwords. `Default` is the AES-256 options with empty passwords (the file opens without a password, so it is not
  protected until a password is set); a null `PdfSaveOptions.Encryption` still means no
  encryption.
- **PdfEncryptionScheme** (public enumeration): `Aes256` (`/V` 5, `/R` 6), `Aes128` (`/V` 4, `/R` 4), and the legacy,
  insecure `LegacyRc4Key128` (`/V` 2, `/R` 3) and `LegacyRc4Key40` (`/V` 1, `/R` 2).

`StandardEncryptionWriter` is a stateless static class.

#### Key Methods

**CreateDictionary(options, documentId)**: creates the encryption dictionary as a new `PdfDictionary` with these
entries:

- *Common*: `/Filter /Standard`, `/V`, `/R`, `/Length` (in bits), and `/P`.
- *AES-256* (Algorithms 8, 9, and 10 of ISO 32000-2 §7.6.4.4): a random 32-byte file key; `/U` and `/UE` from the user
  password and `/O` and `/OE` from the owner password and `/U` (`StandardKeyDerivation.ComputeUnicodePasswordValues`,
  with random validation and key salts, over the SHA-2 password hash of Algorithm 2.B); `/Perms` (`ComputePermsValue`);
  the crypt filter `/StdCF` with the method `/AESV3` and key length 32 for `/StmF` and `/StrF`.
- *AES-128 and RC4* (Algorithms 2 to 5 of §7.6.4.3): the padded user and owner passwords; `/O` from Algorithm 3
  (`ComputeOwnerValue`); the file key from Algorithm 2 (`ComputeFileKey`, which takes `/O`, `/P`, the first element of
  the trailer `/ID`, and for revision 4 the metadata flag); `/U` from Algorithm 4 or 5 (`ComputeUserValue`), completed
  with zeros to 32 bytes for revisions 3 and 4. AES-128 adds the crypt filter `/StdCF` with the method `/AESV2` and key
  length 16. `/EncryptMetadata false` is written only when metadata is left in the clear.

The owner password defaults to the user password (ISO 32000-2). The method returns the dictionary only: the file key is
derived again from it by `StandardSecurityHandler.Create` with the owner password, which both gives the handler that
encrypts and proves that what was written can be read. All values are written as hexadecimal strings.

**ToPermissionsWord(permissions)**: the signed `/P` value: the defined flags (bits 3 to 6 and 9 to 12), bits 7, 8, and
13 to 32 set, and bits 1 and 2 clear, as the standard reserves them.

#### Error Handling

`ArgumentNullException` for null options. `ArgumentException` when a password has a character that PDFDocEncoding cannot
represent (the options check this earlier, in `PdfEncryptionOptions.Validate`, so that a save fails before writing). MD5
and RC4 are broken, but revisions 2 to 4 mandate them; the schemes that use them are documented as legacy and insecure
(the public documentation and the user guide say so), and the code carries justified analyzer suppressions where the
analyzers flag the mandated algorithms.

#### Dependencies

- **StandardKeyDerivation** — the password algorithms in writing direction.
- **PdfEncryptionEnums** — `PdfPermissions` and `PdfEncryptionScheme`.
- **PdfDictionary**, **PdfString**, **PdfName**, and **PdfInteger** — the dictionary it builds.
- **.NET BCL** — `RandomNumberGenerator` for the file key and the salts.

#### Callers

- **DocumentWriter** (Writing subsystem) — creates the dictionary for a save with `PdfSaveOptions.Encryption`.
- **PdfSaveOptions** (Writing subsystem) — validates the options it holds.
