## Security

### Verification Approach

The `Security` subsystem is verified with integration tests in `Security/SecuritySubsystemTests.cs`. Each test drives
the subsystem through its entry point, `StandardSecurityHandler.FromTrailer`, with a trailer and the objects of an
encrypted document, then decrypts objects with `DecryptObject` and asserts on the plain bytes, the reported password
kind, or the reported error. The key derivation and RC4 units are real; nothing is mocked.

The encrypted documents come from two sources that share no code with the subsystem:

- **pypdf fixtures** — seven files generated with Python pypdf, a separate implementation, covering RC4-40
  (revision 2), RC4-128 (revision 3), AES-128 (revision 4), and AES-256 (revisions 5 and 6, including an empty and a
  non-ASCII user password); see `Fixtures/README.md`. They are read with the test-only `FixtureObjectReader`
  (`TestSupport/FixtureObjectReader.cs`), so the tests do not depend on the Parsing subsystem.
- **Independent test encryptor** — `TestSupport/PdfTestEncryptor.cs`, which implements the encrypting direction of
  the standard on its own (ported from the CanvasNet test suite) and covers the configurations pypdf does not write:
  RC4 at other key lengths, RC4 crypt filters, named crypt filters, `/Identity`, and `/EncryptMetadata false`.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- Every pypdf fixture opens with its user password and with its owner password, and its content stream and document
  information string decrypt to the known plain text.
- Documents of every supported revision and cipher built by the test encryptor open with both passwords and their
  strings and streams decrypt.
- A wrong password is reported as `PdfPasswordException`.
- The encryption dictionary, cross-reference streams, metadata with `/EncryptMetadata false`, and identity crypt filter
  streams are returned unchanged.
- The public-key handler is reported as `PdfUnsupportedFeatureException`; a dangling or incomplete encryption
  dictionary as `PdfFormatException`.
- The encryption details of every fixture and of documents of every cipher are reported with the credential used
  (user, owner, or empty user password), the decoded permissions, and `/EncryptMetadata false`.
- The dictionary that `StandardEncryptionWriter` writes for each scheme authenticates both passwords, and what one
  handler encrypts the other decrypts.

### Test Scenarios

**SecuritySubsystem_WriteEncryption_AllSchemes_DictionaryAuthenticatesAndRoundTrips**: for AES-256, AES-128, RC4-128,
and RC4-40, the written dictionary in a trailer with its identifier authenticates the owner and the user password
through `FromTrailer` (reported as owner and not owner), refuses a wrong password, and strings and stream data encrypted
by the owner handler decrypt through the user handler, while a cross-reference stream is left in the clear. This
scenario is tested by `SecuritySubsystem_WriteEncryption_AllSchemes_DictionaryAuthenticatesAndRoundTrips`.

**SecuritySubsystem_PypdfFixtures_Info_ReportsDetailsAndCredential**: five pypdf fixtures (revisions 2 to 6) are opened
with the user and the owner password; the version, revision, algorithm, and key length are as generated, the
permissions agree, and the credential is the password used. This scenario is tested by
`SecuritySubsystem_PypdfFixtures_Info_ReportsDetailsAndCredential`.

**SecuritySubsystem_PypdfFixtures_EmptyUserPassword_ReportsEmptyUserCredential**: the empty-password fixture opens
without a password and reports the empty user password. This scenario is tested by
`SecuritySubsystem_PypdfFixtures_EmptyUserPassword_ReportsEmptyUserCredential`.

**SecuritySubsystem_AllRevisions_Info_ReportsAlgorithmMetadataAndPermissions**: RC4-128 with chosen permissions,
AES-128 without metadata encryption, and AES-256 opened by the owner report their algorithm, permissions, metadata flag,
and credential. This scenario is tested by `SecuritySubsystem_AllRevisions_Info_ReportsAlgorithmMetadataAndPermissions`.

**SecuritySubsystem_PypdfFixtures_UserPassword_DecryptsContentAndInfo**: each of the seven pypdf fixtures opens with
its user password (none for the empty-password file), and its content stream and `/Producer` decrypt. This scenario
is tested by `SecuritySubsystem_PypdfFixtures_UserPassword_DecryptsContentAndInfo`.

**SecuritySubsystem_PypdfFixtures_OwnerPassword_AuthenticatesAsOwner**: each fixture opens with `owner-secret`, is
reported as owner-authenticated, and its content decrypts. This scenario is tested by
`SecuritySubsystem_PypdfFixtures_OwnerPassword_AuthenticatesAsOwner`.

**SecuritySubsystem_PypdfFixtures_WrongPassword_ThrowsPdfPasswordException** (error path): revision 2, 4, and 6
fixtures refuse a wrong password. This scenario is tested by
`SecuritySubsystem_PypdfFixtures_WrongPassword_ThrowsPdfPasswordException`.

**SecuritySubsystem_AllRevisions_UserAndOwnerPasswords_DecryptStringsAndStreams**: ten configurations from
revision 2 to revision 6, including RC4 at 40, 64, and 128 bits, RC4 crypt filters (128, 40, and 48 bits; the short keys
are the padded keys of `/V 4`), and a named AES-128 filter, open
with both passwords and decrypt a stream and the string in its dictionary. This scenario is tested by
`SecuritySubsystem_AllRevisions_UserAndOwnerPasswords_DecryptStringsAndStreams`.

**SecuritySubsystem_EfOpenDocument_NoPassword_DefersAndRefusesEmbeddedFile**: an AES-256 trailer whose strings and
streams use `/Identity` and whose embedded-file crypt filter has `/AuthEvent /EFOpen` opens without a password with a
deferred handler (credential `NotAuthenticated`); the data of an encrypted embedded file is refused with a password
exception and the code `encryption.password-required`, and with the user password it decrypts to the plain text. This
scenario is tested by `SecuritySubsystem_EfOpenDocument_NoPassword_DefersAndRefusesEmbeddedFile`.

**SecuritySubsystem_UnencryptedObjects_LeftInClear**: the encryption dictionary (by identifier), a cross-reference
stream, a metadata stream with `/EncryptMetadata false`, and a stream with a bare `/Crypt` filter are returned
unchanged. This scenario is tested by `SecuritySubsystem_UnencryptedObjects_LeftInClear`.

**SecuritySubsystem_UnsupportedHandler_PublicKeyFixture_ThrowsPdfUnsupportedFeatureException** (error path): the
`encrypted-trailer.pdf` fixture, which names `/Adobe.PubSec`, is refused as unsupported. This scenario is tested by
`SecuritySubsystem_UnsupportedHandler_PublicKeyFixture_ThrowsPdfUnsupportedFeatureException`.

**SecuritySubsystem_MalformedEncryption_ThrowsPdfFormatException** (error path): an `/Encrypt` reference to a missing
object and a dictionary without `/U` are reported as malformed. This scenario is tested by
`SecuritySubsystem_MalformedEncryption_ThrowsPdfFormatException`.
