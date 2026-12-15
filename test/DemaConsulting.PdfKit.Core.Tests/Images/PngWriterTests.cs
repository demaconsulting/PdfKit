using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Images;

namespace DemaConsulting.PdfKit.Core.Tests.Images;

/// <summary>
///     Unit tests for the PNG writer of the ImageContainerMap unit: <see cref="PngWriter"/>.
/// </summary>
/// <remarks>
///     The files the writer produces are read back with <see cref="PngReader"/>, which checks the signature, every
///     chunk's CRC-32, and the chunk order, and with the independent chunk walk of <see cref="TestPngWriter"/>, whose
///     own CRC-32 implementation checks the writer's.
/// </remarks>
public class PngWriterTests
{
    /// <summary>
    ///     A valid zlib stream that no test inflates.
    /// </summary>
    private static readonly byte[] ImageData = TestEncoders.ZlibCompress(TestEncoders.CreateSampleData(100));

    /// <summary>
    ///     Proves that a gray image is written with the header values and its image data unchanged, and that PdfKit's
    ///     reader accepts it.
    /// </summary>
    [Fact]
    public void PngWriter_Write_GrayImage_HeaderAndImageData()
    {
        // Act
        var png = PngWriter.Write(new PngFile { Width = 7, Height = 5, ColorType = 0, BitDepth = 4, ImageData = ImageData });

        // Assert: the reader returns the same values and the same data
        var info = PngReader.Read(png);
        Assert.Equal((7, 5, 0, 4, 1), (info.Width, info.Height, info.ColorType, info.BitDepth, info.Colors));
        Assert.Equal(ImageData, info.ImageData);
        Assert.Equal(ImageData, TestPngWriter.ReadImageData(png));
        Assert.Null(info.Palette);
        Assert.Null(info.TransparentRanges);
    }

    /// <summary>
    ///     Proves that a palette is written as <c>PLTE</c> limited to the entries the bit depth can address, and that
    ///     <c>tRNS</c> arrives as the reader's transparent range.
    /// </summary>
    [Fact]
    public void PngWriter_Write_PaletteAndTransparency_ChunksInOrder()
    {
        // Arrange: a palette of 300 entries at 2 bits, and transparency of entries 1 and 2
        var palette = new byte[900];
        for (var i = 0; i < palette.Length; i++)
        {
            palette[i] = (byte)(i % 251);
        }

        // Act
        var png = PngWriter.Write(new PngFile
        {
            Width = 2,
            Height = 2,
            ColorType = 3,
            BitDepth = 2,
            ImageData = ImageData,
            Palette = palette,
            Transparency = [255, 0, 0],
        });

        // Assert: four palette entries, and the transparent range read back by the reader
        var info = PngReader.Read(png);
        Assert.Equal(palette[..12], info.Palette);
        Assert.Equal([1, 2], info.TransparentRanges!);
        var types = ReadTypes(png);
        Assert.Equal(["IHDR", "PLTE", "tRNS", "IDAT", "IEND"], types);
    }

    /// <summary>
    ///     Proves that a color profile is written as an <c>iCCP</c> chunk before the palette and the image data, with
    ///     the name <c>ICC</c> and compression method 0.
    /// </summary>
    [Fact]
    public void PngWriter_Write_Profile_ChunkBeforeImageData()
    {
        // Arrange
        byte[] compressedProfile = [0x78, 0x9C, 1, 2, 3];

        // Act
        var png = PngWriter.Write(new PngFile { Width = 1, Height = 1, ColorType = 2, BitDepth = 8, ImageData = ImageData, CompressedProfile = compressedProfile });

        // Assert: the chunk order and content; the reader ignores the ancillary chunk
        Assert.Equal(["IHDR", "iCCP", "IDAT", "IEND"], ReadTypes(png));
        Assert.Equal(ImageData, PngReader.Read(png).ImageData);
        var text = System.Text.Encoding.Latin1.GetString(png);
        var start = text.IndexOf("iCCP", StringComparison.Ordinal) + 4;
        Assert.Equal("ICC", text[start..(start + 3)]);
        Assert.Equal([0, 0], png[(start + 3)..(start + 5)]);
        Assert.Equal(compressedProfile, png[(start + 5)..(start + 5 + compressedProfile.Length)]);
    }

    /// <summary>
    ///     Proves that image data larger than a chunk is split into chunks of at most 64 KiB that join to the data.
    /// </summary>
    [Fact]
    public void PngWriter_Write_LargeImageData_SplitIntoChunks()
    {
        // Arrange: 150 000 bytes behind a zlib header
        var data = new byte[150_000];
        new Random(3).NextBytes(data);
        data[0] = 0x78;
        data[1] = 0x01;

        // Act
        var png = PngWriter.Write(new PngFile { Width = 10, Height = 10, ColorType = 0, BitDepth = 8, ImageData = data });

        // Assert
        Assert.Equal(["IHDR", "IDAT", "IDAT", "IDAT", "IEND"], ReadTypes(png));
        Assert.Equal(data, TestPngWriter.ReadImageData(png));
    }

    /// <summary>
    ///     Reads the chunk types of a PNG file.
    /// </summary>
    /// <param name="png">The file.</param>
    /// <returns>The types in file order.</returns>
    private static string[] ReadTypes(byte[] png)
    {
        var types = new List<string>();
        var offset = 8;
        while (offset < png.Length)
        {
            var length = (png[offset] << 24) | (png[offset + 1] << 16) | (png[offset + 2] << 8) | png[offset + 3];
            types.Add(System.Text.Encoding.ASCII.GetString(png, offset + 4, 4));
            offset += 12 + length;
        }

        return [.. types];
    }
}
