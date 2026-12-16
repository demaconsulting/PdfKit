using System.Security.Cryptography;
using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Security;

namespace DemaConsulting.PdfKit.Core.Tests.Security;

/// <summary>
///     Unit tests for the StandardKeyDerivation unit.
/// </summary>
/// <remarks>
///     Expected values come from the independent test encryptor (<see cref="PdfTestEncryptor"/>) and from
///     the encryption dictionaries of the pypdf-generated fixtures, read with the test-only
///     <see cref="FixtureObjectReader"/>; neither shares code with the unit.
/// </remarks>
public class StandardKeyDerivationTests
{
    /// <summary>
    ///     Proves that characters of PDFDocEncoding, including those outside Latin-1, encode to their codes.
    /// </summary>
    [Fact]
    public void StandardKeyDerivation_TryEncodeLegacyPassword_PdfDocEncodingCharacters_EncodesCodes()
    {
        // Arrange: ASCII, the euro sign (0xA0), the bullet (0x80), and e acute (0xE9)
        const string password = "a\u20AC\u2022\u00E9";

        // Act: encode
        var success = StandardKeyDerivation.TryEncodeLegacyPassword(password, out var bytes);

        // Assert: one PDFDocEncoding code per character
        Assert.True(success);
        Assert.Equal(new byte[] { 0x61, 0xA0, 0x80, 0xE9 }, bytes);
    }

    /// <summary>
    ///     Proves that a character PDFDocEncoding cannot represent makes encoding fail.
    /// </summary>
    [Fact]
    public void StandardKeyDerivation_TryEncodeLegacyPassword_UnrepresentableCharacter_ReturnsFalse()
    {
        // Arrange: a CJK character
        const string password = "pw\u5BC6";

        // Act: try to encode
        var success = StandardKeyDerivation.TryEncodeLegacyPassword(password, out var bytes);

        // Assert: encoding fails without output
        Assert.False(success);
        Assert.Null(bytes);
    }

    /// <summary>
    ///     Proves that a null password encodes as the empty password.
    /// </summary>
    [Fact]
    public void StandardKeyDerivation_TryEncodeLegacyPassword_Null_ReturnsEmpty()
    {
        // Act: encode no password
        var success = StandardKeyDerivation.TryEncodeLegacyPassword(null, out var bytes);

        // Assert: the empty password
        Assert.True(success);
        Assert.Empty(bytes!);
    }

    /// <summary>
    ///     Proves that SASLprep mapping turns non-ASCII spaces into spaces and removes invisible characters.
    /// </summary>
    [Fact]
    public void StandardKeyDerivation_EncodeUnicodePassword_SpacesAndInvisibleCharacters_MapsToSpaceOrNothing()
    {
        // Arrange: a no-break space and a soft hyphen
        const string password = "a\u00A0b\u00ADc";

        // Act: encode
        var bytes = StandardKeyDerivation.EncodeUnicodePassword(password);

        // Assert: "a bc" in UTF-8
        Assert.Equal("a bc"u8.ToArray(), bytes);
    }

    /// <summary>
    ///     Proves that the password is normalized to Unicode form NFKC before UTF-8 encoding.
    /// </summary>
    [Fact]
    public void StandardKeyDerivation_EncodeUnicodePassword_CompatibilityAndCombiningCharacters_NormalizesNfkc()
    {
        // Arrange: the fi ligature, the Roman numeral four, and e followed by a combining acute accent
        const string password = "\uFB01\u2163e\u0301";

        // Act: encode
        var bytes = StandardKeyDerivation.EncodeUnicodePassword(password);

        // Assert: "fiIV" and the composed e acute, in UTF-8
        Assert.Equal(Encoding.UTF8.GetBytes("fiIV\u00E9"), bytes);
    }

    /// <summary>
    ///     Proves that a long password is truncated to 127 UTF-8 bytes and a null password is empty.
    /// </summary>
    [Fact]
    public void StandardKeyDerivation_EncodeUnicodePassword_LongPassword_TruncatesTo127Bytes()
    {
        // Arrange: 200 ASCII characters
        var password = new string('a', 200);

        // Act: encode it and no password
        var bytes = StandardKeyDerivation.EncodeUnicodePassword(password);
        var empty = StandardKeyDerivation.EncodeUnicodePassword(null);

        // Assert: 127 bytes, and nothing for no password
        Assert.Equal(127, bytes.Length);
        Assert.Empty(empty);
    }

    /// <summary>
    ///     Proves that passwords are padded with the standard padding string and truncated to 32 bytes.
    /// </summary>
    [Fact]
    public void StandardKeyDerivation_PadPassword_ShortAndLongPasswords_Gives32Bytes()
    {
        // Arrange: the empty password, a short one, and one of 40 bytes
        var padding = StandardKeyDerivation.PasswordPadding.ToArray();
        var longPassword = Enumerable.Range(0, 40).Select(i => (byte)i).ToArray();

        // Act: pad them
        var empty = StandardKeyDerivation.PadPassword([]);
        var shortPadded = StandardKeyDerivation.PadPassword("abc"u8);
        var longPadded = StandardKeyDerivation.PadPassword(longPassword);

        // Assert: the padding string, the password followed by the padding, and the first 32 bytes
        Assert.Equal(0x28, padding[0]);
        Assert.Equal(padding, empty);
        Assert.Equal([.. "abc"u8.ToArray(), .. padding[..29]], shortPadded);
        Assert.Equal(longPassword[..32], longPadded);
    }

    /// <summary>
    ///     Proves that the Algorithm 2 file key matches the independent encryptor for revisions 2 and 3.
    /// </summary>
    /// <param name="revision">The revision.</param>
    /// <param name="keyBits">The key length in bits.</param>
    [Theory]
    [InlineData(2, 40)]
    [InlineData(3, 56)]
    [InlineData(3, 128)]
    public void StandardKeyDerivation_ComputeFileKey_UserPassword_MatchesIndependentEncryptor(int revision, int keyBits)
    {
        // Arrange: a document encrypted by the test encryptor
        var encryptor = PdfTestEncryptor.CreateRc4(revision, keyBits, "user", "owner");
        var owner = GetBytes(encryptor.EncryptDictionary, "O");

        // Act: derive the key from the padded user password
        var key = StandardKeyDerivation.ComputeFileKey(
            StandardKeyDerivation.PadPassword("user"u8), owner, PdfTestEncryptor.DefaultPermissions,
            PdfTestEncryptor.DocumentId, keyBits / 8, revision, encryptMetadata: true);

        // Assert: the key the encryptor used
        Assert.Equal(encryptor.FileKey, key);
    }

    /// <summary>
    ///     Proves that revision 4 with <c>/EncryptMetadata false</c> derives a different key, which matches the
    ///     independent encryptor.
    /// </summary>
    [Fact]
    public void StandardKeyDerivation_ComputeFileKey_EncryptMetadataFalse_MatchesIndependentEncryptor()
    {
        // Arrange: revision 4 documents with and without encrypted metadata
        var clear = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", encryptMetadata: false);
        var owner = GetBytes(clear.EncryptDictionary, "O");
        var padded = StandardKeyDerivation.PadPassword("user"u8);

        // Act: derive the key with each flag value
        var withMarker = StandardKeyDerivation.ComputeFileKey(
            padded, owner, PdfTestEncryptor.DefaultPermissions, PdfTestEncryptor.DocumentId, 16, 4, encryptMetadata: false);
        var withoutMarker = StandardKeyDerivation.ComputeFileKey(
            padded, owner, PdfTestEncryptor.DefaultPermissions, PdfTestEncryptor.DocumentId, 16, 4, encryptMetadata: true);

        // Assert: only the matching flag yields the encryptor's key
        Assert.Equal(clear.FileKey, withMarker);
        Assert.NotEqual(clear.FileKey, withoutMarker);
    }

    /// <summary>
    ///     Proves that the user password check (Algorithms 4 to 6) accepts the right key and rejects a wrong one,
    ///     for revision 2 (all 32 bytes) and revision 3 (16 bytes followed by arbitrary padding).
    /// </summary>
    /// <param name="revision">The revision.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void StandardKeyDerivation_IsUserPasswordKey_RightAndWrongKeys_AcceptsOnlyRightKey(int revision)
    {
        // Arrange: a document and its /U value
        var encryptor = PdfTestEncryptor.CreateRc4(revision, revision == 2 ? 40 : 128, "user", "owner");
        var user = GetBytes(encryptor.EncryptDictionary, "U");
        var wrongKey = encryptor.FileKey.Select(b => (byte)(b ^ 0x80)).ToArray();

        // Act: check both keys
        var right = StandardKeyDerivation.IsUserPasswordKey(encryptor.FileKey, user, PdfTestEncryptor.DocumentId, revision);
        var wrong = StandardKeyDerivation.IsUserPasswordKey(wrongKey, user, PdfTestEncryptor.DocumentId, revision);

        // Assert: only the right key matches
        Assert.True(right);
        Assert.False(wrong);
    }

    /// <summary>
    ///     Proves that Algorithm 3 computes the same <c>/O</c> value as the independent encryptor.
    /// </summary>
    /// <param name="revision">The revision.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void StandardKeyDerivation_ComputeOwnerValue_Passwords_MatchesIndependentEncryptor(int revision)
    {
        // Arrange: a document with distinct owner and user passwords
        var keyBits = revision == 2 ? 40 : 128;
        var encryptor = PdfTestEncryptor.CreateRc4(revision, keyBits, "user", "owner");

        // Act: compute /O from the padded passwords
        var owner = StandardKeyDerivation.ComputeOwnerValue(
            StandardKeyDerivation.PadPassword("owner"u8), StandardKeyDerivation.PadPassword("user"u8), keyBits / 8, revision);

        // Assert: the stored /O value
        Assert.Equal(GetBytes(encryptor.EncryptDictionary, "O"), owner);
    }

    /// <summary>
    ///     Proves that Algorithm 7 recovers the padded user password with the owner password, and not with a
    ///     wrong password.
    /// </summary>
    /// <param name="revision">The revision.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void StandardKeyDerivation_RecoverUserPassword_OwnerAndWrongPasswords_RecoversOnlyWithOwner(int revision)
    {
        // Arrange: a document and its /O value
        var keyBits = revision == 2 ? 40 : 128;
        var encryptor = PdfTestEncryptor.CreateRc4(revision, keyBits, "user", "owner");
        var owner = GetBytes(encryptor.EncryptDictionary, "O");

        // Act: recover with the owner password and with a wrong one
        var recovered = StandardKeyDerivation.RecoverUserPassword(StandardKeyDerivation.PadPassword("owner"u8), owner, keyBits / 8, revision);
        var wrong = StandardKeyDerivation.RecoverUserPassword(StandardKeyDerivation.PadPassword("guess"u8), owner, keyBits / 8, revision);

        // Assert: the padded user password, only for the owner password
        Assert.Equal(StandardKeyDerivation.PadPassword("user"u8), recovered);
        Assert.NotEqual(StandardKeyDerivation.PadPassword("user"u8), wrong);
    }

    /// <summary>
    ///     Proves that the user password of the pypdf-generated RC4 and AES-128 fixtures is authenticated by
    ///     Algorithms 2 and 6, and that the owner password is recovered by Algorithm 7.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    /// <param name="keyLength">The key length in bytes.</param>
    /// <param name="revision">The revision.</param>
    [Theory]
    [InlineData("encrypted-rc4-40-r2-user-password.pdf", 5, 2)]
    [InlineData("encrypted-rc4-128-r3-user-password.pdf", 16, 3)]
    [InlineData("encrypted-aes128-r4-user-password.pdf", 16, 4)]
    public void StandardKeyDerivation_ComputeFileKey_PypdfFixtures_AuthenticatesPasswords(string fileName, int keyLength, int revision)
    {
        // Arrange: the encryption values written by pypdf; /P is written unsigned
        var fixture = FixtureObjectReader.Load(fileName);
        var encrypt = (PdfDictionary)fixture.Objects[new PdfObjectId(6, 0)];
        var owner = GetBytes(encrypt, "O");
        var user = GetBytes(encrypt, "U");
        var permissions = unchecked((int)((PdfInteger)encrypt["P"]).Value);
        var id = ((PdfString)((PdfArray)fixture.Trailer["ID"])[0]).Bytes.ToArray();

        // Act: derive the key from the user password, and from the user password recovered with the owner's
        var userKey = StandardKeyDerivation.ComputeFileKey(
            StandardKeyDerivation.PadPassword("user-secret"u8), owner, permissions, id, keyLength, revision, encryptMetadata: true);
        var recovered = StandardKeyDerivation.RecoverUserPassword(StandardKeyDerivation.PadPassword("owner-secret"u8), owner, keyLength, revision);

        // Assert: the user key authenticates, and the recovered password is the padded user password
        Assert.True(StandardKeyDerivation.IsUserPasswordKey(userKey, user, id, revision));
        Assert.Equal(StandardKeyDerivation.PadPassword("user-secret"u8), recovered);
    }

    /// <summary>
    ///     Proves that the Algorithm 1 RC4 object key decrypts what the independent encryptor encrypted, and
    ///     that its length is the file key length plus five, at most 16.
    /// </summary>
    [Fact]
    public void StandardKeyDerivation_ComputeObjectKey_Rc4_DecryptsIndependentCiphertext()
    {
        // Arrange: a 40-bit document and an encrypted string of object 7, generation 2
        var encryptor = PdfTestEncryptor.CreateRc4(2, 40, "user", "owner");
        var cipher = encryptor.EncryptString(7, 2, "secret text"u8.ToArray());

        // Act: derive the object key and decrypt
        var key = StandardKeyDerivation.ComputeObjectKey(encryptor.FileKey, new PdfObjectId(7, 2), aes: false);
        var plain = Rc4.Transform(key, cipher);

        // Assert: a 10-byte key that restores the text
        Assert.Equal(10, key.Length);
        Assert.Equal("secret text"u8.ToArray(), plain);
    }

    /// <summary>
    ///     Proves that the Algorithm 1 AES object key (with <c>sAlT</c>) decrypts what the independent encryptor
    ///     encrypted, and differs from the RC4 key of the same object.
    /// </summary>
    [Fact]
    public void StandardKeyDerivation_ComputeObjectKey_Aes_DecryptsIndependentCiphertext()
    {
        // Arrange: an AES-128 document and an encrypted string of object 12
        var encryptor = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner");
        var cipher = encryptor.EncryptString(12, 0, "secret text"u8.ToArray());

        // Act: derive the object keys and decrypt with AES-CBC
        var key = StandardKeyDerivation.ComputeObjectKey(encryptor.FileKey, new PdfObjectId(12, 0), aes: true);
        var rc4Key = StandardKeyDerivation.ComputeObjectKey(encryptor.FileKey, new PdfObjectId(12, 0), aes: false);
        using var aes = Aes.Create();
        aes.Key = key;
        var plain = aes.DecryptCbc(cipher.AsSpan(16), cipher.AsSpan(0, 16));

        // Assert: a 16-byte key that restores the text and is not the RC4 key
        Assert.Equal(16, key.Length);
        Assert.Equal("secret text"u8.ToArray(), plain);
        Assert.NotEqual(rc4Key, key);
    }

    /// <summary>
    ///     Proves that revision 5 and 6 file keys are recovered from the user and the owner password, matching
    ///     the independent encryptor, and that a wrong password yields no key.
    /// </summary>
    /// <param name="revision">The revision.</param>
    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void StandardKeyDerivation_TryComputeFileKey_UnicodePasswords_MatchesIndependentEncryptor(int revision)
    {
        // Arrange: an AES-256 document
        var encryptor = PdfTestEncryptor.CreateAes256(revision, "user", "owner");
        var dictionary = encryptor.EncryptDictionary;
        var owner = GetBytes(dictionary, "O");
        var user = GetBytes(dictionary, "U");

        // Act: derive the key from each password and from a wrong one
        var fromUser = StandardKeyDerivation.TryComputeFileKeyFromUserPassword("user"u8, user, GetBytes(dictionary, "UE"), revision);
        var fromOwner = StandardKeyDerivation.TryComputeFileKeyFromOwnerPassword("owner"u8, owner, GetBytes(dictionary, "OE"), user, revision);
        var wrong = StandardKeyDerivation.TryComputeFileKeyFromUserPassword("owner"u8, user, GetBytes(dictionary, "UE"), revision);

        // Assert: both passwords give the file key; the wrong one gives none
        Assert.Equal(encryptor.FileKey, fromUser);
        Assert.Equal(encryptor.FileKey, fromOwner);
        Assert.Null(wrong);
    }

    /// <summary>
    ///     Proves that the pypdf-generated revision 5 and 6 fixtures yield the same file key from the user and
    ///     the owner password, including a non-ASCII user password.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    /// <param name="userPassword">The user password of the fixture.</param>
    /// <param name="revision">The revision.</param>
    [Theory]
    [InlineData("encrypted-aes256-r5-user-password.pdf", "user-secret", 5)]
    [InlineData("encrypted-aes256-r6-user-password.pdf", "user-secret", 6)]
    [InlineData("encrypted-aes256-r6-empty-user-password.pdf", "", 6)]
    [InlineData("encrypted-aes256-r6-utf8-password.pdf", "p\u00e4ssw\u00f6rd\u20ac", 6)]
    public void StandardKeyDerivation_TryComputeFileKey_PypdfFixtures_AuthenticatesBothPasswords(string fileName, string userPassword, int revision)
    {
        // Arrange: the encryption values written by pypdf
        var fixture = FixtureObjectReader.Load(fileName);
        var encrypt = (PdfDictionary)fixture.Objects[new PdfObjectId(6, 0)];
        var user = GetBytes(encrypt, "U");

        // Act: derive the key from the encoded user and owner passwords
        var fromUser = StandardKeyDerivation.TryComputeFileKeyFromUserPassword(
            StandardKeyDerivation.EncodeUnicodePassword(userPassword), user, GetBytes(encrypt, "UE"), revision);
        var fromOwner = StandardKeyDerivation.TryComputeFileKeyFromOwnerPassword(
            StandardKeyDerivation.EncodeUnicodePassword("owner-secret"), GetBytes(encrypt, "O"), GetBytes(encrypt, "OE"), user, revision);

        // Assert: both passwords authenticate and unwrap the same 32-byte key
        Assert.NotNull(fromUser);
        Assert.Equal(32, fromUser.Length);
        Assert.Equal(fromUser, fromOwner);
    }

    /// <summary>
    ///     Proves that the revision 5 hash is a single SHA-256 of the password, salt, and user value.
    /// </summary>
    [Fact]
    public void StandardKeyDerivation_ComputeHash_Revision5_IsSha256()
    {
        // Arrange: a password, a salt, and a user value
        var password = "pw"u8.ToArray();
        byte[] salt = [1, 2, 3, 4, 5, 6, 7, 8];
        var user = new byte[48];

        // Act: hash
        var hash = StandardKeyDerivation.ComputeHash(password, salt, user, 5);

        // Assert: SHA-256 of the concatenation
        Assert.Equal(SHA256.HashData([.. password, .. salt, .. user]), hash);
    }

    /// <summary>
    ///     Proves that out-of-range arguments are rejected as caller errors.
    /// </summary>
    [Fact]
    public void StandardKeyDerivation_InvalidArguments_ThrowArgumentExceptions()
    {
        // Arrange: valid-sized inputs
        var padded = StandardKeyDerivation.PadPassword([]);

        // Act / Assert: wrong revisions, key lengths, and value lengths are refused
        Assert.Throws<ArgumentOutOfRangeException>(() => StandardKeyDerivation.ComputeFileKey(padded, padded, 0, [], 5, 5, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => StandardKeyDerivation.ComputeFileKey(padded, padded, 0, [], 4, 3, true));
        Assert.Throws<ArgumentException>(() => StandardKeyDerivation.ComputeFileKey(padded.AsSpan()[..31], padded, 0, [], 5, 2, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => StandardKeyDerivation.ComputeHash([], new byte[8], [], 4));
        Assert.Throws<ArgumentException>(() => StandardKeyDerivation.TryComputeFileKeyFromUserPassword([], new byte[47], new byte[32], 6));
        Assert.Throws<ArgumentException>(() => StandardKeyDerivation.ComputeObjectKey([], new PdfObjectId(1, 0), aes: false));
        Assert.Throws<ArgumentException>(() => StandardKeyDerivation.IsUserPasswordKey(new byte[5], new byte[31], [], 2));
    }

    /// <summary>
    ///     Proves that the writing algorithms of revisions 5 and 6 are the inverse of the reading ones: the <c>/U</c>,
    ///     <c>/UE</c>, <c>/O</c>, and <c>/OE</c> values unwrap the file key with the right password only, with random
    ///     salts, and the argument lengths are checked.
    /// </summary>
    /// <param name="revision">The revision, 5 or 6.</param>
    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void StandardKeyDerivation_ComputeUnicodePasswordValues_ReadBackByFileKeyAlgorithms(int revision)
    {
        // Arrange: a file key and passwords
        var fileKey = Enumerable.Range(0, 32).Select(i => (byte)(0x70 + i)).ToArray();
        var user = StandardKeyDerivation.EncodeUnicodePassword("user");
        var owner = StandardKeyDerivation.EncodeUnicodePassword("owner");

        // Act: the user values, then the owner values that take the user value into the hash
        var (userValue, userKey) = StandardKeyDerivation.ComputeUnicodePasswordValues(user, fileKey, [], revision);
        var (ownerValue, ownerKey) = StandardKeyDerivation.ComputeUnicodePasswordValues(owner, fileKey, userValue, revision);
        var (otherValue, _) = StandardKeyDerivation.ComputeUnicodePasswordValues(user, fileKey, [], revision);

        // Assert: the sizes, the unwrapped keys, the refusal of the wrong passwords, and the random salts
        Assert.Equal([48, 32, 48, 32], [userValue.Length, userKey.Length, ownerValue.Length, ownerKey.Length]);
        Assert.Equal(fileKey, StandardKeyDerivation.TryComputeFileKeyFromUserPassword(user, userValue, userKey, revision));
        Assert.Equal(fileKey, StandardKeyDerivation.TryComputeFileKeyFromOwnerPassword(owner, ownerValue, ownerKey, userValue, revision));
        Assert.Null(StandardKeyDerivation.TryComputeFileKeyFromUserPassword(owner, userValue, userKey, revision));
        Assert.Null(StandardKeyDerivation.TryComputeFileKeyFromOwnerPassword(user, ownerValue, ownerKey, userValue, revision));
        Assert.NotEqual(userValue, otherValue);
        Assert.Throws<ArgumentException>(() => StandardKeyDerivation.ComputeUnicodePasswordValues(user, new byte[31], [], revision));
        Assert.Throws<ArgumentException>(() => StandardKeyDerivation.ComputeUnicodePasswordValues(owner, fileKey, new byte[47], revision));
        Assert.Throws<ArgumentOutOfRangeException>(() => StandardKeyDerivation.ComputeUnicodePasswordValues(user, fileKey, [], 4));
    }

    /// <summary>
    ///     Proves that the <c>/Perms</c> value is a block of the permissions, the metadata flag, <c>adb</c>, and random
    ///     bytes, encrypted with AES-256 in ECB mode, and that two values for the same inputs differ in their random bytes.
    /// </summary>
    [Fact]
    public void StandardKeyDerivation_ComputePermsValue_DecryptsToPermissionsBlock()
    {
        // Arrange and act
        var fileKey = Enumerable.Range(0, 32).Select(i => (byte)(0x10 + i)).ToArray();
        var first = StandardKeyDerivation.ComputePermsValue(-3904, encryptMetadata: false, fileKey);
        var second = StandardKeyDerivation.ComputePermsValue(-3904, encryptMetadata: false, fileKey);
        using var aes = System.Security.Cryptography.Aes.Create();
        aes.Key = fileKey;
        var block = aes.DecryptEcb(first, System.Security.Cryptography.PaddingMode.None);

        // Assert
        Assert.Equal(16, first.Length);
        Assert.Equal(BitConverter.GetBytes(-3904), block[..4]);
        Assert.Equal([0xFF, 0xFF, 0xFF, 0xFF, (byte)'F', (byte)'a', (byte)'d', (byte)'b'], block[4..12]);
        Assert.NotEqual(first, second);
        Assert.Throws<ArgumentException>(() => StandardKeyDerivation.ComputePermsValue(0, true, new byte[16]));
    }

    /// <summary>
    ///     Reads the bytes of a string entry of an encryption dictionary.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The entry name.</param>
    /// <returns>The string bytes.</returns>
    private static byte[] GetBytes(PdfDictionary dictionary, string key) => ((PdfString)dictionary[key]).Bytes.ToArray();
}
