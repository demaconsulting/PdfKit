### StandardSecurityHandler

#### Verification Approach

The `StandardSecurityHandler` unit is verified with unit tests in `Security/StandardSecurityHandlerTests.cs`. The
encryption dictionaries and the encrypted strings and streams come from the independent test encryptor
(`TestSupport/PdfTestEncryptor.cs`); the objects to decrypt are built with the object model, and indirect references
are served by the `TestObjectResolver` double. The handler's documented dependencies (StandardKeyDerivation, Rc4, and
the object model) are real; nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every supported version and revision opens with the user password, the owner password (reported as such), and, when
  the user password is empty, no password.
- Wrong and missing passwords, and revision 2 to 4 passwords outside PDFDocEncoding, throw `PdfPasswordException`
  without revealing the password.
- Strings and streams decrypt with RC4, AES-128, and AES-256, at any nesting, keeping string formats.
- `/StrF`, `/StmF`, `/EFF`, `/Identity`, per-stream `/Crypt` filters, and `/EncryptMetadata false` select the right
  cipher; an undefined filter is `PdfFormatException`.
- The encryption dictionary, cross-reference streams, and signature `/Contents` stay in the clear, including in a
  signature dictionary without `/Type` whose `/ByteRange` is indirect.
- Damaged AES data decrypts as far as it goes; nesting beyond the limit, or beyond what a nearly exhausted stack
  allows, is `PdfFormatException`.
- Trailers without `/Encrypt` give no handler; indirect dictionaries are followed and identified; a missing `/ID` is
  tolerated.
- Unsupported handlers, versions, revisions, and methods throw `PdfUnsupportedFeatureException`; malformed
  dictionaries throw `PdfFormatException`; unsigned `/P` is read as signed.
- What the handler encrypts for writing (strings and stream data, with a random initialization vector for AES) it
  decrypts; the cipher of a written stream follows its type (cross-reference streams and unencrypted metadata stay in
  the clear, even when the stored dictionary names a crypt filter); signature dictionaries are recognized.

#### Test Scenarios

**StandardSecurityHandler_Create_Rc4UserPassword_DecryptsStrings**: revision 2 and revision 3 (40-bit and 128-bit)
documents open with the user password, report version, revision, and permissions, and decrypt a string. This scenario
is tested by `StandardSecurityHandler_Create_Rc4UserPassword_DecryptsStrings`.

**StandardSecurityHandler_Create_OwnerPassword_AuthenticatesAsOwner**: revisions 2 to 6 open with the owner password,
are reported as owner-authenticated, and decrypt. This scenario is tested by
`StandardSecurityHandler_Create_OwnerPassword_AuthenticatesAsOwner`.

**StandardSecurityHandler_Create_EmptyUserPasswordAndNoPassword_Opens** (boundary): revision 3 and 6 documents with
an empty user password open without a password. This scenario is tested by
`StandardSecurityHandler_Create_EmptyUserPasswordAndNoPassword_Opens`.

**StandardSecurityHandler_Create_Revision5Or6DamagedOwnerEntries_UserPasswordOpens** (error path): AES-256 documents of
revisions 5 and 6 with a 32-byte `/O`, no `/O`, or no `/OE` open with the user password, are not owner-authenticated,
and decrypt a string. This scenario is tested by
`StandardSecurityHandler_Create_Revision5Or6DamagedOwnerEntries_UserPasswordOpens`.

**StandardSecurityHandler_Create_OwnerPasswordWithoutOwnerEntry_ThrowsPdfPasswordException** (error path): without
`/O` the owner password is refused as a password failure. This scenario is tested by
`StandardSecurityHandler_Create_OwnerPasswordWithoutOwnerEntry_ThrowsPdfPasswordException`.

**StandardSecurityHandler_Create_WrongOrMissingPassword_ThrowsPdfPasswordException** (error path): revision 2, 4,
and 6 documents refuse a wrong password and no password, with distinct messages that do not contain the password. This
scenario is tested by `StandardSecurityHandler_Create_WrongOrMissingPassword_ThrowsPdfPasswordException`.

**StandardSecurityHandler_Create_LegacyPasswordOutsidePdfDocEncoding_ThrowsPdfPasswordException** (error path): a CJK
password for a revision 3 document is refused. This scenario is tested by
`StandardSecurityHandler_Create_LegacyPasswordOutsidePdfDocEncoding_ThrowsPdfPasswordException`.

**StandardSecurityHandler_DecryptObject_Version4CryptFilters_DecryptsStringsAndStreams**: RC4 and AES-128 crypt
filters, including one with a custom name, decrypt a stream and the string in its dictionary. This scenario is tested
by `StandardSecurityHandler_DecryptObject_Version4CryptFilters_DecryptsStringsAndStreams`.

**StandardSecurityHandler_Create_Version4Rc4ShortKey_PadsKeyToSixteenBytes**: a `/V 4` RC4 document with a crypt filter
key of 40 or 48 bits, whose objects the independent encryptor encrypted with the key zero-padded to 16 bytes, decrypts a
stream and its string, and `Info.KeyLengthBits` is still the declared length (two cases). The test fails when the key is
not padded. This scenario is tested by `StandardSecurityHandler_Create_Version4Rc4ShortKey_PadsKeyToSixteenBytes`.

**StandardSecurityHandler_Create_Version4Rc4ShortKey_AuthenticatesWithUnpaddedKey**: the user and the owner password of
a 40-bit `/V 4` document are told apart, and a wrong password is refused, so authentication uses the short key. This
scenario is tested by `StandardSecurityHandler_Create_Version4Rc4ShortKey_AuthenticatesWithUnpaddedKey`.

**StandardSecurityHandler_Create_Version2Rc4ShortKey_DoesNotPad** (boundary): `/V 2` documents with 40-, 56-, and 96-bit
keys decrypt with the key as derived, so the padding is keyed on `/V 4` only. This scenario is tested by
`StandardSecurityHandler_Create_Version2Rc4ShortKey_DoesNotPad`.

**PdfDocument_Open_Version4Rc4ShortKeyObjectStream_ReadsPageAndContent**: a `/V 4` RC4 document with 40- and 48-bit keys
whose catalog, page tree, and page are in an encrypted object stream (the shape of the pdf.js files `issue19484_1.pdf`
and `issue19484_2.pdf`) opens with the user password with one page, the decrypted content, and the declared key length.
This scenario is tested by `PdfDocument_Open_Version4Rc4ShortKeyObjectStream_ReadsPageAndContent`.

**StandardSecurityHandler_Create_EfOpenEmptyPassword_DefersAuthentication**: a version 4 (AES-128) and a version 5
(AES-256) document whose strings and streams use `/Identity` and whose embedded-file crypt filter has
`/AuthEvent /EFOpen` open without a password with a deferred handler (credential `NotAuthenticated`, not
owner-authenticated); a string and a plain stream pass through unchanged, and the data of an embedded file is refused
with `PdfPasswordException` and the code `encryption.password-required` (two cases). This scenario is tested by
`StandardSecurityHandler_Create_EfOpenEmptyPassword_DefersAuthentication`.

**StandardSecurityHandler_Create_EfOpenDeferred_DecryptStreamThrowsPasswordException** (error path): a stream whose
`/Filter [/Crypt]` names the filter of the embedded files is refused by a deferred handler in `DecryptObject` and
`DecryptStreamData`, and `EncryptStreamData` of an embedded file is refused too, so no data is returned as garbage. This
scenario is tested by `StandardSecurityHandler_Create_EfOpenDeferred_DecryptStreamThrowsPasswordException`.

**StandardSecurityHandler_Create_EfOpenWithPassword_AuthenticatesAndDecryptsEmbeddedFile**: with the user password the
same document is authenticated normally (the credential is the user password, not deferred) and decrypts the embedded
file; a wrong password is refused with `encryption.password-incorrect` instead of being deferred. This scenario is
tested by `StandardSecurityHandler_Create_EfOpenWithPassword_AuthenticatesAndDecryptsEmbeddedFile`.

**StandardSecurityHandler_Create_EfOpenButNotOnlyEmbeddedFiles_StillRequiresPassword** (error path): when the event is
the default `/DocOpen`, or the streams or the strings use the encrypting filter (for which the event is ignored),
opening without a password throws `PdfPasswordException` with the code `encryption.password-required` (three cases).
This scenario is tested by `StandardSecurityHandler_Create_EfOpenButNotOnlyEmbeddedFiles_StillRequiresPassword`.

**StandardSecurityHandler_DecryptObject_Aes256_DecryptsStringsAndStreams**: revision 5 and 6 documents decrypt a
stream and its string with AES-256. This scenario is tested by
`StandardSecurityHandler_DecryptObject_Aes256_DecryptsStringsAndStreams`.

**StandardSecurityHandler_DecryptObject_NestedContainers_DecryptsEveryString**: strings in a nested array and
dictionary decrypt with their hexadecimal format kept; references and numbers are untouched. This scenario is tested
by `StandardSecurityHandler_DecryptObject_NestedContainers_DecryptsEveryString`.

**StandardSecurityHandler_DecryptObject_IdentityStringFilter_LeavesStringsInClear**: with `/StrF /Identity` strings
stay as they are while the stream decrypts. This scenario is tested by
`StandardSecurityHandler_DecryptObject_IdentityStringFilter_LeavesStringsInClear`.

**StandardSecurityHandler_DecryptObject_EncryptMetadataFalse_LeavesMetadataInClear**: a metadata stream is returned
unchanged while a content stream decrypts. This scenario is tested by
`StandardSecurityHandler_DecryptObject_EncryptMetadataFalse_LeavesMetadataInClear`.

**StandardSecurityHandler_IsMetadataStream_DirectAndIndirectEntries_RecognizedConsistently** (boundary, error path): a
direct `/Type /Metadata`, and one whose type and subtype are references, are metadata; a reference without a resolver, a
subtype other than `/XML`, another type, and an empty dictionary are not; a null dictionary is an
`ArgumentNullException`. This scenario is tested by
`StandardSecurityHandler_IsMetadataStream_DirectAndIndirectEntries_RecognizedConsistently`.

**StandardSecurityHandler_DecryptObject_EmbeddedFileFilter_DecryptsOnlyEmbeddedFiles**: with `/StmF /Identity` and
`/EFF` naming the AES filter, only the embedded file stream decrypts. This scenario is tested by
`StandardSecurityHandler_DecryptObject_EmbeddedFileFilter_DecryptsOnlyEmbeddedFiles`.

**StandardSecurityHandler_DecryptStreamData_CryptFilterName_SelectsNamedFilter**: a `/Crypt` filter naming the AES
filter decrypts; a bare `/Crypt` and `/Name /Identity` leave the data alone. This scenario is tested by
`StandardSecurityHandler_DecryptStreamData_CryptFilterName_SelectsNamedFilter`.

**StandardSecurityHandler_DecryptStreamData_UndefinedCryptFilter_ThrowsPdfFormatException** (error path): a
`/Crypt` filter naming an undefined filter is malformed. This scenario is tested by
`StandardSecurityHandler_DecryptStreamData_UndefinedCryptFilter_ThrowsPdfFormatException`.

**StandardSecurityHandler_DecryptObject_ExemptObjects_LeftInClear**: the encryption dictionary (by identifier), a
cross-reference stream with its `/ID`, and a signature's `/Contents` stay unchanged while the signature's other string
decrypts. This scenario is tested by `StandardSecurityHandler_DecryptObject_ExemptObjects_LeftInClear`.

**StandardSecurityHandler_DecryptObject_SignatureWithIndirectByteRange_LeavesContentsInClear** (boundary): a signature
dictionary without `/Type` whose `/ByteRange` is a reference to an array is still recognized: its `/Contents` stays
unchanged, the reference is kept, and the signer name decrypts. This scenario is tested by
`StandardSecurityHandler_DecryptObject_SignatureWithIndirectByteRange_LeavesContentsInClear`.

**StandardSecurityHandler_DecryptObject_SignatureWithNonStringContents_DecryptsNestedStrings** (error path): a
signature whose `/Contents` is an array holding an encrypted string has that string decrypted, because only a direct
string is exempt. This scenario is tested by
`StandardSecurityHandler_DecryptObject_SignatureWithNonStringContents_DecryptsNestedStrings`.

**StandardSecurityHandler_DecryptString_DamagedAesData_DecryptsAvailableBlocks** (error path): AES data shorter than the
initialization vector yields nothing; data with a partial last block and data without its padding block yield the whole
blocks. This scenario is tested by `StandardSecurityHandler_DecryptString_DamagedAesData_DecryptsAvailableBlocks`.

**StandardSecurityHandler_DecryptObject_NestingBeyondLimit_ThrowsPdfFormatException** (boundary): 129 nested arrays are
refused. This scenario is tested by `StandardSecurityHandler_DecryptObject_NestingBeyondLimit_ThrowsPdfFormatException`.

**StandardSecurityHandler_DecryptObject_StackNearlyExhausted_ThrowsPdfFormatException** (boundary): a string inside
two arrays decrypted with the stack nearly exhausted is refused with a `PdfFormatException` marked as a refusal. This
scenario is tested by `StandardSecurityHandler_DecryptObject_StackNearlyExhausted_ThrowsPdfFormatException`.

**StandardSecurityHandler_FromTrailer_EncryptEntries_CreatesHandlerWhenEncrypted**: a trailer with an indirect
`/Encrypt` gives a handler that knows the dictionary's identifier; a trailer without one gives none. This scenario is
tested by `StandardSecurityHandler_FromTrailer_EncryptEntries_CreatesHandlerWhenEncrypted`.

**StandardSecurityHandler_FromTrailer_MissingId_UsesEmptyIdentifier** (boundary): a trailer with a direct encryption
dictionary and no `/ID` opens. This scenario is tested by
`StandardSecurityHandler_FromTrailer_MissingId_UsesEmptyIdentifier`.

**StandardSecurityHandler_FromTrailer_InvalidEncryptEntry_Throws** (error path): an `/Encrypt` number is malformed and
an `/Encrypt` reference without a resolver is a caller error. This scenario is tested by
`StandardSecurityHandler_FromTrailer_InvalidEncryptEntry_Throws`.

**StandardSecurityHandler_Create_PublicKeyHandler_ThrowsPdfUnsupportedFeatureException** (error path): an
`/Adobe.PubSec` dictionary is unsupported, and the message names it. This scenario is tested by
`StandardSecurityHandler_Create_PublicKeyHandler_ThrowsPdfUnsupportedFeatureException`.

**StandardSecurityHandler_Create_UnsupportedVersionOrRevision_ThrowsPdfUnsupportedFeatureException** (error path):
six unsupported `/V` and `/R` pairs are refused. This scenario is tested by
`StandardSecurityHandler_Create_UnsupportedVersionOrRevision_ThrowsPdfUnsupportedFeatureException`.

**StandardSecurityHandler_Create_UnsupportedCryptFilterMethod_ThrowsPdfUnsupportedFeatureException** (error path):
`/AESV3` under version 4 and an unknown method are refused. This scenario is tested by
`StandardSecurityHandler_Create_UnsupportedCryptFilterMethod_ThrowsPdfUnsupportedFeatureException`.

**StandardSecurityHandler_Create_MalformedDictionary_ThrowsPdfFormatException** (error path): fourteen defects — no
`/Filter`, `/R`, `/O`, `/U`, or `/P`, a short `/O`, a non-numeric `/P`, a 44-bit key, a fractional `/P`, a `/P` above
or below the 32-bit range, an `/R` that would wrap to a valid value, a fractional `/Length`, and an undefined
`/StmF` — are
malformed. This scenario is tested by `StandardSecurityHandler_Create_MalformedDictionary_ThrowsPdfFormatException`.

**StandardSecurityHandler_Create_UnsignedPermissions_ReadAsSigned** (boundary): `/P` written as an unsigned number
authenticates and is reported as the signed value. This scenario is tested by
`StandardSecurityHandler_Create_UnsignedPermissions_ReadAsSigned`.

**StandardSecurityHandler_Info_Rc4Document_ReportsRc4WithKeyLength**: RC4 documents of revision 2 (40 bits) and revision
3 (64 and 128 bits) report the handler, version, revision, key length, RC4 for every method, and encrypted metadata.
This scenario is tested by `StandardSecurityHandler_Info_Rc4Document_ReportsRc4WithKeyLength`.

**StandardSecurityHandler_Info_CryptFilterDocument_ReportsAlgorithm**: RC4 and AES-128 crypt filters (revision 4) and
AES-256 (revisions 5 and 6) report the algorithm, key length, and method. This scenario is tested by
`StandardSecurityHandler_Info_CryptFilterDocument_ReportsAlgorithm`.

**StandardSecurityHandler_Info_IdentityFilters_ReportsNoCipher** (boundary): identity streams with AES strings report
AES-128 with clear streams, and identity everywhere reports no algorithm. This scenario is tested by
`StandardSecurityHandler_Info_IdentityFilters_ReportsNoCipher`.

**StandardSecurityHandler_Info_Credentials_ReportsOwnerUserAndEmptyUser**: the owner password, a non-empty user
password, a null and an empty password for an empty user password, and the owner password of such a document report
owner, user, empty user, empty user, and owner. This scenario is tested by
`StandardSecurityHandler_Info_Credentials_ReportsOwnerUserAndEmptyUser`.

**StandardSecurityHandler_Info_Permissions_DecodesFlagsAndRawValue** (boundary): print, copy, and high-quality print
written signed and as an unsigned number decode to the same flags and the same negative raw value. This scenario is
tested by `StandardSecurityHandler_Info_Permissions_DecodesFlagsAndRawValue`.

**StandardSecurityHandler_Encrypt_StringsAndStreams_RoundTripThroughDecrypt**: for handlers of RC4-40, RC4-128, AES-128,
and AES-256 dictionaries written by `StandardEncryptionWriter`, a string and stream data are encrypted (not equal to the
plain text), decrypt to it, the AES output is the initialization vector plus whole padded blocks and differs between two
calls, the RC4 output has the plain length, and the per-object schemes decrypt another object's data differently. This
scenario is tested by `StandardSecurityHandler_Encrypt_StringsAndStreams_RoundTripThroughDecrypt`.

**StandardSecurityHandler_EncryptStreamData_ByStreamType_ClearOrEncrypted**: with and without metadata encryption, the
cross-reference stream and the unencrypted metadata are returned as they are and reported by `IsMetadataLeftInClear`,
while other streams, encrypted metadata, and a stream whose stored dictionary names the identity crypt filter are
encrypted; null arguments are refused. This scenario is tested by
`StandardSecurityHandler_EncryptStreamData_ByStreamType_ClearOrEncrypted`.

**StandardSecurityHandler_IsSignatureDictionary_SignatureAndOthers_RecognizedByTypeOrByteRange**: a dictionary of type
`/Sig`, and one with a direct hexadecimal `/Contents` and a `/ByteRange`, are signature dictionaries; one with a
`/Contents` string alone is not. This scenario is tested by
`StandardSecurityHandler_IsSignatureDictionary_SignatureAndOthers_RecognizedByTypeOrByteRange`.

**StandardSecurityHandler_Info_EncryptMetadataFalseAndSubFilter_AreReported**: `/EncryptMetadata false` and a
`/SubFilter` name are reported. This scenario is tested by
`StandardSecurityHandler_Info_EncryptMetadataFalseAndSubFilter_AreReported`.
