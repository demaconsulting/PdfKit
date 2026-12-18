using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A content device that lists the images of a page: every image XObject and inline image the content draws, with
///     its placement, its image parameters, and its data, and optionally the image resources it never draws.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Extract(PdfPage, PdfImageExtractionOptions, CancellationToken)"/> runs a page through a <see cref="PdfContentInterpreter"/> and returns the list. A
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
    ///     The paint of the page's content recorded so far, which tells what covers a drawn image later.
    /// </summary>
    private readonly PaintTracker _paint;

    /// <summary>
    ///     Gets the number of paint records the paint tracker examined (a work counter of the heuristics).
    /// </summary>
    internal long PaintProbes => _paint.Probes;

    /// <summary>
    ///     For each image of <see cref="_images"/>, the number of paints recorded when it was painted (its own paint
    ///     included; the paints with a higher index are later).
    /// </summary>
    private readonly List<int> _imagePaintCount = [];

    /// <summary>
    ///     For each image of <see cref="_images"/>, where it is drawn and how much of it lies inside the clip and the
    ///     crop box, from which the covered part is taken when the result is read.
    /// </summary>
    private readonly List<ImageGeometry> _imageGeometry = [];

    /// <summary>
    ///     Where a drawn image is and how much of it is inside the visible region before later paint is considered.
    /// </summary>
    /// <param name="Box">The axis-aligned bounds of the image in page space.</param>
    /// <param name="Region">The region a reader can see: the crop box within the clip bounds.</param>
    /// <param name="Fraction">The fraction of <paramref name="Box"/> inside <paramref name="Region"/>.</param>
    /// <param name="IsRectangle">Whether the image is an axis-aligned rectangle, so that its bounds are its outline.</param>
    private readonly record struct ImageGeometry(PaintBox Box, PaintBox Region, double Fraction, bool IsRectangle);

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
    ///     Reads the parameters of the image dictionaries (once per dictionary, so that an image drawn many times is
    ///     read once) and creates the page images; its defects become issues of the listing.
    /// </summary>
    private readonly ImageDescriber _describer;

    /// <summary>
    ///     The problems found while listing, in order.
    /// </summary>
    private readonly List<PdfIssue> _issues = [];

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
        _paint = new PaintTracker(page.CropBox, page.Resolver);
        _describer = new ImageDescriber(
            page.Resolver,
            (problem, objectId) => _issues.Add(ExtractionIssueMapper.CreateImageDefect(problem) with { PageIndex = _page.Index, ObjectId = objectId }));
    }

    /// <summary>
    ///     Lists the images of a page.
    /// </summary>
    /// <remarks>
    ///     Runs the page's content with a new <see cref="PdfContentInterpreter"/> (default interpreter options) into a
    ///     new extractor. Malformed content never makes listing fail; what can be read is listed. Reads the page's
    ///     content and resources from its document. The token is polled as described for
    ///     <see cref="PdfContentInterpreter.Run(PdfPage, PdfMatrix?, CancellationToken)"/>. Cancellation throws
    ///     <see cref="OperationCanceledException"/> and returns no partial list (it is never reported as an issue and
    ///     never swallowed).
    /// </remarks>
    /// <param name="page">The page; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfImageExtractionOptions.Default"/>.</param>
    /// <param name="cancellationToken">The token that cancels the listing.</param>
    /// <returns>The images: the drawn ones in content order, then the undrawn ones when asked for.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the page's document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static IReadOnlyList<PdfPageImage> Extract(PdfPage page, PdfImageExtractionOptions? options = null, CancellationToken cancellationToken = default)
    {
        var extractor = new PdfImageExtractor(page, options);
        var interpreterOptions = options?.OptionalContent is { } context ? new PdfInterpreterOptions { OptionalContent = context } : null;
        new PdfContentInterpreter(extractor, interpreterOptions).Run(page, PdfMatrix.Identity, cancellationToken);
        return extractor.GetResult();
    }

    /// <summary>
    ///     Gets the problems found while listing the images, in the order found: the defects of the content the
    ///     interpreter reported (including limits such as <see cref="PdfInterpreterOptions.MaxImages"/>, as issues
    ///     of kind <see cref="PdfIssueKind.LimitReached"/>).
    /// </summary>
    /// <remarks>
    ///     Meant to be read after the run. Fonts are not reported here (the image pass does not decode text); the
    ///     number of issues from the content is bounded by the interpreter's <see cref="PdfInterpreterOptions.MaxIssues"/>.
    ///     Image data is never decoded, so an undecodable image is not an issue of this list; an image dictionary whose
    ///     <c>/Decode</c> array cannot be used (it is not an array of numbers, or has the wrong number of values for the
    ///     color space) gives one <see cref="PdfIssueKind.ImageDefect"/> warning, with the page and the image
    ///     object, and the image is listed with <see cref="PdfPageImage.DecodeArray"/> null.
    /// </remarks>
    public IReadOnlyList<PdfIssue> Issues => _issues;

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
        // Occlusion is known only after the later content ran: decide it now for the images painted so far; a reason
        // once found stays
        MarkOccludedImages();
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
        _paint.BeginContent(e);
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
                var own = scope.Stream is { } stream ? Resolve(stream.Dictionary.Get(PdfNames.Resources)) as PdfDictionary : null;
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
        _paint.EndContent(e);
        if (_resources.Count > 0)
        {
            _resources.Pop();
        }
    }

    /// <summary>
    ///     Mirrors the graphics state stack for the exactness of the clip.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void SaveState(in PdfStateEvent e) => _paint.SaveState(e);

    /// <summary>
    ///     Mirrors the graphics state stack for the exactness of the clip.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void RestoreState(in PdfStateEvent e) => _paint.RestoreState(e);

    /// <summary>
    ///     Notes whether a clip is an axis-aligned rectangle.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void Clip(in PdfClipEvent e) => _paint.Clip(e);

    /// <summary>
    ///     Records a painted path, which may cover an image painted before it.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void PaintPath(in PdfPathEvent e) => _paint.PaintPath(e);

    /// <summary>
    ///     Records a painted shading, which may cover an image painted before it.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void PaintShading(in PdfShadingEvent e) => _paint.PaintShading(e);

    /// <summary>
    ///     Lists a drawn image.
    /// </summary>
    /// <param name="e">The event.</param>
    public override void PaintImage(in PdfImageEvent e)
    {
        var resources = _resources.Count > 0 ? _resources.Peek() : _page.Resources;
        _images.Add(CreateImage(new ImageOrigin(e.Dictionary, e.Stream, e.EncodedData, resources, e.ResourceName, e.ObjectId), e));

        // The image's own paint is recorded first, so that only paint after it can cover it
        _paint.PaintImage(e);
        _imagePaintCount.Add(_paint.Count);
        _imageGeometry.Add(new ImageGeometry(
            PaintBox.From(e.Bounds),
            ExtractionVisibility.GetVisibleRegion(e.State, _page.CropBox),
            ExtractionVisibility.ComputeVisibleFraction(e.State, e.Bounds, _page.CropBox),
            PaintTracker.IsAxisAligned(e.Quad)));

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
    ///     Adds <see cref="PdfHiddenReasons.Occluded"/> to the drawn images that a later opaque paint covers entirely,
    ///     and takes the part that later opaque rectangles and images cover from their visible fraction.
    /// </summary>
    /// <remarks>
    ///     The visible fraction of an image that is an axis-aligned rectangle is the fraction of its bounds inside the
    ///     clip and the crop box (<see cref="ExtractionVisibility.ComputeVisibleFraction"/>) times the fraction of that
    ///     part that no later opaque paint covers (<see cref="PaintTracker.GetUncoveredFraction"/>), recomputed from the
    ///     recorded geometry each time the result is read. An image that is rotated or skewed is judged by its bounds:
    ///     it keeps its fraction unless a later cover contains its whole bounds, which gives 0 with the
    ///     <see cref="PdfHiddenReasons.Occluded"/> reason.
    /// </remarks>
    private void MarkOccludedImages()
    {
        if (_paint.Count == 0)
        {
            return;
        }

        for (var index = 0; index < _images.Count; index++)
        {
            var image = _images[index];
            if (image.Bounds is null || _imagePaintCount[index] >= _paint.Count)
            {
                continue;
            }

            var geometry = _imageGeometry[index];
            var covered = _paint.IsCoveredAfter(geometry.Box, _imagePaintCount[index]);
            if (covered && (image.HiddenReasons & PdfHiddenReasons.Occluded) == 0)
            {
                image.HiddenReasons |= PdfHiddenReasons.Occluded;
            }

            var uncovered = covered ? 0 : GetUncoveredFraction(geometry, _imagePaintCount[index]);
            image.VisibleFraction = geometry.Fraction * uncovered;
        }
    }

    /// <summary>
    ///     Computes the fraction of the visible part of an image that no later opaque paint covers.
    /// </summary>
    /// <param name="geometry">The image's geometry.</param>
    /// <param name="after">The number of paints recorded when the image was painted.</param>
    /// <returns>The uncovered fraction, 0 to 1; 1 for an image that is not an axis-aligned rectangle.</returns>
    private double GetUncoveredFraction(ImageGeometry geometry, int after) =>
        geometry.IsRectangle && geometry.Box.HasArea ? _paint.GetUncoveredFraction(geometry.Box.Intersect(geometry.Region), after) : 1;

    /// <summary>
    ///     Creates the page image for an image dictionary.
    /// </summary>
    /// <param name="origin">Where the image comes from.</param>
    /// <param name="drawn">The paint event, or null for an undrawn image.</param>
    /// <returns>The image.</returns>
    private PdfPageImage CreateImage(ImageOrigin origin, PdfImageEvent? drawn)
    {
        // Where the image is drawn and why a reader cannot see it: only a drawn image has either
        DrawnPart? part = null;
        if (drawn is { } paint)
        {
            var quad = paint.Quad;
            PdfDisplayRectangle? displayBounds = PdfDisplayRectangle.TryCreate(_display, quad, out var bounds) ? bounds : null;
            part = new DrawnPart(
                paint,
                quad.GetBounds(),
                displayBounds,
                ExtractionVisibility.Classify(
                    paint.State, paint.Bounds, paint.IsOptionalContentHidden, _page.CropBox, null, ExtractionVisibility.IsDegenerate(quad)),
                ExtractionVisibility.ComputeVisibleFraction(paint.State, paint.Bounds, _page.CropBox));
        }

        return _describer.CreateImage(origin, part);
    }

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
                Resolve(stream.Dictionary.Get(PdfNames.Subtype)) is not PdfName { Value: "Image" } ||
                _drawnStreams.Contains(stream) ||
                (objectId is { } id && _drawnIds.Contains(id)) ||
                !listed.Add(stream))
            {
                continue;
            }

            result.Add(CreateImage(new ImageOrigin(stream.Dictionary, stream, stream.EncodedData, resources, name, objectId), null));
        }
    }

    /// <summary>
    ///     Resolves a value, without throwing for damaged objects.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <returns>The resolved value, or null when it is absent, null, or unreadable.</returns>
    private PdfObject? Resolve(PdfObject? value) => _describer.Resolve(value);
}
