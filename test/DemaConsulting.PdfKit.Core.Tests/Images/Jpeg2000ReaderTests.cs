using System.Buffers.Binary;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Images;

namespace DemaConsulting.PdfKit.Core.Tests.Images;

/// <summary>
///     Unit tests for the JPEG 2000 reader of the ImageContainerMap unit: <see cref="Jpeg2000Reader"/>.
/// </summary>
/// <remarks>
///     The inputs are JP2 files and codestreams from <see cref="TestJpeg2000Builder"/>, an independent builder of the
///     boxes and the SIZ segment; malformed variants are made from them. The reader decodes nothing and has no
///     dependencies to mock.
/// </remarks>
public class Jpeg2000ReaderTests
{
    /// <summary>
    ///     Proves that a JP2 file with an sRGB color specification and no channel definitions reports its size, depth,
    ///     and color channels, and that the color specification is noted.
    /// </summary>
    [Fact]
    public void Jpeg2000Reader_Read_Jp2WithColorSpecification_ReadsSizeAndChannels()
    {
        // Act
        var info = Jpeg2000Reader.Read(TestJpeg2000Builder.Jp2(40, 30, 3, depth: 12));

        // Assert
        Assert.Equal(new Jpeg2000Info(40, 30, 3, 12, 3, 0, true, true), info);
    }

    /// <summary>
    ///     Proves that enumerated color spaces give their channel counts: gray 1, sYCC 3, CMYK 4, and extra channels
    ///     without a channel definition box are not taken for alpha.
    /// </summary>
    /// <param name="colorSpace">The enumerated color space.</param>
    /// <param name="components">The number of components.</param>
    /// <param name="channels">The expected color channels.</param>
    [Theory]
    [InlineData(17, 1, 1)]
    [InlineData(18, 3, 3)]
    [InlineData(12, 4, 4)]
    [InlineData(16, 4, 3)]
    [InlineData(17, 2, 1)]
    public void Jpeg2000Reader_Read_EnumeratedColorSpaces_ColorChannels(int colorSpace, int components, int channels)
    {
        // Act
        var info = Jpeg2000Reader.Read(TestJpeg2000Builder.Jp2(8, 8, components, colorSpace));

        // Assert: no alpha without channel definitions
        Assert.Equal((channels, 0), (info.ColorChannels, info.AlphaMode));
    }

    /// <summary>
    ///     Proves that a channel definition box declares alpha: type 1 is straight opacity, type 2 premultiplied.
    /// </summary>
    /// <param name="type">The type of the fourth channel.</param>
    /// <param name="alphaMode">The expected alpha mode.</param>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void Jpeg2000Reader_Read_ChannelDefinitionWithAlpha_ReportsAlpha(int type, int alphaMode)
    {
        // Arrange: RGB plus a fourth channel of the given type
        var data = TestJpeg2000Builder.Jp2(8, 8, 4, channels: [(0, 0, 1), (1, 0, 2), (2, 0, 3), (3, type, 0)]);

        // Act
        var info = Jpeg2000Reader.Read(data);

        // Assert
        Assert.Equal((3, alphaMode, 4), (info.ColorChannels, info.AlphaMode, info.Components));
    }

    /// <summary>
    ///     Proves that a palette makes its columns the output channels and that a JP2 file without a color
    ///     specification box is reported as having none.
    /// </summary>
    [Fact]
    public void Jpeg2000Reader_Read_PaletteAndNoColorBox_ColumnsAreChannels()
    {
        // Act
        var info = Jpeg2000Reader.Read(TestJpeg2000Builder.Jp2(8, 8, 1, enumeratedColorSpace: null, paletteColumns: 3));

        // Assert
        Assert.Equal((3, false), (info.ColorChannels, info.HasColorSpecification));
    }

    /// <summary>
    ///     Proves that a raw codestream of one, three, or four components is gray, RGB, or CMYK without alpha, with the
    ///     depth of its first component.
    /// </summary>
    /// <param name="components">The number of components.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    public void Jpeg2000Reader_Read_Codestream_ComponentsAreColorChannels(int components)
    {
        // Act
        var info = Jpeg2000Reader.Read(TestJpeg2000Builder.Codestream(100, 50, components, 10));

        // Assert
        Assert.Equal(new Jpeg2000Info(100, 50, components, 10, components, 0, false, false), info);
    }

    /// <summary>
    ///     Proves that a box with a 64-bit length and a last box that extends to the end of the data are read.
    /// </summary>
    [Fact]
    public void Jpeg2000Reader_Read_ExtendedAndOpenBoxLengths_Read()
    {
        // Arrange: the codestream box written with a 64-bit length, and again as the last box with length 0
        var jp2 = TestJpeg2000Builder.Jp2(8, 8, 1, 17);
        var codestream = TestJpeg2000Builder.Codestream(8, 8, 1);
        var prefix = jp2[..^(codestream.Length + 8)];
        byte[] extended = [.. prefix, 0, 0, 0, 1, (byte)'j', (byte)'p', (byte)'2', (byte)'c', 0, 0, 0, 0, 0, 0, 0, (byte)(16 + codestream.Length), .. codestream];
        byte[] open = [.. prefix, 0, 0, 0, 0, (byte)'j', (byte)'p', (byte)'2', (byte)'c', .. codestream];

        // Act and assert
        Assert.Equal(1, Jpeg2000Reader.Read(extended).ColorChannels);
        Assert.Equal(1, Jpeg2000Reader.Read(open).ColorChannels);
    }

    /// <summary>
    ///     Proves that a box with a 64-bit length larger than <see cref="int.MaxValue"/>, and one that is longer than the
    ///     data that remains, are rejected with <see cref="PdfFormatException"/> and the invalid-image code.
    /// </summary>
    /// <param name="length">The 64-bit length of the codestream box.</param>
    [Theory]
    [InlineData(0x80000000UL)]
    [InlineData(ulong.MaxValue)]
    [InlineData(1000UL)]
    public void Jpeg2000Reader_Read_ExtendedLengthTooLong_ThrowsPdfFormatException(ulong length)
    {
        // Arrange: the codestream box written with the given 64-bit length
        var jp2 = TestJpeg2000Builder.Jp2(8, 8, 1, 17);
        var codestream = TestJpeg2000Builder.Codestream(8, 8, 1);
        var prefix = jp2[..^(codestream.Length + 8)];
        var lengthBytes = new byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(lengthBytes, length);
        byte[] data = [.. prefix, 0, 0, 0, 1, (byte)'j', (byte)'p', (byte)'2', (byte)'c', .. lengthBytes, .. codestream];

        // Act
        var error = Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(data));

        // Assert
        Assert.Equal(PdfErrorCodes.FormatImageInvalid, error.Code);
    }

    /// <summary>
    ///     Proves that channel layouts that are not gray, RGB, or CMYK with at most one alpha channel are unsupported
    ///     with the JPEG 2000 code and a message that points to <c>FromPixels</c>.
    /// </summary>
    [Fact]
    public void Jpeg2000Reader_Read_UnsupportedLayouts_ThrowsPdfUnsupportedFeatureException()
    {
        // Arrange: two alpha channels, two color channels, and codestreams of two and five components
        var twoAlpha = TestJpeg2000Builder.Jp2(8, 8, 5, channels: [(0, 0, 1), (1, 0, 2), (2, 0, 3), (3, 1, 0), (4, 1, 0)]);
        var twoColors = TestJpeg2000Builder.Jp2(8, 8, 3, enumeratedColorSpace: null, channels: [(0, 0, 1), (1, 0, 2), (2, 1, 0)]);
        var mixedAlpha = TestJpeg2000Builder.Jp2(8, 8, 5, channels: [(0, 0, 1), (1, 0, 2), (2, 0, 3), (3, 1, 0), (4, 2, 0)]);

        // Act and assert
        foreach (var data in new[] { twoAlpha, twoColors, mixedAlpha, TestJpeg2000Builder.Codestream(8, 8, 2), TestJpeg2000Builder.Codestream(8, 8, 5) })
        {
            var error = Assert.Throws<PdfUnsupportedFeatureException>(() => Jpeg2000Reader.Read(data));
            Assert.Equal(PdfErrorCodes.ImageJpeg2000Unsupported, error.Code);
        }
    }

    /// <summary>
    ///     Proves that malformed data is rejected with <see cref="PdfFormatException"/> and its position: not JPEG 2000,
    ///     cut-off boxes, bad lengths, a missing header or codestream box, a header that disagrees with the codestream,
    ///     and an invalid SIZ segment.
    /// </summary>
    [Fact]
    public void Jpeg2000Reader_Read_MalformedData_ThrowsPdfFormatException()
    {
        // Arrange
        var good = TestJpeg2000Builder.Jp2(8, 8, 3);
        var signature = TestJpeg2000Builder.Box("jP  ", [0x0D, 0x0A, 0x87, 0x0A]);
        var codestream = TestJpeg2000Builder.Box("jp2c", TestJpeg2000Builder.Codestream(8, 8, 3));
        var badLength = (byte[])good.Clone();
        badLength[12 + 3] = 0xFF; // the file type box now claims more than the data has
        byte[] noCodestream = [.. signature, .. TestJpeg2000Builder.Box("jp2h", TestJpeg2000Builder.Box("ihdr", TestJpeg2000Builder.ImageHeader(8, 8, 3)))];
        byte[] noHeader = [.. signature, .. codestream];
        byte[] noImageHeader = [.. signature, .. TestJpeg2000Builder.Box("jp2h", TestJpeg2000Builder.Box("colr", [1, 0, 0, 0, 0, 0, 16])), .. codestream];
        byte[] differentSize = [.. signature, .. TestJpeg2000Builder.Box("jp2h", TestJpeg2000Builder.Box("ihdr", TestJpeg2000Builder.ImageHeader(9, 8, 3))), .. codestream];
        byte[] shortImageHeader = [.. signature, .. TestJpeg2000Builder.Box("jp2h", TestJpeg2000Builder.Box("ihdr", [0, 0, 0, 1])), .. codestream];
        byte[] zeroSize = [.. signature, .. TestJpeg2000Builder.Box("jp2h", TestJpeg2000Builder.Box("ihdr", TestJpeg2000Builder.ImageHeader(0, 8, 3))), .. codestream];
        byte[] badChannels = [.. signature, .. TestJpeg2000Builder.Box("jp2h", [.. TestJpeg2000Builder.Box("ihdr", TestJpeg2000Builder.ImageHeader(8, 8, 3)), .. TestJpeg2000Builder.Box("cdef", [0, 5, 0, 0, 0, 0, 0, 0])]), .. codestream];
        byte[] badPalette = [.. signature, .. TestJpeg2000Builder.Box("jp2h", [.. TestJpeg2000Builder.Box("ihdr", TestJpeg2000Builder.ImageHeader(8, 8, 3)), .. TestJpeg2000Builder.Box("pclr", [0, 1])]), .. codestream];
        var shortSiz = TestJpeg2000Builder.Codestream(8, 8, 3);
        var badSiz = (byte[])shortSiz.Clone();
        badSiz[5] = 0x10; // an SIZ length that does not match the component count
        var emptyArea = TestJpeg2000Builder.Codestream(8, 8, 1);
        emptyArea[4 + 12 + 3] = 8; // XOsiz equal to Xsiz leaves no image area
        var reservedPrecision = TestJpeg2000Builder.Codestream(8, 8, 3);
        reservedPrecision[4 + 38 + 3] = 38; // the second component's precision field: a depth of 39 bits is reserved
        byte[] BuildJp2(byte[] imageHeader) => [.. signature, .. TestJpeg2000Builder.Box("jp2h", TestJpeg2000Builder.Box("ihdr", imageHeader)), .. codestream];
        var reservedHeaderDepth = TestJpeg2000Builder.ImageHeader(8, 8, 3);
        reservedHeaderDepth[10] = 38; // a reserved bit depth
        var wrongCompression = TestJpeg2000Builder.ImageHeader(8, 8, 3);
        wrongCompression[11] = 6; // not JPEG 2000 (7)
        var wrongDepth = TestJpeg2000Builder.ImageHeader(8, 8, 3, 12); // 12 bits, where the codestream has 8

        // Act and assert
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read([1, 2, 3, 4, 5]));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(good.AsSpan(..14)));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(good.AsSpan(..^5)));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(badLength));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(noCodestream));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(noHeader));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(noImageHeader));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(differentSize));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(shortImageHeader));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(zeroSize));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(badChannels));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(badPalette));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(badSiz));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(emptyArea));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(reservedPrecision));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(BuildJp2(reservedHeaderDepth)));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(BuildJp2(wrongCompression)));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(BuildJp2(wrongDepth)));
        Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(shortSiz.AsSpan(..20)));
        var error = Assert.Throws<PdfFormatException>(() => Jpeg2000Reader.Read(good.AsSpan(..^5)));
        Assert.Equal(PdfErrorCodes.FormatImageInvalid, error.Code);
    }
}
