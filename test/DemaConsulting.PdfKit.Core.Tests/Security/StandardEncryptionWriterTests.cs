using System.Security.Cryptography;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Security;

namespace DemaConsulting.PdfKit.Core.Tests.Security;

/// <summary>
///     Unit tests for the StandardEncryptionWriter unit: the encryption dictionaries that a save writes, and the
///     <see cref="PdfEncryptionOptions"/> that select them.
/// </summary>
/// <remarks>
///     The legacy dictionaries are compared with the independent test encryptor (<see cref="PdfTestEncryptor"/>), which
///     computes the same deterministic values with its own code; the dictionaries of AES-256 contain random values
///     and are checked by reading them back with <see cref="StandardSecurityHandler"/> and by decrypting <c>/Perms</c>
///     with the platform AES.
/// </remarks>
public class StandardEncryptionWriterTests
{
    /// <summary>
    ///     The document identifier of the tests.
    /// </summary>
    private static readonly byte[] DocumentId = PdfTestEncryptor.DocumentId;

    /// <summary>
    ///     Proves that the legacy dictionaries have the same <c>/O</c>, the same significant part of <c>/U</c>, and the same
    ///     <c>/P</c> as the independent test encryptor for the same passwords, identifier, and permissions.
    /// </summary>
    /// <param name="scheme">The scheme.</param>
    [Theory]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key40)]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key128)]
    [InlineData(PdfEncryptionScheme.Aes128)]
    public void StandardEncryptionWriter_CreateDictionary_LegacySchemes_MatchIndependentEncryptor(PdfEncryptionScheme scheme)
    {
        // Arrange: the independent encryptor for the scheme; no permission flags give the test encryptor's default /P
        var expected = scheme switch
        {
            PdfEncryptionScheme.LegacyRc4Key40 => PdfTestEncryptor.CreateRc4(2, 40, "user", "owner"),
            PdfEncryptionScheme.LegacyRc4Key128 => PdfTestEncryptor.CreateRc4(3, 128, "user", "owner"),
            _ => PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner"),
        };

        // Act: the writer's dictionary for the same identifier
        var dictionary = StandardEncryptionWriter.CreateDictionary(
            new PdfEncryptionOptions { Scheme = scheme, UserPassword = "user", OwnerPassword = "owner", Permissions = PdfPermissions.None },
            DocumentId);

        // Assert: /O, the 16 or 32 significant bytes of /U, and /P agree
        Assert.Equal(Bytes(expected.EncryptDictionary, "O"), Bytes(dictionary, "O"));
        var significant = scheme == PdfEncryptionScheme.LegacyRc4Key40 ? 32 : 16;
        Assert.Equal(Bytes(expected.EncryptDictionary, "U")[..significant], Bytes(dictionary, "U")[..significant]);
        Assert.Equal(32, Bytes(dictionary, "U").Length);
        Assert.Equal(((PdfInteger)expected.EncryptDictionary["P"]).Value, ((PdfInteger)dictionary["P"]).Value);
    }

    /// <summary>
    ///     Proves that the writer never writes a <c>/V 4</c> document with RC4 (the padded short key is a rule of the
    ///     reader only): every scheme gives the version and crypt filter method that needs no padding.
    /// </summary>
    /// <param name="scheme">The scheme.</param>
    [Theory]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key40)]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key128)]
    [InlineData(PdfEncryptionScheme.Aes128)]
    [InlineData(PdfEncryptionScheme.Aes256)]
    public void StandardEncryptionWriter_CreateDictionary_NeverWritesVersion4Rc4(PdfEncryptionScheme scheme)
    {
        // Act: the dictionary of each scheme
        var dictionary = StandardEncryptionWriter.CreateDictionary(
            new PdfEncryptionOptions { Scheme = scheme, UserPassword = "user", OwnerPassword = "owner", Permissions = PdfPermissions.None },
            DocumentId);

        // Assert: version 4 is written only with AESV2, whose key is always 16 bytes
        var version = ((PdfInteger)dictionary["V"]).Value;
        if (version == 4)
        {
            var filters = (PdfDictionary)dictionary["CF"];
            var methods = filters.Select(pair => ((PdfName)((PdfDictionary)pair.Value)["CFM"]).Value).ToList();
            Assert.NotEmpty(methods);
            Assert.All(methods, method => Assert.Equal("AESV2", method));
        }
    }

    /// <summary>
    ///     Proves that leaving the metadata in the clear changes the key exactly as the standard says (four 0xFF bytes
    ///     in Algorithm 2), by comparing <c>/U</c> with the independent encryptor, and that the dictionary says so.
    /// </summary>
    [Fact]
    public void StandardEncryptionWriter_CreateDictionary_Aes128WithoutMetadataEncryption_MatchesIndependentEncryptor()
    {
        // Arrange and act
        var expected = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", encryptMetadata: false);
        var dictionary = StandardEncryptionWriter.CreateDictionary(
            PdfEncryptionOptions.Aes128("user", "owner", PdfPermissions.None, encryptMetadata: false), DocumentId);
        var encrypted = StandardEncryptionWriter.CreateDictionary(
            PdfEncryptionOptions.Aes128("user", "owner", PdfPermissions.None), DocumentId);

        // Assert: the same /U as the independent encryptor, different from the one of an encrypted-metadata file
        Assert.Equal(Bytes(expected.EncryptDictionary, "U")[..16], Bytes(dictionary, "U")[..16]);
        Assert.NotEqual(Bytes(encrypted, "U")[..16], Bytes(dictionary, "U")[..16]);
        Assert.Equal(PdfBoolean.False, dictionary["EncryptMetadata"]);
        Assert.False(encrypted.ContainsKey("EncryptMetadata"));
    }

    /// <summary>
    ///     Proves that the owner password defaults to the user password for the schemes before AES-256, so that the
    ///     <c>/O</c> value is the same as for an explicit equal owner password.
    /// </summary>
    [Fact]
    public void StandardEncryptionWriter_CreateDictionary_NoOwnerPassword_UsesUserPassword()
    {
        // Act
        var implicitOwner = StandardEncryptionWriter.CreateDictionary(PdfEncryptionOptions.LegacyRc4Key128("same"), DocumentId);
        var emptyOwner = StandardEncryptionWriter.CreateDictionary(PdfEncryptionOptions.LegacyRc4Key128("same", ""), DocumentId);
        var explicitOwner = StandardEncryptionWriter.CreateDictionary(PdfEncryptionOptions.LegacyRc4Key128("same", "same"), DocumentId);

        // Assert
        Assert.Equal(Bytes(explicitOwner, "O"), Bytes(implicitOwner, "O"));
        Assert.Equal(Bytes(explicitOwner, "O"), Bytes(emptyOwner, "O"));
    }

    /// <summary>
    ///     Proves that the AES-256 dictionary can be read back with the user password and with the owner password, with
    ///     the sizes and entries of revision 6, for passwords that are empty, ASCII, and Unicode.
    /// </summary>
    /// <param name="user">The user password.</param>
    /// <param name="owner">The owner password.</param>
    [Theory]
    [InlineData("", "owner")]
    [InlineData("user", "owner")]
    [InlineData("pass\u00E9\u65E5", "owner\u00FC")]
    [InlineData("same", null)]
    public void StandardEncryptionWriter_CreateDictionary_Aes256_ReadsBackWithBothPasswords(string user, string? owner)
    {
        // Act: a dictionary, and handlers for each password
        var dictionary = StandardEncryptionWriter.CreateDictionary(PdfEncryptionOptions.Aes256(user, owner, PdfPermissions.Print), DocumentId);
        var viaUser = StandardSecurityHandler.Create(dictionary, DocumentId, user);
        var viaOwner = StandardSecurityHandler.Create(dictionary, DocumentId, owner ?? user);

        // Assert: the entries of revision 6 with their sizes
        Assert.Equal((5, 6), (((PdfInteger)dictionary["V"]).Value, ((PdfInteger)dictionary["R"]).Value));
        Assert.Equal(256, ((PdfInteger)dictionary["Length"]).Value);
        Assert.Equal([48, 48, 32, 32, 16], new[] { "O", "U", "OE", "UE", "Perms" }.Select(key => Bytes(dictionary, key).Length).ToArray());
        Assert.Equal(CryptFilterMethod.AesV3, viaUser.StreamMethod);
        Assert.Equal(CryptFilterMethod.AesV3, viaUser.StringMethod);
        Assert.False(viaUser.IsOwnerAuthenticated && owner is not null && user != owner);
        Assert.True(viaOwner.IsOwnerAuthenticated);

        // Assert: what one handler encrypts the other decrypts (both hold the same file key), and a wrong password fails
        var cipher = viaUser.EncryptString(new PdfObjectId(3, 0), "plain"u8);
        Assert.Equal("plain"u8.ToArray(), viaOwner.DecryptString(new PdfObjectId(3, 0), cipher));
        Assert.Throws<PdfPasswordException>(() => StandardSecurityHandler.Create(dictionary, DocumentId, "wrong"));
    }

    /// <summary>
    ///     Proves that <c>/Perms</c> decrypts, with the file key and AES-256 in ECB mode, to the permissions word, 0xFF
    ///     bytes, the metadata flag, the letters <c>adb</c>, and four more bytes.
    /// </summary>
    /// <param name="encryptMetadata">Whether the metadata is encrypted.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StandardEncryptionWriter_CreateDictionary_Aes256_PermsDecryptsToPermissions(bool encryptMetadata)
    {
        // Arrange: a dictionary, and the file key unwrapped from /UE with the user password (the reader's algorithm)
        var permissions = PdfPermissions.Print | PdfPermissions.Copy;
        var dictionary = StandardEncryptionWriter.CreateDictionary(
            PdfEncryptionOptions.Aes256("pw", "owner", permissions, encryptMetadata), DocumentId);
        var fileKey = StandardKeyDerivation.TryComputeFileKeyFromUserPassword(
            StandardKeyDerivation.EncodeUnicodePassword("pw"), Bytes(dictionary, "U"), Bytes(dictionary, "UE"), 6)!;

        // Act: decrypt /Perms independently
        using var aes = Aes.Create();
        aes.Key = fileKey;
        var block = aes.DecryptEcb(Bytes(dictionary, "Perms"), PaddingMode.None);

        // Assert
        var expectedWord = StandardEncryptionWriter.ToPermissionsWord(permissions);
        Assert.Equal(BitConverter.GetBytes(expectedWord), block[..4]);
        Assert.Equal([0xFF, 0xFF, 0xFF, 0xFF], block[4..8]);
        Assert.Equal((byte)(encryptMetadata ? 'T' : 'F'), block[8]);
        Assert.Equal("adb"u8.ToArray(), block[9..12]);
        Assert.Equal(expectedWord, (int)((PdfInteger)dictionary["P"]).Value);
        Assert.Equal(encryptMetadata, !dictionary.ContainsKey("EncryptMetadata"));
    }

    /// <summary>
    ///     Proves that two AES-256 dictionaries for the same passwords differ (random file key and salts) and that both
    ///     authenticate.
    /// </summary>
    [Fact]
    public void StandardEncryptionWriter_CreateDictionary_Aes256Twice_DiffersInRandomValues()
    {
        // Act
        var options = PdfEncryptionOptions.Aes256("pw", "owner");
        var one = StandardEncryptionWriter.CreateDictionary(options, DocumentId);
        var two = StandardEncryptionWriter.CreateDictionary(options, DocumentId);

        // Assert
        Assert.NotEqual(Bytes(one, "U"), Bytes(two, "U"));
        Assert.NotEqual(Bytes(one, "UE"), Bytes(two, "UE"));
        Assert.NotEqual(Bytes(one, "O"), Bytes(two, "O"));
        Assert.NotNull(StandardSecurityHandler.Create(one, DocumentId, "pw"));
        Assert.NotNull(StandardSecurityHandler.Create(two, DocumentId, "pw"));
    }

    /// <summary>
    ///     Proves that the permissions word has the reserved bits of the standard: bits 1 and 2 clear, bits 7 and 8
    ///     and 13 to 32 set, and only the defined flags in bits 3 to 6 and 9 to 12.
    /// </summary>
    /// <param name="permissions">The flags.</param>
    /// <param name="expected">The signed word.</param>
    [Theory]
    [InlineData(PdfPermissions.None, -3904)]
    [InlineData(PdfPermissions.All, -4)]
    [InlineData(PdfPermissions.Print, -3900)]
    [InlineData(PdfPermissions.Print | PdfPermissions.HighQualityPrint, -1852)]
    [InlineData(PdfPermissions.Modify | PdfPermissions.Copy | PdfPermissions.Annotate, -3848)]
    [InlineData(PdfPermissions.FillForms | PdfPermissions.AccessibilityExtract | PdfPermissions.Assemble, -2112)]
    public void StandardEncryptionWriter_ToPermissionsWord_Flags_SetReservedBits(PdfPermissions permissions, int expected)
    {
        // Act
        var word = StandardEncryptionWriter.ToPermissionsWord(permissions);

        // Assert: the value, and the reserved bits
        Assert.Equal(expected, word);
        Assert.Equal(0u, (uint)word & 0x3u);
        Assert.Equal(0xFFFFF0C0u, (uint)word & 0xFFFFF0C0u);
    }

    /// <summary>
    ///     Proves that a legacy password that PDFDocEncoding cannot represent is refused by the writer, and that
    ///     AES-256 takes it.
    /// </summary>
    [Fact]
    public void StandardEncryptionWriter_CreateDictionary_UnencodablePassword_ThrowsExceptOnAes256()
    {
        // Act and assert
        Assert.Throws<ArgumentException>(() => StandardEncryptionWriter.CreateDictionary(PdfEncryptionOptions.Aes128("\u65E5"), DocumentId));
        Assert.Throws<ArgumentException>(() => StandardEncryptionWriter.CreateDictionary(PdfEncryptionOptions.LegacyRc4Key40("user", "\u65E5"), DocumentId));
        Assert.NotNull(StandardEncryptionWriter.CreateDictionary(PdfEncryptionOptions.Aes256("\u65E5"), DocumentId));
        Assert.Throws<ArgumentNullException>(() => StandardEncryptionWriter.CreateDictionary(null!, DocumentId));
    }

    /// <summary>
    ///     Proves the defaults and the factories of the options: AES-256 with no password and every permission, and each
    ///     factory sets its scheme, passwords, permissions, and metadata flag.
    /// </summary>
    [Fact]
    public void PdfEncryptionOptions_DefaultsAndFactories_SetProperties()
    {
        // Act
        var defaults = PdfEncryptionOptions.Default;
        var aes256 = PdfEncryptionOptions.Aes256("u", "o", PdfPermissions.Copy, encryptMetadata: false);
        var aes128 = PdfEncryptionOptions.Aes128("u", "o", PdfPermissions.Copy, encryptMetadata: false);
        var rc4 = PdfEncryptionOptions.LegacyRc4Key128("u", "o", PdfPermissions.Copy);
        var rc440 = PdfEncryptionOptions.LegacyRc4Key40("u", "o", PdfPermissions.Copy);

        // Assert
        Assert.Equal((PdfEncryptionScheme.Aes256, "", (string?)null, PdfPermissions.All, true), (defaults.Scheme, defaults.UserPassword, defaults.OwnerPassword, defaults.Permissions, defaults.EncryptMetadata));
        Assert.Equal((PdfEncryptionScheme.Aes256, "u", "o", PdfPermissions.Copy, false), (aes256.Scheme, aes256.UserPassword, aes256.OwnerPassword, aes256.Permissions, aes256.EncryptMetadata));
        Assert.Equal((PdfEncryptionScheme.Aes128, false), (aes128.Scheme, aes128.EncryptMetadata));
        Assert.Equal((PdfEncryptionScheme.LegacyRc4Key128, true), (rc4.Scheme, rc4.EncryptMetadata));
        Assert.Equal((PdfEncryptionScheme.LegacyRc4Key40, true), (rc440.Scheme, rc440.EncryptMetadata));
        Assert.Equal(new PdfEncryptionOptions(), defaults);
        Assert.Same(defaults, PdfEncryptionOptions.Default);
        Assert.Null(new PdfSaveOptions().Encryption);
        Assert.Equal(aes256, PdfEncryptionOptions.Aes256("u", "o", PdfPermissions.Copy, encryptMetadata: false));
        Assert.NotEqual(aes256, aes256 with { UserPassword = "other" });
    }

    /// <summary>
    ///     Proves that the properties of the options are validated when they are set.
    /// </summary>
    [Fact]
    public void PdfEncryptionOptions_InvalidValues_ThrowWhenSet()
    {
        // Act and assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfEncryptionOptions { Scheme = (PdfEncryptionScheme)99 });
        Assert.Throws<ArgumentNullException>(() => new PdfEncryptionOptions { UserPassword = null! });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfEncryptionOptions { Permissions = (PdfPermissions)(1 << 20) });
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfEncryptionOptions.Aes256("pw", null, (PdfPermissions)1));
        Assert.Throws<ArgumentNullException>(() => PdfEncryptionOptions.LegacyRc4Key40(null!));
    }

    /// <summary>
    ///     Proves that the text form of the options never contains a password.
    /// </summary>
    [Fact]
    public void PdfEncryptionOptions_ToString_ShowsSettingsWithoutPasswords()
    {
        // Act
        var text = PdfEncryptionOptions.Aes256("secret-user-pw", "secret-owner-pw", PdfPermissions.Print).ToString();

        // Assert
        Assert.DoesNotContain("secret", text, StringComparison.Ordinal);
        Assert.Contains("Aes256", text, StringComparison.Ordinal);
        Assert.Contains("HasUserPassword = True", text, StringComparison.Ordinal);
        Assert.Contains("HasOwnerPassword = True", text, StringComparison.Ordinal);
        Assert.Contains("HasUserPassword = False", new PdfEncryptionOptions().ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Gets the bytes of a string entry.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The key.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Bytes(PdfDictionary dictionary, string key) => ((PdfString)dictionary[key]).Bytes.ToArray();
}
