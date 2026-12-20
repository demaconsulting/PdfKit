using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Security;

namespace DemaConsulting.PdfKit.Core.Tests.Security;

/// <summary>
///     Unit tests for the StandardSecurityHandler unit.
/// </summary>
/// <remarks>
///     The encryption dictionaries and the encrypted data come from the independent test encryptor
///     (<see cref="PdfTestEncryptor"/>); the objects to decrypt are built with the object model.
/// </remarks>
public class StandardSecurityHandlerTests
{
    /// <summary>
    ///     The plain text used in strings and streams.
    /// </summary>
    private static readonly byte[] PlainText = "BT /F1 12 Tf (Hello) Tj ET"u8.ToArray();

    /// <summary>
    ///     Proves that RC4 documents of revisions 2 and 3 open with the user password, reporting the dictionary
    ///     values, and decrypt their strings.
    /// </summary>
    /// <param name="revision">The revision.</param>
    /// <param name="keyBits">The key length in bits.</param>
    [Theory]
    [InlineData(2, 40)]
    [InlineData(3, 40)]
    [InlineData(3, 128)]
    public void StandardSecurityHandler_Create_Rc4UserPassword_DecryptsStrings(int revision, int keyBits)
    {
        // Arrange: an RC4 document and an encrypted string of object 4
        var encryptor = PdfTestEncryptor.CreateRc4(revision, keyBits, "user", "owner");
        var cipher = encryptor.EncryptString(4, 0, PlainText);

        // Act: open with the user password and decrypt
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var plain = handler.DecryptString(new PdfObjectId(4, 0), cipher);

        // Assert: the text is restored and the dictionary values are reported
        Assert.Equal(PlainText, plain);
        Assert.Equal(revision, handler.Revision);
        Assert.Equal(revision == 2 ? 1 : 2, handler.Version);
        Assert.Equal(PdfTestEncryptor.DefaultPermissions, handler.Permissions);
        Assert.False(handler.IsOwnerAuthenticated);
        Assert.Equal(CryptFilterMethod.Rc4, handler.StringMethod);
    }

    /// <summary>
    ///     Proves that the owner password opens a document and is reported as the owner password.
    /// </summary>
    /// <param name="revision">The revision.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void StandardSecurityHandler_Create_OwnerPassword_AuthenticatesAsOwner(int revision)
    {
        // Arrange: a document of the revision with distinct passwords
        var encryptor = revision switch
        {
            2 => PdfTestEncryptor.CreateRc4(2, 40, "user", "owner"),
            3 => PdfTestEncryptor.CreateRc4(3, 128, "user", "owner"),
            4 => PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner"),
            _ => PdfTestEncryptor.CreateAes256(revision, "user", "owner"),
        };
        var cipher = encryptor.EncryptString(9, 0, PlainText);

        // Act: open with the owner password and decrypt
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "owner");
        var plain = handler.DecryptString(new PdfObjectId(9, 0), cipher);

        // Assert: the owner is authenticated and the text is restored
        Assert.True(handler.IsOwnerAuthenticated);
        Assert.Equal(PlainText, plain);
    }

    /// <summary>
    ///     Proves that a document with an empty user password opens without a password.
    /// </summary>
    /// <param name="revision">The revision.</param>
    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    public void StandardSecurityHandler_Create_EmptyUserPasswordAndNoPassword_Opens(int revision)
    {
        // Arrange: a document whose user password is empty
        var encryptor = revision == 3
            ? PdfTestEncryptor.CreateRc4(3, 128, string.Empty, "owner")
            : PdfTestEncryptor.CreateAes256(6, string.Empty, "owner");

        // Act: open without a password
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, null);

        // Assert: the user is authenticated
        Assert.False(handler.IsOwnerAuthenticated);
    }

    /// <summary>
    ///     Proves that a revision 5 or 6 document whose <c>/O</c> and <c>/OE</c> are absent or short still opens with
    ///     the user password, which does not use them.
    /// </summary>
    /// <param name="revision">The revision.</param>
    /// <param name="variant">How the owner entries are damaged.</param>
    [Theory]
    [InlineData(5, "short-o")]
    [InlineData(6, "short-o")]
    [InlineData(6, "no-o")]
    [InlineData(6, "no-oe")]
    public void StandardSecurityHandler_Create_Revision5Or6DamagedOwnerEntries_UserPasswordOpens(int revision, string variant)
    {
        // Arrange: an AES-256 document whose owner entries are damaged
        var encryptor = PdfTestEncryptor.CreateAes256(revision, "user", "owner");
        var cipher = encryptor.EncryptString(9, 0, PlainText);
        switch (variant)
        {
            case "short-o": encryptor.EncryptDictionary["O"] = new PdfString(new byte[32]); break;
            case "no-o": encryptor.EncryptDictionary.Remove("O"); break;
            default: encryptor.EncryptDictionary.Remove("OE"); break;
        }

        // Act: open with the user password and decrypt
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var plain = handler.DecryptString(new PdfObjectId(9, 0), cipher);

        // Assert: the user is authenticated and the text is restored
        Assert.False(handler.IsOwnerAuthenticated);
        Assert.Equal(PlainText, plain);
    }

    /// <summary>
    ///     Proves that the owner password cannot open a revision 5 or 6 document that has no usable owner entries,
    ///     and is reported as a password failure.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_Create_OwnerPasswordWithoutOwnerEntry_ThrowsPdfPasswordException()
    {
        // Arrange: an AES-256 document without /O
        var encryptor = PdfTestEncryptor.CreateAes256(6, "user", "owner");
        encryptor.EncryptDictionary.Remove("O");

        // Act / Assert: the owner password is refused like any wrong password
        Assert.Throws<PdfPasswordException>(
            () => StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "owner"));
    }

    /// <summary>
    ///     Proves that a wrong password, and a missing password where one is required, are reported as
    ///     password failures whose message does not reveal the password.
    /// </summary>
    /// <param name="revision">The revision.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public void StandardSecurityHandler_Create_WrongOrMissingPassword_ThrowsPdfPasswordException(int revision)
    {
        // Arrange: a document with non-empty passwords
        var encryptor = revision switch
        {
            2 => PdfTestEncryptor.CreateRc4(2, 40, "user", "owner"),
            4 => PdfTestEncryptor.CreateVersion4("V2", "user", "owner"),
            _ => PdfTestEncryptor.CreateAes256(6, "user", "owner"),
        };

        // Act: open with a wrong password and with none
        var wrong = Assert.Throws<PdfPasswordException>(
            () => StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "guess"));
        var missing = Assert.Throws<PdfPasswordException>(
            () => StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, null));

        // Assert: distinct messages, neither containing the password tried
        Assert.DoesNotContain("guess", wrong.Message, StringComparison.Ordinal);
        Assert.Contains("requires a password", missing.Message, StringComparison.Ordinal);

        // Assert: distinct stable codes, and the scheme of the document on both
        Assert.Equal(PdfErrorCodes.EncryptionPasswordIncorrect, wrong.Code);
        Assert.Equal(PdfErrorCodes.EncryptionPasswordRequired, missing.Code);
        Assert.All(new[] { wrong, missing }, exception =>
        {
            Assert.Equal("Standard", exception.Filter);
            Assert.Equal(revision, exception.Revision);
            Assert.Equal(revision switch { 2 => 1, 4 => 4, _ => 5 }, exception.Version);
        });
    }

    /// <summary>
    ///     Proves that a revision 2 to 4 password that PDFDocEncoding cannot represent is reported as a password
    ///     failure.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_Create_LegacyPasswordOutsidePdfDocEncoding_ThrowsPdfPasswordException()
    {
        // Arrange: a revision 3 document
        var encryptor = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner");

        // Act / Assert: a CJK password cannot be the password
        var exception = Assert.Throws<PdfPasswordException>(
            () => StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "\u5BC6"));
        Assert.Contains("PDFDocEncoding", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that version 4 documents decrypt strings and streams with RC4 and AES-128 crypt filters,
    ///     whatever the filter is named.
    /// </summary>
    /// <param name="method">The crypt filter method.</param>
    /// <param name="filterName">The crypt filter name.</param>
    /// <param name="expected">The name of the method the handler reports.</param>
    [Theory]
    [InlineData("V2", "StdCF", "Rc4")]
    [InlineData("AESV2", "StdCF", "AesV2")]
    [InlineData("AESV2", "MyFilter", "AesV2")]
    public void StandardSecurityHandler_DecryptObject_Version4CryptFilters_DecryptsStringsAndStreams(
        string method,
        string filterName,
        string expected)
    {
        // Arrange: a stream whose dictionary holds an encrypted string
        var encryptor = PdfTestEncryptor.CreateVersion4(method, "user", "owner", filterName: filterName);
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var dictionary = new PdfDictionary { { "Title", Encrypted(encryptor, 5) } };
        var stream = new PdfStream(dictionary, encryptor.EncryptStream(5, 0, PlainText));

        // Act: decrypt the object
        var result = (PdfStream)handler.DecryptObject(new PdfObjectId(5, 0), stream);

        // Assert: the string and the data are restored, with the reported methods
        Assert.Equal(PlainText, result.EncodedData.ToArray());
        Assert.Equal(PlainText, ((PdfString)result.Dictionary["Title"]).Bytes.ToArray());
        Assert.Equal(Enum.Parse<CryptFilterMethod>(expected), handler.StreamMethod);
        Assert.Equal(Enum.Parse<CryptFilterMethod>(expected), handler.StringMethod);
    }

    /// <summary>
    ///     Proves that a version 4 document with RC4 and a crypt filter key shorter than 128 bits (as Acrobat writes it)
    ///     decrypts: the object keys are made from the file key zero-padded to 16 bytes, while the reported key length
    ///     stays the declared one. The test fails when the key is not padded.
    /// </summary>
    /// <param name="keyBits">The key length in bits.</param>
    [Theory]
    [InlineData(40)]
    [InlineData(48)]
    public void StandardSecurityHandler_Create_Version4Rc4ShortKey_PadsKeyToSixteenBytes(int keyBits)
    {
        // Arrange: a V4 RC4 document whose objects are encrypted with the padded key, and a stream with a string
        var encryptor = PdfTestEncryptor.CreateVersion4("V2", "user", "owner", keyBits: keyBits);
        var dictionary = new PdfDictionary { { "Title", Encrypted(encryptor, 5) } };
        var stream = new PdfStream(dictionary, encryptor.EncryptStream(5, 0, PlainText));

        // Act: open with the user password and decrypt
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var result = (PdfStream)handler.DecryptObject(new PdfObjectId(5, 0), stream);

        // Assert: the independent encryptor padded its key, the data and the string decrypt, and the declared length is reported
        Assert.Equal(16, encryptor.FileKey.Length);
        Assert.Equal(PlainText, result.EncodedData.ToArray());
        Assert.Equal(PlainText, ((PdfString)result.Dictionary["Title"]).Bytes.ToArray());
        Assert.Equal(CryptFilterMethod.Rc4, handler.StreamMethod);
        Assert.Equal(keyBits, handler.Info.KeyLengthBits);
    }

    /// <summary>
    ///     Proves that a short <c>/V 4</c> key authenticates with the short key: the user and the owner password both open
    ///     the document, and a wrong password is refused.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_Create_Version4Rc4ShortKey_AuthenticatesWithUnpaddedKey()
    {
        // Arrange: a V4 RC4 document with a 40-bit key
        var encryptor = PdfTestEncryptor.CreateVersion4("V2", "user", "owner", keyBits: 40);

        // Act: open with each password
        var asUser = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var asOwner = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "owner");

        // Assert: the credentials are told apart, and a wrong password is refused
        Assert.False(asUser.IsOwnerAuthenticated);
        Assert.True(asOwner.IsOwnerAuthenticated);
        Assert.Throws<PdfPasswordException>(
            () => StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "wrong"));
    }

    /// <summary>
    ///     Proves that the padding is keyed on <c>/V 4</c> only: a <c>/V 2</c> document with a short key is decrypted with
    ///     its short key, not a padded one.
    /// </summary>
    /// <param name="keyBits">The key length in bits.</param>
    [Theory]
    [InlineData(40)]
    [InlineData(56)]
    [InlineData(96)]
    public void StandardSecurityHandler_Create_Version2Rc4ShortKey_DoesNotPad(int keyBits)
    {
        // Arrange: a V2 RC4 document, whose object keys use the short key as derived
        var encryptor = PdfTestEncryptor.CreateRc4(3, keyBits, "user", "owner");

        // Act: open with the user password and decrypt a string
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var plain = handler.DecryptString(new PdfObjectId(4, 0), encryptor.EncryptString(4, 0, PlainText));

        // Assert: the text is restored with the unpadded key
        Assert.Equal(keyBits / 8, encryptor.FileKey.Length);
        Assert.Equal(PlainText, plain);
    }

    /// <summary>
    ///     Proves that a document that only encrypts its embedded files, with a crypt filter whose authorization event is
    ///     <c>/EFOpen</c>, opens without a password: authentication is deferred, the credential is not authenticated, the
    ///     strings and the streams stay in the clear, and the data of the embedded file is refused instead of being
    ///     returned as garbage.
    /// </summary>
    /// <param name="version">The algorithm version, 4 or 5.</param>
    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public void StandardSecurityHandler_Create_EfOpenEmptyPassword_DefersAuthentication(int version)
    {
        // Arrange: the embedded files use the EFOpen filter; strings and streams are in the clear
        var encryptor = CreateEfOpenEncryptor(version, "EFOpen");
        var embedded = new PdfDictionary { { "Type", new PdfName("EmbeddedFile") } };

        // Act: open without a password
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, null);

        // Assert: deferred, not authenticated, nothing decrypted, and the embedded file data is refused
        Assert.True(handler.IsAuthenticationDeferred);
        Assert.False(handler.IsOwnerAuthenticated);
        Assert.Equal(PdfEncryptionCredential.NotAuthenticated, handler.Info.Credential);
        Assert.Equal(CryptFilterMethod.None, handler.StringMethod);
        Assert.Equal(CryptFilterMethod.None, handler.StreamMethod);
        Assert.Equal(PlainText, handler.DecryptString(new PdfObjectId(4, 0), PlainText));
        var plainStream = new PdfStream(new PdfDictionary(), PlainText);
        Assert.Equal(PlainText, ((PdfStream)handler.DecryptObject(new PdfObjectId(4, 0), plainStream)).EncodedData.ToArray());
        var exception = Assert.Throws<PdfPasswordException>(
            () => handler.DecryptStreamData(new PdfObjectId(8, 0), embedded, encryptor.EncryptStream(8, 0, PlainText, "StdCF")));
        Assert.Equal(PdfErrorCodes.EncryptionPasswordRequired, exception.Code);
    }

    /// <summary>
    ///     Proves that a stream that names the crypt filter of the embedded files in its own <c>/Crypt</c> filter is
    ///     refused by a deferred handler too, and that data is never returned as plain text.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_Create_EfOpenDeferred_DecryptStreamThrowsPasswordException()
    {
        // Arrange: a deferred handler and a stream with /Filter [/Crypt] naming StdCF, whose data is ciphertext
        var encryptor = CreateEfOpenEncryptor(5, "EFOpen");
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, null);
        var dictionary = new PdfDictionary
        {
            { "Filter", new PdfArray([new PdfName("Crypt")]) },
            { "DecodeParms", new PdfArray([new PdfDictionary { { "Name", new PdfName("StdCF") } }]) },
        };
        var stream = new PdfStream(dictionary, encryptor.EncryptStream(8, 0, PlainText, "StdCF"));

        // Act / Assert: the object and the data are refused with the password code, in both entry points
        Assert.Throws<PdfPasswordException>(() => handler.DecryptObject(new PdfObjectId(8, 0), stream));
        Assert.Throws<PdfPasswordException>(() => handler.DecryptStreamData(new PdfObjectId(8, 0), dictionary, stream.EncodedData));
        Assert.Throws<PdfPasswordException>(() => handler.EncryptStreamData(new PdfObjectId(8, 0), new PdfDictionary { { "Type", new PdfName("EmbeddedFile") } }, PlainText));
    }

    /// <summary>
    ///     Proves that a password that is given opens the document normally, with the password used for the embedded
    ///     files, and that a wrong password is refused rather than deferred.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_Create_EfOpenWithPassword_AuthenticatesAndDecryptsEmbeddedFile()
    {
        // Arrange: the EFOpen document and an encrypted embedded file stream
        var encryptor = CreateEfOpenEncryptor(5, "EFOpen");
        var embedded = new PdfDictionary { { "Type", new PdfName("EmbeddedFile") } };

        // Act: open with the user password and decrypt the embedded file
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var plain = handler.DecryptStreamData(new PdfObjectId(8, 0), embedded, encryptor.EncryptStream(8, 0, PlainText, "StdCF"));

        // Assert: authenticated with the password, not deferred, and the file decrypts; a wrong password is refused
        Assert.False(handler.IsAuthenticationDeferred);
        Assert.Equal(PdfEncryptionCredential.UserPassword, handler.Info.Credential);
        Assert.Equal(PlainText, plain.ToArray());
        var wrong = Assert.Throws<PdfPasswordException>(
            () => StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "wrong"));
        Assert.Equal(PdfErrorCodes.EncryptionPasswordIncorrect, wrong.Code);
    }

    /// <summary>
    ///     Proves that the deferral needs everything it stands for: the filter of the embedded files must ask for
    ///     authorization on <c>/EFOpen</c> (not the default <c>/DocOpen</c>), and the strings and streams must be in the
    ///     clear (the event is ignored for a filter that is the <c>/StmF</c> or <c>/StrF</c> of the document); otherwise
    ///     the missing password is still an error.
    /// </summary>
    /// <param name="authEvent">The event of the crypt filter.</param>
    /// <param name="streamFilter">The <c>/StmF</c> filter.</param>
    /// <param name="stringFilter">The <c>/StrF</c> filter.</param>
    [Theory]
    [InlineData("DocOpen", "Identity", "Identity")]
    [InlineData("EFOpen", "StdCF", "Identity")]
    [InlineData("EFOpen", "Identity", "StdCF")]
    public void StandardSecurityHandler_Create_EfOpenButNotOnlyEmbeddedFiles_StillRequiresPassword(
        string authEvent,
        string streamFilter,
        string stringFilter)
    {
        // Arrange: an AES-256 document that encrypts the embedded files and, as chosen, more
        var encryptor = PdfTestEncryptor.CreateAes256(6, "user", "owner", stringFilter, streamFilter, "StdCF", authEvent);

        // Act / Assert: no password is not deferred
        var exception = Assert.Throws<PdfPasswordException>(
            () => StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, null));
        Assert.Equal(PdfErrorCodes.EncryptionPasswordRequired, exception.Code);
    }

    /// <summary>
    ///     Proves that AES-256 documents of revisions 5 and 6 decrypt strings and streams with the file key.
    /// </summary>
    /// <param name="revision">The revision.</param>
    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void StandardSecurityHandler_DecryptObject_Aes256_DecryptsStringsAndStreams(int revision)
    {
        // Arrange: an AES-256 document and a stream object
        var encryptor = PdfTestEncryptor.CreateAes256(revision, "user", "owner");
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var stream = new PdfStream(new PdfDictionary { { "Title", Encrypted(encryptor, 8) } }, encryptor.EncryptStream(8, 0, PlainText));

        // Act: decrypt
        var result = (PdfStream)handler.DecryptObject(new PdfObjectId(8, 0), stream);

        // Assert: the string and data are restored
        Assert.Equal(PlainText, result.EncodedData.ToArray());
        Assert.Equal(PlainText, ((PdfString)result.Dictionary["Title"]).Bytes.ToArray());
        Assert.Equal(CryptFilterMethod.AesV3, handler.StreamMethod);
        Assert.Equal(5, handler.Version);
    }

    /// <summary>
    ///     Proves that strings nested in arrays and dictionaries are decrypted, keeping their format, while
    ///     other values and references are left alone.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_DecryptObject_NestedContainers_DecryptsEveryString()
    {
        // Arrange: a dictionary with a nested array and dictionary of strings, a reference, and a number
        var encryptor = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner");
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var reference = new PdfReference(3, 0);
        var value = new PdfDictionary
        {
            { "A", new PdfArray([Encrypted(encryptor, 10), new PdfDictionary { { "B", Encrypted(encryptor, 10) } }]) },
            { "R", reference },
            { "N", new PdfInteger(7) },
        };

        // Act: decrypt
        var result = (PdfDictionary)handler.DecryptObject(new PdfObjectId(10, 0), value);

        // Assert: both strings are plain, hexadecimal format kept, and the other values are the same instances
        var array = (PdfArray)result["A"];
        var first = (PdfString)array[0];
        Assert.Same(value, result);
        Assert.Equal(PlainText, first.Bytes.ToArray());
        Assert.Equal(PdfStringFormat.Hexadecimal, first.Format);
        Assert.Equal(PlainText, ((PdfString)((PdfDictionary)array[1])["B"]).Bytes.ToArray());
        Assert.Same(reference, result["R"]);
        Assert.Equal(7, ((PdfInteger)result["N"]).Value);
    }

    /// <summary>
    ///     Proves that the identity string filter leaves strings in the clear while streams are decrypted.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_DecryptObject_IdentityStringFilter_LeavesStringsInClear()
    {
        // Arrange: strings use /Identity, streams use the AES filter
        var encryptor = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", stringFilter: "Identity");
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var title = new PdfString(PlainText);
        var stream = new PdfStream(new PdfDictionary { { "Title", title } }, encryptor.EncryptStream(6, 0, PlainText));

        // Act: decrypt
        var result = (PdfStream)handler.DecryptObject(new PdfObjectId(6, 0), stream);

        // Assert: the string is untouched and the data decrypted
        Assert.Same(title, result.Dictionary["Title"]);
        Assert.Equal(PlainText, result.EncodedData.ToArray());
        Assert.Equal(CryptFilterMethod.None, handler.StringMethod);
    }

    /// <summary>
    ///     Proves that with <c>/EncryptMetadata false</c> a metadata stream stays in the clear while other
    ///     streams are decrypted.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_DecryptObject_EncryptMetadataFalse_LeavesMetadataInClear()
    {
        // Arrange: a revision 4 document without metadata encryption
        var encryptor = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", encryptMetadata: false);
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var metadata = new PdfStream(
            new PdfDictionary { { "Type", PdfNames.Metadata }, { "Subtype", new PdfName("XML") } }, PlainText);
        var content = new PdfStream([], encryptor.EncryptStream(7, 0, PlainText));

        // Act: decrypt both
        var metadataResult = (PdfStream)handler.DecryptObject(new PdfObjectId(11, 0), metadata);
        var contentResult = (PdfStream)handler.DecryptObject(new PdfObjectId(7, 0), content);

        // Assert: the metadata is the same stream; the content is decrypted
        Assert.False(handler.EncryptMetadata);
        Assert.Same(metadata, metadataResult);
        Assert.Equal(PlainText, contentResult.EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that embedded file streams use the <c>/EFF</c> crypt filter.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_DecryptObject_EmbeddedFileFilter_DecryptsOnlyEmbeddedFiles()
    {
        // Arrange: streams use /Identity, embedded files the AES filter
        var encryptor = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", streamFilter: "Identity", embeddedFileFilter: "StdCF");
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var embedded = new PdfStream(
            new PdfDictionary { { "Type", new PdfName("EmbeddedFile") } }, encryptor.EncryptStream(12, 0, PlainText, "StdCF"));
        var content = new PdfStream([], PlainText);

        // Act: decrypt both
        var embeddedResult = (PdfStream)handler.DecryptObject(new PdfObjectId(12, 0), embedded);
        var contentResult = (PdfStream)handler.DecryptObject(new PdfObjectId(13, 0), content);

        // Assert: only the embedded file was encrypted and decrypted
        Assert.Equal(PlainText, embeddedResult.EncodedData.ToArray());
        Assert.Same(content, contentResult);
        Assert.Equal(CryptFilterMethod.AesV2, handler.EmbeddedFileMethod);
    }

    /// <summary>
    ///     Proves that a stream's <c>/Crypt</c> filter selects the crypt filter named in its parameters, and the
    ///     identity filter by default.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_DecryptStreamData_CryptFilterName_SelectsNamedFilter()
    {
        // Arrange: streams use /Identity by default; one names the AES filter, two use /Identity
        var encryptor = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", streamFilter: "Identity");
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var named = new PdfDictionary
        {
            { "Filter", new PdfArray([new PdfName("Crypt"), new PdfName("FlateDecode")]) },
            { "DecodeParms", new PdfArray([new PdfDictionary { { "Name", new PdfName("StdCF") } }, PdfNull.Instance]) },
        };
        var unnamed = new PdfDictionary { { "Filter", new PdfName("Crypt") } };
        var identity = new PdfDictionary
        {
            { "Filter", new PdfName("Crypt") },
            { "DecodeParms", new PdfDictionary { { "Name", new PdfName("Identity") } } },
        };
        var cipher = encryptor.EncryptStream(14, 0, PlainText, "StdCF");

        // Act: decrypt the data of each stream
        var namedData = handler.DecryptStreamData(new PdfObjectId(14, 0), named, cipher);
        var unnamedData = handler.DecryptStreamData(new PdfObjectId(15, 0), unnamed, PlainText);
        var identityData = handler.DecryptStreamData(new PdfObjectId(16, 0), identity, PlainText);

        // Assert: the named filter decrypts; the identity filter leaves the data alone
        Assert.Equal(PlainText, namedData.ToArray());
        Assert.Equal(PlainText, unnamedData.ToArray());
        Assert.Equal(PlainText, identityData.ToArray());
    }

    /// <summary>
    ///     Proves that a stream naming a crypt filter that <c>/CF</c> does not define is reported as malformed.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_DecryptStreamData_UndefinedCryptFilter_ThrowsPdfFormatException()
    {
        // Arrange: a stream that names an undefined crypt filter
        var encryptor = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner");
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var dictionary = new PdfDictionary
        {
            { "Filter", new PdfName("Crypt") },
            { "DecodeParms", new PdfDictionary { { "Name", new PdfName("Missing") } } },
        };

        // Act / Assert: the filter cannot be found
        Assert.Throws<PdfFormatException>(() => handler.DecryptStreamData(new PdfObjectId(3, 0), dictionary, PlainText));
    }

    /// <summary>
    ///     Proves that the encryption dictionary, a cross-reference stream, and the <c>/Contents</c> of a
    ///     signature dictionary are left in the clear.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_DecryptObject_ExemptObjects_LeftInClear()
    {
        // Arrange: a handler that knows the encryption dictionary is object 20
        var encryptor = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner");
        var handler = StandardSecurityHandler.Create(
            encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user", encryptDictionaryId: new PdfObjectId(20, 0));
        var encryptString = new PdfString(PlainText);
        var encryptDictionary = new PdfDictionary { { "O", encryptString } };
        var xrefString = new PdfString(PlainText);
        var xref = new PdfStream(new PdfDictionary { { "Type", PdfNames.XRef }, { "ID", new PdfArray([xrefString]) } }, PlainText);
        var signatureContents = new PdfString(PlainText, PdfStringFormat.Hexadecimal);
        var signature = new PdfDictionary
        {
            { "Contents", signatureContents },
            { "ByteRange", new PdfArray([new PdfInteger(0), new PdfInteger(10)]) },
            { "Name", Encrypted(encryptor, 22) },
        };

        // Act: decrypt each
        var encryptResult = handler.DecryptObject(new PdfObjectId(20, 0), encryptDictionary);
        var xrefResult = handler.DecryptObject(new PdfObjectId(21, 0), xref);
        var signatureResult = (PdfDictionary)handler.DecryptObject(new PdfObjectId(22, 0), signature);

        // Assert: the exempt values are untouched; the signer name is decrypted
        Assert.Same(encryptString, ((PdfDictionary)encryptResult)["O"]);
        Assert.Same(xref, xrefResult);
        Assert.Same(xrefString, ((PdfArray)xref.Dictionary["ID"])[0]);
        Assert.Same(signatureContents, signatureResult["Contents"]);
        Assert.Equal(PlainText, ((PdfString)signatureResult["Name"]).Bytes.ToArray());
        Assert.Equal(new PdfObjectId(20, 0), handler.EncryptDictionaryId);
    }

    /// <summary>
    ///     Proves that a signature dictionary without <c>/Type</c> whose <c>/ByteRange</c> is an indirect
    ///     reference is still recognized, so its <c>/Contents</c> is left in the clear.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_DecryptObject_SignatureWithIndirectByteRange_LeavesContentsInClear()
    {
        // Arrange: a resolver holding the byte range as object 40, and a signature dictionary referring to it
        var encryptor = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner");
        var resolver = new TestObjectResolver();
        var byteRange = resolver.Add(
            40,
            new PdfArray([new PdfInteger(0), new PdfInteger(10), new PdfInteger(20), new PdfInteger(30)]));
        var handler = StandardSecurityHandler.Create(
            encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user", resolver);
        var signatureContents = new PdfString(PlainText, PdfStringFormat.Hexadecimal);
        var signature = new PdfDictionary
        {
            { "Contents", signatureContents },
            { "ByteRange", byteRange },
            { "Name", Encrypted(encryptor, 22) },
        };

        // Act: decrypt the signature dictionary
        var result = (PdfDictionary)handler.DecryptObject(new PdfObjectId(22, 0), signature);

        // Assert: the signature value is untouched, the reference is kept, and the signer name is decrypted
        Assert.Same(signatureContents, result["Contents"]);
        Assert.Same(byteRange, result["ByteRange"]);
        Assert.Equal(PlainText, ((PdfString)result["Name"]).Bytes.ToArray());
    }

    /// <summary>
    ///     Proves that only a direct <c>/Contents</c> string of a signature is left in the clear; a malformed
    ///     <c>/Contents</c> holding strings is decrypted like any other value.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_DecryptObject_SignatureWithNonStringContents_DecryptsNestedStrings()
    {
        // Arrange: a signature whose /Contents is an array holding an encrypted string
        var encryptor = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner");
        var handler = StandardSecurityHandler.Create(
            encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var signature = new PdfDictionary
        {
            { "Type", new PdfName("Sig") },
            { "Contents", new PdfArray([Encrypted(encryptor, 23)]) },
        };

        // Act: decrypt the signature dictionary
        var result = (PdfDictionary)handler.DecryptObject(new PdfObjectId(23, 0), signature);

        // Assert: the nested string is decrypted
        var contents = Assert.IsType<PdfArray>(result["Contents"]);
        Assert.Equal(PlainText, ((PdfString)contents[0]).Bytes.ToArray());
    }

    /// <summary>
    ///     Proves that damaged AES data is decrypted as far as it goes: too short for an initialization vector,
    ///     a partial final block, and invalid padding.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_DecryptString_DamagedAesData_DecryptsAvailableBlocks()
    {
        // Arrange: valid ciphertext of 32 plain bytes (three blocks after the vector), and damaged variants
        var encryptor = PdfTestEncryptor.CreateAes256(6, "user", "owner");
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var plain = Enumerable.Range(0, 32).Select(i => (byte)('a' + (i % 26))).ToArray();
        var cipher = encryptor.EncryptString(2, 0, plain);
        var id = new PdfObjectId(2, 0);

        // Act: decrypt short data, data with a partial block, and data whose padding block is missing
        var tooShort = handler.DecryptString(id, cipher.AsSpan()[..10]);
        var partial = handler.DecryptString(id, cipher.AsSpan()[..^5]);
        var withoutPadding = handler.DecryptString(id, cipher.AsSpan()[..^16]);

        // Assert: nothing, the first two blocks, and the first two blocks (no valid padding to remove)
        Assert.Empty(tooShort);
        Assert.Equal(plain, partial);
        Assert.Equal(plain, withoutPadding);
    }

    /// <summary>
    ///     Proves that a structure nested deeper than the limit is reported as malformed rather than overflowing
    ///     the stack.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_DecryptObject_NestingBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange: arrays nested beyond the limit
        var encryptor = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner");
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        PdfObject value = new PdfString(PlainText);
        for (var i = 0; i <= StandardSecurityHandler.MaxNestingDepth; i++)
        {
            value = new PdfArray([value]);
        }

        // Act / Assert: the walk stops at the limit
        Assert.Throws<PdfFormatException>(() => handler.DecryptObject(new PdfObjectId(1, 0), value));
    }

    /// <summary>
    ///     Proves that nested containers within the limit are refused, as a refusal, when the calling thread's
    ///     stack is nearly exhausted, instead of overflowing it.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_DecryptObject_StackNearlyExhausted_ThrowsPdfFormatException()
    {
        // Arrange: a string inside two arrays
        var encryptor = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner");
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");
        var value = new PdfArray([new PdfArray([new PdfString(PlainText)])]);

        // Act: decrypt with the stack nearly exhausted
        var failure = StackTestRunner.RunWithStackExhausted(() => handler.DecryptObject(new PdfObjectId(1, 0), value));

        // Assert: refused as malformed input, marked as a refusal
        Assert.True(Assert.IsType<PdfFormatException>(failure).IsRefusal);
    }

    /// <summary>
    ///     Proves that the handler is created from a trailer: absent <c>/Encrypt</c> means no handler, an
    ///     indirect dictionary is followed and its identifier kept, and the <c>/ID</c> supplies the key input.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_FromTrailer_EncryptEntries_CreatesHandlerWhenEncrypted()
    {
        // Arrange: a resolver holding the encryption dictionary as object 30, and two trailers
        var encryptor = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner");
        var resolver = new TestObjectResolver();
        var reference = resolver.Add(30, encryptor.EncryptDictionary);
        var encrypted = new PdfDictionary
        {
            { "Encrypt", reference },
            { "ID", new PdfArray([new PdfString(PdfTestEncryptor.DocumentId), new PdfString(PdfTestEncryptor.DocumentId)]) },
        };
        var plain = new PdfDictionary { { "Size", new PdfInteger(3) } };

        // Act: create handlers from both trailers
        var handler = StandardSecurityHandler.FromTrailer(encrypted, "user", resolver);
        var none = StandardSecurityHandler.FromTrailer(plain, "user", resolver);

        // Assert: only the encrypted trailer has a handler, which knows the dictionary's identifier
        Assert.NotNull(handler);
        Assert.Equal(new PdfObjectId(30, 0), handler.EncryptDictionaryId);
        Assert.Null(none);
    }

    /// <summary>
    ///     Proves that a missing <c>/ID</c> is tolerated as an empty identifier.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_FromTrailer_MissingId_UsesEmptyIdentifier()
    {
        // Arrange: an AES-256 document (which does not use the identifier) without /ID
        var encryptor = PdfTestEncryptor.CreateAes256(6, "user", "owner");
        var trailer = new PdfDictionary { { "Encrypt", encryptor.EncryptDictionary } };

        // Act: create the handler
        var handler = StandardSecurityHandler.FromTrailer(trailer, "user", resolver: null);

        // Assert: the handler exists and the direct dictionary has no identifier
        Assert.NotNull(handler);
        Assert.Null(handler.EncryptDictionaryId);
    }

    /// <summary>
    ///     Proves that an <c>/Encrypt</c> entry that is not a dictionary is malformed, and that a reference
    ///     without a resolver is a caller error.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_FromTrailer_InvalidEncryptEntry_Throws()
    {
        // Arrange: an /Encrypt number and an /Encrypt reference
        var number = new PdfDictionary { { "Encrypt", new PdfInteger(5) } };
        var reference = new PdfDictionary { { "Encrypt", new PdfReference(5, 0) } };

        // Act / Assert: the number is malformed; the reference cannot be followed without a resolver
        Assert.Throws<PdfFormatException>(() => StandardSecurityHandler.FromTrailer(number, null, null));
        Assert.Throws<InvalidOperationException>(() => StandardSecurityHandler.FromTrailer(reference, null, null));
    }

    /// <summary>
    ///     Proves that security handlers other than the Standard one are reported as unsupported.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_Create_PublicKeyHandler_ThrowsPdfUnsupportedFeatureException()
    {
        // Arrange: a public-key encryption dictionary
        var dictionary = new PdfDictionary
        {
            { "Filter", new PdfName("Adobe.PubSec") },
            { "SubFilter", new PdfName("adbe.pkcs7.s5") },
            { "V", new PdfInteger(4) },
        };

        // Act / Assert: the handler is not supported and the message names it
        var exception = Assert.Throws<PdfUnsupportedFeatureException>(
            () => StandardSecurityHandler.Create(dictionary, PdfTestEncryptor.DocumentId, null));
        Assert.Contains("Adobe.PubSec", exception.Message, StringComparison.Ordinal);
        Assert.Equal(PdfErrorCodes.EncryptionUnsupportedHandler, exception.Code);
        Assert.Equal("Adobe.PubSec", exception.Feature);
    }

    /// <summary>
    ///     Proves that unknown algorithm versions, revisions, and their combinations are reported as unsupported.
    /// </summary>
    /// <param name="version">The <c>/V</c> value.</param>
    /// <param name="revision">The <c>/R</c> value.</param>
    [Theory]
    [InlineData(0, 2)]
    [InlineData(3, 3)]
    [InlineData(2, 5)]
    [InlineData(5, 4)]
    [InlineData(5, 7)]
    [InlineData(6, 6)]
    public void StandardSecurityHandler_Create_UnsupportedVersionOrRevision_ThrowsPdfUnsupportedFeatureException(int version, int revision)
    {
        // Arrange: a valid dictionary with the version and revision replaced
        var dictionary = PdfTestEncryptor.CreateAes256(6, "user", "owner").EncryptDictionary;
        dictionary["V"] = new PdfInteger(version);
        dictionary["R"] = new PdfInteger(revision);

        // Act / Assert: the combination is not supported
        var exception = Assert.Throws<PdfUnsupportedFeatureException>(
            () => StandardSecurityHandler.Create(dictionary, PdfTestEncryptor.DocumentId, "user"));
        Assert.Equal(PdfErrorCodes.EncryptionUnsupportedVersion, exception.Code);
        Assert.Equal($"V{version}R{revision}", exception.Feature);
    }

    /// <summary>
    ///     Proves that a crypt filter method that does not belong to the version, or is unknown, is reported as
    ///     unsupported.
    /// </summary>
    /// <param name="method">The crypt filter method.</param>
    [Theory]
    [InlineData("AESV3")]
    [InlineData("Unknown")]
    public void StandardSecurityHandler_Create_UnsupportedCryptFilterMethod_ThrowsPdfUnsupportedFeatureException(string method)
    {
        // Arrange: a version 4 dictionary with the method replaced
        var dictionary = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner").EncryptDictionary;
        ((PdfDictionary)((PdfDictionary)dictionary["CF"])["StdCF"])["CFM"] = new PdfName(method);

        // Act / Assert: the method is not supported
        var exception = Assert.Throws<PdfUnsupportedFeatureException>(
            () => StandardSecurityHandler.Create(dictionary, PdfTestEncryptor.DocumentId, "user"));
        Assert.Equal(PdfErrorCodes.EncryptionUnsupportedMethod, exception.Code);
        Assert.Equal(method, exception.Feature);
    }

    /// <summary>
    ///     Proves that missing required entries, short values, and bad key lengths are reported as malformed.
    /// </summary>
    /// <param name="change">The defect to introduce.</param>
    [Theory]
    [InlineData("no-filter")]
    [InlineData("no-r")]
    [InlineData("no-o")]
    [InlineData("no-u")]
    [InlineData("no-p")]
    [InlineData("short-o")]
    [InlineData("p-not-number")]
    [InlineData("bad-length")]
    [InlineData("p-fractional")]
    [InlineData("p-above-32-bits")]
    [InlineData("p-below-32-bits")]
    [InlineData("r-wraps-to-valid")]
    [InlineData("length-fractional")]
    [InlineData("undefined-stream-filter")]
    public void StandardSecurityHandler_Create_MalformedDictionary_ThrowsPdfFormatException(string change)
    {
        // Arrange: a valid revision 3 (or 4 for the filter case) dictionary with one defect
        var dictionary = change == "undefined-stream-filter"
            ? PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner").EncryptDictionary
            : PdfTestEncryptor.CreateRc4(3, 128, "user", "owner").EncryptDictionary;
        switch (change)
        {
            case "no-filter": dictionary.Remove("Filter"); break;
            case "no-r": dictionary.Remove("R"); break;
            case "no-o": dictionary.Remove("O"); break;
            case "no-u": dictionary.Remove("U"); break;
            case "no-p": dictionary.Remove("P"); break;
            case "short-o": dictionary["O"] = new PdfString(new byte[31]); break;
            case "p-not-number": dictionary["P"] = new PdfName("All"); break;
            case "bad-length": dictionary["Length"] = new PdfInteger(44); break;
            case "p-fractional": dictionary["P"] = new PdfReal(-3904.5); break;
            case "p-above-32-bits": dictionary["P"] = new PdfInteger(uint.MaxValue + 1L); break;
            case "p-below-32-bits": dictionary["P"] = new PdfInteger(int.MinValue - 1L); break;
            case "r-wraps-to-valid": dictionary["R"] = new PdfInteger((1L << 32) + 3); break;
            case "length-fractional": dictionary["Length"] = new PdfReal(128.5); break;
            default: dictionary["StmF"] = new PdfName("Missing"); break;
        }

        // Act / Assert: the dictionary is malformed
        Assert.Throws<PdfFormatException>(
            () => StandardSecurityHandler.Create(dictionary, PdfTestEncryptor.DocumentId, "user"));
    }

    /// <summary>
    ///     Proves that permissions written as an unsigned 32-bit number are read as the signed value the key
    ///     derivation needs.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_Create_UnsignedPermissions_ReadAsSigned()
    {
        // Arrange: /P written as the unsigned form of -3904
        var encryptor = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner");
        encryptor.EncryptDictionary["P"] = new PdfInteger(unchecked((uint)PdfTestEncryptor.DefaultPermissions));

        // Act: open the document
        var handler = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user");

        // Assert: the password authenticated and the signed value is reported
        Assert.Equal(PdfTestEncryptor.DefaultPermissions, handler.Permissions);
    }

    /// <summary>
    ///     Proves that the public description of RC4 documents reports the handler, key length, and ciphers.
    /// </summary>
    /// <param name="revision">The revision.</param>
    /// <param name="keyBits">The key length in bits.</param>
    [Theory]
    [InlineData(2, 40)]
    [InlineData(3, 64)]
    [InlineData(3, 128)]
    public void StandardSecurityHandler_Info_Rc4Document_ReportsRc4WithKeyLength(int revision, int keyBits)
    {
        // Arrange: an RC4 document
        var encryptor = PdfTestEncryptor.CreateRc4(revision, keyBits, "user", "owner");

        // Act: open with the user password
        var info = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user").Info;

        // Assert: RC4 with the stated key length for strings, streams, and embedded files
        Assert.Equal("Standard", info.Filter);
        Assert.Null(info.SubFilter);
        Assert.Equal(revision == 2 ? 1 : 2, info.Version);
        Assert.Equal(revision, info.Revision);
        Assert.Equal(keyBits, info.KeyLengthBits);
        Assert.Equal(PdfEncryptionAlgorithm.Rc4, info.Algorithm);
        Assert.Equal(PdfCryptMethod.Rc4, info.StringMethod);
        Assert.Equal(PdfCryptMethod.Rc4, info.StreamMethod);
        Assert.Equal(PdfCryptMethod.Rc4, info.EmbeddedFileMethod);
        Assert.True(info.EncryptMetadata);
    }

    /// <summary>
    ///     Proves that the public description of crypt filter documents reports the algorithm of each revision.
    /// </summary>
    /// <param name="configuration">The encryption configuration.</param>
    /// <param name="expected">The expected algorithm.</param>
    /// <param name="keyBits">The expected key length in bits.</param>
    /// <param name="method">The expected string and stream method.</param>
    [Theory]
    [InlineData("R4-RC4-128", PdfEncryptionAlgorithm.Rc4, 128, PdfCryptMethod.Rc4)]
    [InlineData("R4-AESV2", PdfEncryptionAlgorithm.Aes128, 128, PdfCryptMethod.AesV2)]
    [InlineData("R5-AESV3", PdfEncryptionAlgorithm.Aes256, 256, PdfCryptMethod.AesV3)]
    [InlineData("R6-AESV3", PdfEncryptionAlgorithm.Aes256, 256, PdfCryptMethod.AesV3)]
    public void StandardSecurityHandler_Info_CryptFilterDocument_ReportsAlgorithm(
        string configuration,
        PdfEncryptionAlgorithm expected,
        int keyBits,
        PdfCryptMethod method)
    {
        // Arrange: a document of the configuration
        var encryptor = configuration switch
        {
            "R4-RC4-128" => PdfTestEncryptor.CreateVersion4("V2", "user", "owner"),
            "R4-AESV2" => PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner"),
            "R5-AESV3" => PdfTestEncryptor.CreateAes256(5, "user", "owner"),
            _ => PdfTestEncryptor.CreateAes256(6, "user", "owner"),
        };

        // Act: open with the user password
        var info = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user").Info;

        // Assert: the algorithm, key length, and filter methods
        Assert.Equal(expected, info.Algorithm);
        Assert.Equal(keyBits, info.KeyLengthBits);
        Assert.Equal(method, info.StringMethod);
        Assert.Equal(method, info.StreamMethod);
        Assert.Equal(method, info.EmbeddedFileMethod);
    }

    /// <summary>
    ///     Proves that identity crypt filters are reported as no cipher, per filter and as a whole.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_Info_IdentityFilters_ReportsNoCipher()
    {
        // Arrange: strings use AES, streams are in the clear; and a document where both are in the clear
        var mixed = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", streamFilter: "Identity");
        var clear = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", stringFilter: "Identity", streamFilter: "Identity");

        // Act: open both
        var mixedInfo = StandardSecurityHandler.Create(mixed.EncryptDictionary, PdfTestEncryptor.DocumentId, "user").Info;
        var clearInfo = StandardSecurityHandler.Create(clear.EncryptDictionary, PdfTestEncryptor.DocumentId, "user").Info;

        // Assert: the mixed document is AES-128 with clear streams; the other has no cipher
        Assert.Equal(PdfCryptMethod.AesV2, mixedInfo.StringMethod);
        Assert.Equal(PdfCryptMethod.None, mixedInfo.StreamMethod);
        Assert.Equal(PdfEncryptionAlgorithm.Aes128, mixedInfo.Algorithm);
        Assert.Equal(PdfEncryptionAlgorithm.None, clearInfo.Algorithm);
    }

    /// <summary>
    ///     Proves that the public description reports which credential opened the document.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_Info_Credentials_ReportsOwnerUserAndEmptyUser()
    {
        // Arrange: documents with a user password and with an empty one
        var secret = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner");
        var open = PdfTestEncryptor.CreateAes256(6, string.Empty, "owner");

        // Act: open them with each password
        var owner = StandardSecurityHandler.Create(secret.EncryptDictionary, PdfTestEncryptor.DocumentId, "owner").Info;
        var user = StandardSecurityHandler.Create(secret.EncryptDictionary, PdfTestEncryptor.DocumentId, "user").Info;
        var empty = StandardSecurityHandler.Create(open.EncryptDictionary, PdfTestEncryptor.DocumentId, null).Info;
        var emptyText = StandardSecurityHandler.Create(open.EncryptDictionary, PdfTestEncryptor.DocumentId, string.Empty).Info;
        var ownerOfOpen = StandardSecurityHandler.Create(open.EncryptDictionary, PdfTestEncryptor.DocumentId, "owner").Info;

        // Assert: the credential of each
        Assert.Equal(PdfEncryptionCredential.OwnerPassword, owner.Credential);
        Assert.Equal(PdfEncryptionCredential.UserPassword, user.Credential);
        Assert.Equal(PdfEncryptionCredential.EmptyUserPassword, empty.Credential);
        Assert.Equal(PdfEncryptionCredential.EmptyUserPassword, emptyText.Credential);
        Assert.Equal(PdfEncryptionCredential.OwnerPassword, ownerOfOpen.Credential);
    }

    /// <summary>
    ///     Proves that the permissions of <c>/P</c>, signed or unsigned, are decoded and the raw value is kept.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_Info_Permissions_DecodesFlagsAndRawValue()
    {
        // Arrange: a document that allows printing, copying, and high-quality printing, written signed
        var allowed = PdfPermissions.Print | PdfPermissions.Copy | PdfPermissions.HighQualityPrint;
        var raw = unchecked((int)0xFFFFF0C0) | (int)allowed;
        var encryptor = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner", raw);

        // Act: open it, and again with /P rewritten in unsigned form
        var signed = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user").Info;
        encryptor.EncryptDictionary["P"] = new PdfInteger(unchecked((uint)raw));
        var unsigned = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user").Info;

        // Assert: both decode to the same flags and the same signed raw value
        Assert.Equal(allowed, signed.Permissions);
        Assert.Equal(raw, signed.RawPermissions);
        Assert.True(signed.RawPermissions < 0);
        Assert.Equal(allowed, unsigned.Permissions);
        Assert.Equal(raw, unsigned.RawPermissions);
    }

    /// <summary>
    ///     Proves that <c>/EncryptMetadata false</c> and a <c>/SubFilter</c> name are reported.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_Info_EncryptMetadataFalseAndSubFilter_AreReported()
    {
        // Arrange: a revision 4 document without metadata encryption, with a sub-filter name
        var encryptor = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", encryptMetadata: false);
        encryptor.EncryptDictionary["SubFilter"] = new PdfName("Example.SubFilter");

        // Act: open it
        var info = StandardSecurityHandler.Create(encryptor.EncryptDictionary, PdfTestEncryptor.DocumentId, "user").Info;

        // Assert: metadata is reported as not encrypted, and the sub-filter is kept
        Assert.False(info.EncryptMetadata);
        Assert.Equal("Example.SubFilter", info.SubFilter);
    }
    /// <summary>
    ///     Proves that what the handler encrypts for writing, the same handler decrypts, for every cipher, with a new
    ///     random initialization vector for each AES value, and that the encrypted bytes differ from the plain text.
    /// </summary>
    /// <param name="scheme">The scheme whose dictionary the handler is created from.</param>
    /// <param name="method">The expected cipher.</param>
    [Theory]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key40, PdfCryptMethod.Rc4)]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key128, PdfCryptMethod.Rc4)]
    [InlineData(PdfEncryptionScheme.Aes128, PdfCryptMethod.AesV2)]
    [InlineData(PdfEncryptionScheme.Aes256, PdfCryptMethod.AesV3)]
    public void StandardSecurityHandler_Encrypt_StringsAndStreams_RoundTripThroughDecrypt(PdfEncryptionScheme scheme, PdfCryptMethod method)
    {
        // Arrange: a handler for a written dictionary
        var options = new PdfEncryptionOptions { Scheme = scheme, UserPassword = "user", OwnerPassword = "owner" };
        var dictionary = StandardEncryptionWriter.CreateDictionary(options, PdfTestEncryptor.DocumentId);
        var handler = StandardSecurityHandler.Create(dictionary, PdfTestEncryptor.DocumentId, "owner");
        var id = new PdfObjectId(7, 0);
        var stream = new PdfDictionary { { PdfNames.Length, new PdfInteger(0) } };

        // Act
        var text = handler.EncryptString(id, PlainText);
        var again = handler.EncryptString(id, PlainText);
        var data = handler.EncryptStreamData(id, stream, PlainText);

        // Assert: encrypted, readable again, and random for AES (the initialization vector) and the same for RC4
        Assert.Equal(method, handler.Info.StringMethod);
        Assert.NotEqual(PlainText, text);
        Assert.Equal(PlainText, handler.DecryptString(id, text));
        Assert.Equal(PlainText, handler.DecryptStreamData(id, stream, data).ToArray());
        if (method == PdfCryptMethod.Rc4)
        {
            Assert.Equal(PlainText.Length, text.Length);
            Assert.Equal(text, again);
        }
        else
        {
            Assert.Equal(16 + ((PlainText.Length / 16) + 1) * 16, text.Length);
            Assert.NotEqual(text, again);
        }

        // Assert: another object decrypts differently for the per-object key schemes, and the empty string works
        Assert.Equal(Array.Empty<byte>(), handler.DecryptString(id, handler.EncryptString(id, [])));
        if (method != PdfCryptMethod.AesV3)
        {
            Assert.NotEqual(PlainText, handler.DecryptString(new PdfObjectId(8, 0), text));
        }
    }

    /// <summary>
    ///     Proves that the stream encryption follows the type of the stream: nothing for a cross-reference stream and
    ///     for metadata that the document leaves in the clear, which is marked as such, and encryption for the rest
    ///     even when the stored dictionary names a crypt filter, because a writer does not keep it.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_EncryptStreamData_ByStreamType_ClearOrEncrypted()
    {
        // Arrange: handlers for AES-256 with and without metadata encryption
        var clear = StandardSecurityHandler.Create(
            StandardEncryptionWriter.CreateDictionary(PdfEncryptionOptions.Aes256("pw", encryptMetadata: false), PdfTestEncryptor.DocumentId),
            PdfTestEncryptor.DocumentId,
            "pw");
        var encrypted = StandardSecurityHandler.Create(
            StandardEncryptionWriter.CreateDictionary(PdfEncryptionOptions.Aes256("pw"), PdfTestEncryptor.DocumentId),
            PdfTestEncryptor.DocumentId,
            "pw");
        var id = new PdfObjectId(5, 0);
        var xref = new PdfDictionary { { PdfNames.Type, PdfNames.XRef } };
        var metadata = new PdfDictionary { { PdfNames.Type, PdfNames.Metadata } };
        var named = new PdfDictionary
        {
            { PdfNames.Filter, new PdfArray([new PdfName("Crypt")]) },
            { PdfNames.DecodeParms, new PdfArray([new PdfDictionary { { "Name", new PdfName("Identity") } }]) },
        };

        // Act and assert: the cross-reference stream and the metadata that is left in the clear are returned as they are
        Assert.Equal(PlainText, clear.EncryptStreamData(id, xref, PlainText).ToArray());
        Assert.Equal(PlainText, clear.EncryptStreamData(id, metadata, PlainText).ToArray());
        Assert.True(clear.IsMetadataLeftInClear(metadata));
        Assert.False(clear.IsMetadataLeftInClear(xref));
        Assert.False(encrypted.IsMetadataLeftInClear(metadata));

        // Assert: everything else is encrypted, an explicit crypt filter in the stored dictionary included
        Assert.NotEqual(PlainText, encrypted.EncryptStreamData(id, metadata, PlainText).ToArray());
        Assert.NotEqual(PlainText, clear.EncryptStreamData(id, new PdfDictionary(), PlainText).ToArray());
        Assert.NotEqual(PlainText, clear.EncryptStreamData(id, named, PlainText).ToArray());
        Assert.Equal(PlainText, clear.EncryptStreamData(id, xref, PlainText).ToArray());
        Assert.Throws<ArgumentNullException>(() => clear.EncryptStreamData(id, null!, PlainText));
        Assert.Throws<ArgumentNullException>(() => clear.IsMetadataLeftInClear(null!));
    }

    /// <summary>
    ///     Proves that a metadata stream is recognized by its <c>/Type</c> and, when present, its <c>/Subtype</c>, given
    ///     directly or through references, and that a reference without a resolver does not match.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_IsMetadataStream_DirectAndIndirectEntries_RecognizedConsistently()
    {
        // Arrange: a resolver that holds the type and the subtype names
        var resolver = new TestObjectResolver();
        var type = resolver.Add(30, PdfNames.Metadata);
        var subtype = resolver.Add(31, new PdfName("XML"));
        var direct = new PdfDictionary { { PdfNames.Type, PdfNames.Metadata } };
        var indirectType = new PdfDictionary { { PdfNames.Type, type }, { PdfNames.Subtype, new PdfName("XML") } };
        var indirectBoth = new PdfDictionary { { PdfNames.Type, type }, { PdfNames.Subtype, subtype } };
        var otherSubtype = new PdfDictionary { { PdfNames.Type, PdfNames.Metadata }, { PdfNames.Subtype, new PdfName("Image") } };
        var otherType = new PdfDictionary { { PdfNames.Type, PdfNames.XRef } };

        // Act and assert
        Assert.True(StandardSecurityHandler.IsMetadataStream(direct, null));
        Assert.True(StandardSecurityHandler.IsMetadataStream(indirectType, resolver));
        Assert.True(StandardSecurityHandler.IsMetadataStream(indirectBoth, resolver));
        Assert.False(StandardSecurityHandler.IsMetadataStream(indirectType, null));
        Assert.False(StandardSecurityHandler.IsMetadataStream(otherSubtype, resolver));
        Assert.False(StandardSecurityHandler.IsMetadataStream(otherType, resolver));
        Assert.False(StandardSecurityHandler.IsMetadataStream(new PdfDictionary(), resolver));
        Assert.Throws<ArgumentNullException>(() => StandardSecurityHandler.IsMetadataStream(null!, resolver));
    }

    /// <summary>
    ///     Proves that a signature dictionary is recognized for the writer, which leaves its contents in the clear.
    /// </summary>
    [Fact]
    public void StandardSecurityHandler_IsSignatureDictionary_SignatureAndOthers_RecognizedByTypeOrByteRange()
    {
        // Arrange
        var handler = StandardSecurityHandler.Create(
            StandardEncryptionWriter.CreateDictionary(PdfEncryptionOptions.Aes256("pw"), PdfTestEncryptor.DocumentId),
            PdfTestEncryptor.DocumentId,
            "pw");

        // Act and assert
        Assert.True(handler.IsSignatureDictionary(new PdfDictionary { { PdfNames.Type, new PdfName("Sig") } }));
        Assert.True(handler.IsSignatureDictionary(new PdfDictionary
        {
            { "Contents", new PdfString(new byte[4], PdfStringFormat.Hexadecimal) },
            { "ByteRange", new PdfArray([new PdfInteger(0), new PdfInteger(1)]) },
        }));
        Assert.False(handler.IsSignatureDictionary(new PdfDictionary { { "Contents", new PdfString(new byte[4]) } }));
    }

    /// <summary>
    ///     Encrypts the plain text as a hexadecimal string of an object.
    /// </summary>
    /// <param name="encryptor">The encryptor.</param>
    /// <param name="number">The object number.</param>
    /// <returns>The encrypted string.</returns>
    private static PdfString Encrypted(PdfTestEncryptor encryptor, int number) =>
        new(encryptor.EncryptString(number, 0, PlainText), PdfStringFormat.Hexadecimal);

    /// <summary>
    ///     Creates the encryptor of a document that encrypts only its embedded files, with a crypt filter that has the given
    ///     authorization event; strings and streams are in the clear.
    /// </summary>
    /// <param name="version">The algorithm version, 4 (AES-128) or 5 (AES-256).</param>
    /// <param name="authEvent">The <c>/AuthEvent</c> of the crypt filter.</param>
    /// <returns>The encryptor.</returns>
    private static PdfTestEncryptor CreateEfOpenEncryptor(int version, string authEvent) =>
        version == 4
            ? PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", stringFilter: "Identity", streamFilter: "Identity", embeddedFileFilter: "StdCF", authEvent: authEvent)
            : PdfTestEncryptor.CreateAes256(6, "user", "owner", "Identity", "Identity", "StdCF", authEvent);
}
