using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Writing;

/// <summary>
///     Unit tests for the encryption of the DocumentWriter unit (full save with <see cref="PdfSaveOptions.Encryption"/>).
/// </summary>
/// <remarks>
///     Each test builds a small document with strings and streams, saves it encrypted, and reads the file back with
///     PdfKit's own reader, which has its own known-answer tests against independently written encrypted files. The
///     structure of the file (the encryption dictionary, the trailer, which bytes are in the clear) is checked
///     on the raw bytes, and the legacy schemes are also compared with the independent <see cref="PdfTestEncryptor"/>.
/// </remarks>
public partial class DocumentWriterTests
{
    /// <summary>
    ///     The secret text that the tests put into a string and a stream and look for in the written bytes.
    /// </summary>
    private const string Secret = "TopSecretNoteText";

    /// <summary>
    ///     The XMP packet of the metadata tests.
    /// </summary>
    private const string Xmp = "<?xpacket begin='' id='W5M0MpCehiHzreSzNTczkc9d'?><x:xmpmeta xmlns:x='adobe:ns:meta/'><rdf:RDF xmlns:rdf='http://www.w3.org/1999/02/22-rdf-syntax-ns#'><rdf:Description xmlns:dc='http://purl.org/dc/elements/1.1/'><dc:title>MetaTitleText</dc:title></rdf:Description></rdf:RDF></x:xmpmeta><?xpacket end='w'?>";

    /// <summary>
    ///     Proves that every scheme writes a file that opens with the user password, the owner password, or no
    ///     password when the user password is empty, with the strings and the streams decrypted, the scheme and the
    ///     permissions reported, and nothing secret in the clear.
    /// </summary>
    /// <param name="scheme">The scheme.</param>
    /// <param name="useObjectStreams">Whether the file packs objects into encrypted object streams (cross-reference stream).</param>
    /// <param name="expectedAlgorithm">The expected algorithm.</param>
    /// <param name="expectedKeyBits">The expected key length in bits.</param>
    /// <param name="expectedRevision">The expected revision.</param>
    [Theory]
    [InlineData(PdfEncryptionScheme.Aes256, false, PdfEncryptionAlgorithm.Aes256, 256, 6)]
    [InlineData(PdfEncryptionScheme.Aes256, true, PdfEncryptionAlgorithm.Aes256, 256, 6)]
    [InlineData(PdfEncryptionScheme.Aes128, false, PdfEncryptionAlgorithm.Aes128, 128, 4)]
    [InlineData(PdfEncryptionScheme.Aes128, true, PdfEncryptionAlgorithm.Aes128, 128, 4)]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key128, false, PdfEncryptionAlgorithm.Rc4, 128, 3)]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key128, true, PdfEncryptionAlgorithm.Rc4, 128, 3)]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key40, false, PdfEncryptionAlgorithm.Rc4, 40, 2)]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key40, true, PdfEncryptionAlgorithm.Rc4, 40, 2)]
    public void DocumentWriter_Write_EachScheme_ReadsBackWithUserAndOwnerPassword(
        PdfEncryptionScheme scheme,
        bool useObjectStreams,
        PdfEncryptionAlgorithm expectedAlgorithm,
        int expectedKeyBits,
        int expectedRevision)
    {
        // Arrange: a document with a string and stream secrets, saved with the scheme and a restricted permission set
        using var document = CreateSecretDocument();
        var permissions = PdfPermissions.Print | PdfPermissions.Copy | PdfPermissions.AccessibilityExtract;
        var options = new PdfSaveOptions
        {
            Encryption = new PdfEncryptionOptions { Scheme = scheme, UserPassword = "user-pw", OwnerPassword = "owner-pw", Permissions = permissions },
            CompressStreams = false,
            CrossReferenceFormat = useObjectStreams ? PdfCrossReferenceFormat.Stream : PdfCrossReferenceFormat.Table,
            UseObjectStreams = useObjectStreams,
        };

        // Act: save and read back with each password
        var bytes = document.ToArray(options);
        using var asUser = PdfDocument.Open(bytes, "user-pw");
        using var asOwner = PdfDocument.Open(bytes, "owner-pw");

        // Assert: nothing secret is in the clear, and the file is encrypted with the chosen scheme
        Assert.DoesNotContain(Secret, Encoding.Latin1.GetString(bytes), StringComparison.Ordinal);
        Assert.DoesNotContain("0 0 m 50 50 l S", Encoding.Latin1.GetString(bytes), StringComparison.Ordinal);
        var info = asUser.Encryption!;
        Assert.Equal((expectedAlgorithm, expectedKeyBits, expectedRevision), (info.Algorithm, info.KeyLengthBits, info.Revision));
        Assert.Equal(PdfEncryptionCredential.UserPassword, info.Credential);
        Assert.Equal(PdfEncryptionCredential.OwnerPassword, asOwner.Encryption!.Credential);
        Assert.Equal(permissions, info.Permissions);
        Assert.Equal(PdfEncryptionStandard.ExpectedPermissionsWord(permissions), info.RawPermissions);

        // Assert: the strings and streams decrypt under both passwords
        foreach (var opened in new[] { asUser, asOwner })
        {
            Assert.True(opened.IsEncrypted);
            Assert.Equal("Encrypted Title", opened.Info.Title);
            Assert.Equal(Secret, opened.Resolve<PdfString>(opened.Catalog["Note"])!.ToText());
            Assert.Equal("0 0 m 50 50 l S", Encoding.ASCII.GetString(opened.Pages[0].GetContentData()));
            Assert.Empty(opened.Issues);
        }

        // Assert: a wrong password and a missing password are refused
        Assert.Equal(PdfErrorCodes.EncryptionPasswordIncorrect, Assert.Throws<PdfPasswordException>(() => PdfDocument.Open(bytes, "wrong")).Code);
        Assert.Equal(PdfErrorCodes.EncryptionPasswordRequired, Assert.Throws<PdfPasswordException>(() => PdfDocument.Open(bytes, null)).Code);
    }

    /// <summary>
    ///     Proves that an empty user password makes the file open without a password, and that the owner password
    ///     of the file still opens it with the owner credential, for the convenience factories.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_EmptyUserPassword_OpensWithoutPassword()
    {
        // Arrange: files from each factory with an empty user password and an owner password
        using var document = CreateSecretDocument();
        var factories = new[]
        {
            PdfEncryptionOptions.Aes256("", "owner"),
            PdfEncryptionOptions.Aes128("", "owner"),
            PdfEncryptionOptions.LegacyRc4Key128("", "owner"),
            PdfEncryptionOptions.LegacyRc4Key40("", "owner"),
        };

        foreach (var encryption in factories)
        {
            // Act
            var bytes = document.ToArray(new PdfSaveOptions { Encryption = encryption });
            using var open = PdfDocument.Open(bytes);
            using var owner = PdfDocument.Open(bytes, "owner");

            // Assert
            Assert.Equal(PdfEncryptionCredential.EmptyUserPassword, open.Encryption!.Credential);
            Assert.Equal(PdfEncryptionCredential.OwnerPassword, owner.Encryption!.Credential);
            Assert.Equal(Secret, open.Resolve<PdfString>(open.Catalog["Note"])!.ToText());
            Assert.Equal(PdfPermissions.All, open.Encryption.Permissions);
        }
    }

    /// <summary>
    ///     Proves that the owner password defaults to the user password, so that one password opens the file with the
    ///     owner credential.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_NoOwnerPassword_UserPasswordIsOwnerPassword()
    {
        // Arrange and act: a file whose only password is "only"
        using var document = CreateSecretDocument();
        var bytes = document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256("only") });
        using var open = PdfDocument.Open(bytes, "only");

        // Assert: the password is the owner password too
        Assert.Equal(PdfEncryptionCredential.OwnerPassword, open.Encryption!.Credential);
    }

    /// <summary>
    ///     Proves that the metadata stream stays readable in the clear when it is not encrypted, marked with the
    ///     identity crypt filter and written with the other streams encrypted, and that it is encrypted otherwise.
    /// </summary>
    /// <param name="scheme">The AES scheme.</param>
    /// <param name="encryptMetadata">Whether the metadata is encrypted.</param>
    [Theory]
    [InlineData(PdfEncryptionScheme.Aes256, false)]
    [InlineData(PdfEncryptionScheme.Aes128, false)]
    [InlineData(PdfEncryptionScheme.Aes256, true)]
    [InlineData(PdfEncryptionScheme.Aes128, true)]
    public void DocumentWriter_Write_EncryptMetadata_ControlsMetadataStream(PdfEncryptionScheme scheme, bool encryptMetadata)
    {
        // Arrange: a document with XMP metadata
        using var document = CreateSecretDocument();
        document.SetXmpMetadata(Xmp);
        var encryption = new PdfEncryptionOptions { Scheme = scheme, UserPassword = "pw", EncryptMetadata = encryptMetadata };

        // Act
        var bytes = document.ToArray(new PdfSaveOptions { Encryption = encryption });
        var text = Encoding.Latin1.GetString(bytes);
        using var open = PdfDocument.Open(bytes, "pw");

        // Assert: the packet is in the clear exactly when it is not encrypted, the stream carries the identity
        // crypt filter then, and the document reads the packet either way
        Assert.Equal(!encryptMetadata, text.Contains("MetaTitleText", StringComparison.Ordinal));
        Assert.Equal(!encryptMetadata, CryptFilter().IsMatch(text));
        Assert.Equal(!encryptMetadata, IdentityName().IsMatch(text));
        Assert.Equal(encryptMetadata, open.Encryption!.EncryptMetadata);
        Assert.Contains("MetaTitleText", open.GetXmpMetadata(), StringComparison.Ordinal);
        Assert.Equal(Secret, open.Resolve<PdfString>(open.Catalog["Note"])!.ToText());
        Assert.DoesNotContain(Secret, text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a metadata stream that already has a filter keeps it behind the identity crypt filter, with its
    ///     decode parameters aligned, and still reads.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_FilteredMetadataInClear_IdentityFilterInFront()
    {
        // Arrange: a Flate-compressed metadata stream with decode parameters (a predictor of 1) and EncryptMetadata false
        using var document = CreateSecretDocument();
        var dictionary = new PdfDictionary
        {
            { PdfNames.Type, PdfNames.Metadata },
            { "Subtype", new PdfName("XML") },
            { PdfNames.Filter, PdfNames.FlateDecode },
            { PdfNames.DecodeParms, new PdfDictionary { { "Predictor", new PdfInteger(1) } } },
        };
        document.Catalog["Metadata"] = document.AddObject(new PdfStream(dictionary, TestEncoders.ZlibCompress(Encoding.UTF8.GetBytes(Xmp))));

        // Act
        var bytes = document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256("pw", encryptMetadata: false) });
        using var open = PdfDocument.Open(bytes, "pw");

        // Assert: the crypt filter leads the filter array and its parameters lead the parameters array
        var text = Encoding.Latin1.GetString(bytes);
        Assert.Matches(@"/Filter \[/Crypt /FlateDecode\]", text);
        Assert.Matches(@"/DecodeParms \[<<[^>]*/Name /Identity[^>]*>> <</Predictor 1>>\]", text);
        Assert.Contains("MetaTitleText", open.GetXmpMetadata(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the header version is raised to the minimum version of the encryption scheme (ISO 32000-2
    ///     Tables 20 and 21), to the cross-reference stream version when that is higher, and never lowered.
    /// </summary>
    /// <param name="scheme">The scheme.</param>
    /// <param name="sourceMajor">The major part of the document's version.</param>
    /// <param name="sourceMinor">The minor part of the document's version.</param>
    /// <param name="useStreams">Whether a cross-reference stream is written.</param>
    /// <param name="expected">The expected header line.</param>
    [Theory]
    [InlineData(PdfEncryptionScheme.Aes256, 1, 7, false, "%PDF-2.0")]
    [InlineData(PdfEncryptionScheme.Aes256, 1, 3, true, "%PDF-2.0")]
    [InlineData(PdfEncryptionScheme.Aes256, 2, 0, false, "%PDF-2.0")]
    [InlineData(PdfEncryptionScheme.Aes128, 1, 3, false, "%PDF-1.6")]
    [InlineData(PdfEncryptionScheme.Aes128, 1, 3, true, "%PDF-1.6")]
    [InlineData(PdfEncryptionScheme.Aes128, 1, 7, false, "%PDF-1.7")]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key128, 1, 2, false, "%PDF-1.4")]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key128, 1, 2, true, "%PDF-1.5")]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key128, 1, 7, false, "%PDF-1.7")]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key40, 1, 0, false, "%PDF-1.1")]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key40, 1, 3, false, "%PDF-1.3")]
    public void DocumentWriter_Write_Encryption_RaisesHeaderVersionToSchemeMinimum(
        PdfEncryptionScheme scheme,
        int sourceMajor,
        int sourceMinor,
        bool useStreams,
        string expected)
    {
        // Arrange: a document of the given version, saved with the scheme
        using var document = CreateSecretDocument();
        document.Version = new Version(sourceMajor, sourceMinor);
        var options = new PdfSaveOptions
        {
            Encryption = new PdfEncryptionOptions { Scheme = scheme, UserPassword = "pw" },
            CrossReferenceFormat = useStreams ? PdfCrossReferenceFormat.Stream : PdfCrossReferenceFormat.Table,
        };

        // Act
        var bytes = document.ToArray(options);
        using var open = PdfDocument.Open(bytes, "pw");

        // Assert: the header is the greatest of the three versions, and the file reads back with it
        Assert.StartsWith(expected, Encoding.Latin1.GetString(bytes, 0, 8), StringComparison.Ordinal);
        Assert.Equal(Version.Parse(expected["%PDF-".Length..]), open.HeaderVersion);
        Assert.Equal(Secret, open.Resolve<PdfString>(open.Catalog["Note"])!.ToText());
    }

    /// <summary>
    ///     Proves that the encryption dictionary, the trailer, and the identifier are written as the standard
    ///     describes: an unencrypted indirect dictionary named by the trailer, the reserved bits of <c>/P</c>, the
    ///     crypt filters of the AES schemes, and a permanent identifier that the document did not have.
    /// </summary>
    /// <param name="scheme">The scheme.</param>
    /// <param name="version">The expected <c>/V</c>.</param>
    /// <param name="revision">The expected <c>/R</c>.</param>
    /// <param name="method">The expected crypt filter method, or null for none.</param>
    [Theory]
    [InlineData(PdfEncryptionScheme.Aes256, 5, 6, "AESV3")]
    [InlineData(PdfEncryptionScheme.Aes128, 4, 4, "AESV2")]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key128, 2, 3, null)]
    [InlineData(PdfEncryptionScheme.LegacyRc4Key40, 1, 2, null)]
    public void DocumentWriter_Write_EncryptionDictionary_HasStandardEntries(PdfEncryptionScheme scheme, int version, int revision, string? method)
    {
        // Arrange: a created document, which has no identifier
        using var document = CreateSecretDocument();
        Assert.False(document.Trailer.ContainsKey(PdfNames.ID));

        // Act
        var bytes = document.ToArray(new PdfSaveOptions { Encryption = new PdfEncryptionOptions { Scheme = scheme, UserPassword = "pw", Permissions = PdfPermissions.Print } });
        var parsed = new ParsedPdf(bytes);

        // Assert: the trailer names the dictionary, which is an indirect object with the scheme's entries
        var reference = Assert.IsType<PdfReference>(parsed.Trailer[PdfNames.Encrypt]);
        var dictionary = Assert.IsType<PdfDictionary>(parsed.GetObject(reference.Id));
        Assert.Equal("Standard", ((PdfName)dictionary["Filter"]).Value);
        Assert.Equal(version, ((PdfInteger)dictionary["V"]).Value);
        Assert.Equal(revision, ((PdfInteger)dictionary["R"]).Value);
        var permissions = unchecked((int)((PdfInteger)dictionary["P"]).Value);
        Assert.Equal(PdfEncryptionStandard.ExpectedPermissionsWord(PdfPermissions.Print), permissions);
        Assert.Equal(0u, (uint)permissions & 0b11u);
        Assert.Equal(0xC0u, (uint)permissions & 0xC0u);
        Assert.Equal(0xFFFFF000u, (uint)permissions & 0xFFFFF000u);
        Assert.Equal(revision == 6 ? 48 : 32, ((PdfString)dictionary["O"]).Bytes.Length);
        if (method is null)
        {
            Assert.False(dictionary.ContainsKey("CF"));
        }
        else
        {
            var filter = (PdfDictionary)((PdfDictionary)dictionary["CF"])["StdCF"];
            Assert.Equal(method, ((PdfName)filter["CFM"]).Value);
            Assert.Equal("StdCF", ((PdfName)dictionary["StmF"]).Value);
            Assert.Equal("StdCF", ((PdfName)dictionary["StrF"]).Value);
        }

        // Assert: the identifier is a pair of 16-byte strings, and the file reads back (the keys depend on it)
        var id = Assert.IsType<PdfArray>(parsed.Trailer[PdfNames.ID]);
        Assert.Equal(2, id.Count);
        Assert.Equal(16, ((PdfString)id[0]).Bytes.Length);
        using var open = PdfDocument.Open(bytes, "pw");
        Assert.Equal(Secret, open.Resolve<PdfString>(open.Catalog["Note"])!.ToText());
    }

    /// <summary>
    ///     Proves that the identifier of a document that has one is kept as the permanent part, and that two saves of the
    ///     same document differ (random initialization vectors, salts, and file key) while both read back.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_TwoSaves_KeepIdentifierAndDifferInRandomValues()
    {
        // Arrange: a document that has an identifier from an earlier save
        using var first = CreateSecretDocument();
        using var document = PdfDocument.Open(first.ToArray());
        var permanent = ((PdfString)((PdfArray)document.Resolve(document.Trailer[PdfNames.ID]))[0]).Bytes.ToArray();

        // Act: two encrypted saves
        var options = new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256("pw") };
        var one = document.ToArray(options);
        var two = document.ToArray(options);

        // Assert: the permanent identifier is kept, the files differ, and both open
        Assert.Equal(permanent, ((PdfString)((PdfArray)new ParsedPdf(one).Trailer[PdfNames.ID])[0]).Bytes.ToArray());
        Assert.NotEqual(one, two);
        using var openOne = PdfDocument.Open(one, "pw");
        using var openTwo = PdfDocument.Open(two, "pw");
        Assert.Equal(openOne.Info.Title, openTwo.Info.Title);
    }

    /// <summary>
    ///     Proves that an encrypted document is protected again with new settings on request, and that the new
    ///     passwords, not the old ones, open the copy.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_EncryptedDocumentWithNewEncryption_ReplacesProtection()
    {
        // Arrange: an encrypted fixture opened with its password
        using var document = PdfDocument.Open(FixtureLoader.Load("encrypted-aes128-r4-user-password.pdf"), "user-secret");

        // Act: save it with AES-256 and another password
        var bytes = document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256("new-secret") });
        using var copy = PdfDocument.Open(bytes, "new-secret");

        // Assert: the content survives under the new protection, which replaces the old one
        Assert.Equal(PdfEncryptionAlgorithm.Aes256, copy.Encryption!.Algorithm);
        Assert.Equal(document.Pages[0].GetContentData(), copy.Pages[0].GetContentData());
        Assert.Throws<PdfPasswordException>(() => PdfDocument.Open(bytes, "user-secret"));
    }

    /// <summary>
    ///     Proves that the <c>/Contents</c> of a signature dictionary stays in the clear in an encrypted file, while
    ///     the other strings of the dictionary are encrypted, also when the file packs objects into object streams
    ///     (a signature dictionary is then written directly, because a packed object is encrypted with its stream).
    /// </summary>
    /// <param name="useObjectStreams">Whether the file packs objects into encrypted object streams.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DocumentWriter_Write_SignatureContents_StaysInClear(bool useObjectStreams)
    {
        // Arrange: a signature dictionary with a recognizable contents string and a reason string
        using var document = CreateSecretDocument();
        var contents = Enumerable.Range(0, 24).Select(i => (byte)(0xA0 + i)).ToArray();
        document.Catalog["Sig"] = document.AddObject(new PdfDictionary
        {
            { PdfNames.Type, new PdfName("Sig") },
            { "Contents", new PdfString(contents, PdfStringFormat.Hexadecimal) },
            { "ByteRange", new PdfArray([new PdfInteger(0), new PdfInteger(1), new PdfInteger(2), new PdfInteger(3)]) },
            { "Reason", PdfString.FromText("SigReasonText") },
        });

        // Act
        var bytes = document.ToArray(new PdfSaveOptions
        {
            Encryption = PdfEncryptionOptions.Aes256("pw"),
            CrossReferenceFormat = useObjectStreams ? PdfCrossReferenceFormat.Stream : PdfCrossReferenceFormat.Table,
            UseObjectStreams = useObjectStreams,
        });
        using var open = PdfDocument.Open(bytes, "pw");

        // Assert: the hexadecimal contents appear in the file as they are; the reason does not, and reads back
        Assert.Contains($"<{Convert.ToHexString(contents)}>", Encoding.Latin1.GetString(bytes), StringComparison.Ordinal);
        Assert.DoesNotContain("SigReasonText", Encoding.Latin1.GetString(bytes), StringComparison.Ordinal);
        var signature = open.Resolve<PdfDictionary>(open.Catalog["Sig"])!;
        Assert.Equal(contents, ((PdfString)signature["Contents"]).Bytes.ToArray());
        Assert.Equal("SigReasonText", ((PdfString)signature["Reason"]).ToText());
    }

    /// <summary>
    ///     Proves that the invalid combinations are refused before anything is written: an incremental save with
    ///     encryption, encryption together with the removal of encryption, an RC4 scheme that leaves metadata in the
    ///     clear, a password PDFDocEncoding cannot represent, PDF/A, and an encrypted document saved with neither.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_InvalidCombinations_AreRefused()
    {
        // Arrange
        using var document = CreateSecretDocument();
        using var encrypted = PdfDocument.Open(FixtureLoader.Load("encrypted-aes128-r4-user-password.pdf"), "user-secret");
        using var pdfa = CreateSecretDocument();
        pdfa.EnablePdfA(PdfAConformance.A3b);

        // Act and assert
        Assert.Throws<ArgumentException>(() => document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental, Encryption = PdfEncryptionOptions.Aes256("pw") }));
        Assert.Throws<ArgumentException>(() => document.ToArray(new PdfSaveOptions { RemoveEncryption = true, Encryption = PdfEncryptionOptions.Aes256("pw") }));
        Assert.Throws<ArgumentException>(() => document.ToArray(new PdfSaveOptions { Encryption = new PdfEncryptionOptions { Scheme = PdfEncryptionScheme.LegacyRc4Key128, EncryptMetadata = false } }));
        Assert.Throws<ArgumentException>(() => document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes128("pw\u65E5") }));
        Assert.Throws<ArgumentException>(() => document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.LegacyRc4Key40("pw", "o\u65E5") }));
        var forbidden = Assert.Throws<PdfUnsupportedFeatureException>(() => pdfa.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256("pw") }));
        Assert.Equal(PdfErrorCodes.EncryptionPdfAForbidden, forbidden.Code);
        var refused = Assert.Throws<PdfUnsupportedFeatureException>(() => encrypted.ToArray());
        Assert.Equal(PdfErrorCodes.EncryptionUnsupportedWrite, refused.Code);
        var incremental = Assert.Throws<PdfUnsupportedFeatureException>(() => encrypted.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        Assert.Equal(PdfErrorCodes.EncryptionUnsupportedWrite, incremental.Code);

        // Assert: a password that PDFDocEncoding cannot represent is fine for AES-256
        using var open = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256("pw\u65E5") }), "pw\u65E5");
        Assert.True(open.IsEncrypted);
    }

    /// <summary>
    ///     Proves that the passwords of the schemes before AES-256 are cut at 32 bytes, as the standard says, so
    ///     that the first 32 characters open a file whose password was longer.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_LongLegacyPassword_OnlyFirst32BytesCount()
    {
        // Arrange: a 40-character password
        using var document = CreateSecretDocument();
        var password = new string('p', 32) + "ignored!";

        // Act
        var bytes = document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes128(password) });

        // Assert: the first 32 characters are enough
        using var open = PdfDocument.Open(bytes, new string('p', 32));
        Assert.True(open.IsEncrypted);
    }

    /// <summary>
    ///     Creates a document with a title, a secret note string (direct and in an indirect string object), and a page
    ///     whose content stream is a short drawing.
    /// </summary>
    /// <returns>The document.</returns>
    private static PdfDocument CreateSecretDocument()
    {
        var document = PdfDocument.Create();
        document.Info.Title = "Encrypted Title";
        document.Catalog["Note"] = PdfString.FromText(Secret);
        document.Catalog["Indirect"] = document.AddObject(PdfString.FromText(Secret + "Indirect"));
        var page = document.AddPage(PdfPageSize.Letter);
        page.SetContent("0 0 m 50 50 l S"u8);
        return document;
    }

    /// <summary>
    ///     The crypt filter entry of a stream dictionary, written for a stream that is not encrypted.
    /// </summary>
    [GeneratedRegex(@"/Filter /Crypt\b")]
    private static partial Regex CryptFilter();

    /// <summary>
    ///     The identity crypt filter name, written for a stream that is not encrypted.
    /// </summary>
    [GeneratedRegex(@"/Name /Identity")]
    private static partial Regex IdentityName();

    /// <summary>
    ///     Standard values that the tests compute independently of the production code.
    /// </summary>
    private static class PdfEncryptionStandard
    {
        /// <summary>
        ///     Computes the signed <c>/P</c> value for permission flags: the flags in bits 3 to 6 and 9 to 12, the
        ///     reserved bits 7, 8, and 13 to 32 set, and bits 1 and 2 clear.
        /// </summary>
        /// <param name="permissions">The flags.</param>
        /// <returns>The value.</returns>
        public static int ExpectedPermissionsWord(PdfPermissions permissions) =>
            unchecked((int)(0xFFFFF0C0u | ((uint)permissions & 0xF3Cu)));
    }
}
