namespace DemaConsulting.PdfKit.Core.Tests.Security;

/// <summary>
///     Unit tests for the PdfEncryptionInfo unit: <see cref="PdfEncryptionInfo"/> and the enumerations
///     <see cref="PdfEncryptionAlgorithm"/>, <see cref="PdfCryptMethod"/>, <see cref="PdfPermissions"/>, and
///     <see cref="PdfEncryptionCredential"/>.
/// </summary>
/// <remarks>
///     The values are supplied directly through the internal constructor, so the unit is tested without the
///     security handler or a document.
/// </remarks>
public class PdfEncryptionInfoTests
{
    /// <summary>
    ///     Creates an information object with chosen permissions and methods, the other values fixed.
    /// </summary>
    /// <param name="rawPermissions">The <c>/P</c> value.</param>
    /// <param name="stringMethod">The string method.</param>
    /// <param name="streamMethod">The stream method.</param>
    /// <param name="embeddedFileMethod">The embedded file method.</param>
    /// <returns>The information.</returns>
    private static PdfEncryptionInfo Create(
        int rawPermissions = 0,
        PdfCryptMethod stringMethod = PdfCryptMethod.Rc4,
        PdfCryptMethod streamMethod = PdfCryptMethod.Rc4,
        PdfCryptMethod embeddedFileMethod = PdfCryptMethod.Rc4) =>
        new(
            new PdfEncryptionInfo.Details
            {
                Filter = "Standard",
                Version = 2,
                Revision = 3,
                KeyLengthBits = 128,
                StringMethod = stringMethod,
                StreamMethod = streamMethod,
                EmbeddedFileMethod = embeddedFileMethod,
                EncryptMetadata = true,
                RawPermissions = rawPermissions,
            },
            PdfEncryptionCredential.UserPassword);

    /// <summary>
    ///     Proves that every value passed to the constructor is reported by its property.
    /// </summary>
    [Fact]
    public void PdfEncryptionInfo_Constructor_Values_AreReported()
    {
        // Arrange / Act: an information object with distinct values
        var info = new PdfEncryptionInfo(
            new PdfEncryptionInfo.Details
            {
                Filter = "Standard",
                SubFilter = "Sub",
                Version = 4,
                Revision = 4,
                KeyLengthBits = 128,
                StringMethod = PdfCryptMethod.AesV2,
                StreamMethod = PdfCryptMethod.None,
                EmbeddedFileMethod = PdfCryptMethod.Rc4,
                EncryptMetadata = false,
                RawPermissions = -3392,
            },
            PdfEncryptionCredential.OwnerPassword);

        // Assert: every property reads back
        Assert.Equal("Standard", info.Filter);
        Assert.Equal("Sub", info.SubFilter);
        Assert.Equal(4, info.Version);
        Assert.Equal(4, info.Revision);
        Assert.Equal(128, info.KeyLengthBits);
        Assert.Equal(PdfCryptMethod.AesV2, info.StringMethod);
        Assert.Equal(PdfCryptMethod.None, info.StreamMethod);
        Assert.Equal(PdfCryptMethod.Rc4, info.EmbeddedFileMethod);
        Assert.False(info.EncryptMetadata);
        Assert.Equal(-3392, info.RawPermissions);
        Assert.Equal(PdfEncryptionCredential.OwnerPassword, info.Credential);
    }

    /// <summary>
    ///     Proves that each permission flag is decoded from its bit of <c>/P</c> (ISO 32000-2 Table 22).
    /// </summary>
    /// <param name="bit">The one-based bit position in <c>/P</c>.</param>
    /// <param name="expected">The flag the bit means.</param>
    [Theory]
    [InlineData(3, PdfPermissions.Print)]
    [InlineData(4, PdfPermissions.Modify)]
    [InlineData(5, PdfPermissions.Copy)]
    [InlineData(6, PdfPermissions.Annotate)]
    [InlineData(9, PdfPermissions.FillForms)]
    [InlineData(10, PdfPermissions.AccessibilityExtract)]
    [InlineData(11, PdfPermissions.Assemble)]
    [InlineData(12, PdfPermissions.HighQualityPrint)]
    public void PdfEncryptionInfo_Permissions_SingleBit_DecodesFlag(int bit, PdfPermissions expected)
    {
        // Arrange / Act: only that bit set
        var info = Create(rawPermissions: 1 << (bit - 1));

        // Assert: exactly that flag
        Assert.Equal(expected, info.Permissions);
    }

    /// <summary>
    ///     Proves that the reserved and unknown bits of a typical negative <c>/P</c> are not reported as
    ///     permissions, while the raw value is kept as signed.
    /// </summary>
    [Fact]
    public void PdfEncryptionInfo_Permissions_NegativeValueWithReservedBits_DecodesOnlyKnownFlags()
    {
        // Arrange: all permissions allowed with the reserved bits set, as 0xFFFFFFFC is written
        var info = Create(rawPermissions: -4);

        // Act / Assert: all eight flags, nothing else, and the signed value
        var all = PdfPermissions.Print | PdfPermissions.Modify | PdfPermissions.Copy | PdfPermissions.Annotate |
                  PdfPermissions.FillForms | PdfPermissions.AccessibilityExtract | PdfPermissions.Assemble |
                  PdfPermissions.HighQualityPrint;
        Assert.Equal(all, info.Permissions);
        Assert.Equal(-4, info.RawPermissions);
        Assert.Equal(PdfPermissions.None, Create(rawPermissions: unchecked((int)0xFFFFF0C0)).Permissions);
    }

    /// <summary>
    ///     Proves that the algorithm is summarized from the crypt filter methods, strongest first.
    /// </summary>
    /// <param name="stringMethod">The string method.</param>
    /// <param name="streamMethod">The stream method.</param>
    /// <param name="embeddedFileMethod">The embedded file method.</param>
    /// <param name="expected">The expected algorithm.</param>
    [Theory]
    [InlineData(PdfCryptMethod.Rc4, PdfCryptMethod.Rc4, PdfCryptMethod.Rc4, PdfEncryptionAlgorithm.Rc4)]
    [InlineData(PdfCryptMethod.AesV2, PdfCryptMethod.AesV2, PdfCryptMethod.AesV2, PdfEncryptionAlgorithm.Aes128)]
    [InlineData(PdfCryptMethod.AesV3, PdfCryptMethod.AesV3, PdfCryptMethod.AesV3, PdfEncryptionAlgorithm.Aes256)]
    [InlineData(PdfCryptMethod.None, PdfCryptMethod.AesV2, PdfCryptMethod.AesV2, PdfEncryptionAlgorithm.Aes128)]
    [InlineData(PdfCryptMethod.Rc4, PdfCryptMethod.AesV2, PdfCryptMethod.None, PdfEncryptionAlgorithm.Aes128)]
    [InlineData(PdfCryptMethod.None, PdfCryptMethod.None, PdfCryptMethod.AesV3, PdfEncryptionAlgorithm.Aes256)]
    [InlineData(PdfCryptMethod.None, PdfCryptMethod.None, PdfCryptMethod.None, PdfEncryptionAlgorithm.None)]
    public void PdfEncryptionInfo_Algorithm_Methods_SummarizesStrongestCipher(
        PdfCryptMethod stringMethod,
        PdfCryptMethod streamMethod,
        PdfCryptMethod embeddedFileMethod,
        PdfEncryptionAlgorithm expected)
    {
        // Arrange / Act: an information object with the methods
        var info = Create(0, stringMethod, streamMethod, embeddedFileMethod);

        // Assert: the summarized algorithm
        Assert.Equal(expected, info.Algorithm);
    }

    /// <summary>
    ///     Proves that a null handler name is refused.
    /// </summary>
    [Fact]
    public void PdfEncryptionInfo_Constructor_NullFilter_ThrowsArgumentNullException()
    {
        // Act / Assert: the name is required
        Assert.Throws<ArgumentNullException>(() => new PdfEncryptionInfo(
            new PdfEncryptionInfo.Details
            {
                Filter = null!,
                Version = 2,
                Revision = 3,
                KeyLengthBits = 128,
                StringMethod = PdfCryptMethod.Rc4,
                StreamMethod = PdfCryptMethod.Rc4,
                EmbeddedFileMethod = PdfCryptMethod.Rc4,
                EncryptMetadata = true,
                RawPermissions = 0,
            },
            PdfEncryptionCredential.UserPassword));
    }
}
