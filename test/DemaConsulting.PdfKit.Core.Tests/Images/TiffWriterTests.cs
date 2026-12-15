using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Images;

namespace DemaConsulting.PdfKit.Core.Tests.Images;

/// <summary>
///     Unit tests for the TIFF writer of the ImageContainerMap unit: <see cref="TiffWriter"/>.
/// </summary>
/// <remarks>
///     The files the writer produces are read back with <see cref="TestTiffReader"/>, a minimal independent reader of
///     the image file directory.
/// </remarks>
public class TiffWriterTests
{
    /// <summary>
    ///     Proves the structure of a Group 4 file: little-endian header, one directory with ascending tags and no
    ///     further directory, the tag values, and the strip at its offset with its byte count.
    /// </summary>
    [Fact]
    public void TiffWriter_Write_Group4_BaselineStructure()
    {
        // Arrange
        byte[] strip = [1, 2, 3, 4, 5];

        // Act
        var bytes = TiffWriter.Write(new TiffCcittFile
        {
            Width = 100,
            Height = 50,
            Tags = new TiffCcittTags(4, 0, 1),
            Strip = strip,
            HorizontalDpi = 300,
            VerticalDpi = 150.5,
        });

        // Assert
        Assert.Equal([(byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0], bytes[..8]);
        var tiff = new TestTiffReader(bytes);
        Assert.Equal(0u, tiff.NextDirectory);
        Assert.Equal([256, 257, 258, 259, 262, 273, 277, 278, 279, 282, 283, 293, 296], tiff.Tags);
        Assert.Equal(new uint[] { 100, 50, 1, 4, 1, 1, 50, 5, 0, 2 }, new[] { tiff.Get(256), tiff.Get(257), tiff.Get(258), tiff.Get(259), tiff.Get(262), tiff.Get(277), tiff.Get(278), tiff.Get(279), tiff.Get(293), tiff.Get(296) });
        Assert.Equal((300.0, 150.5), (tiff.GetResolution(282), tiff.GetResolution(283)));
        Assert.Equal(strip, tiff.GetStrips());
        Assert.Equal(bytes.Length, (int)tiff.Get(273) + strip.Length);
        Assert.Equal(0, (int)tiff.Get(273) % 2);
    }

    /// <summary>
    ///     Proves that a Group 3 file has <c>T4Options</c> instead of <c>T6Options</c> and the default resolution of 72
    ///     pixels per inch.
    /// </summary>
    [Fact]
    public void TiffWriter_Write_Group3_T4OptionsAndDefaultResolution()
    {
        // Act
        var bytes = TiffWriter.Write(new TiffCcittFile { Width = 8, Height = 2, Tags = new TiffCcittTags(3, 5, 0), Strip = new byte[] { 9 } });

        // Assert
        var tiff = new TestTiffReader(bytes);
        Assert.True(tiff.Has(292));
        Assert.False(tiff.Has(293));
        Assert.Equal(5u, tiff.Get(292));
        Assert.Equal(3u, tiff.Get(259));
        Assert.Equal(0u, tiff.Get(262));
        Assert.Equal((72.0, 72.0), (tiff.GetResolution(282), tiff.GetResolution(283)));
        Assert.Equal([9], tiff.GetStrips());
    }
}
