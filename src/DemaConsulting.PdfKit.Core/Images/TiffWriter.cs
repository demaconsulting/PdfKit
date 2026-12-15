using System.Buffers.Binary;

namespace DemaConsulting.PdfKit.Images;

/// <summary>
///     The parts of a baseline TIFF file that wraps CCITT-compressed bilevel data in one strip.
/// </summary>
/// <remarks>
///     A plain description, independent of the PDF object model. The strip is written unchanged.
/// </remarks>
internal sealed record TiffCcittFile
{
    /// <summary>
    ///     Gets the number of pixels per row.
    /// </summary>
    public required int Width { get; init; }

    /// <summary>
    ///     Gets the number of rows.
    /// </summary>
    public required int Height { get; init; }

    /// <summary>
    ///     Gets the tags that describe the compression and the polarity of the data.
    /// </summary>
    public required TiffCcittTags Tags { get; init; }

    /// <summary>
    ///     Gets the CCITT-compressed data of all rows, written unchanged as the single strip.
    /// </summary>
    public required ReadOnlyMemory<byte> Strip { get; init; }

    /// <summary>
    ///     Gets the horizontal resolution in pixels per inch.
    /// </summary>
    public double HorizontalDpi { get; init; } = 72;

    /// <summary>
    ///     Gets the vertical resolution in pixels per inch.
    /// </summary>
    public double VerticalDpi { get; init; } = 72;
}

/// <summary>
///     Writes a baseline TIFF file (little-endian, one image, one strip) around CCITT-compressed data that is not
///     touched.
/// </summary>
/// <remarks>
///     <para>
///         The file has a header, one image file directory with the baseline tags of a bilevel image (width, length,
///         one bit per sample, compression, photometric interpretation, strip offset and byte count, one sample per
///         pixel, rows per strip, resolution with its unit in inches, and <c>T4Options</c> or <c>T6Options</c>),
///         the two resolution values, and the strip. Offsets are 32-bit, so the file must stay below 4 GiB, which an
///         array in memory cannot exceed in any case.
///     </para>
///     <para>
///         The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class TiffWriter
{
    /// <summary>
    ///     The number of entries in the directory.
    /// </summary>
    private const int EntryCount = 13;

    /// <summary>
    ///     The length of the file header.
    /// </summary>
    private const int HeaderLength = 8;

    /// <summary>
    ///     The length of the directory: the entry count, the entries, and the offset of the next directory.
    /// </summary>
    private const int DirectoryLength = 2 + (12 * EntryCount) + 4;

    /// <summary>
    ///     The denominator of the resolution fractions.
    /// </summary>
    private const int ResolutionDenominator = 100;

    /// <summary>
    ///     The TIFF field type of 16-bit unsigned integers.
    /// </summary>
    private const int Short = 3;

    /// <summary>
    ///     The TIFF field type of 32-bit unsigned integers.
    /// </summary>
    private const int Long = 4;

    /// <summary>
    ///     The TIFF field type of fractions of two 32-bit unsigned integers.
    /// </summary>
    private const int Rational = 5;

    /// <summary>
    ///     Writes a TIFF file.
    /// </summary>
    /// <param name="file">The parts of the file.</param>
    /// <returns>The TIFF file.</returns>
    public static byte[] Write(TiffCcittFile file)
    {
        var strip = file.Strip.Span;
        var resolutionOffset = HeaderLength + DirectoryLength;
        var stripOffset = resolutionOffset + 16;
        var output = new byte[stripOffset + strip.Length];

        // Header: little-endian byte order, the magic number 42, and the offset of the first directory
        "II"u8.CopyTo(output);
        BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(2), 42);
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(4), HeaderLength);

        // Directory: the entries in ascending tag order, with no further directory
        var directory = output.AsSpan(HeaderLength);
        BinaryPrimitives.WriteUInt16LittleEndian(directory, EntryCount);
        var position = 2;
        var isGroup3 = file.Tags.Compression == ImageContainerMap.TiffGroup3;
        WriteEntry(directory, ref position, 256, Long, (uint)file.Width);
        WriteEntry(directory, ref position, 257, Long, (uint)file.Height);
        WriteEntry(directory, ref position, 258, Short, 1);
        WriteEntry(directory, ref position, 259, Short, (uint)file.Tags.Compression);
        WriteEntry(directory, ref position, 262, Short, (uint)file.Tags.Photometric);
        WriteEntry(directory, ref position, 273, Long, (uint)stripOffset);
        WriteEntry(directory, ref position, 277, Short, 1);
        WriteEntry(directory, ref position, 278, Long, (uint)file.Height);
        WriteEntry(directory, ref position, 279, Long, (uint)strip.Length);
        WriteEntry(directory, ref position, 282, Rational, (uint)resolutionOffset);
        WriteEntry(directory, ref position, 283, Rational, (uint)resolutionOffset + 8);
        WriteEntry(directory, ref position, isGroup3 ? 292 : 293, Long, isGroup3 ? (uint)file.Tags.T4Options : 0);
        WriteEntry(directory, ref position, 296, Short, 2);

        // Resolutions as fractions, then the strip
        WriteResolution(output.AsSpan(resolutionOffset), file.HorizontalDpi);
        WriteResolution(output.AsSpan(resolutionOffset + 8), file.VerticalDpi);
        strip.CopyTo(output.AsSpan(stripOffset));
        return output;
    }

    /// <summary>
    ///     Writes one directory entry whose single value fits in its four value bytes.
    /// </summary>
    /// <param name="directory">The directory.</param>
    /// <param name="position">The position of the entry, advanced past it.</param>
    /// <param name="tag">The tag number.</param>
    /// <param name="type">The field type.</param>
    /// <param name="value">The value, or for a rational the offset of the fraction.</param>
    private static void WriteEntry(Span<byte> directory, ref int position, int tag, int type, uint value)
    {
        var entry = directory[position..];
        BinaryPrimitives.WriteUInt16LittleEndian(entry, (ushort)tag);
        BinaryPrimitives.WriteUInt16LittleEndian(entry[2..], (ushort)type);
        BinaryPrimitives.WriteUInt32LittleEndian(entry[4..], 1);
        if (type == Short)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(entry[8..], (ushort)value);
        }
        else
        {
            BinaryPrimitives.WriteUInt32LittleEndian(entry[8..], value);
        }

        position += 12;
    }

    /// <summary>
    ///     Writes a resolution as a fraction.
    /// </summary>
    /// <param name="destination">The eight bytes of the fraction.</param>
    /// <param name="dpi">The resolution in pixels per inch.</param>
    private static void WriteResolution(Span<byte> destination, double dpi)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(destination, (uint)Math.Round(dpi * ResolutionDenominator));
        BinaryPrimitives.WriteUInt32LittleEndian(destination[4..], ResolutionDenominator);
    }
}
