using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A content device that lists the images of a page: every image XObject and inline image the content draws, with
///     its placement, its image parameters, and its data, and optionally the image resources it never draws.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Extract(PdfPage, PdfImageExtractionOptions)"/> runs a page through a <see cref="PdfContentInterpreter"/> and returns the list. A
///         caller that needs other events in the same pass can instead create the extractor, run the page with its own
///         interpreter (with the identity initial transformation, so that page space is the page's default user
///         space), and call <see cref="GetResult"/>.
///     </para>
///     <para>
///         <b>Drawn images.</b> One <see cref="PdfPageImage"/> per draw, in content order: an image drawn twice is
///         listed twice, images inside the form XObjects the page draws are listed where the form draws them, and
///         inline images are listed with their expanded parameters. An inline image's color space given by a resource
///         name is resolved through the <c>/ColorSpace</c> resources of the content that draws it (the form's
///         resources inside a form, the Type 3 font's inside a glyph procedure, else the page's).
///     </para>
///     <para>
///         <b>Undrawn images.</b> With <see cref="PdfImageExtractionOptions.IncludeUndrawnImages"/>, the image
///         XObjects defined in the page's <c>/XObject</c> resources and in those of the form XObjects the page draws
///         that the content never draws follow the drawn images, once each, with <see cref="PdfPageImage.IsDrawn"/>
///         false.
///     </para>
///     <para>
///         <b>Boundary.</b> Pixels are never decoded and colors never converted; <see cref="PdfPageImage.Decode"/>
///         undoes only the general-purpose filters. The number of drawn images listed is bounded by the interpreter's
///         <see cref="PdfInterpreterOptions.MaxImages"/>, and the parameters of an image dictionary are read once and
///         shared by every draw of the image (an inline image's expanded parameters are shared by every execution of
///         its operation), so the list grows with the number of draws only. An extractor belongs to one page and one
///         run; it is not thread-safe.
///     </para>
/// </remarks>
public sealed class PdfImageExtractor : PdfContentDevice
{
    /// <summary>
    ///     The largest number of values a <c>/Decode</c> array may have when the image's number of color components
    ///     is not known: two for each of the 32 components of the largest DeviceN color space.
    /// </summary>
    private const int MaxUnknownDecodeValues = 64;
    /// <summary>
    ///     The page whose images are listed.
    /// </summary>
    private readonly PdfPage _page;

    /// <summary>
    ///     The listing options.
    /// </summary>
    private readonly PdfImageExtractionOptions _options;

    /// <summary>
    ///     The page's display transformation, captured when the extractor is created.
    /// </summary>
    private readonly PdfMatrix _display;

    /// <summary>
    ///     The drawn images found so far, in content order.
    /// </summary>
    private readonly List<PdfPageImage> _images = [];

    /// <summary>
    ///     The resource dictionaries of the running contents, innermost on top.
    /// </summary>
    private readonly Stack<PdfDictionary?> _resources = new();

    /// <summary>
    ///     The image XObject streams drawn so far.
    /// </summary>
    private readonly HashSet<PdfStream> _drawnStreams = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The object identifiers of the image XObjects drawn so far.
    /// </summary>
    private readonly HashSet<PdfObjectId> _drawnIds = [];

    /// <summary>
    ///     The own resource dictionaries of the form XObjects drawn so far, in the order first drawn.
    /// </summary>
    private readonly List<PdfDictionary> _formResources = [];

    /// <summary>
    ///     The own resource dictionaries of the form XObjects drawn so far, for a constant-time check of whether one is
    ///     known (a fan-out of forms can begin millions of form runs).
    /// </summary>
    private readonly HashSet<PdfDictionary> _knownFormResources = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The parameters read from each image dictionary, keyed by the dictionary (and, for an inline image, the
    ///     resources that define its color space names), so that an image drawn many times is read once.
    /// </summary>
    private readonly Dictionary<DescriptionKey, ImageDescription> _descriptions = [];

    /// <summary>
    ///     The problems found while listing, in order.
    /// </summary>
    private readonly List<PdfExtractionIssue> _issues = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfImageExtractor"/> class for a page.
    /// </summary>
    /// <param name="page">The page whose content will be run into the extractor; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfImageExtractionOptions.Default"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    public PdfImageExtractor(PdfPage page, PdfImageExtractionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        _page = page;
        _options = options ?? PdfImageExtractionOptions.Default;
        _display = page.DisplayTransform;
    }

    /// <summary>
    ///     Lists the images of a page.
    /// </summary>
    /// <remarks>
    ///     Runs the page's content with a new <see cref="PdfContentInterpreter"/> (default interpreter options) into a
    ///     new extractor. Malformed content never makes listing fail; what can be read is listed. Reads the page's
    ///     content and resources from its document.
    /// </remarks>
    /// <param name="page">The page; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfImageExtractionOptions.Default"/>.</param>
    /// <returns>The images: the drawn ones in content order, then the undrawn ones when asked for.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the page's document has been disposed.</exception>
    public static IReadOnlyList<PdfPageImage> Extract(PdfPage page, PdfImageExtractionOptions? options = null) =>
        Extract(page, options, CancellationToken.None);

    /// <summary>
    ///     Lists the images of a page, honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     The token is polled as described for
    ///     <see cref="PdfContentInterpreter.Run(PdfPage, PdfMatrix, CancellationToken)"/>. Cancellation throws
    ///     <see cref="OperationCanceledException"/> and returns no partial list (it is never reported as an issue and
    ///     never swallowed). Everything else is as in <see cref="Extract(PdfPage, PdfImageExtractionOptions)"/>.
    /// </remarks>
    /// <param name="page">The page; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfImageExtractionOptions.Default"/>.</param>
    /// <param name="cancellationToken">The token that cancels the listing.</param>
    /// <returns>The images: the drawn ones in content order, then the undrawn ones when asked for.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the page's document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static IReadOnlyList<PdfPageImage> Extract(PdfPage page, PdfImageExtractionOptions? options, CancellationToken cancellationToken)
    {
        var extractor = new PdfImageExtractor(page, options);
        var interpreterOptions = options?.OptionalContent is { } context ? new PdfInterpreterOptions { OptionalContent = context } : null;
        new PdfContentInterpreter(extractor, interpreterOptions).Run(page, PdfMatrix.Identity, cancellationToken);
        return extractor.GetResult();
    }

    /// <summary>
    ///     Gets the problems found while listing the images, in the order found: the defects of the content the
    ///     interpreter reported (including limits such as <see cref="PdfInterpreterOptions.MaxImages"/>, as issues
    ///     of kind <see cref="PdfExtractionIssueKind.LimitReached"/>).
    /// </summary>
    /// <remarks>
    ///     Meant to be read after the run. Fonts are not reported here (the image pass does not decode text); the
    ///     number of issues from the content is bounded by the interpreter's <see cref="PdfInterpreterOptions.MaxIssues"/>.
    ///     Image data is never decoded, so an undecodable image is not an issue of this list; an image dictionary whose
    ///     <c>/Decode</c> array cannot be used (it is not an array of numbers, or has the wrong number of values for the
    ///     color space) gives one <see cref="PdfExtractionIssueKind.ImageDefect"/> warning, with the page and the image
    ///     object, and the image is listed with <see cref="PdfPageImage.DecodeArray"/> null.
    /// </remarks>
    public IReadOnlyList<PdfExtractionIssue> Issues => _issues;

    /// <summary>
    ///     Records the defects the interpreter reports.
    /// </summary>
    /// <param name="issue">The issue.</param>
    public override void ReportIssue(PdfContentIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);

        // Fonts are not reported by the image pass, which decodes no text: neither the interpreter's summary nor a
        // font that cannot be found or loaded (the text pass reports those)
        if (issue.Kind == PdfContentIssueKind.FontError)
        {
            return;
        }

        if (ExtractionIssueMapper.FromContent(issue, _page.Index) is { } mapped)
        {
            _issues.Add(mapped);
        }
    }

    /// <summary>
    ///     Gets the images found so far: after a run, the images of the page.
    /// </summary>
    /// <remarks>
    ///     With <see cref="PdfImageExtractionOptions.IncludeUndrawnImages"/>, the undrawn images are looked up in the
    ///     resources on each call, so call it after the run.
    /// </remarks>
    /// <returns>A new list: the drawn images in content order, then the undrawn ones when asked for.</returns>
    public IReadOnlyList<PdfPageImage> GetResult()
    {
        var result = new List<PdfPageImage>(_images);
        if (_options.IncludeUndrawnImages)
        {
            // The page's resources first, then those of the forms in the order they were first drawn; each image once
            var listed = new HashSet<PdfStream>(ReferenceEqualityComparer.Instance);
            AddUndrawnImages(_page.Resources, result, listed);
            foreach (var resources in _formResources)
            {
                AddUndrawnImages(resources, result, listed);
            }
        }

        return result;
    }

    /// <summary>
    ///     Tracks the resources of the content that begins running.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void BeginContent(in PdfContentScopeEvent e)
    {
        var outer = _resources.Count > 0 ? _resources.Peek() : _page.Resources;
        var scope = e.Scope;
        PdfDictionary? resources;
        switch (scope.Kind)
        {
            case PdfContentScopeKind.Page:
                resources = scope.Page?.Resources ?? _page.Resources;
                break;

            case PdfContentScopeKind.Form:
                // A form uses its own resources, else those of the content that draws it
                var own = scope.Stream is { } stream ? Resolve(stream.Dictionary.Get(PdfName.Resources)) as PdfDictionary : null;
                if (own is not null && _knownFormResources.Add(own))
                {
                    _formResources.Add(own);
                }

                resources = own ?? outer;
                break;

            case PdfContentScopeKind.Type3Glyph:
                resources = scope.Font?.Type3Resources ?? outer;
                break;

            default:
                resources = outer;
                break;
        }

        _resources.Push(resources);
    }

    /// <summary>
    ///     Returns to the resources of the content that invoked the content that ends.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void EndContent(in PdfContentScopeEvent e)
    {
        if (_resources.Count > 0)
        {
            _resources.Pop();
        }
    }

    /// <summary>
    ///     Lists a drawn image.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void PaintImage(in PdfImageEvent e)
    {
        var resources = _resources.Count > 0 ? _resources.Peek() : _page.Resources;
        _images.Add(CreateImage(e.Dictionary, e.Stream, e.EncodedData, resources, e.ResourceName, e.ObjectId, e));

        // Remember the XObject, so it is not listed again as undrawn
        if (e.Stream is { } stream)
        {
            _drawnStreams.Add(stream);
        }

        if (e.ObjectId is { } id)
        {
            _drawnIds.Add(id);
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
    ///     Creates the description of an image.
    /// </summary>
    /// <param name="dictionary">The image dictionary (expanded for inline images).</param>
    /// <param name="stream">The image XObject, or null for an inline image.</param>
    /// <param name="data">The encoded data.</param>
    /// <param name="resources">The resources of the content stream the image came from, or null.</param>
    /// <param name="name">The resource name, or null.</param>
    /// <param name="objectId">The object identifier, or null.</param>
    /// <param name="drawn">The paint event, or null for an undrawn image.</param>
    /// <returns>The image.</returns>
    private PdfPageImage CreateImage(
        PdfDictionary dictionary,
        PdfStream? stream,
        ReadOnlyMemory<byte> data,
        PdfDictionary? resources,
        PdfName? name,
        PdfObjectId? objectId,
        PdfImageEvent? drawn)
    {
        // Read the image parameters once per image dictionary (and, for an inline image, the resources that define
        // its color space names), so an image drawn many times shares one description
        var key = new DescriptionKey(dictionary, stream is null ? resources : null);
        if (!_descriptions.TryGetValue(key, out var description))
        {
            description = Describe(dictionary, key.Resources, name, objectId);
            _descriptions.Add(key, description);
        }

        var quad = drawn?.Quad;
        PdfDisplayRectangle? displayBounds = quad is { } outline && PdfDisplayRectangle.TryCreate(_display, outline, out var bounds) ? bounds : null;

        // Why a reader cannot see the image: only a drawn image can be hidden
        var hidden = PdfHiddenReason.None;
        if (drawn is { } paint)
        {
            hidden = ExtractionVisibility.Classify(
                paint.State, paint.Bounds, paint.IsOptionalContentHidden, _page.CropBox, null, ExtractionVisibility.IsDegenerate(paint.Quad));
        }

        return new PdfPageImage(_page.Resolver)
        {
            Source = stream is null ? PdfPageImageSource.Inline : PdfPageImageSource.XObject,
            ResourceName = name,
            ObjectId = objectId,
            Stream = stream,
            Dictionary = dictionary,
            Resources = resources,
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
            Interpolate = description.Interpolate,
            DecodeArray = description.DecodeArray,
            ComponentCount = description.ComponentCount,
            Intent = description.Intent,
            EncodedData = data,
            IsDrawn = drawn is not null,
            Placement = drawn?.Placement,
            Quad = quad,
            Bounds = quad?.GetBounds(),
            DisplayBounds = displayBounds,
            Location = drawn?.Location,
            MarkedContent = drawn?.MarkedContent,
            HiddenReasons = hidden,
        };
    }

    /// <summary>
    ///     Reads the parameters of an image dictionary.
    /// </summary>
    /// <param name="dictionary">The image dictionary (expanded for inline images).</param>
    /// <param name="resources">
    ///     The resources that define the color space names of an inline image, or null for an XObject.
    /// </param>
    /// <param name="name">The resource name, or null for an inline image, for messages.</param>
    /// <param name="objectId">The object identifier, or null, for messages.</param>
    /// <returns>The parameters.</returns>
    private ImageDescription Describe(PdfDictionary dictionary, PdfDictionary? resources, PdfName? name, PdfObjectId? objectId)
    {
        // Resolve references and an inline image's color space resource name
        var isMask = Resolve(dictionary.Get("ImageMask")) is PdfBoolean { Value: true };
        var (colorSpace, colorSpaceName) = ReadColorSpace(dictionary, resources);
        var components = GetComponentCount(colorSpace, isMask);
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
            Mask = Resolve(dictionary.Get("Mask")),
            Interpolate = Resolve(dictionary.Get("Interpolate")) is PdfBoolean { Value: true },
            DecodeArray = ReadDecodeArray(dictionary, components, name, objectId),
            ComponentCount = components,
            Intent = Resolve(dictionary.Get("Intent")) as PdfName,
        };
    }

    /// <summary>
    ///     Reads the <c>/Decode</c> array of an image, and reports it when it cannot be used.
    /// </summary>
    /// <param name="dictionary">The image dictionary.</param>
    /// <param name="components">The number of color components of the image, or null when unknown.</param>
    /// <param name="name">The resource name, or null for an inline image, for the message.</param>
    /// <param name="objectId">The object identifier, or null, for the issue.</param>
    /// <returns>
    ///     The numbers, as stored; null when the entry is absent or not usable (one <see cref="PdfExtractionIssueKind.ImageDefect"/>
    ///     is recorded then).
    /// </returns>
    private ReadOnlyCollection<double>? ReadDecodeArray(PdfDictionary dictionary, int? components, PdfName? name, PdfObjectId? objectId)
    {
        var entry = Resolve(dictionary.Get("Decode"));
        if (entry is null)
        {
            return null;
        }

        var image = name is null ? "the inline image" : $"image {name}";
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

        _issues.Add(ExtractionIssueMapper.CreateImageDefect(problem) with { PageIndex = _page.Index, ObjectId = objectId });
        return null;
    }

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

    /// <summary>
    ///     Lists the image XObjects of a resource dictionary that the content did not draw.
    /// </summary>
    /// <param name="resources">The resource dictionary.</param>
    /// <param name="result">The list to add to.</param>
    /// <param name="listed">The undrawn images listed so far.</param>
    private void AddUndrawnImages(PdfDictionary resources, List<PdfPageImage> result, HashSet<PdfStream> listed)
    {
        if (Resolve(resources.Get("XObject")) is not PdfDictionary xObjects)
        {
            return;
        }

        foreach (var (name, entry) in xObjects)
        {
            // Only image streams that were never drawn, each once
            var objectId = (entry as PdfReference)?.Id;
            if (Resolve(entry) is not PdfStream stream ||
                Resolve(stream.Dictionary.Get(PdfName.Subtype)) is not PdfName { Value: "Image" } ||
                _drawnStreams.Contains(stream) ||
                (objectId is { } id && _drawnIds.Contains(id)) ||
                !listed.Add(stream))
            {
                continue;
            }

            result.Add(CreateImage(stream.Dictionary, stream, stream.EncodedData, resources, name, objectId, null));
        }
    }

    /// <summary>
    ///     Resolves a value, without throwing for damaged objects.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <returns>The resolved value, or null when it is absent, null, or unreadable.</returns>
    private PdfObject? Resolve(PdfObject? value)
    {
        if (value is null)
        {
            return null;
        }

        try
        {
            var resolved = _page.Resolver.Resolve(value);
            return resolved is PdfNull ? null : resolved;
        }
        catch (PdfException)
        {
            // An object that cannot be read is treated as absent
            return null;
        }
    }

    /// <summary>
    ///     The key of an image description: an image dictionary and, for an inline image, the resources of the content
    ///     that draws it, both compared by identity.
    /// </summary>
    /// <param name="Dictionary">The image dictionary.</param>
    /// <param name="Resources">The resources that define an inline image's color space names, or null.</param>
    private readonly record struct DescriptionKey(PdfDictionary Dictionary, PdfDictionary? Resources)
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
    private sealed record ImageDescription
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
}
