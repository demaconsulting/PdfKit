using System.Diagnostics.CodeAnalysis;
using DemaConsulting.PdfKit.Filters;
using DemaConsulting.PdfKit.Images;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Makes a complete image file from an embedded image when its compressed data needs no decoding: the stream is
///     written unchanged into the container of a JPEG, JPEG 2000, PNG, or TIFF file.
/// </summary>
/// <remarks>
///     <para>
///         Implements <c>PdfPageImage.TryExportFile</c> by the mapping of <see cref="ImageContainerMap"/>. The
///         decision is made from the image dictionary alone, in this order: stencil masks, soft masks, and explicit
///         masks are refused; then the filter chain (only ASCII filters may precede the one image or Flate filter,
///         and they are removed with the library's own filters, which is not pixel processing); then the rules of
///         the container. No pixel is decoded, no row filter reversed, no sample converted. The only data produced
///         rather than moved is the container: headers, a palette lookup rewritten as <c>PLTE</c>, the transparency
///         chunk, and an ICC profile recompressed for <c>iCCP</c>.
///     </para>
///     <para>
///         Malformed data never throws: it is a refusal with <see cref="PdfErrorCodes.ExportInvalidData"/>. A disposed
///         document is a caller mistake and throws <see cref="ObjectDisposedException"/>. The class is stateless and
///         thread-safe.
///     </para>
/// </remarks>
internal static class ImageFileExporter
{
    /// <summary>
    ///     The resolution of an exported TIFF in pixels per inch when the image has no placement.
    /// </summary>
    private const double DefaultDpi = 72;

    /// <summary>
    ///     The smallest and largest resolution a placement may imply in pixels per inch, so that a degenerate
    ///     placement does not produce nonsense in the file.
    /// </summary>
    private const double MinDpi = 1;

    /// <summary>
    ///     The largest resolution a placement may imply, in pixels per inch.
    /// </summary>
    private const double MaxDpi = 100000;

    /// <summary>
    ///     The default of the <c>/Columns</c> parameter of the CCITT filter.
    /// </summary>
    private const int DefaultCcittColumns = 1728;

    /// <summary>
    ///     The length of the fixed header of an ICC profile, which holds the data color space signature.
    /// </summary>
    private const int IccHeaderLength = 128;

    /// <summary>
    ///     The position of the data color space signature in an ICC profile header.
    /// </summary>
    private const int IccColorSpaceOffset = 16;

    /// <summary>
    ///     The decode array of an Adobe CMYK JPEG, which stores inverted values and marks them with an APP14 marker.
    /// </summary>
    private static readonly double[] InvertedCmyk = [1, 0, 1, 0, 1, 0, 1, 0];

    /// <summary>
    ///     Tries to make an image file from an embedded image.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="file">The file when the image needs no decoding; otherwise null.</param>
    /// <param name="reason">The <see cref="PdfErrorCodes"/> constant of the refusal; null when a file was made.</param>
    /// <param name="cancellationToken">The token that stops the validation of Flate data.</param>
    /// <returns><see langword="true"/> when a file was made.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and a reference must be resolved.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
    public static bool TryExport(
        PdfPageImage image,
        [NotNullWhen(true)] out PdfExportedImage? file,
        [NotNullWhen(false)] out string? reason,
        CancellationToken cancellationToken = default)
    {
        Outcome outcome;
        try
        {
            outcome = Export(image, cancellationToken);
        }
        catch (PdfException)
        {
            // Damaged dictionaries, parameters, or profiles are refusals, not failures of the caller
            outcome = Outcome.Fail(PdfErrorCodes.ExportInvalidData);
        }

        file = outcome.File;
        reason = outcome.Reason;
        return file is not null;
    }

    /// <summary>
    ///     Decides which container the image maps to and writes it.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="cancellationToken">The token that stops the validation of Flate data.</param>
    /// <returns>The file or the reason it cannot be made.</returns>
    private static Outcome Export(PdfPageImage image, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Masks and transparency stored apart from the stream would be lost by a file
        if (image.IsImageMask)
        {
            return Outcome.Fail(PdfErrorCodes.ExportImageMask);
        }

        if (image.SoftMask is not null || image.SoftMaskImage is not null)
        {
            return Outcome.Fail(PdfErrorCodes.ExportSoftMask);
        }

        if (image.Mask is PdfStream || image.StencilMaskImage is not null)
        {
            return Outcome.Fail(PdfErrorCodes.ExportMask);
        }

        // Only ASCII filters may precede the one filter that maps to a container
        var names = image.Filters.Select(GetFullName).ToArray();
        var ascii = names.TakeWhile(name => name is "ASCIIHexDecode" or "ASCII85Decode").Count();
        if (ascii == names.Length)
        {
            return Outcome.Fail(PdfErrorCodes.ExportNeedsDecode);
        }

        if (ascii + 1 != names.Length)
        {
            return Outcome.Fail(PdfErrorCodes.ExportFilterChain);
        }

        var isJpx = names[ascii] == "JPXDecode";
        if (image.SMaskInData != 0 && !isJpx)
        {
            return Outcome.Fail(PdfErrorCodes.ExportSoftMask);
        }

        return names[ascii] switch
        {
            "FlateDecode" => ExportPng(image, ascii, cancellationToken),
            "DCTDecode" => ExportJpeg(image, ascii),
            "JPXDecode" => ExportJpeg2000(image, ascii),
            "CCITTFaxDecode" => ExportTiff(image, ascii),
            "LZWDecode" or "RunLengthDecode" or "BrotliDecode" or "JBIG2Decode" => Outcome.Fail(PdfErrorCodes.ExportNeedsDecode),
            _ => Outcome.Fail(PdfErrorCodes.ExportFilterChain),
        };
    }

    /// <summary>
    ///     Writes a JPEG file: the stream unchanged.
    /// </summary>
    /// <param name="image">The image, whose last filter is <c>DCTDecode</c>.</param>
    /// <param name="filterIndex">The position of the filter, after the ASCII filters.</param>
    /// <returns>The file or the reason.</returns>
    private static Outcome ExportJpeg(PdfPageImage image, int filterIndex)
    {
        if (image.Mask is not null)
        {
            return Outcome.Fail(PdfErrorCodes.ExportMask);
        }

        var data = GetPayload(image, filterIndex);
        if (!ImageContainerMap.IsJpeg(data.Span))
        {
            return Outcome.Fail(PdfErrorCodes.ExportInvalidData);
        }

        // The frame header gives the component count and whether an Adobe marker is present
        JpegInfo info;
        try
        {
            info = JpegReader.Read(data.Span);
        }
        catch (PdfException)
        {
            return Outcome.Fail(PdfErrorCodes.ExportInvalidData);
        }

        var colorSpace = image.ColorSpace;
        if (colorSpace is not { Family: PdfColorSpaceFamily.DeviceGray or PdfColorSpaceFamily.DeviceRgb or PdfColorSpaceFamily.DeviceCmyk or PdfColorSpaceFamily.IccBased } ||
            colorSpace.ComponentCount != info.Components)
        {
            return Outcome.Fail(PdfErrorCodes.ExportUnsupportedColorSpace);
        }

        // A non-default decode array is refused, except the inversion an Adobe CMYK JPEG's own marker announces: the
        // file carries the same marker, so every viewer applies the same inversion
        var decode = image.Dictionary.ContainsKey("Decode");
        var isAdobeInversion = info.Components == 4 && info.AdobeTransform is not null &&
                               image.DecodeArray is { } array && array.SequenceEqual(InvertedCmyk);
        if (decode && !isAdobeInversion && !IsDefaultDecode(image.DecodeArray, info.Components * 2, null))
        {
            return Outcome.Fail(PdfErrorCodes.ExportDecodeArray);
        }

        // Without an Adobe marker, the color transform the parameters ask for must be the one a viewer infers
        var parameters = GetParameters(image, filterIndex);
        if (info.AdobeTransform is null && info.Components != 1)
        {
            if (!TryReadInt(parameters, "ColorTransform", info.Components == 3 ? 1 : 0, image.Resolver, out var transform))
            {
                return Outcome.Fail(PdfErrorCodes.ExportInvalidData);
            }

            if (transform != (info.Components == 3 ? 1 : 0))
            {
                return Outcome.Fail(PdfErrorCodes.ExportParameterMismatch);
            }
        }

        return Outcome.Ok(new PdfExportedImage(data, ImageContainerMap.JpegMediaType, ImageContainerMap.JpegExtension));
    }

    /// <summary>
    ///     Writes a JPEG 2000 file: the stream unchanged, as a JP2 file or a raw codestream by its start.
    /// </summary>
    /// <param name="image">The image, whose last filter is <c>JPXDecode</c>.</param>
    /// <param name="filterIndex">The position of the filter, after the ASCII filters.</param>
    /// <returns>The file or the reason.</returns>
    private static Outcome ExportJpeg2000(PdfPageImage image, int filterIndex)
    {
        // The alpha channel of the data (/SMaskInData) stays in the file; a color key mask would be lost. PDF ignores
        // /Decode for JPEG 2000 data, so it does not matter.
        if (image.Mask is not null)
        {
            return Outcome.Fail(PdfErrorCodes.ExportMask);
        }

        var data = GetPayload(image, filterIndex);
        if (ImageContainerMap.IsJp2(data.Span))
        {
            return Outcome.Ok(new PdfExportedImage(data, ImageContainerMap.Jp2MediaType, ImageContainerMap.Jp2Extension));
        }

        return ImageContainerMap.IsCodestream(data.Span)
            ? Outcome.Ok(new PdfExportedImage(data, ImageContainerMap.CodestreamMediaType, ImageContainerMap.CodestreamExtension))
            : Outcome.Fail(PdfErrorCodes.ExportInvalidData);
    }

    /// <summary>
    ///     Writes a TIFF file around CCITT data: one strip, unchanged.
    /// </summary>
    /// <param name="image">The image, whose last filter is <c>CCITTFaxDecode</c>.</param>
    /// <param name="filterIndex">The position of the filter, after the ASCII filters.</param>
    /// <returns>The file or the reason.</returns>
    private static Outcome ExportTiff(PdfPageImage image, int filterIndex)
    {
        if (image.Mask is not null)
        {
            return Outcome.Fail(PdfErrorCodes.ExportMask);
        }

        if (image.ColorSpace is not { Family: PdfColorSpaceFamily.DeviceGray })
        {
            return Outcome.Fail(PdfErrorCodes.ExportUnsupportedColorSpace);
        }

        if (image.BitsPerComponent is not null and not 1)
        {
            return Outcome.Fail(PdfErrorCodes.ExportUnsupportedBitDepth);
        }

        // The decode array of a bilevel image is the default or its inversion
        var inverted = false;
        if (image.Dictionary.ContainsKey("Decode"))
        {
            if (IsDefaultDecode(image.DecodeArray, 2, null))
            {
                inverted = false;
            }
            else if (image.DecodeArray is { Count: 2 } array && IsValue(array[0], 1) && IsValue(array[1], 0))
            {
                inverted = true;
            }
            else
            {
                return Outcome.Fail(PdfErrorCodes.ExportDecodeArray);
            }
        }

        var parameters = GetParameters(image, filterIndex);
        var resolver = image.Resolver;
        if (!TryReadInt(parameters, "K", 0, resolver, out var k) ||
            !TryReadInt(parameters, "Columns", DefaultCcittColumns, resolver, out var columns) ||
            !TryReadInt(parameters, "Rows", 0, resolver, out var rows) ||
            !TryReadBool(parameters, "BlackIs1", false, resolver, out var blackIs1) ||
            !TryReadBool(parameters, "EncodedByteAlign", false, resolver, out var byteAlign) ||
            !TryReadBool(parameters, "EndOfLine", false, resolver, out var endOfLine))
        {
            return Outcome.Fail(PdfErrorCodes.ExportInvalidData);
        }

        // The size must be known and agree between the dictionary and the parameters
        if (columns != image.Width)
        {
            return Outcome.Fail(PdfErrorCodes.ExportParameterMismatch);
        }

        if (image.Height <= 0 && rows <= 0)
        {
            return Outcome.Fail(PdfErrorCodes.ExportUnknownSize);
        }

        if (image.Height > 0 && rows > 0 && image.Height != rows)
        {
            return Outcome.Fail(PdfErrorCodes.ExportParameterMismatch);
        }

        var data = GetPayload(image, filterIndex);
        var ccitt = new CcittParameters(k, endOfLine, byteAlign, blackIs1, inverted);
        if (!ImageContainerMap.TryToTiff(ccitt, data.Span, out var tags))
        {
            return Outcome.Fail(PdfErrorCodes.ExportUnsupportedCcitt);
        }

        // The displayed size, when the image is drawn, gives the resolution; otherwise 72 pixels per inch
        var (horizontal, vertical) = GetResolution(image.Placement, image.Width, image.Height > 0 ? image.Height : rows);
        var file = TiffWriter.Write(new TiffCcittFile
        {
            Width = columns,
            Height = image.Height > 0 ? image.Height : rows,
            Tags = tags,
            Strip = data,
            HorizontalDpi = horizontal,
            VerticalDpi = vertical,
        });
        return Outcome.Ok(new PdfExportedImage(file, ImageContainerMap.TiffMediaType, ImageContainerMap.TiffExtension));
    }

    /// <summary>
    ///     Writes a PNG file around predicted Flate data: the stream is the <c>IDAT</c> payload, unchanged.
    /// </summary>
    /// <param name="image">The image, whose last filter is <c>FlateDecode</c>.</param>
    /// <param name="filterIndex">The position of the filter, after the ASCII filters.</param>
    /// <param name="cancellationToken">The token that stops the validation of the data.</param>
    /// <returns>The file or the reason.</returns>
    private static Outcome ExportPng(PdfPageImage image, int filterIndex, CancellationToken cancellationToken)
    {
        var parameters = GetParameters(image, filterIndex);
        var resolver = image.Resolver;
        if (!TryReadInt(parameters, "Predictor", 1, resolver, out var predictor))
        {
            return Outcome.Fail(PdfErrorCodes.ExportInvalidData);
        }

        // Flate without a PNG predictor holds raw samples (or TIFF-predicted ones): that needs a decoder
        if (predictor is < 10 or > 15)
        {
            return Outcome.Fail(PdfErrorCodes.ExportNeedsDecode);
        }

        var model = DescribeModel(image);
        if (model.Reason is not null)
        {
            return Outcome.Fail(model.Reason);
        }

        var depth = image.BitsPerComponent;
        if (depth is null || !ImageContainerMap.IsPngBitDepth(model.ColorType, depth.Value))
        {
            return Outcome.Fail(PdfErrorCodes.ExportUnsupportedBitDepth);
        }

        if (image.Dictionary.ContainsKey("Decode") && !IsDefaultDecode(image.DecodeArray, model.Components * 2, model.ColorType == 3 ? (1 << depth.Value) - 1 : null))
        {
            return Outcome.Fail(PdfErrorCodes.ExportDecodeArray);
        }

        byte[]? transparency = null;
        if (image.Mask is not null &&
            (image.ColorKeyMask is not { } ranges || !ImageContainerMap.TryCreatePngTransparency(model.ColorType, depth.Value, ranges, out transparency)))
        {
            return Outcome.Fail(PdfErrorCodes.ExportMask);
        }

        // The predictor parameters must describe exactly the rows of a PNG of this image
        if (!TryReadInt(parameters, "Colors", 1, resolver, out var colors) ||
            !TryReadInt(parameters, "BitsPerComponent", 8, resolver, out var predictorDepth) ||
            !TryReadInt(parameters, "Columns", 1, resolver, out var columns))
        {
            return Outcome.Fail(PdfErrorCodes.ExportInvalidData);
        }

        if (colors != ImageContainerMap.GetPngColors(model.ColorType) || predictorDepth != depth || columns != image.Width || image.Height <= 0)
        {
            return Outcome.Fail(PdfErrorCodes.ExportParameterMismatch);
        }

        var data = GetPayload(image, filterIndex);
        if (!PngReader.HasZlibHeader(data.Span))
        {
            return Outcome.Fail(PdfErrorCodes.ExportInvalidData);
        }

        // The file is a byte-faithful container, so the data must be what a PNG decoder can read: inflate it once,
        // keeping nothing, and check the framing, the checksum, the length, and the row filter types
        var rowBytes = PngDataValidator.GetRowBytes(columns, colors, predictorDepth);
        switch (PngDataValidator.Validate(data.Span, image.Height, rowBytes, cancellationToken))
        {
            case PngDataVerdict.Corrupt:
                return Outcome.Fail(PdfErrorCodes.ExportCorruptData);
            case PngDataVerdict.LengthMismatch:
                return Outcome.Fail(PdfErrorCodes.ExportLengthMismatch);
        }

        var file = PngWriter.Write(new PngFile
        {
            Width = image.Width,
            Height = image.Height,
            ColorType = model.ColorType,
            BitDepth = depth.Value,
            ImageData = data,
            Palette = model.Palette is null ? null : ExtendPalette(model.Palette, depth.Value),
            Transparency = transparency,
            CompressedProfile = model.Profile is null ? null : RawImageEncoder.Compress(model.Profile),
        });
        return Outcome.Ok(new PdfExportedImage(file, ImageContainerMap.PngMediaType, ImageContainerMap.PngExtension));
    }

    /// <summary>
    ///     Maps the color space of an image to a PNG color type with its palette or profile.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <returns>The PNG color model, or the reason the color space has none.</returns>
    private static PngModel DescribeModel(PdfPageImage image)
    {
        switch (image.ColorSpace)
        {
            case { Family: PdfColorSpaceFamily.DeviceGray }:
                return new PngModel { ColorType = PngReader.Gray, Components = 1 };
            case { Family: PdfColorSpaceFamily.DeviceRgb }:
                return new PngModel { ColorType = PngReader.Rgb, Components = 3 };
            case PdfIccBasedColorSpace icc:
                return DescribeIccModel(icc);
            case PdfIndexedColorSpace indexed:
                return DescribeIndexedModel(indexed);
            default:
                return PngModel.Refuse(PdfErrorCodes.ExportUnsupportedColorSpace);
        }
    }

    /// <summary>
    ///     Maps an ICC-based color space to a gray or RGB PNG with an <c>iCCP</c> profile.
    /// </summary>
    /// <param name="icc">The color space.</param>
    /// <returns>The PNG color model, or the reason it has none.</returns>
    private static PngModel DescribeIccModel(PdfIccBasedColorSpace icc)
    {
        if (icc.N is not (1 or 3))
        {
            return PngModel.Refuse(PdfErrorCodes.ExportUnsupportedColorSpace);
        }

        // A range other than the default changes the default decode array
        if (icc.Range is { } range && !IsDefaultDecode(range, icc.N * 2, null))
        {
            return PngModel.Refuse(PdfErrorCodes.ExportDecodeArray);
        }

        // PNG requires the profile's data color space to match the image's color type
        var profile = icc.GetProfileBytes();
        ReadOnlySpan<byte> expected = icc.N == 1 ? "GRAY"u8 : "RGB "u8;
        if (profile.Length < IccHeaderLength || !profile.AsSpan(IccColorSpaceOffset, 4).SequenceEqual(expected))
        {
            return PngModel.Refuse(PdfErrorCodes.ExportUnsupportedColorSpace);
        }

        return new PngModel { ColorType = icc.N == 1 ? PngReader.Gray : PngReader.Rgb, Components = icc.N, Profile = profile };
    }

    /// <summary>
    ///     Maps an indexed color space with a gray or RGB base to a palette PNG.
    /// </summary>
    /// <param name="indexed">The color space.</param>
    /// <returns>The PNG color model with the palette as RGB triples, or the reason it has none.</returns>
    private static PngModel DescribeIndexedModel(PdfIndexedColorSpace indexed)
    {
        var baseComponents = indexed.Base.Family switch
        {
            PdfColorSpaceFamily.DeviceGray => 1,
            PdfColorSpaceFamily.DeviceRgb => 3,
            _ => 0,
        };
        if (baseComponents == 0 || indexed.HighValue is < 0 or > 255)
        {
            return PngModel.Refuse(PdfErrorCodes.ExportUnsupportedColorSpace);
        }

        // Rewrite the lookup table as RGB triples: a gray entry becomes three equal bytes; entries the lookup lacks are black
        var lookup = indexed.Lookup.Span;
        var palette = new byte[(indexed.HighValue + 1) * 3];
        for (var entry = 0; entry <= indexed.HighValue; entry++)
        {
            for (var channel = 0; channel < 3; channel++)
            {
                var source = (entry * baseComponents) + (baseComponents == 1 ? 0 : channel);
                palette[(entry * 3) + channel] = source < lookup.Length ? lookup[source] : (byte)0;
            }
        }

        return new PngModel { ColorType = PngReader.Palette, Components = 1, Palette = palette };
    }

    /// <summary>
    ///     Extends a palette with black entries to one entry per index the bit depth can express, as
    ///     <c>PdfImage.FromPng</c> does, so that every index has a defined color.
    /// </summary>
    /// <param name="palette">The palette as RGB triples.</param>
    /// <param name="depth">The bit depth of the indices.</param>
    /// <returns>The palette, with at most 2^depth entries.</returns>
    private static byte[] ExtendPalette(byte[] palette, int depth)
    {
        var entries = 1 << depth;
        var extended = new byte[entries * 3];
        Array.Copy(palette, extended, Math.Min(palette.Length, extended.Length));
        return extended;
    }

    /// <summary>
    ///     Determines whether a decode array is the default of an image: <c>[0 1]</c> for each component, or
    ///     <c>[0 maximum]</c> for an indexed image.
    /// </summary>
    /// <param name="decode">The decode array; null when the entry is not usable.</param>
    /// <param name="length">The number of values the default has.</param>
    /// <param name="indexedMaximum">The largest index for an indexed image; null otherwise.</param>
    /// <returns><see langword="true"/> when the array is the default.</returns>
    private static bool IsDefaultDecode(IReadOnlyList<double>? decode, int length, int? indexedMaximum)
    {
        if (decode is null || decode.Count != length)
        {
            return false;
        }

        for (var i = 0; i < length; i += 2)
        {
            if (!IsValue(decode[i], 0) || !IsValue(decode[i + 1], indexedMaximum ?? 1))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Determines whether a decode value is a number, to the precision the numbers of a PDF file have.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="expected">The number it is compared with.</param>
    /// <returns><see langword="true"/> when the two differ by less than 1e-9.</returns>
    private static bool IsValue(double value, double expected) => Math.Abs(value - expected) < 1e-9;

    /// <summary>
    ///     Gets the stream data with the leading ASCII filters removed.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="asciiCount">The number of ASCII filters before the image or Flate filter.</param>
    /// <returns>The data the image filter would receive.</returns>
    /// <exception cref="PdfException">Thrown when an ASCII filter finds malformed data.</exception>
    private static ReadOnlyMemory<byte> GetPayload(PdfPageImage image, int asciiCount)
    {
        if (asciiCount == 0)
        {
            return image.EncodedData;
        }

        // Only the leading ASCII filters are applied; the pipeline is given a dictionary that lists nothing else
        var dictionary = new PdfDictionary { [PdfNames.Filter] = new PdfArray(image.Filters.Take(asciiCount)) };
        var result = FilterPipeline.Decode(dictionary, image.EncodedData, image.Resolver);
        return result.Data;
    }

    /// <summary>
    ///     Gets the parameter dictionary of the filter at a position.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="index">The position of the filter in <see cref="PdfPageImage.Filters"/>.</param>
    /// <returns>The dictionary, or null when the filter has none.</returns>
    private static PdfDictionary? GetParameters(PdfPageImage image, int index) => image.DecodeParms switch
    {
        PdfDictionary single => single,
        PdfArray list when index < list.Count => image.Resolver.Resolve(list[index]) as PdfDictionary,
        _ => null,
    };

    /// <summary>
    ///     Reads an integer parameter.
    /// </summary>
    /// <param name="parameters">The parameters; may be null.</param>
    /// <param name="key">The key.</param>
    /// <param name="fallback">The value when the key is absent or null.</param>
    /// <param name="resolver">The resolver for an indirect value.</param>
    /// <param name="value">The value.</param>
    /// <returns><see langword="false"/> when the entry is not a number in the integer range.</returns>
    private static bool TryReadInt(PdfDictionary? parameters, string key, int fallback, IPdfObjectResolver resolver, out int value)
    {
        value = fallback;
        if (parameters is null || !parameters.ContainsKey(key))
        {
            return true;
        }

        switch (resolver.Resolve(parameters.Get(key)))
        {
            case PdfNull:
                return true;
            case PdfNumber number when number.ToDouble() is >= int.MinValue and <= int.MaxValue:
                value = (int)number.ToDouble();
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    ///     Reads a boolean parameter.
    /// </summary>
    /// <param name="parameters">The parameters; may be null.</param>
    /// <param name="key">The key.</param>
    /// <param name="fallback">The value when the key is absent or null.</param>
    /// <param name="resolver">The resolver for an indirect value.</param>
    /// <param name="value">The value.</param>
    /// <returns><see langword="false"/> when the entry is not a boolean.</returns>
    private static bool TryReadBool(PdfDictionary? parameters, string key, bool fallback, IPdfObjectResolver resolver, out bool value)
    {
        value = fallback;
        if (parameters is null || !parameters.ContainsKey(key))
        {
            return true;
        }

        switch (resolver.Resolve(parameters.Get(key)))
        {
            case PdfNull:
                return true;
            case PdfBoolean boolean:
                value = boolean.Value;
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    ///     Gets the resolution an image has when it is drawn: its pixels divided by the length of its sides in inches.
    /// </summary>
    /// <param name="placement">The matrix that maps the unit square to page space; null when not drawn.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <returns>The horizontal and vertical resolution in pixels per inch; 72 for a missing or implausible side.</returns>
    private static (double Horizontal, double Vertical) GetResolution(PdfMatrix? placement, int width, int height)
    {
        if (placement is not { } matrix)
        {
            return (DefaultDpi, DefaultDpi);
        }

        return (
            ToDpi(width, Math.Sqrt((matrix.A * matrix.A) + (matrix.B * matrix.B))),
            ToDpi(height, Math.Sqrt((matrix.C * matrix.C) + (matrix.D * matrix.D))));
    }

    /// <summary>
    ///     Converts a side to pixels per inch.
    /// </summary>
    /// <param name="pixels">The number of pixels.</param>
    /// <param name="points">The length of the side in points.</param>
    /// <returns>The resolution, or 72 when it is not a number between 1 and 100000.</returns>
    private static double ToDpi(int pixels, double points)
    {
        var dpi = pixels * 72.0 / points;
        return double.IsFinite(dpi) && dpi is >= MinDpi and <= MaxDpi ? dpi : DefaultDpi;
    }

    /// <summary>
    ///     Gets the full name of a filter, which may be written abbreviated.
    /// </summary>
    /// <param name="name">The name as stored.</param>
    /// <returns>The full name of a filter with an abbreviation; the name otherwise.</returns>
    private static string GetFullName(PdfName name) => name.Value switch
    {
        "AHx" => "ASCIIHexDecode",
        "A85" => "ASCII85Decode",
        "Fl" => "FlateDecode",
        "LZW" => "LZWDecode",
        "RL" => "RunLengthDecode",
        "DCT" => "DCTDecode",
        "CCF" => "CCITTFaxDecode",
        var full => full,
    };

    /// <summary>
    ///     The result of an export: a file or the reason it cannot be made.
    /// </summary>
    /// <param name="File">The file, or null.</param>
    /// <param name="Reason">The reason, or null when there is a file.</param>
    private readonly record struct Outcome(PdfExportedImage? File, string? Reason)
    {
        /// <summary>
        ///     Creates the outcome of a file.
        /// </summary>
        /// <param name="file">The file.</param>
        /// <returns>The outcome.</returns>
        public static Outcome Ok(PdfExportedImage file) => new(file, null);

        /// <summary>
        ///     Creates the outcome of a refusal.
        /// </summary>
        /// <param name="reason">The <see cref="PdfErrorCodes"/> constant.</param>
        /// <returns>The outcome.</returns>
        public static Outcome Fail(string reason) => new(null, reason);
    }

    /// <summary>
    ///     The PNG color model of an image: its color type, samples per pixel, and palette or profile.
    /// </summary>
    private sealed record PngModel
    {
        /// <summary>
        ///     Gets the PNG color type: 0 gray, 2 RGB, or 3 palette.
        /// </summary>
        public int ColorType { get; init; }

        /// <summary>
        ///     Gets the number of components of the image's color space.
        /// </summary>
        public int Components { get; init; }

        /// <summary>
        ///     Gets the palette as RGB triples for a palette image.
        /// </summary>
        public byte[]? Palette { get; init; }

        /// <summary>
        ///     Gets the decoded ICC profile for an ICC-based image.
        /// </summary>
        public byte[]? Profile { get; init; }

        /// <summary>
        ///     Gets the reason the color space has no PNG model, or null.
        /// </summary>
        public string? Reason { get; init; }

        /// <summary>
        ///     Creates the result of a color space with no PNG model.
        /// </summary>
        /// <param name="reason">The <see cref="PdfErrorCodes"/> constant.</param>
        /// <returns>The result.</returns>
        public static PngModel Refuse(string reason) => new() { Reason = reason };
    }
}
