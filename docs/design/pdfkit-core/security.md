## Security

![Security Structure](SecurityView.svg)

### Overview

The `Security` subsystem decrypts and, for a save that asks for it, encrypts documents. A document encrypted with the
PDF Standard security handler (ISO 32000-2 §7.6) stores every string and stream of its file body encrypted under a key
derived from a password; the encryption dictionary, named by the trailer's `/Encrypt` entry, describes the algorithm and
holds the values that authenticate the password. The subsystem authenticates a password against that dictionary and
decrypts strings and stream data so that the rest of PdfKit sees plain objects.

The subsystem lives in the internal `DemaConsulting.PdfKit.Security` namespace and the `Security/` source folder. It
contains five units:

- **StandardSecurityHandler** — reads the encryption dictionary, authenticates the password, selects the crypt filter
  for each string and stream, and decrypts them. It is the subsystem's entry point.
- **StandardKeyDerivation** — the password encodings, key derivations, and password checks of the standard
  (Algorithms 1 to 7, 2.A, and 2.B) as pure functions over bytes.
- **StandardEncryptionWriter** — the encryption dictionary of an encrypted save and the public `PdfEncryptionOptions`
  that select the scheme, passwords, permissions, and metadata encryption.
- **Rc4** — the RC4 stream cipher, which .NET does not provide.
- **PdfEncryptionInfo** — the public, immutable description of the encryption of an opened document (handler,
  algorithm, key length, crypt filters, permissions, and the credential that opened it) with its public enumerations;
  public, in the `DemaConsulting.PdfKit` namespace, like the options of `StandardEncryptionWriter`.

Supported: the Standard security handler with revisions 2 to 6 — RC4 with 40-bit to 128-bit keys (`/V` 1, 2, and 4),
AES-128 (`/V 4`, `/AESV2`), and AES-256 (`/V 5`, `/AESV3`, revisions 5 and 6) — with user and owner passwords, named
crypt filters, `/Identity`, per-stream `/Crypt` filters, and `/EncryptMetadata false`. Not supported: the public-key
security handlers and any other handler. Encryption on write (full saves only) uses the same algorithms in the writing
direction: AES-256 (revision 6), AES-128 (revision 4), and, for compatibility only, RC4 with 128-bit and 40-bit keys;
the `StandardSecurityHandler` encrypts strings and stream data with `EncryptString` and `EncryptStreamData`, driven by
the Writing subsystem's serializer. AES and the SHA-2 and MD5 hashes come from the .NET base class library; the
subsystem has no package dependencies.

### Interfaces

**StandardSecurityHandler.FromTrailer** and **StandardSecurityHandler.Create**: authenticate and create the handler.

- *Type*: In-process internal static methods,
  `FromTrailer(PdfDictionary trailer, string? password, IPdfObjectResolver? resolver)` and
  `Create(PdfDictionary encryptDictionary, ReadOnlySpan<byte> documentId, string? password, IPdfObjectResolver? resolver, PdfObjectId? encryptDictionaryId)`.
- *Role*: Provider, consumed by the object store of the Document subsystem when a document is opened.
- *Contract*: `FromTrailer` returns null when the trailer has no `/Encrypt` entry; otherwise it follows the entry,
  remembers the dictionary's object identifier, takes the first `/ID` element (empty when missing), and calls `Create`.
  `Create` tries the password as the owner password, then as the user password; null means the empty password.
- *Constraints*: Throws `PdfPasswordException` for a wrong or missing password, `PdfUnsupportedFeatureException` for
  a non-Standard handler or unknown `/V`, `/R`, or crypt filter method, `PdfFormatException` for a malformed
  dictionary, and `InvalidOperationException` when a needed entry is a reference and no resolver is given. The
  resolver must return the encryption dictionary and its indirect values without decryption.

**StandardSecurityHandler.DecryptObject**, **DecryptString**, and **DecryptStreamData**: decrypt object values.

- *Type*: In-process internal instance methods,
  `DecryptObject(PdfObjectId id, PdfObject value)`, `DecryptString(PdfObjectId id, ReadOnlySpan<byte> data)`, and
  `DecryptStreamData(PdfObjectId id, PdfDictionary dictionary, ReadOnlyMemory<byte> data)`.
- *Role*: Provider, consumed by the object store for every indirect object it loads from the file body.
- *Contract*: `DecryptObject` returns the decrypted value: new `PdfString` and `PdfStream` instances where bytes
  changed, with arrays and dictionaries updated in place. The exempt objects (below) are returned unchanged.
- *Constraints*: The value must be freshly parsed and not shared. Objects read from inside an object stream and the
  trailer must not be passed. Thread-safe for concurrent calls on distinct values.

**StandardSecurityHandler.Info**: the public description of the encryption.

- *Type*: In-process internal property of type `PdfEncryptionInfo`, created once when the handler authenticates.
- *Role*: Provider; the object store exposes it as `Encryption`, and `PdfDocument.Encryption` and the `pdfkit info`
  command show it to applications and users.
- *Contract*: Reports the dictionary values and which credential opened the document: the owner password, a non-empty
  user password, or the empty user password. Keys, password data, and the `/O`, `/U`, `/OE`, `/UE`, and `/Perms` values
  are not exposed, and creating the description does not change decryption.
- *Constraints*: Immutable and thread-safe.

**StandardSecurityHandler.EncryptString**, **EncryptStreamData**, **IsMetadataLeftInClear**, and
**IsSignatureDictionary**: encrypt values for a save.

- *Type*: In-process internal instance methods, `EncryptString(PdfObjectId id, ReadOnlySpan<byte> data)`,
  `EncryptStreamData(PdfObjectId id, PdfDictionary dictionary, ReadOnlyMemory<byte> data)`,
  `IsMetadataLeftInClear(PdfDictionary dictionary)`, and `IsSignatureDictionary(PdfDictionary dictionary)`.
- *Role*: Provider, consumed by the object serializer of the Writing subsystem while it writes each indirect object of
  an encrypted save. The handler for a save is created with `Create` from the dictionary of `StandardEncryptionWriter`
  and the owner password, which also checks what was written.
- *Contract*: `EncryptString` and `EncryptStreamData` apply the cipher of the string and stream crypt filters with the
  per-object key (or the file key for AES-256) and, for AES, a new random 16-byte initialization vector and PKCS #7
  padding. The cipher of a stream follows its type alone (a written stream never keeps its stored crypt filter): none
  for a cross-reference stream and for metadata when `/EncryptMetadata` is false, `/EFF` for an embedded file, otherwise
  `/StmF`. `IsMetadataLeftInClear` tells the serializer to mark such a stream with the `/Identity` crypt filter.
  `IsSignatureDictionary` is the reader's rule, shared: a signature's `/Contents` is not encrypted.
- *Constraints*: Thread-safe for concurrent calls on distinct values; the identifier must be the object's written
  identifier.

**PdfEncryptionOptions** and **PdfSaveOptions.Encryption**: choose the encryption of a save (public).

- *Type*: Public sealed record `PdfEncryptionOptions` (`Scheme`, `UserPassword`, `OwnerPassword`, `Permissions`,
  `EncryptMetadata`, and the factories `Aes256`, `Aes128`, `LegacyRc4Key128`, and `LegacyRc4Key40`) and the property
  `PdfEncryptionOptions? Encryption` of `PdfSaveOptions`.
- *Role*: Provider, consumed by applications and by `DocumentWriter`.
- *Contract*: See the *StandardEncryptionWriter* unit; the properties validate when set, and `ToString` never shows a
  password.
- *Constraints*: Immutable and thread-safe; legacy schemes are documented as insecure.

**Object model** (consumed): `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfStream`, `PdfInteger`,
`PdfReal`, `PdfBoolean`, `PdfNull`, `PdfReference`, `PdfObjectId`, and `IPdfObjectResolver` to read the encryption
dictionary and to rebuild decrypted values; `PdfDocEncoding` (part of the *PdfString* unit) to encode passwords.

### Design

Opening an encrypted document has two phases. Authentication happens once:

1. `StandardSecurityHandler` reads and validates the encryption dictionary: `/Filter` must be `/Standard`; `/V` and
   `/R` must be a supported pair; `/O`, `/U`, `/P` (and `/OE`, `/UE` for revisions 5 and 6) must be present and long
   enough; for `/V` 4 and 5 the `/CF` crypt filters are read and `/StmF`, `/StrF`, and `/EFF` resolved to methods.
2. For revisions 2 to 4 the password is encoded in PDFDocEncoding and padded; as the owner password,
   `StandardKeyDerivation` recovers the user password from `/O` (Algorithm 7), derives the key (Algorithm 2), and
   checks it against `/U` (Algorithms 4 to 6); otherwise the same password is checked as the user password.
3. For revisions 5 and 6 the password is prepared with SASLprep mapping and NFKC normalization and encoded as UTF-8;
   it is validated against `/O` and then `/U` with Algorithm 2.B, and the matching `/OE` or `/UE` is unwrapped into the
   32-byte file key (Algorithm 2.A).

Decryption then happens per object. For revisions 2 to 4 each string and stream is decrypted with a key derived from
the file key and the object's number and generation (Algorithm 1, with `sAlT` for AES-128); AES-256 uses the file key
directly (Algorithm 1.A). AES data carries its initialization vector in its first 16 bytes. The crypt filter is chosen
per value:

- strings use `/StrF`;
- streams use `/StmF`, or `/EFF` for `/Type /EmbeddedFile`, or the filter named by a leading `/Crypt` filter's
  `/Name` (default `/Identity`), or none for `/Type /Metadata` when `/EncryptMetadata` is false.

The objects ISO 32000-2 §7.6.2 leaves in the clear are recognized structurally: the encryption dictionary by its
object identifier, a cross-reference stream by `/Type /XRef`, and the `/Contents` of a signature dictionary by
`/Type /Sig` or `/DocTimeStamp`, or by a `/ByteRange` array next to a `/Contents` string. Objects inside object
streams are not passed to the handler because their container stream was already decrypted; the trailer, which holds
`/ID`, is never passed.

Damage handling follows the tolerance of the Filters subsystem: AES data shorter than its initialization vector
yields nothing, a final partial block is ignored, and invalid padding is kept rather than rejected. A malformed
encryption dictionary, however, cannot be authenticated and is reported as `PdfFormatException`. The `/Perms` entry of
revisions 5 and 6 is not validated, and the permission flags are reported, not enforced.

The following diagram shows how a stream is decrypted when the object store loads it:

```mermaid
flowchart LR
    A[Loaded object] --> B{Encryption dictionary or XRef stream?}
    B -- yes --> C[Unchanged]
    B -- no --> D[Decrypt strings with StrF]
    D --> E{Crypt filter for data}
    E -- Identity / clear metadata --> F[Data unchanged]
    E -- RC4 / AESV2 --> G[Object key, decrypt]
    E -- AESV3 --> H[File key, decrypt]
```
