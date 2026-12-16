### StandardKeyDerivation

#### Verification Approach

The `StandardKeyDerivation` unit is verified with unit tests in `Security/StandardKeyDerivationTests.cs`. The unit is
a set of pure functions, so no mocking is used. Expected values come from sources that share no code with the unit:

- the independent test encryptor `TestSupport/PdfTestEncryptor.cs`, which computes `/O`, `/U`, `/OE`, `/UE`, file
  keys, and encrypted data from the standard on its own;
- the encryption dictionaries of the pypdf-generated fixtures (revisions 2 to 6), read with the test-only
  `TestSupport/FixtureObjectReader.cs`;
- the .NET SHA-256 and AES implementations for the revision 5 hash and for AES object-key decryption;
- Unicode facts for the password encodings (PDFDocEncoding codes, NFKC forms).

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- PDFDocEncoding passwords encode to their codes; unrepresentable characters fail; padding and truncation give 32
  bytes.
- Revision 5 and 6 passwords are mapped, NFKC-normalized, UTF-8 encoded, and truncated to 127 bytes.
- Algorithm 2 file keys, Algorithm 3 owner values, and Algorithm 7 recovery match the independent encryptor, including
  `/EncryptMetadata false`; Algorithm 6 accepts only the right key.
- The pypdf revision 2 to 4 values authenticate the user password and recover it with the owner password.
- Algorithm 1 object keys (RC4 and AES-128) decrypt independently encrypted data.
- The writing counterparts of revision 5 and 6 (`/U`, `/UE`, `/O`, `/OE`, and `/Perms`) are read back by the checks of
  the unit with the right password only, use random salts, and `/Perms` decrypts to the permissions block.
- Revision 5 and 6 file keys are recovered from both passwords, for the encryptor and for every pypdf fixture,
  including the empty and the non-ASCII password; a wrong password yields none.
- Invalid arguments throw `ArgumentException` or `ArgumentOutOfRangeException`.

#### Test Scenarios

**StandardKeyDerivation_TryEncodeLegacyPassword_PdfDocEncodingCharacters_EncodesCodes**: ASCII, the euro sign, the
bullet, and e acute encode to `61 A0 80 E9`. This scenario is tested by
`StandardKeyDerivation_TryEncodeLegacyPassword_PdfDocEncodingCharacters_EncodesCodes`.

**StandardKeyDerivation_TryEncodeLegacyPassword_UnrepresentableCharacter_ReturnsFalse** (error path): a CJK
character cannot be encoded. This scenario is tested by
`StandardKeyDerivation_TryEncodeLegacyPassword_UnrepresentableCharacter_ReturnsFalse`.

**StandardKeyDerivation_TryEncodeLegacyPassword_Null_ReturnsEmpty** (boundary): no password encodes as empty. This
scenario is tested by `StandardKeyDerivation_TryEncodeLegacyPassword_Null_ReturnsEmpty`.

**StandardKeyDerivation_EncodeUnicodePassword_SpacesAndInvisibleCharacters_MapsToSpaceOrNothing**: a no-break space
becomes a space and a soft hyphen disappears. This scenario is tested by
`StandardKeyDerivation_EncodeUnicodePassword_SpacesAndInvisibleCharacters_MapsToSpaceOrNothing`.

**StandardKeyDerivation_EncodeUnicodePassword_CompatibilityAndCombiningCharacters_NormalizesNfkc**: a ligature, a
Roman numeral, and a combining accent normalize to `fiIV` and a composed e acute. This scenario is tested by
`StandardKeyDerivation_EncodeUnicodePassword_CompatibilityAndCombiningCharacters_NormalizesNfkc`.

**StandardKeyDerivation_EncodeUnicodePassword_LongPassword_TruncatesTo127Bytes** (boundary): 200 characters give 127
bytes, and no password gives none. This scenario is tested by
`StandardKeyDerivation_EncodeUnicodePassword_LongPassword_TruncatesTo127Bytes`.

**StandardKeyDerivation_PadPassword_ShortAndLongPasswords_Gives32Bytes** (boundary): empty, short, and 40-byte
passwords pad or truncate to 32 bytes. This scenario is tested by
`StandardKeyDerivation_PadPassword_ShortAndLongPasswords_Gives32Bytes`.

**StandardKeyDerivation_ComputeFileKey_UserPassword_MatchesIndependentEncryptor**: revision 2 (40-bit) and revision 3
(56-bit and 128-bit) file keys match the encryptor. This scenario is tested by
`StandardKeyDerivation_ComputeFileKey_UserPassword_MatchesIndependentEncryptor`.

**StandardKeyDerivation_ComputeFileKey_EncryptMetadataFalse_MatchesIndependentEncryptor**: a revision 4 key with
unencrypted metadata matches only when the marker is included. This scenario is tested by
`StandardKeyDerivation_ComputeFileKey_EncryptMetadataFalse_MatchesIndependentEncryptor`.

**StandardKeyDerivation_IsUserPasswordKey_RightAndWrongKeys_AcceptsOnlyRightKey** (error path): revision 2 and 3
checks accept the file key and reject a different key; the revision 3 `/U` carries arbitrary trailing padding. This
scenario is tested by `StandardKeyDerivation_IsUserPasswordKey_RightAndWrongKeys_AcceptsOnlyRightKey`.

**StandardKeyDerivation_ComputeOwnerValue_Passwords_MatchesIndependentEncryptor**: revision 2 and 3 owner values match
the encryptor. This scenario is tested by
`StandardKeyDerivation_ComputeOwnerValue_Passwords_MatchesIndependentEncryptor`.

**StandardKeyDerivation_RecoverUserPassword_OwnerAndWrongPasswords_RecoversOnlyWithOwner** (error path): the owner
password recovers the padded user password; a wrong password does not. This scenario is tested by
`StandardKeyDerivation_RecoverUserPassword_OwnerAndWrongPasswords_RecoversOnlyWithOwner`.

**StandardKeyDerivation_ComputeFileKey_PypdfFixtures_AuthenticatesPasswords**: for the pypdf revision 2, 3, and 4
files (with unsigned `/P`), the user password authenticates and the owner password recovers it. This scenario is
tested by `StandardKeyDerivation_ComputeFileKey_PypdfFixtures_AuthenticatesPasswords`.

**StandardKeyDerivation_ComputeObjectKey_Rc4_DecryptsIndependentCiphertext**: the 10-byte object key of a 40-bit
file key decrypts an encryptor string of object 7, generation 2. This scenario is tested by
`StandardKeyDerivation_ComputeObjectKey_Rc4_DecryptsIndependentCiphertext`.

**StandardKeyDerivation_ComputeObjectKey_Aes_DecryptsIndependentCiphertext**: the 16-byte AES object key decrypts an
encryptor string with .NET AES and differs from the RC4 key. This scenario is tested by
`StandardKeyDerivation_ComputeObjectKey_Aes_DecryptsIndependentCiphertext`.

**StandardKeyDerivation_TryComputeFileKey_UnicodePasswords_MatchesIndependentEncryptor** (error path): revision 5
and 6 keys are recovered from both passwords; a wrong password gives null. This scenario is tested by
`StandardKeyDerivation_TryComputeFileKey_UnicodePasswords_MatchesIndependentEncryptor`.

**StandardKeyDerivation_TryComputeFileKey_PypdfFixtures_AuthenticatesBothPasswords**: the pypdf revision 5 and 6
files, including the empty and non-ASCII user passwords, give the same 32-byte key from both passwords. This scenario
is tested by `StandardKeyDerivation_TryComputeFileKey_PypdfFixtures_AuthenticatesBothPasswords`.

**StandardKeyDerivation_ComputeHash_Revision5_IsSha256**: the revision 5 hash equals .NET SHA-256 of the inputs. This
scenario is tested by `StandardKeyDerivation_ComputeHash_Revision5_IsSha256`.

**StandardKeyDerivation_ComputeUnicodePasswordValues_ReadBackByFileKeyAlgorithms**: for revisions 5 and 6, the user
and owner values and encrypted keys have the sizes 48 and 32, unwrap the file key with their own password through
`TryComputeFileKeyFromUserPassword` and `TryComputeFileKeyFromOwnerPassword` and not with the other, differ between two
calls (random salts), and wrong key and value lengths and a revision other than 5 or 6 are rejected. This scenario is
tested by `StandardKeyDerivation_ComputeUnicodePasswordValues_ReadBackByFileKeyAlgorithms`.

**StandardKeyDerivation_ComputePermsValue_DecryptsToPermissionsBlock**: `/Perms` is 16 bytes that decrypt with the file
key in AES-256 ECB mode to the permissions word, four 0xFF bytes, the metadata flag, and `adb`, two values differ in
their random bytes, and a 16-byte key is rejected. This scenario is tested by
`StandardKeyDerivation_ComputePermsValue_DecryptsToPermissionsBlock`.

**StandardKeyDerivation_InvalidArguments_ThrowArgumentExceptions** (error path): wrong revisions, key lengths, and
value lengths are rejected. This scenario is tested by `StandardKeyDerivation_InvalidArguments_ThrowArgumentExceptions`.
