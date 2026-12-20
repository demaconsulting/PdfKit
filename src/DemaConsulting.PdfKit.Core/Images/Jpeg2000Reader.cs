using System.Buffers.Binary;

namespace DemaConsulting.PdfKit.Images;

/// <summary>
///     The values of a JPEG 2000 file that an image XObject needs, read from its boxes and codestream header.
/// </summary>
/// <remarks>
///     A plain result of <see cref="Jpeg2000Reader.Read"/>, independent of the PDF object model, so the reader stays
///     free of PDF concerns. Instances are immutable and thread-safe.
/// </remarks>
/// <param name="Width">The width of the image in samples, at least 1.</param>
/// <param name="Height">The height of the image in samples, at least 1.</param>
/// <param name="Components">The number of components of the codestream.</param>
/// <param name="BitsPerComponent">The bit depth of the first component, 1 to 38.</param>
/// <param name="ColorChannels">The number of color channels (without alpha): 1, 3, or 4.</param>
/// <param name="AlphaMode">0 without an alpha channel, 1 with an opacity channel, 2 with premultiplied opacity.</param>
/// <param name="IsJp2">Whether the data is a JP2 file; otherwise it is a raw codestream.</param>
/// <param name="HasColorSpecification">Whether the file has a color specification box (<c>colr</c>).</param>
internal sealed record Jpeg2000Info(
    int Width,
    int Height,
    int Components,
    int BitsPerComponent,
    int ColorChannels,
    int AlphaMode,
    bool IsJp2,
    bool HasColorSpecification);

/// <summary>
///     Reads the header boxes of a JP2 file or the header of a raw JPEG 2000 codestream, so the data can be embedded
///     unchanged in a PDF.
/// </summary>
/// <remarks>
///     <para>
///         PDF readers decode JPEG 2000 data themselves through the <c>JPXDecode</c> filter (ISO 32000-2 §7.4.9), so
///         embedding it needs no decoding, only the values the image dictionary states: the size, the component
///         count, the bit depth, the color channels, and whether the data carries an alpha channel. They come from the
///         JP2 header boxes (ISO/IEC 15444-1 Annex I: <c>ihdr</c>, <c>colr</c>, <c>pclr</c>, and <c>cdef</c>) and the
///         SIZ marker segment of the codestream (Annex A.5.1). The codestream itself is not read beyond SIZ.
///     </para>
///     <para>
///         A JP2 file's alpha channel is the one its channel definition box (<c>cdef</c>) declares with type 1
///         (opacity) or 2 (premultiplied opacity); without that box the data has no declared alpha. A raw codestream
///         has no color information and no channel definitions, so its 1, 3, or 4 components are gray, RGB, or CMYK
///         without alpha. Every box length and field is checked against the data. The class is stateless and
///         thread-safe.
///     </para>
/// </remarks>
internal static class Jpeg2000Reader
{
    /// <summary>
    ///     The length of the fixed part of a box header: the length and the type.
    /// </summary>
    private const int BoxHeaderLength = 8;

    /// <summary>
    ///     The length of the header of a box with a 64-bit length.
    /// </summary>
    private const int ExtendedBoxHeaderLength = 16;

    /// <summary>
    ///     The length of the content of an image header box.
    /// </summary>
    private const int ImageHeaderLength = 14;

    /// <summary>
    ///     The length of the SIZ segment before its component entries: its length, the capabilities, eight sizes, and the
    ///     component count.
    /// </summary>
    private const int SizFixedLength = 38;

    /// <summary>
    ///     The largest value of a precision field: a bit depth of 38 less one (ISO/IEC 15444-1 A.5.1 and I.5.3.1).
    /// </summary>
    private const int MaxPrecisionField = 37;

    /// <summary>
    ///     The image header box's bit depth value for components that differ in depth.
    /// </summary>
    private const int VariableBitDepth = 255;

    /// <summary>
    ///     The compression type of an image header box that names JPEG 2000.
    /// </summary>
    private const int Jpeg2000Compression = 7;

    /// <summary>
    ///     The most components a codestream can have (ISO/IEC 15444-1 A.5.1).
    /// </summary>
    private const int MaxComponents = 16384;

    /// <summary>
    ///     The box type of the JP2 header superbox, <c>jp2h</c>.
    /// </summary>
    private const uint HeaderBox = 0x6A703268;

    /// <summary>
    ///     The box type of the image header box, <c>ihdr</c>.
    /// </summary>
    private const uint ImageHeaderBox = 0x69686472;

    /// <summary>
    ///     The box type of the color specification box, <c>colr</c>.
    /// </summary>
    private const uint ColorBox = 0x636F6C72;

    /// <summary>
    ///     The box type of the palette box, <c>pclr</c>.
    /// </summary>
    private const uint PaletteBox = 0x70636C72;

    /// <summary>
    ///     The box type of the channel definition box, <c>cdef</c>.
    /// </summary>
    private const uint ChannelDefinitionBox = 0x63646566;

    /// <summary>
    ///     The box type of the contiguous codestream box, <c>jp2c</c>.
    /// </summary>
    private const uint CodestreamBox = 0x6A703263;

    /// <summary>
    ///     Reads the values an image XObject needs from JPEG 2000 data.
    /// </summary>
    /// <param name="data">The complete data: a JP2 file or a raw codestream.</param>
    /// <returns>The size, depth, color channels, and alpha of the image.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data is neither a JP2 file nor a codestream, a box or the SIZ segment is invalid or runs past
    ///     the data, the header boxes disagree with the codestream, or a required box is missing.
    ///     <see cref="PdfFormatException.Offset"/> is the position in the data.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the channels cannot be described as gray, RGB, or CMYK with at most one alpha channel.
    /// </exception>
    public static Jpeg2000Info Read(ReadOnlySpan<byte> data)
    {
        if (ImageContainerMap.IsJp2(data))
        {
            return ReadJp2(data);
        }

        if (!ImageContainerMap.IsCodestream(data))
        {
            throw Malformed("The data is neither a JP2 file nor a JPEG 2000 codestream.", 0);
        }

        // A raw codestream has no color information: the component count decides
        var size = ReadSize(data, 0);
        var channels = size.Components;
        if (channels is not (1 or 3 or 4))
        {
            throw Unsupported(
                $"A raw JPEG 2000 codestream with {channels} components is not supported; only 1 (gray), 3 (RGB), or 4 " +
                "(CMYK) are. Wrap it in a JP2 file with a channel definition box, or decode it and use FromPixels.");
        }

        return new Jpeg2000Info(size.Width, size.Height, channels, size.BitsPerComponent, channels, 0, false, false);
    }

    /// <summary>
    ///     Reads a JP2 file: the header boxes and the codestream header.
    /// </summary>
    /// <param name="data">The JP2 file.</param>
    /// <returns>The values of the image.</returns>
    /// <exception cref="PdfFormatException">Thrown for an invalid box, a missing box, or a disagreement with the codestream.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown for a channel layout that cannot be described.</exception>
    private static Jpeg2000Info ReadJp2(ReadOnlySpan<byte> data)
    {
        // Walk the top-level boxes up to the first codestream
        HeaderBoxes? header = null;
        var position = 0;
        while (true)
        {
            var box = ReadBox(data, position, data.Length);
            if (box.Type == HeaderBox)
            {
                header = ReadHeader(data.Slice(box.ContentStart, box.ContentLength), box.ContentStart);
            }
            else if (box.Type == CodestreamBox)
            {
                return header is null
                    ? throw Malformed("The JP2 file has a codestream before its header box.", position)
                    : Combine(header, ReadSize(data, box.ContentStart), box.ContentStart);
            }

            position = box.ContentStart + box.ContentLength;
            if (position >= data.Length)
            {
                throw Malformed("The JP2 file has no codestream box.", position);
            }
        }
    }

    /// <summary>
    ///     Reads the boxes of the JP2 header superbox.
    /// </summary>
    /// <param name="content">The content of the superbox.</param>
    /// <param name="offset">The position of the content in the file, for error reports.</param>
    /// <returns>The values of the header boxes.</returns>
    /// <exception cref="PdfFormatException">Thrown for an invalid box or a missing image header box.</exception>
    private static HeaderBoxes ReadHeader(ReadOnlySpan<byte> content, int offset)
    {
        var header = new HeaderBoxes();
        var position = 0;
        while (position < content.Length)
        {
            var box = ReadBox(content, position, content.Length);
            var body = content.Slice(box.ContentStart, box.ContentLength);
            var at = offset + box.ContentStart;
            header = box.Type switch
            {
                ImageHeaderBox => header with { Image = ReadImageHeader(body, at) },
                ColorBox => header with { HasColor = true, EnumeratedColorSpace = ReadEnumeratedColorSpace(body) },
                PaletteBox => header with { PaletteColumns = ReadPaletteColumns(body, at) },
                ChannelDefinitionBox => header with { Channels = ReadChannels(body, at) },
                _ => header,
            };
            position = box.ContentStart + box.ContentLength;
        }

        return header.Image is null ? throw Malformed("The JP2 header has no image header box.", offset) : header;
    }

    /// <summary>
    ///     Reads one box header and checks the box against the data.
    /// </summary>
    /// <param name="data">The data that holds the box.</param>
    /// <param name="position">The position of the box.</param>
    /// <param name="end">The end of the data the box may use.</param>
    /// <returns>The type, and the start and length of the content.</returns>
    /// <exception cref="PdfFormatException">Thrown when the box is cut off or its length is invalid.</exception>
    private static Box ReadBox(ReadOnlySpan<byte> data, int position, int end)
    {
        if (end - position < BoxHeaderLength)
        {
            throw Malformed("The JP2 data ends inside a box header.", position);
        }

        long length = BinaryPrimitives.ReadUInt32BigEndian(data[position..]);
        var type = BinaryPrimitives.ReadUInt32BigEndian(data[(position + 4)..]);
        var headerLength = BoxHeaderLength;
        if (length == 1)
        {
            // A 64-bit length follows the type
            if (end - position < ExtendedBoxHeaderLength)
            {
                throw Malformed("The JP2 data ends inside a box header.", position);
            }

            var extended = BinaryPrimitives.ReadUInt64BigEndian(data[(position + 8)..]);
            if (extended > int.MaxValue)
            {
                // No box in an array can be this long
                throw Malformed($"The JP2 box length {extended} is invalid or runs past the end of the data.", position);
            }

            length = (long)extended;
            headerLength = ExtendedBoxHeaderLength;
        }
        else if (length == 0)
        {
            // The last box extends to the end of the data
            length = end - position;
        }

        if (length < headerLength || length > end - position)
        {
            throw Malformed($"The JP2 box length {length} is invalid or runs past the end of the data.", position);
        }

        // The range check above guarantees headerLength <= length <= end - position, so the body length fits in an int
        var bodyLength = (int)(length - headerLength);
        return new Box(type, position + headerLength, bodyLength);
    }

    /// <summary>
    ///     Reads the image header box: the size, the component count, and the bit depth.
    /// </summary>
    /// <param name="body">The content of the box.</param>
    /// <param name="offset">The position of the content, for error reports.</param>
    /// <returns>The size and component count.</returns>
    /// <exception cref="PdfFormatException">Thrown when the box has the wrong length, a zero size, a reserved bit depth, or a compression type other than JPEG 2000.</exception>
    private static ImageHeader ReadImageHeader(ReadOnlySpan<byte> body, int offset)
    {
        if (body.Length != ImageHeaderLength)
        {
            throw Malformed("The JP2 image header box has the wrong length.", offset);
        }

        var height = BinaryPrimitives.ReadUInt32BigEndian(body);
        var width = BinaryPrimitives.ReadUInt32BigEndian(body[4..]);
        var components = BinaryPrimitives.ReadUInt16BigEndian(body[8..]);
        if (height is 0 or > int.MaxValue || width is 0 or > int.MaxValue || components == 0)
        {
            throw Malformed("The JP2 image header box has a zero or oversized dimension or no components.", offset);
        }

        // BPC is the bit depth less one (bit 7 is the sign), or 255 when the components differ
        var bitsPerComponent = body[10];
        var variesByComponent = bitsPerComponent == VariableBitDepth;
        if (!variesByComponent && (bitsPerComponent & 0x7F) > MaxPrecisionField)
        {
            throw Malformed("The JP2 image header box has a reserved bit depth.", offset + 10);
        }

        if (body[11] != Jpeg2000Compression)
        {
            throw Malformed("The JP2 image header box names a compression type other than JPEG 2000.", offset + 11);
        }

        return new ImageHeader((int)width, (int)height, components, variesByComponent ? 0 : (bitsPerComponent & 0x7F) + 1);
    }

    /// <summary>
    ///     Reads the enumerated color space of a color specification box.
    /// </summary>
    /// <param name="body">The content of the box.</param>
    /// <returns>The enumerated color space (16 sRGB, 17 gray, 18 sYCC, 12 CMYK); 0 for an ICC profile or another method.</returns>
    private static int ReadEnumeratedColorSpace(ReadOnlySpan<byte> body) =>
        body.Length >= 7 && body[0] == 1 ? (int)BinaryPrimitives.ReadUInt32BigEndian(body[3..]) : 0;

    /// <summary>
    ///     Reads the number of palette columns (output channels) of a palette box.
    /// </summary>
    /// <param name="body">The content of the box.</param>
    /// <param name="offset">The position of the content, for error reports.</param>
    /// <returns>The number of columns.</returns>
    /// <exception cref="PdfFormatException">Thrown when the box is too short or has no columns.</exception>
    private static int ReadPaletteColumns(ReadOnlySpan<byte> body, int offset)
    {
        if (body.Length < 3 || body[2] == 0)
        {
            throw Malformed("The JP2 palette box is too short or has no columns.", offset);
        }

        return body[2];
    }

    /// <summary>
    ///     Reads the channel definition box and counts the opacity channels.
    /// </summary>
    /// <param name="body">The content of the box.</param>
    /// <param name="offset">The position of the content, for error reports.</param>
    /// <returns>The channel definitions with their types.</returns>
    /// <exception cref="PdfFormatException">Thrown when the box length does not match its entry count.</exception>
    private static ChannelDefinition ReadChannels(ReadOnlySpan<byte> body, int offset)
    {
        if (body.Length < 2)
        {
            throw Malformed("The JP2 channel definition box is too short.", offset);
        }

        var count = BinaryPrimitives.ReadUInt16BigEndian(body);
        if (body.Length != 2 + (6 * count))
        {
            throw Malformed("The JP2 channel definition box length does not match its entry count.", offset);
        }

        int straight = 0, premultiplied = 0, color = 0;
        for (var i = 0; i < count; i++)
        {
            switch (BinaryPrimitives.ReadUInt16BigEndian(body[(2 + (6 * i) + 2)..]))
            {
                case 0:
                    color++;
                    break;
                case 1:
                    straight++;
                    break;
                case 2:
                    premultiplied++;
                    break;
                default:
                    break;
            }
        }

        return new ChannelDefinition(color, straight, premultiplied);
    }

    /// <summary>
    ///     Reads the size, component count, and bit depth from the SIZ segment at the start of a codestream.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <param name="start">The position of the codestream.</param>
    /// <returns>The values of the codestream.</returns>
    /// <exception cref="PdfFormatException">Thrown when the codestream does not start with SOC and SIZ or SIZ is invalid.</exception>
    private static CodestreamSize ReadSize(ReadOnlySpan<byte> data, int start)
    {
        var codestream = data[start..];
        if (!ImageContainerMap.IsCodestream(codestream))
        {
            throw Malformed("The JPEG 2000 codestream does not start with the SOC and SIZ markers.", start);
        }

        // SIZ: length, capabilities, eight 32-bit sizes, the component count, and three bytes for each component
        var segment = codestream[4..];
        if (segment.Length < SizFixedLength)
        {
            throw Malformed("The JPEG 2000 SIZ segment is cut off.", start + 4);
        }

        var length = BinaryPrimitives.ReadUInt16BigEndian(segment);
        var components = BinaryPrimitives.ReadUInt16BigEndian(segment[36..]);
        if (components is 0 or > MaxComponents || length != SizFixedLength + (3 * components) || segment.Length < length)
        {
            throw Malformed("The JPEG 2000 SIZ segment has an invalid length or component count.", start + 4);
        }

        var width = (long)BinaryPrimitives.ReadUInt32BigEndian(segment[4..]) - BinaryPrimitives.ReadUInt32BigEndian(segment[12..]);
        var height = (long)BinaryPrimitives.ReadUInt32BigEndian(segment[8..]) - BinaryPrimitives.ReadUInt32BigEndian(segment[16..]);
        if (width is < 1 or > int.MaxValue || height is < 1 or > int.MaxValue)
        {
            throw Malformed("The JPEG 2000 SIZ segment has an empty or oversized image area.", start + 4);
        }

        // The precision field of every component is the bit depth less one, in the range 1 to 38; bit 7 is the sign
        for (var i = 0; i < components; i++)
        {
            if ((segment[38 + (3 * i)] & 0x7F) > MaxPrecisionField)
            {
                throw Malformed("The JPEG 2000 SIZ segment has a reserved component precision.", start + 4 + 38 + (3 * i));
            }
        }

        var depth = (segment[38] & 0x7F) + 1;
        return new CodestreamSize((int)width, (int)height, components, depth);
    }

    /// <summary>
    ///     Combines the header boxes of a JP2 file with its codestream header.
    /// </summary>
    /// <param name="header">The values of the header boxes.</param>
    /// <param name="size">The values of the codestream.</param>
    /// <param name="offset">The position of the codestream, for error reports.</param>
    /// <returns>The values of the image.</returns>
    /// <exception cref="PdfFormatException">Thrown when the header boxes and the codestream disagree.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown for a channel layout that cannot be described.</exception>
    private static Jpeg2000Info Combine(HeaderBoxes header, CodestreamSize size, int offset)
    {
        var image = header.Image!;
        if (image.Width != size.Width || image.Height != size.Height || image.Components != size.Components)
        {
            throw Malformed("The JP2 image header box disagrees with the codestream's SIZ segment.", offset);
        }

        if (image.BitsPerComponent != 0 && image.BitsPerComponent != size.BitsPerComponent)
        {
            throw Malformed("The JP2 image header box disagrees with the codestream's SIZ segment on the bit depth.", offset);
        }

        // A palette makes the output channels its columns; opacity channels are declared by the channel definitions
        var outputChannels = header.PaletteColumns > 0 ? header.PaletteColumns : image.Components;
        var alphaMode = 0;
        var colorChannels = outputChannels;
        if (header.Channels is { } channels)
        {
            if (channels.Straight + channels.Premultiplied > 1 || (channels.Straight > 0 && channels.Premultiplied > 0))
            {
                throw Unsupported("A JPEG 2000 image with more than one alpha channel is not supported.");
            }

            alphaMode = channels.Premultiplied > 0 ? 2 : channels.Straight;
            colorChannels = channels.Color;
        }
        else if (GetEnumeratedChannels(header.EnumeratedColorSpace) is { } expected && expected <= outputChannels)
        {
            // Channels the color specification does not need are not declared as alpha, so they are not used
            colorChannels = expected;
        }

        if (colorChannels is not (1 or 3 or 4))
        {
            throw Unsupported(
                $"A JPEG 2000 image with {colorChannels} color channels is not supported; only 1 (gray), 3 (RGB), or 4 " +
                "(CMYK) are. Decode the image and use FromPixels.");
        }

        return new Jpeg2000Info(
            size.Width, size.Height, size.Components, size.BitsPerComponent, colorChannels, alphaMode, true, header.HasColor);
    }

    /// <summary>
    ///     Gets the number of channels an enumerated color space has.
    /// </summary>
    /// <param name="colorSpace">The enumerated color space.</param>
    /// <returns>3 for sRGB and sYCC, 1 for gray, 4 for CMYK; null for another value.</returns>
    private static int? GetEnumeratedChannels(int colorSpace) => colorSpace switch
    {
        16 or 18 => 3,
        17 => 1,
        12 => 4,
        _ => null,
    };

    /// <summary>
    ///     Creates the exception of malformed JPEG 2000 data.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="offset">The position in the data.</param>
    /// <returns>The exception.</returns>
    private static PdfFormatException Malformed(string message, int offset) =>
        new(message, offset) { Code = PdfErrorCodes.FormatImageInvalid };

    /// <summary>
    ///     Creates the exception of an unsupported JPEG 2000 layout.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The exception.</returns>
    private static PdfUnsupportedFeatureException Unsupported(string message) =>
        new(message) { Code = PdfErrorCodes.ImageJpeg2000Unsupported };

    /// <summary>
    ///     A box header: its type and where its content is.
    /// </summary>
    /// <param name="Type">The four-character type as a number.</param>
    /// <param name="ContentStart">The position of the content.</param>
    /// <param name="ContentLength">The length of the content.</param>
    private readonly record struct Box(uint Type, int ContentStart, int ContentLength);

    /// <summary>
    ///     The values of the image header box.
    /// </summary>
    /// <param name="Width">The width.</param>
    /// <param name="Height">The height.</param>
    /// <param name="Components">The component count.</param>
    /// <param name="BitsPerComponent">The bit depth of every component, or 0 when the components differ.</param>
    private sealed record ImageHeader(int Width, int Height, int Components, int BitsPerComponent);

    /// <summary>
    ///     The channel types of the channel definition box.
    /// </summary>
    /// <param name="Color">The number of color channels.</param>
    /// <param name="Straight">The number of opacity channels.</param>
    /// <param name="Premultiplied">The number of premultiplied opacity channels.</param>
    private sealed record ChannelDefinition(int Color, int Straight, int Premultiplied);

    /// <summary>
    ///     The values of the codestream's SIZ segment.
    /// </summary>
    /// <param name="Width">The width of the image area.</param>
    /// <param name="Height">The height of the image area.</param>
    /// <param name="Components">The component count.</param>
    /// <param name="BitsPerComponent">The bit depth of the first component.</param>
    private readonly record struct CodestreamSize(int Width, int Height, int Components, int BitsPerComponent);

    /// <summary>
    ///     The values collected from the JP2 header boxes.
    /// </summary>
    private sealed record HeaderBoxes
    {
        /// <summary>
        ///     Gets the image header box values, or null when not seen.
        /// </summary>
        public ImageHeader? Image { get; init; }

        /// <summary>
        ///     Gets a value indicating whether a color specification box was seen.
        /// </summary>
        public bool HasColor { get; init; }

        /// <summary>
        ///     Gets the enumerated color space of the color specification box; 0 for none or an ICC profile.
        /// </summary>
        public int EnumeratedColorSpace { get; init; }

        /// <summary>
        ///     Gets the number of palette columns; 0 for no palette.
        /// </summary>
        public int PaletteColumns { get; init; }

        /// <summary>
        ///     Gets the channel types, or null when there is no channel definition box.
        /// </summary>
        public ChannelDefinition? Channels { get; init; }
    }
}
