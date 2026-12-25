### StandardKeyDerivation

![Security Structure](SecurityView.svg)

#### Purpose

The `StandardKeyDerivation` unit holds the key derivation and password algorithms of the Standard security handler
(ISO 32000-2 §7.6.4) as pure functions over bytes. Keeping them apart from the dictionary handling lets each algorithm
be verified against independently computed values and the pypdf-generated fixtures. Ported from the CanvasNet reader
(same owner, MIT) and extended with PDFDocEncoding passwords, the SASLprep preparation of revision 5 and 6 passwords,
and the encrypting direction of Algorithm 3.

Source file: `src/DemaConsulting.PdfKit.Core/Security/StandardKeyDerivation.cs`.

#### Data Model

The unit is a static class. Its only state is read-only data built once: the 32-byte password padding string, the
`sAlT` bytes, the four `0xFF` bytes of the unencrypted-metadata marker, and a table from characters to PDFDocEncoding
codes built by decoding every byte with `PdfDocEncoding` (so encoding and decoding cannot disagree). Named constants
give the value lengths: 32 (padded password, revision 2 to 4 `/O` and `/U`), 16 (compared part of `/U`), 127 (longest
revision 5 and 6 password), 48 (revision 5 and 6 `/O` and `/U`: 32-byte hash, 8-byte validation salt, 8-byte key salt),
and 32 (AES-256 key, `/OE`, `/UE`).

#### Key Methods

**TryEncodeLegacyPassword(string? password, out byte[]? bytes)**: encodes a revision 2 to 4 password in
PDFDocEncoding; returns false when a character has no code. **PadPassword(`ReadOnlySpan<byte>`)** then pads or
truncates it to 32 bytes with the padding string (Algorithm 2 step a).

**EncodeUnicodePassword(string? password)**: prepares a revision 5 or 6 password with the mapping and normalization
steps of SASLprep (RFC 4013): non-ASCII spaces (RFC 3454 table C.1.2) become U+0020, characters "commonly mapped to
nothing" (table B.1) are removed, and the text is normalized to NFKC; the UTF-8 bytes are truncated to 127 bytes. The
prohibited-character and bidirectional checks only reject passwords and are not applied; such a password simply fails
to authenticate. Text with an unpaired surrogate, which cannot be normalized, is used as given.

**ComputeFileKey(paddedPassword, ownerValue, permissions, documentId, keyLength, revision, encryptMetadata)**:
Algorithm 2. MD5 of the padded password, `/O`, `/P` (4 bytes, little-endian), the document identifier, and — for
revision 4 with unencrypted metadata — four `0xFF` bytes; for revision 3 and later the first n bytes are rehashed 50
times; the key is the first n bytes.

**ComputeUserValue(fileKey, documentId, revision)** and **IsUserPasswordKey(fileKey, userValue, documentId,
revision)**: Algorithms 4 and 5 compute the `/U` value (revision 2: RC4 of the padding string; revisions 3 and 4: MD5
of the padding string and identifier, then RC4 with the key and its 19 variants); Algorithm 6 compares it with `/U` in
constant time — 32 bytes for revision 2, the first 16 bytes for revisions 3 and 4, because the rest is arbitrary.

**ComputeOwnerValue(paddedOwner, paddedUser, keyLength, revision)** and **RecoverUserPassword(paddedOwner,
ownerValue, keyLength, revision)**: Algorithm 3 derives the owner key (MD5 of the padded owner password, rehashed 50
times for revision 3 and later) and encrypts the padded user password with it (once, or with round keys 0 to 19);
Algorithm 7 decrypts `/O` with round keys 19 down to 0 to recover the padded user password, which the caller then
checks with Algorithms 2 and 6.

**ComputeObjectKey(fileKey, id, aes)**: Algorithm 1. MD5 of the file key, the low three bytes of the object number and
the low two bytes of the generation (little-endian), and `sAlT` for AES-128; the key is the first `min(n + 5, 16)`
bytes.

**ComputeHash(password, salt, userValue, revision)**: Algorithm 2.B. SHA-256 of password, salt, and user value; for
revision 5 that is the hash. For revision 6, rounds repeat: 64 copies of (password, K, user value) are encrypted with
AES-128-CBC (key: the first 16 bytes of K, initialization vector: the next 16), the sum of the first 16 encrypted bytes
modulo 3 selects SHA-256, SHA-384, or SHA-512 for the next K, and the loop ends after at least 64 rounds once the last
encrypted byte is at most the round number minus 32. K keeps its full length between rounds; only the result is
truncated to 32 bytes. A defensive limit of 320 rounds guards the loop.

**TryComputeFileKeyFromUserPassword** and **TryComputeFileKeyFromOwnerPassword**: Algorithm 2.A. The hash with the
validation salt (and, for the owner, the 48-byte `/U`) must equal the stored hash (constant-time comparison); the hash
with the key salt is then the AES-256 key that decrypts `/UE` or `/OE` (CBC, zero initialization vector, no padding)
into the file key. A mismatch returns null.

**ComputeUnicodePasswordValues(password, fileKey, userValue, revision)**: Algorithms 8 and 9, the writing counterparts
of Algorithm 2.A. Two random 8-byte salts (`RandomNumberGenerator`), the validation salt and the key salt; the value is
the hash of the password, the validation salt, and (for the owner) the 48-byte `/U`, followed by both salts; the
encrypted key is the file key encrypted with AES-256 (CBC, zero initialization vector, no padding) under the hash with
the key salt. Returns the 48-byte `/U` or `/O` and the 32-byte `/UE` or `/OE`.

**ComputePermsValue(permissions, encryptMetadata, fileKey)**: Algorithm 10. The 16-byte block is `/P` (little-endian),
four 0xFF bytes, `T` or `F`, `adb`, and four random bytes, encrypted with the file key in AES-256 ECB mode without
padding. ECB is what the standard prescribes for this single block; the Sonar rules for the mode (S5542, S5547) are
suppressed on this method with that justification.

#### Error Handling

The algorithms validate their arguments: wrong value lengths throw `ArgumentException`, and a revision or key length
out of range throws `ArgumentOutOfRangeException`. These are caller errors; the security handler validates the
dictionary first. A wrong password is not an error here: `IsUserPasswordKey` returns false and the `TryCompute…`
methods return null. `ComputeHash` throws `PdfFormatException` if the revision 6 loop exceeds its limit, which a
correct AES makes impossible.

MD5 and RC4 are mandated by revisions 2 to 4, for reading and for writing the schemes of the same revisions; the Sonar
weak-hash rule (S4790) is suppressed on exactly the methods that call MD5, each with that justification.

#### Dependencies

- **Rc4** — Algorithms 3, 4, 5, and 7.
- **.NET BCL** — `RandomNumberGenerator`, `Aes`, and the hash functions.
- **PdfString** — `PdfDocEncoding`, to build the password encoding table.
- **PdfObject** — `PdfObjectId` for Algorithm 1.
- **PdfException** — `PdfFormatException`.

#### Callers

- **StandardSecurityHandler** — authentication and per-object keys.
- **StandardEncryptionWriter** — the writing algorithms (3, 4, 5, 8, 9, and 10) and Algorithm 2 for the dictionary of a
  save.
