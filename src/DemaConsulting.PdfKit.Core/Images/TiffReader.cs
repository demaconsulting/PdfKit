using System.Buffers.Binary;

namespace DemaConsulting.PdfKit.Images;

/// <summary>
///     The values of a CCITT-compressed TIFF file that an image XObject needs: the size, the tags that describe the
///     compression, and the compressed data of the strips joined unchanged.
/// </summary>
/// <remarks>
///     A plain result of <see cref="TiffReader.Read"/>, independent of the PDF object model. The data is owned by the
///     instance and must not be modified.
/// </remarks>
/// <param name="Width">The width of the image in pixels, at least 1.</param>
/// <param name="Height">The height of the image in pixels, at least 1.</param>
/// <param name="Tags">The compression, <c>T4Options</c>, and photometric interpretation.</param>
/// <param name="Data">The compressed data of all strips in strip order, unchanged.</param>
internal sealed record TiffCcittInfo(int Width, int Height, TiffCcittTags Tags, byte[] Data);

/// <summary>
///     Reads the image file directory of a single-page TIFF file that uses CCITT Group 3 or Group 4 compression, so
///     that its compressed strips can be embedded unchanged in a PDF.
/// </summary>
/// <remarks>
///     <para>
///         CCITT data is the same bit stream in a TIFF file and in a PDF <c>CCITTFaxDecode</c> stream, so embedding a
///         TIFF needs no decoding, only the values the decode parameters state, read from the tags: image width and
///         length, compression, photometric interpretation, <c>T4Options</c>, and the strip offsets and byte counts.
///         Both byte orders are read. Every offset, count, and length is checked against the data.
///     </para>
///     <para>
///         <strong>Strips.</strong> Every strip of a TIFF file is coded independently: a Group 4 strip starts with an
///         all-white reference line and ends byte-aligned, so joining the strips of a Group 4 file would change what
///         the following rows are coded against. Several strips are therefore accepted only for Group 3
///         one-dimensional data, whose rows do not depend on one another and each begin with an end-of-line code: the
///         zero fill bits that pad a strip to a byte are valid fill before the next end-of-line code. Every strip must
///         then start with an end-of-line code. A single strip is always accepted.
///     </para>
///     <para>
///         Other compressions, several pages, pixel layouts other than one bilevel sample, a fill order other than
///         most significant bit first, and the uncompressed mode extension are unsupported (the message points to
///         <c>FromPixels</c>). The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class TiffReader
{
    /// <summary>
    ///     The tag of the image width.
    /// </summary>
    private const int ImageWidth = 256;

    /// <summary>
    ///     The tag of the image length.
    /// </summary>
    private const int ImageLength = 257;

    /// <summary>
    ///     The tag of the number of bits per sample.
    /// </summary>
    private const int BitsPerSample = 258;

    /// <summary>
    ///     The tag of the compression.
    /// </summary>
    private const int Compression = 259;

    /// <summary>
    ///     The tag of the photometric interpretation.
    /// </summary>
    private const int Photometric = 262;

    /// <summary>
    ///     The tag of the fill order.
    /// </summary>
    private const int FillOrder = 266;

    /// <summary>
    ///     The tag of the strip offsets.
    /// </summary>
    private const int StripOffsets = 273;

    /// <summary>
    ///     The tag of the number of samples per pixel.
    /// </summary>
    private const int SamplesPerPixel = 277;

    /// <summary>
    ///     The tag of the number of rows per strip.
    /// </summary>
    private const int RowsPerStrip = 278;

    /// <summary>
    ///     The tag of the strip byte counts.
    /// </summary>
    private const int StripByteCounts = 279;

    /// <summary>
    ///     The tag of the Group 3 options.
    /// </summary>
    private const int T4Options = 292;

    /// <summary>
    ///     The tag of the Group 4 options.
    /// </summary>
    private const int T6Options = 293;

    /// <summary>
    ///     The TIFF field type of 16-bit unsigned integers.
    /// </summary>
    private const int Short = 3;

    /// <summary>
    ///     The TIFF field type of 32-bit unsigned integers.
    /// </summary>
    private const int Long = 4;

    /// <summary>
    ///     The length of the file header.
    /// </summary>
    private const int HeaderLength = 8;

    /// <summary>
    ///     The length of one directory entry.
    /// </summary>
    private const int EntryLength = 12;

    /// <summary>
    ///     The advice every unsupported message gives.
    /// </summary>
    private const string DecodeAdvice = "Decode the image with an imaging library and create the image with FromPixels.";

    /// <summary>
    ///     Reads the values an image XObject needs from a TIFF file.
    /// </summary>
    /// <param name="data">The complete TIFF file.</param>
    /// <returns>The size, tags, and joined strips.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the header, a directory entry, or a strip is invalid or runs past the data, a required tag is
    ///     missing, or the strips do not match the image length. <see cref="PdfFormatException.Offset"/> is the
    ///     position in the data.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown for a compression other than CCITT Group 3 or Group 4, several pages, BigTIFF, a pixel layout other
    ///     than one bilevel sample, a fill order other than 1, the uncompressed mode, or strips that cannot be joined
    ///     unchanged.
    /// </exception>
    public static TiffCcittInfo Read(ReadOnlySpan<byte> data)
    {
        // The header: byte order, the magic number 42, and the offset of the first directory
        if (data.Length < HeaderLength || !(data.StartsWith("II"u8) || data.StartsWith("MM"u8)))
        {
            throw Malformed("The data is not a TIFF file.", 0);
        }

        var order = new Order(data[0] == (byte)'I');
        var magic = order.ReadUInt16(data, 2);
        if (magic == 43)
        {
            throw Unsupported("BigTIFF files are not supported.");
        }

        if (magic != 42)
        {
            throw Malformed("The data is not a TIFF file.", 2);
        }

        var tags = ReadDirectory(data, order);
        var width = GetRequired(tags, ImageWidth);
        var height = GetRequired(tags, ImageLength);
        if (width is 0 or > int.MaxValue || height is 0 or > int.MaxValue)
        {
            throw Malformed("The TIFF image width or length is zero or too large.", 0);
        }

        CheckPixelLayout(tags);
        var compression = GetRequired(tags, Compression);
        if (compression is not (ImageContainerMap.TiffGroup3 or ImageContainerMap.TiffGroup4))
        {
            throw Unsupported($"TIFF compression {compression} is not supported; only CCITT Group 3 (3) and Group 4 (4) are. {DecodeAdvice}");
        }

        var photometric = GetRequired(tags, Photometric);
        if (photometric > 1)
        {
            throw Unsupported($"TIFF photometric interpretation {photometric} is not a bilevel image. {DecodeAdvice}");
        }

        var options = compression == ImageContainerMap.TiffGroup3 ? GetOptional(tags, T4Options, 0) : GetOptional(tags, T6Options, 0);
        if ((options & ImageContainerMap.T4Uncompressed) != 0)
        {
            throw Unsupported($"The uncompressed mode of CCITT data in a TIFF file is not supported. {DecodeAdvice}");
        }

        var info = new TiffCcittTags((int)compression, compression == ImageContainerMap.TiffGroup3 ? (int)options : 0, (int)photometric);
        var strips = JoinStrips(data, tags, (int)height, info);
        return new TiffCcittInfo((int)width, (int)height, info, strips);
    }

    /// <summary>
    ///     Checks that the pixels are one bilevel sample with the most significant bit first.
    /// </summary>
    /// <param name="tags">The tags.</param>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown for another layout or fill order.</exception>
    private static void CheckPixelLayout(Dictionary<int, uint[]> tags)
    {
        if (GetOptional(tags, BitsPerSample, 1) != 1 || GetOptional(tags, SamplesPerPixel, 1) != 1)
        {
            throw Unsupported($"Only TIFF images with one bit per pixel are supported. {DecodeAdvice}");
        }

        if (GetOptional(tags, FillOrder, 1) != 1)
        {
            throw Unsupported($"A TIFF fill order other than 1 (most significant bit first) is not supported. {DecodeAdvice}");
        }
    }

    /// <summary>
    ///     Joins the strips of the file in order, checking that they can be joined unchanged.
    /// </summary>
    /// <param name="data">The TIFF file.</param>
    /// <param name="tags">The tags.</param>
    /// <param name="height">The image length.</param>
    /// <param name="info">The compression tags.</param>
    /// <returns>The compressed data of all strips.</returns>
    /// <exception cref="PdfFormatException">Thrown for missing, mismatching, or out-of-range strips.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown for several strips that cannot be joined unchanged.</exception>
    private static byte[] JoinStrips(ReadOnlySpan<byte> data, Dictionary<int, uint[]> tags, int height, TiffCcittTags info)
    {
        if (!tags.TryGetValue(StripOffsets, out var offsets) || !tags.TryGetValue(StripByteCounts, out var counts) ||
            offsets.Length == 0 || offsets.Length != counts.Length)
        {
            throw Malformed("The TIFF strip offsets and byte counts are missing or differ in number.", 0);
        }

        // The strip count follows from the rows per strip (the default is one strip for the whole image)
        var rowsPerStrip = GetOptional(tags, RowsPerStrip, uint.MaxValue);
        if (rowsPerStrip == 0 || (height + (long)rowsPerStrip - 1) / rowsPerStrip != offsets.Length)
        {
            throw Malformed("The number of TIFF strips does not match the image length and rows per strip.", 0);
        }

        long total = 0;
        for (var i = 0; i < counts.Length; i++)
        {
            if (counts[i] == 0 || offsets[i] > data.Length || counts[i] > data.Length - offsets[i])
            {
                throw Malformed($"TIFF strip {i} is empty or runs past the end of the data.", (int)Math.Min(offsets[i], int.MaxValue));
            }

            total = checked(total + counts[i]);
        }

        // Strips that overlap could declare a combined size far larger than the file, so they are rejected before
        // anything is allocated; disjoint strips that lie within the data cannot total more than the data
        CheckStripsDisjoint(offsets, counts);
        if (total > data.Length)
        {
            throw Malformed("The TIFF strips together are larger than the data.", 0);
        }

        if (offsets.Length > 1)
        {
            CheckStripsJoinable(data, offsets, info);
        }

        var joined = new byte[total];
        var position = 0;
        for (var i = 0; i < offsets.Length; i++)
        {
            data.Slice((int)offsets[i], (int)counts[i]).CopyTo(joined.AsSpan(position));
            position += (int)counts[i];
        }

        return joined;
    }

    /// <summary>
    ///     Checks that no two strips share bytes of the file.
    /// </summary>
    /// <param name="offsets">The strip offsets.</param>
    /// <param name="counts">The strip byte counts, each already checked to lie within the data.</param>
    /// <exception cref="PdfFormatException">Thrown when two strips overlap.</exception>
    private static void CheckStripsDisjoint(uint[] offsets, uint[] counts)
    {
        var order = new int[offsets.Length];
        for (var i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }

        Array.Sort(order, (a, b) => offsets[a].CompareTo(offsets[b]));
        for (var i = 1; i < order.Length; i++)
        {
            var previous = order[i - 1];
            if ((long)offsets[previous] + counts[previous] > offsets[order[i]])
            {
                throw Malformed($"TIFF strip {order[i]} overlaps another strip.", (int)Math.Min(offsets[order[i]], int.MaxValue));
            }
        }
    }

    /// <summary>
    ///     Checks that several strips can be joined without changing what they mean.
    /// </summary>
    /// <param name="data">The TIFF file.</param>
    /// <param name="offsets">The strip offsets.</param>
    /// <param name="info">The compression tags.</param>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown for Group 4, two-dimensional Group 3, or a strip that does not start with an end-of-line code.
    /// </exception>
    private static void CheckStripsJoinable(ReadOnlySpan<byte> data, uint[] offsets, TiffCcittTags info)
    {
        if (info.Compression == ImageContainerMap.TiffGroup4 || (info.T4Options & ImageContainerMap.T4TwoDimensional) != 0)
        {
            throw Unsupported(
                "A TIFF file with several strips is supported only for one-dimensional Group 3 data: the strips of " +
                $"Group 4 and two-dimensional Group 3 data are coded independently and cannot be joined unchanged. {DecodeAdvice}");
        }

        foreach (var offset in offsets)
        {
            if (!ImageContainerMap.StartsWithEndOfLine(data[(int)offset..]))
            {
                throw Unsupported($"A strip of the TIFF file does not start with an end-of-line code, so the strips cannot be joined unchanged. {DecodeAdvice}");
            }
        }
    }

    /// <summary>
    ///     Reads the first image file directory and the values of its tags.
    /// </summary>
    /// <param name="data">The TIFF file.</param>
    /// <param name="order">The byte order of the file.</param>
    /// <returns>The values of every tag, by tag number.</returns>
    /// <exception cref="PdfFormatException">Thrown when the directory or a value runs past the data.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the file has a second directory.</exception>
    private static Dictionary<int, uint[]> ReadDirectory(ReadOnlySpan<byte> data, Order order)
    {
        var directory = order.ReadUInt32(data, 4);
        if (directory < HeaderLength || directory > data.Length - 2)
        {
            throw Malformed("The offset of the TIFF directory is invalid.", 4);
        }

        var position = (int)directory;
        var count = order.ReadUInt16(data, position);
        if (count == 0 || position + 2 + ((long)count * EntryLength) + 4 > data.Length)
        {
            throw Malformed("The TIFF directory is empty or runs past the end of the data.", position);
        }

        var tags = new Dictionary<int, uint[]>();
        for (var i = 0; i < count; i++)
        {
            var entry = position + 2 + (i * EntryLength);
            var values = ReadValues(data, order, entry);
            if (values is not null)
            {
                tags[order.ReadUInt16(data, entry)] = values;
            }
        }

        if (order.ReadUInt32(data, position + 2 + (count * EntryLength)) != 0)
        {
            throw Unsupported($"TIFF files with several pages are not supported. {DecodeAdvice}");
        }

        return tags;
    }

    /// <summary>
    ///     Reads the values of one directory entry of an integer type.
    /// </summary>
    /// <param name="data">The TIFF file.</param>
    /// <param name="order">The byte order.</param>
    /// <param name="entry">The position of the entry.</param>
    /// <returns>The values; null for a field type other than SHORT and LONG, which the reader does not need.</returns>
    /// <exception cref="PdfFormatException">Thrown when the values run past the data.</exception>
    private static uint[]? ReadValues(ReadOnlySpan<byte> data, Order order, int entry)
    {
        var type = order.ReadUInt16(data, entry + 2);
        var count = order.ReadUInt32(data, entry + 4);
        if (type is not (Short or Long))
        {
            return null;
        }

        var size = type == Short ? 2 : 4;
        var length = (long)count * size;

        // Values that fit in four bytes are in the entry; others are at the offset it holds
        long start = length <= 4 ? entry + 8 : order.ReadUInt32(data, entry + 8);
        if (length > data.Length || start > data.Length - length)
        {
            throw Malformed("The values of a TIFF directory entry run past the end of the data.", entry);
        }

        var values = new uint[count];
        for (var i = 0; i < values.Length; i++)
        {
            var at = (int)start + (i * size);
            values[i] = type == Short ? order.ReadUInt16(data, at) : order.ReadUInt32(data, at);
        }

        return values;
    }

    /// <summary>
    ///     Gets the single value of a tag that the image needs.
    /// </summary>
    /// <param name="tags">The tags.</param>
    /// <param name="tag">The tag number.</param>
    /// <returns>The first value.</returns>
    /// <exception cref="PdfFormatException">Thrown when the tag is missing.</exception>
    private static uint GetRequired(Dictionary<int, uint[]> tags, int tag) =>
        tags.TryGetValue(tag, out var values) && values.Length > 0
            ? values[0]
            : throw Malformed($"The TIFF file has no tag {tag}.", 0);

    /// <summary>
    ///     Gets the single value of a tag that has a default.
    /// </summary>
    /// <param name="tags">The tags.</param>
    /// <param name="tag">The tag number.</param>
    /// <param name="fallback">The value when the tag is absent.</param>
    /// <returns>The first value, or the fallback.</returns>
    private static uint GetOptional(Dictionary<int, uint[]> tags, int tag, uint fallback) =>
        tags.TryGetValue(tag, out var values) && values.Length > 0 ? values[0] : fallback;

    /// <summary>
    ///     Creates the exception of malformed TIFF data.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="offset">The position in the data.</param>
    /// <returns>The exception.</returns>
    private static PdfFormatException Malformed(string message, int offset) =>
        new(message, offset) { Code = PdfErrorCodes.FormatImageInvalid };

    /// <summary>
    ///     Creates the exception of an unsupported TIFF variant.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The exception.</returns>
    private static PdfUnsupportedFeatureException Unsupported(string message) =>
        new(message) { Code = PdfErrorCodes.ImageTiffUnsupported };

    /// <summary>
    ///     The byte order of a TIFF file.
    /// </summary>
    /// <param name="IsLittleEndian">Whether numbers are stored with the least significant byte first.</param>
    private readonly record struct Order(bool IsLittleEndian)
    {
        /// <summary>
        ///     Reads a 16-bit number.
        /// </summary>
        /// <param name="data">The data.</param>
        /// <param name="position">The position.</param>
        /// <returns>The number.</returns>
        public ushort ReadUInt16(ReadOnlySpan<byte> data, int position) => IsLittleEndian
            ? BinaryPrimitives.ReadUInt16LittleEndian(data[position..])
            : BinaryPrimitives.ReadUInt16BigEndian(data[position..]);

        /// <summary>
        ///     Reads a 32-bit number.
        /// </summary>
        /// <param name="data">The data.</param>
        /// <param name="position">The position.</param>
        /// <returns>The number.</returns>
        public uint ReadUInt32(ReadOnlySpan<byte> data, int position) => IsLittleEndian
            ? BinaryPrimitives.ReadUInt32LittleEndian(data[position..])
            : BinaryPrimitives.ReadUInt32BigEndian(data[position..]);
    }
}
