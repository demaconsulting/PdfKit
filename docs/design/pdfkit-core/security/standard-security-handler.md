### StandardSecurityHandler

![Security Structure](SecurityView.svg)

#### Purpose

The `StandardSecurityHandler` unit is the Security subsystem's entry point. Its responsibility is to turn an
encryption dictionary and a password into an authenticated handler, and then to decrypt the strings and stream data of
each indirect object with the crypt filter that applies to it, leaving the values the standard exempts in the clear.
Ported from the CanvasNet reader (same owner, MIT) and extended with named crypt filters, `/EFF`, per-stream `/Crypt`
filters, `/Identity`, the signature `/Contents` exemption, tolerant AES decryption, and the PdfKit exception types.

Source file: `src/DemaConsulting.PdfKit.Core/Security/StandardSecurityHandler.cs` (with the `CryptFilterMethod`
enumeration).

#### Data Model

- `CryptFilterMethod` — `None`, `Rc4`, `AesV2`, `AesV3`.
- The handler instance, immutable after creation: `Version`, `Revision`, `Permissions` (signed 32-bit),
  `EncryptMetadata`, `IsOwnerAuthenticated`, `IsAuthenticationDeferred`, `EncryptDictionaryId`, the methods
  `StringMethod`, `StreamMethod`, and
  `EmbeddedFileMethod`, the private file key (empty when authentication is deferred), the crypt filters by name, and
  the optional resolver.
- `Info` — the public `PdfEncryptionInfo` built once at the end of authentication from the validated settings, the
  authentication result, and whether the password tried was empty (see below).
- `EncryptionSettings` — a private record holding the validated dictionary values while authenticating, including the
  handler name, the optional `/SubFilter` name, and the `/AuthEvent` of the crypt filter that `/EFF` selects.
- `MaxNestingDepth` = 128, twice the parser's limit, bounds the decryption walk; each level also makes the stack
  check `PdfFormatException.EnsureSufficientStack`, because decryption runs inside nested object loads.

#### Key Methods

**FromTrailer(trailer, password, resolver)**: returns null without `/Encrypt` (or with `/Encrypt null`); otherwise
resolves the entry (keeping its object identifier when it is a reference), requires a dictionary, reads the first
`/ID` string (empty when missing or unusable), and calls `Create`.

**Create(encryptDictionary, documentId, password, resolver, encryptDictionaryId)**:

1. *Read*: `/Filter` must be `/Standard`. `/V` (default 0) and `/R` must be one of V 1, 2, or 4 with R 2 to 4, or V 5
   with R 5 or 6. `/O` and `/U` must be at least 32 bytes (`/U` 16 bytes for R 3 and 4) or, for R 5 and 6, `/U` 48 bytes
   and `/UE` 32 bytes. For R 5 and 6, `/O` (48 bytes) and `/OE` (32 bytes) are read leniently: missing or short values
   are empty and only mean that there is no owner password path (the user path never uses them); `/P` is a whole number
   from -2^31 to 2^32-1, read modulo 2^32 so the unsigned form works. Every integer entry (`/V`, `/R`, `/P`, `/Length`)
   must be a whole number: a real with a fractional part, or a value outside the range of its field (32-bit for `/V` and
   `/R`), is malformed rather than truncated or wrapped. `/EncryptMetadata false` is honored for V 4 and 5.
2. *Crypt filters* (V 4 and 5): each `/CF` entry's `/CFM` maps to a method — `/None` to `None`, `/V2` and `/AESV2`
   (V 4 only) to `Rc4` and `AesV2`, `/AESV3` (V 5 only) to `AesV3`; `/Identity` is predefined. `/StrF` and `/StmF`
   default to `/Identity`, `/EFF` to the `/StmF` method. V 1 and 2 use `Rc4` for everything.
3. *Key length*: 5 bytes for V 1 and for R 2; `/Length` bits (default 40) for V 2; for V 4, 16 bytes when an AES-128
   filter is selected, otherwise the `/Length` of the stream or string filter definition (bytes when below 40,
   otherwise bits), the dictionary `/Length`, or 128 bits; 32 bytes for V 5. Lengths must be multiples of 8 from 40 to
   128 bits.
4. *Authenticate*: owner password first (R 5 and 6 only when `/O` and `/OE` are long enough to have an owner path), then
   user password, as described in the subsystem design. A document whose owner entries are damaged therefore opens with
   its user password, and the owner password is refused like any wrong password. A password failure is deferred instead
   of reported (`CanDeferAuthentication`) when all of these hold: no password was given, `/V` is 4 or 5, strings
   (`/StrF`) and streams (`/StmF`) are not encrypted (`/Identity` or `/None`), `/EFF` selects a crypt filter that
   encrypts, and that filter's `/AuthEvent` is `/EFOpen` (ISO 32000-2 §7.6.5: the entry is ignored for the `/StmF` and
   `/StrF` filters, so a document that encrypts them still needs the password; the table number of the entry is not
   cited because it could not be verified). The handler is then created with an empty key and
   `IsAuthenticationDeferred`, and its credential is `NotAuthenticated`. Any other failure, and every password that is
   given and wrong, throws as before.
5. *Pad a short V 4 key*: when `/V` is 4 and the authenticated file key is shorter than 16 bytes (RC4 with a crypt
   filter key of 40 to 120 bits), the handler keeps a copy of the key padded with zero bytes to 16 bytes and uses that
   for every object key, as Acrobat and pdf.js do (pdf.js keys the rule on `/V` 4, not on `/R`, and applies it after
   authentication, which used the short key). The standard does not describe the padding; the pdf.js files
   `issue19484_1.pdf` and `issue19484_2.pdf` (a 5-byte and a 6-byte crypt filter key) need it. Every other version
   keeps its key as derived, AESV2 keys are always 16 bytes, and `Info.KeyLengthBits` still reports the declared
   length. The padding is for reading only: `StandardEncryptionWriter` writes `/V` 4 with AESV2 only and never writes
   a short `/V` 4 key.

**Info** (built by the private constructor): `PdfEncryptionInfo` receives the handler name, `/SubFilter` (null when
absent), `/V`, `/R`, the key length in bits (the key length in bytes times 8), the three methods converted to the
public `PdfCryptMethod`, the metadata flag, the signed `/P` value, and the credential: `OwnerPassword` when the owner
check succeeded (an empty password that matches the owner password counts), otherwise `EmptyUserPassword` when the
password tried was null or empty, otherwise `UserPassword`. It reads values the handler already parsed and changes
neither authentication nor decryption.

**DecryptObject(id, value)**: returns the value unchanged for the encryption dictionary's identifier; otherwise walks
it. Strings become new `PdfString` instances with the same format (unless strings use `None`); arrays and dictionaries
are updated in place, skipping only a direct `/Contents` string of a signature dictionary (any other `/Contents` value,
such as an array holding strings, is decrypted like every other value); a stream with `/Type /XRef` is
returned as is; any other stream has its dictionary walked and, when its method is not `None`, is replaced by a new
`PdfStream` with the decrypted data. A signature dictionary is one with `/Type /Sig` or `/DocTimeStamp`, or one with a
direct `/Contents` string and a `/ByteRange` array, which may be direct or indirect. Referenced objects are never
decrypted by this walk (each is decrypted when it is loaded); only `/Type`, a signature's `/ByteRange`, and a stream's
crypt filter entries are resolved through the resolver to classify the value. The direct `/Contents` string is tested
before `/ByteRange` is resolved, so ordinary dictionaries with an indirect `/Contents`, such as pages, load nothing
extra. Limitation: a signature's `/Contents` stored as a separate indirect string object is decrypted when that object
is loaded, because the object alone does not show that it is a signature value and it may be loaded before the
signature dictionary. Signature values are direct in practice, because the `/ByteRange` gap must cover the value inside
the signature dictionary.

**DecryptStreamData(id, dictionary, data)** selects the method: `None` for `/Type /XRef`; for a first filter `/Crypt`,
the filter named by its decode parameters' `/Name` (default `/Identity`; for V 1 and 2 any other name uses RC4); `None`
for `/Type /Metadata` when metadata is not encrypted; the `/EFF` method for `/Type /EmbeddedFile`; otherwise the
`/StmF` method. **DecryptString(id, data)** uses the `/StrF` method.

**Decrypt** applies a method: RC4 with the Algorithm 1 key, AES-128 with the Algorithm 1 key with `sAlT`, AES-256 with
the file key. AES data is the 16-byte initialization vector followed by CBC blocks; only whole blocks are decrypted and
valid PKCS #7 padding (1 to 16 bytes each holding the count) is removed.

**EncryptString(id, data)**, **EncryptStreamData(id, dictionary, data)**, **IsMetadataLeftInClear(dictionary)**, and
**IsSignatureDictionary(dictionary)** are the writing side, used by the object serializer of an encrypted save with a
handler that `Create` made from the dictionary of `StandardEncryptionWriter` and the owner password. **Encrypt** is the
mirror of `Decrypt`: RC4 with the Algorithm 1 key (symmetric), AES-128 with the Algorithm 1 key with `sAlT`, AES-256
with the file key, and for AES a new random 16-byte initialization vector in front of the PKCS #7 padded CBC blocks.
`EncryptStreamData` selects the method with `SelectDefaultStreamMethod`, the type-based half of the reader's rule
(`None` for `/Type /XRef` and for `/Type /Metadata` when metadata is not encrypted, `/EFF` for `/Type /EmbeddedFile`,
otherwise `/StmF`) and ignores a stored `/Crypt` filter, because a written stream no longer names it.
`IsMetadataLeftInClear` is the same metadata condition, for the serializer to mark the stream with the identity crypt
filter. The metadata test is the public static **IsMetadataStream(dictionary, resolver)** (`/Type` resolves to
`/Metadata`, and `/Subtype`, when present, to `/XML`; either may be a reference, followed through the resolver, and a
reference with no resolver does not match), shared by `SelectDefaultStreamMethod`, `IsMetadataLeftInClear`, and the
serializer's decision whether to compress, so that they always agree. `IsSignatureDictionary` is the reader's rule,
public to the serializer, so that a signature's `/Contents` is exempt in both directions.

#### Error Handling

- `PdfPasswordException` — the password is neither the owner nor the user password, or (R 2 to 4) cannot be encoded in
  PDFDocEncoding. The message differs for a missing password and never contains the password.
- `PdfUnsupportedFeatureException` — `/Filter` other than `/Standard` (the message names it), an unsupported `/V` and
  `/R` pair, or a crypt filter method that is unknown or does not belong to the version.
- `PdfFormatException` — `/Encrypt` not a dictionary, `/Filter`, `/R`, `/O` (R 2 to 4), `/U`, `/UE` (R 5 and 6), or `/P`
  missing or of the wrong type, a password value too short, an invalid key length, `/StmF`, `/StrF`, `/EFF`, or a
  stream's `/Crypt` naming an undefined filter, and nesting beyond `MaxNestingDepth` or (as a refusal) beyond what the
  stack space left on the calling thread allows.
- `InvalidOperationException` — an entry the handler needs is an indirect reference and no resolver was given (a
  caller error, consistent with `FilterPipeline`).
- Tolerated without an exception: a missing `/ID` (empty identifier), AES data shorter than the initialization vector
  (empty result), a final partial AES block (ignored), and invalid padding (kept). `/Perms` is not validated.

#### Dependencies

- **StandardKeyDerivation** — password encoding, file keys, password checks, and object keys.
- **.NET BCL** — `Aes` and `RandomNumberGenerator` for encryption.
- **Rc4** — RC4 decryption.
- **PdfDictionary**, **PdfArray**, **PdfName**, **PdfString**, **PdfStream**, **PdfObject** — reading the dictionary and
  rebuilding decrypted values; `IPdfObjectResolver` follows references.
- **PdfException** — `PdfFormatException`, `PdfPasswordException`, and `PdfUnsupportedFeatureException`.

#### Callers

- **ObjectStore** (Document subsystem) — creates the handler from the trailer when a document is opened and
  calls `DecryptObject` for every indirect object loaded from the file body.
- **DocumentWriter** and **ObjectSerializer** (Writing subsystem) — create the handler of an encrypted save and call the
  `Encrypt*` and exemption methods while writing.
