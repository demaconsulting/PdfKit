using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Where an image comes from: its dictionary, stream, data, and the resources of the content it is in.
/// </summary>
/// <param name="Dictionary">The image dictionary (expanded for an inline image).</param>
/// <param name="Stream">The image XObject stream, or null for an inline image.</param>
/// <param name="Data">The encoded data.</param>
/// <param name="Resources">The resources of the content stream the image came from, or null.</param>
/// <param name="Name">The resource name, or null.</param>
/// <param name="ObjectId">The object identifier, or null.</param>
internal readonly record struct ImageOrigin(
    PdfDictionary Dictionary,
    PdfStream? Stream,
    ReadOnlyMemory<byte> Data,
    PdfDictionary? Resources,
    PdfName? Name,
    PdfObjectId? ObjectId);

/// <summary>
///     What is known of a drawn image besides its description: the paint event, its bounds, and why it is hidden.
/// </summary>
/// <param name="Event">The paint event.</param>
/// <param name="Bounds">The axis-aligned bounds of the image in page space.</param>
/// <param name="DisplayBounds">The bounds in display space, or null when out of range.</param>
/// <param name="Hidden">The reasons a reader does not see the image.</param>
/// <param name="VisibleFraction">The fraction of the image bounds inside the clip and the crop box.</param>
internal readonly record struct DrawnPart(
    PdfImageEvent Event,
    PdfRectangle Bounds,
    PdfDisplayRectangle? DisplayBounds,
    PdfHiddenReason Hidden,
    double VisibleFraction);

/// <summary>
///     The key of an image description: an image dictionary and, for an inline image, the resources of the content
///     that draws it, both compared by identity.
/// </summary>
/// <param name="Dictionary">The image dictionary.</param>
/// <param name="Resources">The resources that define an inline image's color space names, or null.</param>
internal readonly record struct DescriptionKey(PdfDictionary Dictionary, PdfDictionary? Resources)
{
    /// <summary>
    ///     Compares two keys by the identity of their dictionaries.
    /// </summary>
    /// <param name="other">The other key.</param>
    /// <returns><see langword="true"/> when both keys hold the same dictionary instances.</returns>
    public bool Equals(DescriptionKey other) =>
        ReferenceEquals(Dictionary, other.Dictionary) && ReferenceEquals(Resources, other.Resources);

    /// <summary>
    ///     Gets a hash code from the identity of the dictionaries.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode() =>
        HashCode.Combine(RuntimeHelpers.GetHashCode(Dictionary), Resources is null ? 0 : RuntimeHelpers.GetHashCode(Resources));
}

/// <summary>
///     The parameters read from an image dictionary, shared by every draw of the image.
/// </summary>
internal sealed record ImageDescription
{
    /// <summary>
    ///     Gets the width in samples.
    /// </summary>
    public required int Width { get; init; }

    /// <summary>
    ///     Gets the height in samples.
    /// </summary>
    public required int Height { get; init; }

    /// <summary>
    ///     Gets the bits per component, or null.
    /// </summary>
    public required int? BitsPerComponent { get; init; }

    /// <summary>
    ///     Gets the resolved color space, or null.
    /// </summary>
    public required PdfObject? ColorSpace { get; init; }

    /// <summary>
    ///     Gets the color space family name, or null.
    /// </summary>
    public required PdfName? ColorSpaceName { get; init; }

    /// <summary>
    ///     Gets the filter names, in order.
    /// </summary>
    public required IReadOnlyList<PdfName> Filters { get; init; }

    /// <summary>
    ///     Gets the resolved decode parameters, or null.
    /// </summary>
    public required PdfObject? DecodeParms { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the image is a stencil mask.
    /// </summary>
    public required bool IsImageMask { get; init; }

    /// <summary>
    ///     Gets the soft mask, or null.
    /// </summary>
    public required PdfStream? SoftMask { get; init; }

    /// <summary>
    ///     Gets the resolved mask, or null.
    /// </summary>
    public required PdfObject? Mask { get; init; }

    /// <summary>
    ///     Gets the soft mask as an image of its own, or null.
    /// </summary>
    public required PdfPageImage? SoftMaskImage { get; init; }

    /// <summary>
    ///     Gets the stencil mask as an image of its own, or null.
    /// </summary>
    public required PdfPageImage? StencilMaskImage { get; init; }

    /// <summary>
    ///     Gets the color-key ranges, or null.
    /// </summary>
    public required IReadOnlyList<int>? ColorKeyMask { get; init; }

    /// <summary>
    ///     Gets the matte color, or null.
    /// </summary>
    public required IReadOnlyList<double>? Matte { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the image is interpolated.
    /// </summary>
    public required bool Interpolate { get; init; }

    /// <summary>
    ///     Gets the valid <c>/Decode</c> numbers as stored, or null.
    /// </summary>
    public required IReadOnlyList<double>? DecodeArray { get; init; }

    /// <summary>
    ///     Gets the number of color components, or null when unknown.
    /// </summary>
    public required int? ComponentCount { get; init; }

    /// <summary>
    ///     Gets the rendering intent, or null.
    /// </summary>
    public required PdfName? Intent { get; init; }
}

/// <summary>
///     Reads the parameters of image dictionaries into <see cref="PdfPageImage"/> values, once per image dictionary.
/// </summary>
/// <remarks>
///     Shared by <see cref="PdfImageExtractor"/>, which lists every draw of every image of a page, and by
///     <see cref="ImageInfoSource"/>, which answers <see cref="PdfImageEvent.GetImage"/> for the interpreter's
///     events, so the two readings of an image dictionary can never differ. The parameters of an image dictionary are
///     read once (keyed by the dictionary and, for an inline image, the resources that define its color space names)
///     and shared by every draw of the image. Damaged entries are tolerated; a defect that matters is given to the
///     defect sink, when there is one. Not thread-safe.
/// </remarks>
internal sealed class ImageDescriber
{
    /// <summary>
    ///     The largest number of values a <c>/Decode</c> array may have when the image's number of color components
    ///     is not known: two for each of the 32 components of the largest DeviceN color space.
    /// </summary>
    private const int MaxUnknownDecodeValues = 64;

    /// <summary>
    ///     The document that resolves the references of the image dictionaries.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     Receives the defects found in image dictionaries (the message and the object identifier of the image), or
    ///     is null when they are not reported.
    /// </summary>
    private readonly Action<string, PdfObjectId?>? _reportDefect;

    /// <summary>
    ///     The parameters read from each image dictionary, keyed by the dictionary (and, for an inline image, the
    ///     resources that define its color space names), so that an image drawn many times is read once.
    /// </summary>
    private readonly Dictionary<DescriptionKey, ImageDescription> _descriptions = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="ImageDescriber"/> class.
    /// </summary>
    /// <param name="resolver">The document that resolves references.</param>
    /// <param name="reportDefect">The sink for defects of image dictionaries, or null to ignore them.</param>
    public ImageDescriber(IPdfObjectResolver resolver, Action<string, PdfObjectId?>? reportDefect)
    {
        _resolver = resolver;
        _reportDefect = reportDefect;
    }

    /// <summary>
    ///     Creates the page image for an image.
    /// </summary>
    /// <param name="origin">Where the image comes from.</param>
    /// <param name="part">Where the image is drawn and why a reader cannot see it, or null for an undrawn image.</param>
    /// <returns>The image.</returns>
    public PdfPageImage CreateImage(ImageOrigin origin, DrawnPart? part)
    {
        // Read the image parameters once per image dictionary (and, for an inline image, the resources that define
        // its color space names), so an image drawn many times shares one description
        var key = new DescriptionKey(origin.Dictionary, origin.Stream is null ? origin.Resources : null);
        if (!_descriptions.TryGetValue(key, out var description))
        {
            description = Describe(origin, key.Resources, origin.Name is null ? "the inline image" : $"image {origin.Name}", readMasks: true);
            _descriptions.Add(key, description);
        }

        return CreatePageImage(origin, description, part);
    }

    /// <summary>
    ///     Resolves a value, without throwing for damaged objects.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <returns>The resolved value, or null when it is absent, null, or unreadable.</returns>
    public PdfObject? Resolve(PdfObject? value)
    {
        if (value is null)
        {
            return null;
        }

        try
        {
            var resolved = _resolver.Resolve(value);
            return resolved is PdfNull ? null : resolved;
        }
        catch (PdfException)
        {
            // An object that cannot be read is treated as absent
            return null;
        }
    }

    /// <summary>
    ///     Reads an integer entry.
    /// </summary>
    /// <param name="value">The entry value, already resolved, or null.</param>
    /// <returns>The value when it is an integer in the range of <see cref="int"/>; otherwise null.</returns>
    private static int? ReadInteger(PdfObject? value) =>
        value is PdfInteger { Value: >= int.MinValue and <= int.MaxValue } integer ? (int)integer.Value : null;

    /// <summary>
    ///     Gets the family name of a color space: the name itself, or the first element of an array.
    /// </summary>
    /// <param name="colorSpace">The resolved color space, or null.</param>
    /// <returns>The family name, or null.</returns>
    private static PdfName? GetFamily(PdfObject? colorSpace) => colorSpace switch
    {
        PdfName name => name,
        PdfArray { Count: > 0 } array => array[0] as PdfName,
        _ => null,
    };

    /// <summary>
    ///     Gets a value indicating whether a color space name is a device space (or <c>/Pattern</c>), which is never a
    ///     resource name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns><see langword="true"/> for the device spaces and <c>/Pattern</c>.</returns>
    private static bool IsDeviceSpace(PdfName name) => name.Value is "DeviceGray" or "DeviceRGB" or "DeviceCMYK" or "Pattern";

    /// <summary>
    ///     Checks that a <c>/Decode</c> array is of the size the image needs.
    /// </summary>
    /// <param name="array">The array.</param>
    /// <param name="components">The number of color components of the image, or null when unknown.</param>
    /// <param name="image">The description of the image, for the message.</param>
    /// <returns>The problem to report, or null when the array has a usable size.</returns>
    private static string? CheckDecodeShape(PdfArray array, int? components, string image)
    {
        if (components is { } needed)
        {
            return array.Count != 2 * needed
                ? $"The /Decode array of {image} has {array.Count} values; {2 * needed} are needed for {needed} component(s); it is ignored."
                : null;
        }

        return array.Count < 2 || array.Count % 2 != 0 || array.Count > MaxUnknownDecodeValues
            ? $"The /Decode array of {image} has {array.Count} values, which is not an even number from 2 to {MaxUnknownDecodeValues}; it is ignored."
            : null;
    }

    /// <summary>
    ///     Creates the page image for an origin and the description of its dictionary.
    /// </summary>
    /// <param name="origin">Where the image comes from.</param>
    /// <param name="description">The parameters of the image dictionary.</param>
    /// <param name="part">Where the image is drawn, or null for an undrawn image.</param>
    /// <returns>The image.</returns>
    private PdfPageImage CreatePageImage(ImageOrigin origin, ImageDescription description, DrawnPart? part) =>
        new(_resolver)
        {
            Source = origin.Stream is null ? PdfPageImageSource.Inline : PdfPageImageSource.XObject,
            ResourceName = origin.Name,
            ObjectId = origin.ObjectId,
            Stream = origin.Stream,
            Dictionary = origin.Dictionary,
            Resources = origin.Resources,
            Width = description.Width,
            Height = description.Height,
            BitsPerComponent = description.BitsPerComponent,
            ColorSpace = description.ColorSpace,
            ColorSpaceName = description.ColorSpaceName,
            Filters = description.Filters,
            DecodeParms = description.DecodeParms,
            IsImageMask = description.IsImageMask,
            SoftMask = description.SoftMask,
            Mask = description.Mask,
            SoftMaskImage = description.SoftMaskImage,
            StencilMaskImage = description.StencilMaskImage,
            ColorKeyMask = description.ColorKeyMask,
            Matte = description.Matte,
            Interpolate = description.Interpolate,
            DecodeArray = description.DecodeArray,
            ComponentCount = description.ComponentCount,
            Intent = description.Intent,
            EncodedData = origin.Data,
            IsDrawn = part is not null,
            Placement = part?.Event.Placement,
            Quad = part?.Event.Quad,
            Bounds = part?.Bounds,
            DisplayBounds = part?.DisplayBounds,
            Location = part?.Event.Location,
            MarkedContent = part?.Event.MarkedContent,
            HiddenReasons = part?.Hidden ?? PdfHiddenReason.None,
            VisibleFraction = part?.VisibleFraction ?? 1.0,
        };

    /// <summary>
    ///     Reads the parameters of an image dictionary.
    /// </summary>
    /// <param name="origin">Where the image comes from; the dictionary is expanded for inline images.</param>
    /// <param name="nameResources">
    ///     The resources that define the color space names of an inline image, or null for an XObject.
    /// </param>
    /// <param name="label">The description of the image, for messages: <c>image /Im0</c> or <c>the inline image</c>.</param>
    /// <param name="readMasks">
    ///     Whether to read the masks of the image as page images of their own; false for a mask image, whose own masks
    ///     are not read.
    /// </param>
    /// <param name="isStencilMask">Whether the image is a stencil mask whatever its <c>/ImageMask</c> entry says.</param>
    /// <param name="matteComponents">
    ///     For a soft mask image, the number of color components of the image it belongs to, or -1 when that is
    ///     unknown; null for every other image, which has no matte.
    /// </param>
    /// <returns>The parameters.</returns>
    private ImageDescription Describe(
        ImageOrigin origin,
        PdfDictionary? nameResources,
        string label,
        bool readMasks,
        bool isStencilMask = false,
        int? matteComponents = null)
    {
        // Resolve references and an inline image's color space resource name
        var dictionary = origin.Dictionary;
        var isMask = isStencilMask || Resolve(dictionary.Get("ImageMask")) is PdfBoolean { Value: true };
        var (colorSpace, colorSpaceName) = ReadColorSpace(dictionary, nameResources);
        var components = GetComponentCount(colorSpace, isMask);
        var mask = Resolve(dictionary.Get("Mask"));
        return new ImageDescription
        {
            Width = Math.Max(ReadInteger(Resolve(dictionary.Get("Width"))) ?? 0, 0),
            Height = Math.Max(ReadInteger(Resolve(dictionary.Get("Height"))) ?? 0, 0),
            BitsPerComponent = ReadInteger(Resolve(dictionary.Get("BitsPerComponent"))) ?? (isMask ? 1 : null),
            ColorSpace = colorSpace,
            ColorSpaceName = colorSpaceName,
            Filters = Array.AsReadOnly(ReadFilters(dictionary)),
            DecodeParms = Resolve(dictionary.Get("DecodeParms")),
            IsImageMask = isMask,
            SoftMask = Resolve(dictionary.Get("SMask")) as PdfStream,
            Mask = mask,
            SoftMaskImage = readMasks ? ReadMaskImage(dictionary.Get("SMask"), origin, $"the soft mask of {label}", false, components ?? -1) : null,
            StencilMaskImage = readMasks && mask is PdfStream ? ReadMaskImage(dictionary.Get("Mask"), origin, $"the stencil mask of {label}", true, null) : null,
            ColorKeyMask = readMasks ? ReadColorKeyMask(mask, components, label, origin.ObjectId) : null,
            Matte = matteComponents is { } expected ? ReadMatte(dictionary, expected, label, origin.ObjectId) : null,
            Interpolate = Resolve(dictionary.Get("Interpolate")) is PdfBoolean { Value: true },
            DecodeArray = ReadDecodeArray(dictionary, components, label, origin.ObjectId),
            ComponentCount = components,
            Intent = Resolve(dictionary.Get("Intent")) as PdfName,
        };
    }

    /// <summary>
    ///     Reads a mask image (the <c>/SMask</c> or an explicit <c>/Mask</c> stream) as a page image of its own.
    /// </summary>
    /// <param name="entry">The <c>/SMask</c> or <c>/Mask</c> entry of the image dictionary, possibly a reference.</param>
    /// <param name="parent">The image the mask belongs to, whose resources the mask image shares.</param>
    /// <param name="label">The description of the mask, for messages.</param>
    /// <param name="isStencilMask">Whether the mask is a stencil mask.</param>
    /// <param name="matteComponents">
    ///     For a soft mask, the number of color components of the parent image, or -1 when unknown; null for a stencil mask.
    /// </param>
    /// <returns>The mask image, undrawn and without masks of its own; null when the entry is not a stream.</returns>
    private PdfPageImage? ReadMaskImage(PdfObject? entry, ImageOrigin parent, string label, bool isStencilMask, int? matteComponents)
    {
        if (Resolve(entry) is not PdfStream stream)
        {
            return null;
        }

        var origin = new ImageOrigin(
            stream.Dictionary,
            stream,
            stream.EncodedData,
            parent.Resources,
            null,
            (entry as PdfReference)?.Id);
        return CreatePageImage(origin, Describe(origin, null, label, readMasks: false, isStencilMask, matteComponents), null);
    }

    /// <summary>
    ///     Reads the color-key ranges of an image, an array in <c>/Mask</c>, and reports them when they cannot be used.
    /// </summary>
    /// <param name="mask">The resolved <c>/Mask</c> entry, or null.</param>
    /// <param name="components">The number of color components of the image, or null when unknown.</param>
    /// <param name="label">The description of the image, for the message.</param>
    /// <param name="objectId">The object identifier, or null, for the issue.</param>
    /// <returns>
    ///     The minimum and maximum of each component; null when the entry is not an array or the array is not usable
    ///     (an <see cref="PdfExtractionIssueKind.ImageDefect"/> is recorded then).
    /// </returns>
    private ReadOnlyCollection<int>? ReadColorKeyMask(PdfObject? mask, int? components, string label, PdfObjectId? objectId)
    {
        if (mask is not PdfArray array)
        {
            return null;
        }

        // Every value must be an integer, and a pair is needed for each color component
        var values = new List<int>(array.Count);
        foreach (var item in array)
        {
            if (ReadInteger(Resolve(item)) is not { } value)
            {
                break;
            }

            values.Add(value);
        }

        if (values.Count == array.Count && values.Count > 0 && values.Count % 2 == 0 && (components is null || values.Count == 2 * components))
        {
            return values.AsReadOnly();
        }

        ReportImageDefect($"The /Mask array of {label} is not a list of integer ranges, a minimum and a maximum for each color component; it is ignored.", objectId);
        return null;
    }

    /// <summary>
    ///     Reads the <c>/Matte</c> color of an image, which a soft mask image gives.
    /// </summary>
    /// <param name="dictionary">The soft mask image dictionary.</param>
    /// <param name="components">The number of color components of the image the mask belongs to, or -1 when unknown.</param>
    /// <param name="label">The description of the mask, for the message.</param>
    /// <param name="objectId">The object identifier of the mask, or null, for the issue.</param>
    /// <returns>
    ///     The numbers; null when the entry is absent, or is not an array of one finite number for each component of
    ///     the parent image (an <see cref="PdfExtractionIssueKind.ImageDefect"/> is recorded then).
    /// </returns>
    private ReadOnlyCollection<double>? ReadMatte(PdfDictionary dictionary, int components, string label, PdfObjectId? objectId)
    {
        var entry = Resolve(dictionary.Get("Matte"));
        if (entry is null)
        {
            return null;
        }

        var numbers = entry is PdfArray { Count: > 0 } array && (components < 0 || array.Count == components)
            ? ReadFiniteNumbers(array)
            : null;
        if (numbers is null)
        {
            ReportImageDefect($"The /Matte entry of {label} is not an array of one finite number for each color component of the image; it is ignored.", objectId);
        }

        return numbers?.AsReadOnly();
    }

    /// <summary>
    ///     Records an image defect for the page, when defects are reported.
    /// </summary>
    /// <param name="problem">The message.</param>
    /// <param name="objectId">The object identifier of the image, or null.</param>
    private void ReportImageDefect(string problem, PdfObjectId? objectId) => _reportDefect?.Invoke(problem, objectId);

    /// <summary>
    ///     Reads the <c>/Decode</c> array of an image, and reports it when it cannot be used.
    /// </summary>
    /// <param name="dictionary">The image dictionary.</param>
    /// <param name="components">The number of color components of the image, or null when unknown.</param>
    /// <param name="image">The description of the image, for the message.</param>
    /// <param name="objectId">The object identifier, or null, for the issue.</param>
    /// <returns>
    ///     The numbers, as stored; null when the entry is absent or not usable (one <see cref="PdfExtractionIssueKind.ImageDefect"/>
    ///     is recorded then).
    /// </returns>
    private ReadOnlyCollection<double>? ReadDecodeArray(PdfDictionary dictionary, int? components, string image, PdfObjectId? objectId)
    {
        var entry = Resolve(dictionary.Get("Decode"));
        if (entry is null)
        {
            return null;
        }

        var problem = entry is PdfArray array
            ? CheckDecodeShape(array, components, image)
            : $"The /Decode entry of {image} is not an array; it is ignored.";
        if (problem is null)
        {
            var values = ReadFiniteNumbers((PdfArray)entry);
            if (values is not null)
            {
                return values.AsReadOnly();
            }

            problem = $"The /Decode array of {image} has a value that is not a finite number; it is ignored.";
        }

        ReportImageDefect(problem, objectId);
        return null;
    }

    /// <summary>
    ///     Reads the numbers of an array, which must all be finite.
    /// </summary>
    /// <param name="array">The array.</param>
    /// <returns>The numbers; null when an element is not a finite number.</returns>
    private List<double>? ReadFiniteNumbers(PdfArray array)
    {
        var values = new List<double>(array.Count);
        foreach (var item in array)
        {
            if (Resolve(item) is not PdfNumber number || !double.IsFinite(number.ToDouble()))
            {
                return null;
            }

            values.Add(number.ToDouble());
        }

        return values;
    }

    /// <summary>
    ///     Gets the number of color components of an image's samples.
    /// </summary>
    /// <param name="colorSpace">The resolved color space, or null.</param>
    /// <param name="isMask">Whether the image is a stencil mask, whose samples have one component.</param>
    /// <returns>
    ///     The number of components: 1 for a stencil mask and for the gray, indexed, and separation spaces, 3 for the RGB
    ///     and Lab spaces, 4 for CMYK, the <c>/N</c> of an ICC profile, and the number of colorants of a DeviceN space;
    ///     null when it cannot be told (no color space, a pattern, or a damaged entry).
    /// </returns>
    private int? GetComponentCount(PdfObject? colorSpace, bool isMask)
    {
        if (isMask)
        {
            return 1;
        }

        return GetFamily(colorSpace)?.Value switch
        {
            "DeviceGray" or "CalGray" or "Indexed" or "Separation" => 1,
            "DeviceRGB" or "CalRGB" or "Lab" => 3,
            "DeviceCMYK" => 4,
            "ICCBased" when colorSpace is PdfArray { Count: > 1 } icc &&
                Resolve(icc[1]) is PdfStream profile &&
                Resolve(profile.Dictionary.Get("N")) is PdfInteger { Value: 1 or 3 or 4 } count => (int)count.Value,
            "DeviceN" when colorSpace is PdfArray { Count: > 1 } deviceN &&
                Resolve(deviceN[1]) is PdfArray { Count: > 0 } colorants => colorants.Count,
            _ => null,
        };
    }

    /// <summary>
    ///     Reads the color space of an image.
    /// </summary>
    /// <param name="dictionary">The image dictionary.</param>
    /// <param name="resources">
    ///     The resources that define the color space names of an inline image, or null for an XObject (whose names are
    ///     never resource names).
    /// </param>
    /// <returns>The resolved color space (null when absent or undefined) and its family name.</returns>
    private (PdfObject? ColorSpace, PdfName? Name) ReadColorSpace(PdfDictionary dictionary, PdfDictionary? resources)
    {
        var colorSpace = Resolve(dictionary.Get("ColorSpace"));
        if (colorSpace is PdfName name && resources is not null && !IsDeviceSpace(name))
        {
            // An inline image names a color space of the resources; an undefined name keeps the name alone
            var defined = Resolve((Resolve(resources.Get("ColorSpace")) as PdfDictionary)?.Get(name));
            return defined is null ? (null, name) : (defined, GetFamily(defined));
        }

        return (colorSpace, GetFamily(colorSpace));
    }

    /// <summary>
    ///     Reads the filter names of an image.
    /// </summary>
    /// <param name="dictionary">The image dictionary.</param>
    /// <returns>The names in order; empty when there are none or the entry is malformed.</returns>
    private PdfName[] ReadFilters(PdfDictionary dictionary) => Resolve(dictionary.Get("Filter")) switch
    {
        PdfName name => [name],
        PdfArray array => array.Select(Resolve).OfType<PdfName>().ToArray(),
        _ => [],
    };
}
