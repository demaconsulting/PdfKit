### StandardEncryptionWriter

#### Verification Approach

The `StandardEncryptionWriter` unit is verified with unit tests in `Security/StandardEncryptionWriterTests.cs`. The
deterministic dictionaries of the schemes before AES-256 are compared with the dictionaries of the independent test
encryptor `TestSupport/PdfTestEncryptor.cs`, which computes `/O`, `/U`, and the keys with its own code; the random
dictionary of AES-256 is read back by `StandardSecurityHandler` with the user and the owner password and its `/Perms` is
decrypted with the platform AES. Whole saved files are also checked in `Writing/DocumentWriterEncryptionTests.cs` (see
the DocumentWriter unit). In addition, files of every scheme, with and without object streams and metadata encryption,
were opened with `qpdf` (through pikepdf 10.16 with libqpdf 12.4.2), `pypdf` 6.10.2, and a third text extraction tool
with the user and the owner password, with their text, titles, permissions, and streams read correctly; this manual
check is not part of the build.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The `/O`, the significant part of `/U`, and `/P` of RC4-40, RC4-128, and AES-128 equal the independent encryptor's;
  the metadata marker changes `/U` as Algorithm 2 says.
- The AES-256 dictionary has the sizes and entries of revision 6, opens with each password and not with another,
  decrypts `/Perms` to the permissions block, and differs between two calls.
- The permissions word has the reserved bits as the standard requires.
- The options validate their properties when set, hide the passwords in `ToString`, and refuse unencodable legacy
  passwords.

#### Test Scenarios

**StandardEncryptionWriter_CreateDictionary_LegacySchemes_MatchIndependentEncryptor**: the three schemes before AES-256
give the independent encryptor's `/O`, significant `/U`, and `/P`. This scenario is tested by
`StandardEncryptionWriter_CreateDictionary_LegacySchemes_MatchIndependentEncryptor`.

**StandardEncryptionWriter_CreateDictionary_NeverWritesVersion4Rc4** (boundary): for the four schemes, a dictionary of
`/V 4` names only `/AESV2` crypt filters, so a version 4 RC4 key shorter than 16 bytes (which readers pad) is never
written. This scenario is tested by `StandardEncryptionWriter_CreateDictionary_NeverWritesVersion4Rc4`.

**StandardEncryptionWriter_CreateDictionary_Aes128WithoutMetadataEncryption_MatchesIndependentEncryptor**: leaving the
metadata in the clear gives the independent encryptor's `/U`, which differs from the one with encrypted metadata, and
writes `/EncryptMetadata false`. This scenario is tested by
`StandardEncryptionWriter_CreateDictionary_Aes128WithoutMetadataEncryption_MatchesIndependentEncryptor`.

**StandardEncryptionWriter_CreateDictionary_NoOwnerPassword_UsesUserPassword**: a missing and an empty owner password
give the `/O` of an owner password equal to the user password. This scenario is tested by
`StandardEncryptionWriter_CreateDictionary_NoOwnerPassword_UsesUserPassword`.

**StandardEncryptionWriter_CreateDictionary_Aes256_ReadsBackWithBothPasswords**: empty, ASCII, and Unicode passwords,
and an absent owner password, give a revision 6 dictionary of the documented sizes that both passwords open, that
decrypts what the other handler encrypted, and that a wrong password refuses. This scenario is tested by
`StandardEncryptionWriter_CreateDictionary_Aes256_ReadsBackWithBothPasswords`.

**StandardEncryptionWriter_CreateDictionary_Aes256_PermsDecryptsToPermissions**: with and without metadata
encryption, `/Perms` decrypts (AES-256 ECB, file key unwrapped from `/UE`) to the permissions word, four 0xFF bytes,
`T` or `F`, and `adb`. This scenario is tested by
`StandardEncryptionWriter_CreateDictionary_Aes256_PermsDecryptsToPermissions`.

**StandardEncryptionWriter_CreateDictionary_Aes256Twice_DiffersInRandomValues**: two dictionaries for the same options
differ in `/U`, `/UE`, and `/O`, and both authenticate. This scenario is tested by
`StandardEncryptionWriter_CreateDictionary_Aes256Twice_DiffersInRandomValues`.

**StandardEncryptionWriter_ToPermissionsWord_Flags_SetReservedBits** (boundary): six flag combinations from none to all
give the expected signed words with bits 1 and 2 clear and bits 7, 8, and 13 to 32 set. This scenario is tested by
`StandardEncryptionWriter_ToPermissionsWord_Flags_SetReservedBits`.

**StandardEncryptionWriter_CreateDictionary_UnencodablePassword_ThrowsExceptOnAes256** (error path): a user or owner
password with a character PDFDocEncoding lacks is refused for AES-128 and RC4, accepted for AES-256, and null options
are refused. This scenario is tested by
`StandardEncryptionWriter_CreateDictionary_UnencodablePassword_ThrowsExceptOnAes256`.

**PdfEncryptionOptions_DefaultsAndFactories_SetProperties**: the defaults (AES-256, no password, every permission,
encrypted metadata), exposed as `Default`, and the four factories set their properties, and equal options are equal.
This scenario is tested by `PdfEncryptionOptions_DefaultsAndFactories_SetProperties`.

**PdfEncryptionOptions_InvalidValues_ThrowWhenSet** (error path): an undefined scheme, a null user password, and a
permission bit that is not a flag are refused when set, also through the factories. This scenario is tested by
`PdfEncryptionOptions_InvalidValues_ThrowWhenSet`.

**PdfEncryptionOptions_ToString_ShowsSettingsWithoutPasswords**: the text form has the scheme and whether passwords are
set, and never a password. This scenario is tested by `PdfEncryptionOptions_ToString_ShowsSettingsWithoutPasswords`.
