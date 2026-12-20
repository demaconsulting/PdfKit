using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Security;

namespace DemaConsulting.PdfKit.Core.Tests.Security;

/// <summary>
///     Subsystem tests for the Security subsystem.
/// </summary>
/// <remarks>
///     The tests drive the subsystem through its entry point, <see cref="StandardSecurityHandler.FromTrailer"/>,
///     with the trailer and objects of real encrypted files: the pypdf-generated fixtures, read by the
///     test-only <see cref="FixtureObjectReader"/>, and documents produced by the independent
///     <see cref="PdfTestEncryptor"/>. Key derivation and RC4 are the real units.
/// </remarks>
public class SecuritySubsystemTests
{
    /// <summary>
    ///     The decrypted content stream of every pypdf fixture.
    /// </summary>
    private static readonly byte[] FixtureContent = "0 0 1 rg 20 20 60 60 re f"u8.ToArray();

    /// <summary>
    ///     The plain text of the documents built by the test encryptor.
    /// </summary>
    private static readonly byte[] PlainText = "q 1 0 0 1 0 0 cm Q"u8.ToArray();

    /// <summary>
    ///     The pypdf fixtures with their user passwords (see <c>Fixtures/README.md</c>).
    /// </summary>
    private static readonly (string FileName, string? UserPassword)[] Fixtures =
    [
        ("encrypted-rc4-40-r2-user-password.pdf", "user-secret"),
        ("encrypted-rc4-128-r3-user-password.pdf", "user-secret"),
        ("encrypted-aes128-r4-user-password.pdf", "user-secret"),
        ("encrypted-aes256-r5-user-password.pdf", "user-secret"),
        ("encrypted-aes256-r6-user-password.pdf", "user-secret"),
        ("encrypted-aes256-r6-empty-user-password.pdf", null),
        ("encrypted-aes256-r6-utf8-password.pdf", "p\u00e4ssw\u00f6rd\u20ac"),
    ];

    /// <summary>
    ///     Gets the pypdf fixtures with their user passwords.
    /// </summary>
#pragma warning disable IDE0028 // A two-column theory data set is built from rows; it is not a collection of single elements
    public static TheoryData<string, string?> PypdfFixtures => new(Fixtures);
#pragma warning restore IDE0028

    /// <summary>
    ///     Gets the names of the pypdf fixtures.
    /// </summary>
    public static TheoryData<string> PypdfFixtureNames => [.. Fixtures.Select(fixture => fixture.FileName)];

    /// <summary>
    ///     Proves that independently generated documents of every revision open with the user password and
    ///     their content stream and document information string decrypt.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    /// <param name="userPassword">The user password; null for none.</param>
    [Theory]
    [MemberData(nameof(PypdfFixtures))]
    public void SecuritySubsystem_PypdfFixtures_UserPassword_DecryptsContentAndInfo(string fileName, string? userPassword)
    {
        // Arrange: the trailer and objects of the fixture
        var fixture = FixtureObjectReader.Load(fileName);

        // Act: open with the user password and decrypt the content stream and the information dictionary
        var handler = StandardSecurityHandler.FromTrailer(fixture.Trailer, userPassword, fixture.CreateResolver());
        var content = (PdfStream)handler!.DecryptObject(new PdfObjectId(5, 0), fixture.Objects[new PdfObjectId(5, 0)]);
        var info = (PdfDictionary)handler.DecryptObject(new PdfObjectId(1, 0), fixture.Objects[new PdfObjectId(1, 0)]);

        // Assert: the user is authenticated and both decrypt to the known plain text
        Assert.False(handler.IsOwnerAuthenticated);
        Assert.Equal(FixtureContent, content.EncodedData.ToArray());
        Assert.Equal("pypdf", ((PdfString)info["Producer"]).ToText());
    }

    /// <summary>
    ///     Proves that independently generated documents of every revision open with the owner password.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    [Theory]
    [MemberData(nameof(PypdfFixtureNames))]
    public void SecuritySubsystem_PypdfFixtures_OwnerPassword_AuthenticatesAsOwner(string fileName)
    {
        // Arrange: the trailer and objects of the fixture, whose owner password is always the same
        var fixture = FixtureObjectReader.Load(fileName);

        // Act: open with the owner password and decrypt the content stream
        var handler = StandardSecurityHandler.FromTrailer(fixture.Trailer, "owner-secret", fixture.CreateResolver());
        var content = (PdfStream)handler!.DecryptObject(new PdfObjectId(5, 0), fixture.Objects[new PdfObjectId(5, 0)]);

        // Assert: the owner is authenticated and the content decrypts
        Assert.True(handler.IsOwnerAuthenticated);
        Assert.Equal(FixtureContent, content.EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that a wrong password for an independently generated document is reported as a password
    ///     failure.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    [Theory]
    [InlineData("encrypted-rc4-40-r2-user-password.pdf")]
    [InlineData("encrypted-aes128-r4-user-password.pdf")]
    [InlineData("encrypted-aes256-r6-user-password.pdf")]
    public void SecuritySubsystem_PypdfFixtures_WrongPassword_ThrowsPdfPasswordException(string fileName)
    {
        // Arrange: the trailer and objects of the fixture
        var fixture = FixtureObjectReader.Load(fileName);

        // Act / Assert: a wrong password does not open it
        Assert.Throws<PdfPasswordException>(
            () => StandardSecurityHandler.FromTrailer(fixture.Trailer, "wrong", fixture.CreateResolver()));
    }

    /// <summary>
    ///     Proves that documents of every supported revision and cipher, built by the independent encryptor,
    ///     open with the user and the owner password and decrypt strings and streams.
    /// </summary>
    /// <param name="configuration">The encryption configuration.</param>
    [Theory]
    [InlineData("R2-RC4-40")]
    [InlineData("R3-RC4-64")]
    [InlineData("R3-RC4-128")]
    [InlineData("R4-RC4-128")]
    [InlineData("R4-RC4-40")]
    [InlineData("R4-RC4-48")]
    [InlineData("R4-AESV2")]
    [InlineData("R4-AESV2-NamedFilter")]
    [InlineData("R5-AESV3")]
    [InlineData("R6-AESV3")]
    public void SecuritySubsystem_AllRevisions_UserAndOwnerPasswords_DecryptStringsAndStreams(string configuration)
    {
        // Arrange: a document of the configuration and an encrypted page-like object
        var encryptor = configuration switch
        {
            "R2-RC4-40" => PdfTestEncryptor.CreateRc4(2, 40, "user", "owner"),
            "R3-RC4-64" => PdfTestEncryptor.CreateRc4(3, 64, "user", "owner"),
            "R3-RC4-128" => PdfTestEncryptor.CreateRc4(3, 128, "user", "owner"),
            "R4-RC4-128" => PdfTestEncryptor.CreateVersion4("V2", "user", "owner"),
            "R4-RC4-40" => PdfTestEncryptor.CreateVersion4("V2", "user", "owner", keyBits: 40),
            "R4-RC4-48" => PdfTestEncryptor.CreateVersion4("V2", "user", "owner", keyBits: 48),
            "R4-AESV2" => PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner"),
            "R4-AESV2-NamedFilter" => PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", filterName: "DocFilter"),
            "R5-AESV3" => PdfTestEncryptor.CreateAes256(5, "user", "owner"),
            _ => PdfTestEncryptor.CreateAes256(6, "user", "owner"),
        };
        var (trailer, resolver) = CreateTrailer(encryptor);

        foreach (var (password, isOwner) in new[] { ("user", false), ("owner", true) })
        {
            // Act: open with the password and decrypt a stream that carries a string in its dictionary
            var stream = new PdfStream(
                new PdfDictionary { { "Title", new PdfString(encryptor.EncryptString(4, 0, PlainText)) } },
                encryptor.EncryptStream(4, 0, PlainText));
            var handler = StandardSecurityHandler.FromTrailer(trailer, password, resolver);
            var result = (PdfStream)handler!.DecryptObject(new PdfObjectId(4, 0), stream);

            // Assert: the right password kind is reported and everything decrypts
            Assert.Equal(isOwner, handler.IsOwnerAuthenticated);
            Assert.Equal(PlainText, result.EncodedData.ToArray());
            Assert.Equal(PlainText, ((PdfString)result.Dictionary["Title"]).Bytes.ToArray());
        }
    }

    /// <summary>
    ///     Proves that the objects the standard leaves in the clear are not decrypted: the encryption dictionary,
    ///     a cross-reference stream, metadata with <c>/EncryptMetadata false</c>, and a stream with the
    ///     identity crypt filter.
    /// </summary>
    [Fact]
    public void SecuritySubsystem_UnencryptedObjects_LeftInClear()
    {
        // Arrange: a revision 4 document without metadata encryption and four clear objects
        var encryptor = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", encryptMetadata: false);
        var (trailer, resolver) = CreateTrailer(encryptor);
        var handler = StandardSecurityHandler.FromTrailer(trailer, "user", resolver)!;
        var xref = new PdfStream(new PdfDictionary { { "Type", PdfNames.XRef } }, PlainText);
        var metadata = new PdfStream(new PdfDictionary { { "Type", PdfNames.Metadata } }, PlainText);
        var identity = new PdfStream(new PdfDictionary { { "Filter", new PdfName("Crypt") } }, PlainText);

        // Act: decrypt each object
        var encryptResult = handler.DecryptObject(handler.EncryptDictionaryId!.Value, encryptor.EncryptDictionary);
        var xrefResult = handler.DecryptObject(new PdfObjectId(40, 0), xref);
        var metadataResult = handler.DecryptObject(new PdfObjectId(41, 0), metadata);
        var identityResult = handler.DecryptObject(new PdfObjectId(42, 0), identity);

        // Assert: every object is returned unchanged
        Assert.Same(encryptor.EncryptDictionary, encryptResult);
        Assert.Same(xref, xrefResult);
        Assert.Same(metadata, metadataResult);
        Assert.Same(identity, identityResult);
    }

    /// <summary>
    ///     Proves that a document using the public-key security handler is reported as unsupported.
    /// </summary>
    [Fact]
    public void SecuritySubsystem_UnsupportedHandler_PublicKeyFixture_ThrowsPdfUnsupportedFeatureException()
    {
        // Arrange: the fixture whose /Encrypt names /Adobe.PubSec
        var fixture = FixtureObjectReader.Load("encrypted-trailer.pdf");

        // Act / Assert: the handler is refused
        Assert.Throws<PdfUnsupportedFeatureException>(
            () => StandardSecurityHandler.FromTrailer(fixture.Trailer, null, fixture.CreateResolver()));
    }

    /// <summary>
    ///     Proves that an <c>/Encrypt</c> reference to a missing object and a dictionary without its password
    ///     values are reported as malformed.
    /// </summary>
    [Fact]
    public void SecuritySubsystem_MalformedEncryption_ThrowsPdfFormatException()
    {
        // Arrange: a dangling /Encrypt reference, and a dictionary without /U
        var resolver = new TestObjectResolver();
        var dangling = new PdfDictionary { { "Encrypt", new PdfReference(99, 0) } };
        var encryptor = PdfTestEncryptor.CreateAes256(6, "user", "owner");
        encryptor.EncryptDictionary.Remove("U");
        var incomplete = new PdfDictionary { { "Encrypt", encryptor.EncryptDictionary } };

        // Act / Assert: both are malformed
        Assert.Throws<PdfFormatException>(() => StandardSecurityHandler.FromTrailer(dangling, null, resolver));
        Assert.Throws<PdfFormatException>(() => StandardSecurityHandler.FromTrailer(incomplete, "user", resolver));
    }

    /// <summary>
    ///     Proves that the encryption details of independently generated documents of every revision are
    ///     reported with the credential that opened them.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    /// <param name="version">The expected algorithm version.</param>
    /// <param name="revision">The expected revision.</param>
    /// <param name="algorithm">The expected algorithm.</param>
    /// <param name="keyBits">The expected key length in bits.</param>
    [Theory]
    [InlineData("encrypted-rc4-40-r2-user-password.pdf", 1, 2, PdfEncryptionAlgorithm.Rc4, 40)]
    [InlineData("encrypted-rc4-128-r3-user-password.pdf", 2, 3, PdfEncryptionAlgorithm.Rc4, 128)]
    [InlineData("encrypted-aes128-r4-user-password.pdf", 4, 4, PdfEncryptionAlgorithm.Aes128, 128)]
    [InlineData("encrypted-aes256-r5-user-password.pdf", 5, 5, PdfEncryptionAlgorithm.Aes256, 256)]
    [InlineData("encrypted-aes256-r6-user-password.pdf", 5, 6, PdfEncryptionAlgorithm.Aes256, 256)]
    public void SecuritySubsystem_PypdfFixtures_Info_ReportsDetailsAndCredential(
        string fileName,
        int version,
        int revision,
        PdfEncryptionAlgorithm algorithm,
        int keyBits)
    {
        // Arrange: the trailer and objects of the fixture
        var fixture = FixtureObjectReader.Load(fileName);

        // Act: open with the user password and with the owner password
        var user = StandardSecurityHandler.FromTrailer(fixture.Trailer, "user-secret", fixture.CreateResolver())!.Info;
        var owner = StandardSecurityHandler.FromTrailer(fixture.Trailer, "owner-secret", fixture.CreateResolver())!.Info;

        // Assert: the same details either way, with the credential that was used
        Assert.Equal(version, user.Version);
        Assert.Equal(revision, user.Revision);
        Assert.Equal(algorithm, user.Algorithm);
        Assert.Equal(keyBits, user.KeyLengthBits);
        Assert.Equal(user.RawPermissions, owner.RawPermissions);
        Assert.Equal(PdfEncryptionCredential.UserPassword, user.Credential);
        Assert.Equal(PdfEncryptionCredential.OwnerPassword, owner.Credential);
    }

    /// <summary>
    ///     Proves that a document with an empty user password is reported as opened with the empty user password.
    /// </summary>
    [Fact]
    public void SecuritySubsystem_PypdfFixtures_EmptyUserPassword_ReportsEmptyUserCredential()
    {
        // Arrange: the fixture with an empty user password
        var fixture = FixtureObjectReader.Load("encrypted-aes256-r6-empty-user-password.pdf");

        // Act: open without a password
        var info = StandardSecurityHandler.FromTrailer(fixture.Trailer, null, fixture.CreateResolver())!.Info;

        // Assert: opened by the empty user password
        Assert.Equal(PdfEncryptionCredential.EmptyUserPassword, info.Credential);
        Assert.Equal(PdfEncryptionAlgorithm.Aes256, info.Algorithm);
    }

    /// <summary>
    ///     Proves that the details of documents built by the independent encryptor are reported for every
    ///     configuration, and that <c>/EncryptMetadata false</c> is reported.
    /// </summary>
    [Fact]
    public void SecuritySubsystem_AllRevisions_Info_ReportsAlgorithmMetadataAndPermissions()
    {
        // Arrange: one document per cipher, one without metadata encryption, and one with chosen permissions
        var permissions = unchecked((int)0xFFFFF0C0) | (int)(PdfPermissions.Modify | PdfPermissions.Annotate);
        var rc4 = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner", permissions);
        var aes128 = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", encryptMetadata: false);
        var aes256 = PdfTestEncryptor.CreateAes256(6, "user", "owner");

        // Act: open them through their trailers
        var rc4Info = StandardSecurityHandler.FromTrailer(CreateTrailer(rc4).Trailer, "user", CreateTrailer(rc4).Resolver)!.Info;
        var aes128Info = StandardSecurityHandler.FromTrailer(CreateTrailer(aes128).Trailer, "user", CreateTrailer(aes128).Resolver)!.Info;
        var aes256Info = StandardSecurityHandler.FromTrailer(CreateTrailer(aes256).Trailer, "owner", CreateTrailer(aes256).Resolver)!.Info;

        // Assert: algorithms, metadata flag, permissions, and credentials
        Assert.Equal(PdfEncryptionAlgorithm.Rc4, rc4Info.Algorithm);
        Assert.Equal(PdfPermissions.Modify | PdfPermissions.Annotate, rc4Info.Permissions);
        Assert.True(rc4Info.EncryptMetadata);
        Assert.Equal(PdfEncryptionAlgorithm.Aes128, aes128Info.Algorithm);
        Assert.False(aes128Info.EncryptMetadata);
        Assert.Equal(PdfEncryptionAlgorithm.Aes256, aes256Info.Algorithm);
        Assert.Equal(PdfEncryptionCredential.OwnerPassword, aes256Info.Credential);
    }

    /// <summary>
    ///     Proves that the dictionary and the handler of a written encryption work together for every scheme: both
    ///     passwords authenticate through the trailer, and what the handler of one password encrypts, the handler of
    ///     the other decrypts, for strings and streams, with a cross-reference stream left in the clear.
    /// </summary>
    /// <param name="scheme">The scheme.</param>
    [Theory]
    [InlineData(PdfEncryptionScheme.Aes256)]
    [InlineData(PdfEncryptionScheme.Aes128)]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key128)]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key40)]
    public void SecuritySubsystem_WriteEncryption_AllSchemes_DictionaryAuthenticatesAndRoundTrips(PdfEncryptionScheme scheme)
    {
        // Arrange: the written dictionary in a trailer with the identifier it was derived from
        var options = new PdfEncryptionOptions { Scheme = scheme, UserPassword = "user", OwnerPassword = "owner" };
        var resolver = new TestObjectResolver();
        var trailer = new PdfDictionary
        {
            { "Encrypt", resolver.Add(50, StandardEncryptionWriter.CreateDictionary(options, PdfTestEncryptor.DocumentId)) },
            { "ID", new PdfArray([new PdfString(PdfTestEncryptor.DocumentId), new PdfString(PdfTestEncryptor.DocumentId)]) },
        };
        var id = new PdfObjectId(12, 0);
        var plain = "BT /F1 12 Tf (Hello) Tj ET"u8.ToArray();

        // Act: authenticate with each password, and encrypt with the owner's handler
        var owner = StandardSecurityHandler.FromTrailer(trailer, "owner", resolver)!;
        var user = StandardSecurityHandler.FromTrailer(trailer, "user", resolver)!;
        var text = owner.EncryptString(id, plain);
        var data = owner.EncryptStreamData(id, new PdfDictionary(), plain);
        var xref = owner.EncryptStreamData(id, new PdfDictionary { { PdfNames.Type, PdfNames.XRef } }, plain);

        // Assert: the credentials, the round trip through the other handler, and the stream left in the clear
        Assert.True(owner.IsOwnerAuthenticated);
        Assert.False(user.IsOwnerAuthenticated);
        Assert.NotEqual(plain, text);
        Assert.Equal(plain, user.DecryptString(id, text));
        Assert.Equal(plain, user.DecryptStreamData(id, new PdfDictionary(), data).ToArray());
        Assert.Equal(plain, xref.ToArray());
        Assert.Throws<PdfPasswordException>(() => StandardSecurityHandler.FromTrailer(trailer, "wrong", resolver));
    }

    /// <summary>
    ///     Proves that the subsystem opens a document that encrypts only its embedded files with an <c>/EFOpen</c> crypt
    ///     filter without a password (the credential is not authenticated, the strings and streams are in the clear), refuses
    ///     the data of the embedded file with a password exception rather than returning garbage, and decrypts it with the
    ///     password.
    /// </summary>
    [Fact]
    public void SecuritySubsystem_EfOpenDocument_NoPassword_DefersAndRefusesEmbeddedFile()
    {
        // Arrange: an AES-256 trailer with an EFOpen filter for the embedded files only, and an encrypted embedded file
        var encryptor = PdfTestEncryptor.CreateAes256(6, "user", "owner", "Identity", "Identity", "StdCF", "EFOpen");
        var (trailer, resolver) = CreateTrailer(encryptor);
        var dictionary = new PdfDictionary { { "Type", new PdfName("EmbeddedFile") } };
        var cipher = encryptor.EncryptStream(8, 0, PlainText, "StdCF");

        // Act: open without a password and with the user password
        var deferred = StandardSecurityHandler.FromTrailer(trailer, null, resolver)!;
        var opened = StandardSecurityHandler.FromTrailer(trailer, "user", resolver)!;

        // Assert: the deferred handler refuses the data with the password code; the opened one decrypts it
        Assert.True(deferred.IsAuthenticationDeferred);
        Assert.Equal(PdfEncryptionCredential.NotAuthenticated, deferred.Info.Credential);
        Assert.Equal(PdfErrorCodes.EncryptionPasswordRequired, Assert.Throws<PdfPasswordException>(() => deferred.DecryptStreamData(new PdfObjectId(8, 0), dictionary, cipher)).Code);
        Assert.Equal(PlainText, opened.DecryptStreamData(new PdfObjectId(8, 0), dictionary, cipher).ToArray());
    }

    /// <summary>
    ///     Builds a trailer whose <c>/Encrypt</c> refers to the encryptor's dictionary as object 50.
    /// </summary>
    /// <param name="encryptor">The encryptor.</param>
    /// <returns>The trailer and the resolver holding the dictionary.</returns>
    private static (PdfDictionary Trailer, TestObjectResolver Resolver) CreateTrailer(PdfTestEncryptor encryptor)
    {
        var resolver = new TestObjectResolver();
        var trailer = new PdfDictionary
        {
            { "Encrypt", resolver.Add(50, encryptor.EncryptDictionary) },
            { "ID", new PdfArray([new PdfString(PdfTestEncryptor.DocumentId), new PdfString(PdfTestEncryptor.DocumentId)]) },
        };
        return (trailer, resolver);
    }
}
