using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Reads color space objects into the typed <see cref="PdfColorSpaceInfo"/> model, resolving color space names
///     through a resource dictionary.
/// </summary>
/// <remarks>
///     The reader never throws for damage: an entry that cannot be read, a missing required entry, a color space that
///     contains itself, and nesting deeper than <see cref="MaxDepth"/> levels all give
///     <see cref="PdfColorSpaceFamily.Unknown"/> for the color space concerned. Only an
///     <see cref="ObjectDisposedException"/> (the document is disposed) is passed on. A reader serves one
///     <see cref="Read"/> call at a time and is not thread-safe.
/// </remarks>
internal sealed class ColorSpaceReader
{
    /// <summary>
    ///     The deepest nesting of color spaces read: a base, an alternate, or a resource name inside another color
    ///     space. Real documents nest two levels at most (an indexed space over a separation space over a device
    ///     space).
    /// </summary>
    public const int MaxDepth = 8;

    /// <summary>
    ///     The largest decoded size of an indexed palette stream: 1 MiB (a palette is at most 256 entries of at most 32
    ///     bytes).
    /// </summary>
    private const long MaxLookupBytes = 1024 * 1024;

    /// <summary>
    ///     The document that resolves references.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     The resources whose <c>/ColorSpace</c> dictionary defines color space names, or null.
    /// </summary>
    private readonly PdfDictionary? _resources;

    /// <summary>
    ///     The color space arrays being read, by identity, which detects an array that contains itself.
    /// </summary>
    private readonly HashSet<PdfObject> _open = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     Initializes a new instance of the <see cref="ColorSpaceReader"/> class.
    /// </summary>
    /// <param name="resolver">The document that resolves references.</param>
    /// <param name="resources">The resources that define color space names, or null.</param>
    public ColorSpaceReader(IPdfObjectResolver resolver, PdfDictionary? resources)
    {
        _resolver = resolver;
        _resources = resources;
    }

    /// <summary>
    ///     Reads a color space.
    /// </summary>
    /// <param name="colorSpace">The color space object (a name or an array), or null.</param>
    /// <returns>The typed color space; null when <paramref name="colorSpace"/> is null.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfColorSpaceInfo? Read(PdfObject? colorSpace) =>
        colorSpace is null ? null : ReadSpace(colorSpace, 0);

    /// <summary>
    ///     Reads a color space at a nesting depth.
    /// </summary>
    /// <param name="value">The color space object, possibly a reference.</param>
    /// <param name="depth">The nesting depth of the color space.</param>
    /// <returns>The typed color space.</returns>
    private PdfColorSpaceInfo ReadSpace(PdfObject value, int depth)
    {
        // A missing or unreadable object, and nesting beyond the limit, give an unknown space
        var resolved = Resolve(value);
        if (resolved is null)
        {
            return Unknown(PdfNull.Instance);
        }

        if (depth > MaxDepth)
        {
            return Unknown(resolved);
        }

        return resolved switch
        {
            PdfName name => ReadName(name, depth),
            PdfArray { Count: > 0 } array when Resolve(array[0]) is PdfName family => ReadArray(family, array, depth),
            _ => Unknown(resolved),
        };
    }

    /// <summary>
    ///     Reads a color space given by a name: a device space, <c>/Pattern</c>, or a name the resources define.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="depth">The nesting depth of the color space.</param>
    /// <returns>The typed color space.</returns>
    private PdfColorSpaceInfo ReadName(PdfName name, int depth)
    {
        var device = ReadDeviceName(name);
        if (device is not null)
        {
            return device;
        }

        if (name.Value == "Pattern")
        {
            return new PdfColorSpaceInfo(PdfColorSpaceFamily.Pattern, null, name);
        }

        // Any other name must be defined by the resources
        var defined = Resolve((Resolve(_resources?.Get("ColorSpace")) as PdfDictionary)?.Get(name));
        return defined is null ? Unknown(name) : ReadSpace(defined, depth + 1);
    }

    /// <summary>
    ///     Reads a device color space name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The device space; null when the name is not <c>/DeviceGray</c>, <c>/DeviceRGB</c>, or <c>/DeviceCMYK</c>.</returns>
    private static PdfColorSpaceInfo? ReadDeviceName(PdfName name) => name.Value switch
    {
        "DeviceGray" => new PdfColorSpaceInfo(PdfColorSpaceFamily.DeviceGray, 1, name),
        "DeviceRGB" => new PdfColorSpaceInfo(PdfColorSpaceFamily.DeviceRgb, 3, name),
        "DeviceCMYK" => new PdfColorSpaceInfo(PdfColorSpaceFamily.DeviceCmyk, 4, name),
        _ => null,
    };

    /// <summary>
    ///     Reads a color space given by an array.
    /// </summary>
    /// <param name="family">The family name, the first element of the array.</param>
    /// <param name="array">The array.</param>
    /// <param name="depth">The nesting depth of the color space.</param>
    /// <returns>The typed color space.</returns>
    private PdfColorSpaceInfo ReadArray(PdfName family, PdfArray array, int depth)
    {
        // An array that is being read already contains itself
        if (!_open.Add(array))
        {
            return Unknown(array);
        }

        try
        {
            var result = family.Value switch
            {
                "Indexed" => ReadIndexed(array, depth),
                "ICCBased" => ReadIccBased(array, depth),
                "Separation" => ReadSeparation(array, depth),
                "DeviceN" => ReadDeviceN(array, depth),
                "CalGray" or "CalRGB" or "Lab" => ReadCalibrated(family.Value, array),
                "Pattern" => new PdfColorSpaceInfo(PdfColorSpaceFamily.Pattern, null, array),
                _ => ReadDeviceName(family),
            };
            return result ?? Unknown(array);
        }
        finally
        {
            _open.Remove(array);
        }
    }

    /// <summary>
    ///     Reads an indexed color space, <c>[/Indexed base highValue lookup]</c>.
    /// </summary>
    /// <param name="array">The array.</param>
    /// <param name="depth">The nesting depth of the color space.</param>
    /// <returns>The color space; null when the highest index or the palette is missing or unusable.</returns>
    private PdfColorSpaceInfo? ReadIndexed(PdfArray array, int depth)
    {
        if (array.Count < 4 || Resolve(array[2]) is not PdfInteger { Value: >= 0 and <= 255 } highValue)
        {
            return null;
        }

        var lookup = ReadLookup(Resolve(array[3]));
        return lookup is null
            ? null
            : new PdfIndexedColorSpace(array, ReadSpace(array[1], depth + 1), (int)highValue.Value, lookup.Value);
    }

    /// <summary>
    ///     Reads the palette of an indexed color space.
    /// </summary>
    /// <param name="lookup">The lookup entry: a string or a stream.</param>
    /// <returns>The palette bytes; empty for a stream that cannot be decoded; null when the entry is neither.</returns>
    private ReadOnlyMemory<byte>? ReadLookup(PdfObject? lookup)
    {
        switch (lookup)
        {
            case PdfString text:
                return text.Bytes;

            case PdfStream stream:
                try
                {
                    return stream.GetDecodedData(_resolver, MaxLookupBytes);
                }
                catch (PdfException)
                {
                    // A palette stream that cannot be decoded is an empty palette
                    return ReadOnlyMemory<byte>.Empty;
                }

            default:
                return null;
        }
    }

    /// <summary>
    ///     Reads an ICC-based color space, <c>[/ICCBased stream]</c>.
    /// </summary>
    /// <param name="array">The array.</param>
    /// <param name="depth">The nesting depth of the color space.</param>
    /// <returns>The color space; null when the profile stream or its <c>/N</c> is missing or unusable.</returns>
    private PdfColorSpaceInfo? ReadIccBased(PdfArray array, int depth)
    {
        if (array.Count < 2 ||
            Resolve(array[1]) is not PdfStream profile ||
            Resolve(profile.Dictionary.Get("N")) is not PdfInteger { Value: 1 or 3 or 4 } count)
        {
            return null;
        }

        var components = (int)count.Value;
        var alternate = profile.Dictionary.Get("Alternate") is { } entry ? ReadSpace(entry, depth + 1) : null;
        return new PdfIccBasedColorSpace(
            array,
            profile,
            components,
            alternate,
            ReadNumbers(profile.Dictionary.Get("Range"), 2 * components),
            _resolver);
    }

    /// <summary>
    ///     Reads a separation color space, <c>[/Separation name alternate tint]</c>.
    /// </summary>
    /// <param name="array">The array.</param>
    /// <param name="depth">The nesting depth of the color space.</param>
    /// <returns>The color space; null when the name or the tint transform is missing or unusable.</returns>
    private PdfColorSpaceInfo? ReadSeparation(PdfArray array, int depth) =>
        array.Count >= 4 && Resolve(array[1]) is PdfName colorant
            ? CreateSeparation(PdfColorSpaceFamily.Separation, array, [colorant], depth)
            : null;

    /// <summary>
    ///     Reads a DeviceN color space, <c>[/DeviceN names alternate tint attributes]</c>.
    /// </summary>
    /// <param name="array">The array.</param>
    /// <param name="depth">The nesting depth of the color space.</param>
    /// <returns>The color space; null when the names or the tint transform is missing or unusable.</returns>
    private PdfColorSpaceInfo? ReadDeviceN(PdfArray array, int depth)
    {
        if (array.Count < 4 || Resolve(array[1]) is not PdfArray { Count: > 0 } entries)
        {
            return null;
        }

        var colorants = entries.Select(Resolve).OfType<PdfName>().ToList();
        return colorants.Count == entries.Count
            ? CreateSeparation(PdfColorSpaceFamily.DeviceN, array, colorants, depth)
            : null;
    }

    /// <summary>
    ///     Creates a separation or DeviceN color space from its colorants, alternate space, and tint transform.
    /// </summary>
    /// <param name="family">Separation or DeviceN.</param>
    /// <param name="array">The color space array, whose third and fourth elements are the alternate space and the tint transform.</param>
    /// <param name="colorants">The colorant names.</param>
    /// <param name="depth">The nesting depth of the color space.</param>
    /// <returns>The color space; null when the tint transform is neither a dictionary nor a stream.</returns>
    private PdfSeparationColorSpace? CreateSeparation(
        PdfColorSpaceFamily family,
        PdfArray array,
        List<PdfName> colorants,
        int depth) =>
        Resolve(array[3]) is PdfDictionary or PdfStream
            ? new PdfSeparationColorSpace(family, array, colorants.AsReadOnly(), ReadSpace(array[2], depth + 1), Resolve(array[3])!, _resolver)
            : null;

    /// <summary>
    ///     Reads a CalGray, CalRGB, or Lab color space, <c>[/CalGray dict]</c>.
    /// </summary>
    /// <param name="family">The family name.</param>
    /// <param name="array">The array.</param>
    /// <returns>The color space; null when the dictionary or its required <c>/WhitePoint</c> is missing or unusable.</returns>
    private PdfColorSpaceInfo? ReadCalibrated(string family, PdfArray array)
    {
        if (array.Count < 2 ||
            Resolve(array[1]) is not PdfDictionary dictionary ||
            ReadNumbers(dictionary.Get("WhitePoint"), 3) is not { } whitePoint)
        {
            return null;
        }

        var blackPoint = ReadNumbers(dictionary.Get("BlackPoint"), 3) ?? new double[3];
        return family switch
        {
            "CalGray" => new PdfCalibratedColorSpace(PdfColorSpaceFamily.CalGray, array, 1, whitePoint, blackPoint)
            {
                Gamma = ReadGrayGamma(dictionary.Get("Gamma")),
            },
            "CalRGB" => new PdfCalibratedColorSpace(PdfColorSpaceFamily.CalRgb, array, 3, whitePoint, blackPoint)
            {
                Gamma = ReadNumbers(dictionary.Get("Gamma"), 3) ?? [1.0, 1.0, 1.0],
                Matrix = ReadNumbers(dictionary.Get("Matrix"), 9) ?? [1.0, 0, 0, 0, 1, 0, 0, 0, 1],
            },
            _ => new PdfCalibratedColorSpace(PdfColorSpaceFamily.Lab, array, 3, whitePoint, blackPoint)
            {
                Range = ReadNumbers(dictionary.Get("Range"), 4) ?? [-100.0, 100, -100, 100],
            },
        };
    }

    /// <summary>
    ///     Reads the <c>/Gamma</c> of a CalGray color space, a single number.
    /// </summary>
    /// <param name="value">The entry, or null.</param>
    /// <returns>A list of the number; a list of 1 when the entry is absent or not a finite number.</returns>
    private IReadOnlyList<double> ReadGrayGamma(PdfObject? value) =>
        Resolve(value) is PdfNumber number && double.IsFinite(number.ToDouble()) ? [number.ToDouble()] : [1.0];

    /// <summary>
    ///     Reads an array of finite numbers of an exact length.
    /// </summary>
    /// <param name="value">The entry, possibly a reference, or null.</param>
    /// <param name="count">The number of values required.</param>
    /// <returns>The numbers; null when the entry is not an array of exactly <paramref name="count"/> finite numbers.</returns>
    private IReadOnlyList<double>? ReadNumbers(PdfObject? value, int count)
    {
        if (Resolve(value) is not PdfArray array || array.Count != count)
        {
            return null;
        }

        var numbers = new List<double>(count);
        foreach (var item in array)
        {
            if (Resolve(item) is not PdfNumber number || !double.IsFinite(number.ToDouble()))
            {
                return null;
            }

            numbers.Add(number.ToDouble());
        }

        return numbers.AsReadOnly();
    }

    /// <summary>
    ///     Creates the description of a color space that is unknown or damaged.
    /// </summary>
    /// <param name="definition">The object as found.</param>
    /// <returns>The color space of family <see cref="PdfColorSpaceFamily.Unknown"/>.</returns>
    private static PdfColorSpaceInfo Unknown(PdfObject definition) =>
        new(PdfColorSpaceFamily.Unknown, null, definition);

    /// <summary>
    ///     Resolves a value, without throwing for damaged objects.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <returns>The resolved value, or null when it is absent, null, or unreadable.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfObject? Resolve(PdfObject? value)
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
}
