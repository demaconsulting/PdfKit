using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Finds the device color spaces (<c>DeviceRGB</c> and <c>DeviceCMYK</c>) that content uses although the output intent
///     does not allow them; used by <see cref="PdfAChecker"/> for ISO 19005-1, 6.2.3.3 and ISO 19005-2 to 19005-4,
///     6.2.4.3.
/// </summary>
/// <remarks>
///     <para>
///         <b>The rule.</b> A device space may be used only when the <c>GTS_PDFA1</c> output intent has a color space of
///         the same kind (RGB or CMYK; ICC header bytes 16 to 19) or a device-independent <c>DefaultRGB</c> or
///         <c>DefaultCMYK</c> color space is in the resources of the content that uses it. <c>DeviceGray</c> is not
///         examined, as in veraPDF: it only needs that some output intent exists, and a missing one is reported by the
///         output intent check. A document without a usable output intent gets no issue from this scan, because the
///         output intent check already fails it.
///     </para>
///     <para>
///         <b>Use, not presence.</b> The scan runs the content through a <see cref="PdfContentInterpreter"/> (this class
///         is its device), so a space counts when content reaches it: a color operator (<c>rg RG k K cs CS</c>), a pattern
///         that <c>scn</c> or <c>SCN</c> selects (tiling cells run as content, shading patterns count their shading),
///         <c>sh</c>, an image that is drawn (including inline images), the color space of a transparency group that
///         starts, the glyph procedures of a Type 3 font that shows text, annotation appearance streams (all of them,
///         whatever the state), and the group of a soft mask in a graphics state that is set. A color space is examined
///         through <c>Indexed</c> bases and <c>Separation</c> and <c>DeviceN</c> alternates; <c>ICCBased</c> alternates and
///         the base of an uncolored pattern are not examined, as veraPDF does not. A resource that nothing reaches is not
///         reported.
///     </para>
///     <para>
///         <b>Where it differs.</b> A <c>Default</c> space counts only in the resources of the content that uses the
///         color (a form, cell, or appearance stream without its own <c>/Resources</c> has none, and a default must be
///         an ICC-based or calibrated space), as veraPDF reads it. PDF/A-4 also lets the output intent of the page replace
///         the one of the document and lets an ICC-based or calibrated blending space of the page allow the device space of
///         the same kind. Soft-mask groups are reported although veraPDF does not (see <see cref="ReportSoftMaskGroups"/>).
///     </para>
///     <para>
///         <b>Limits.</b> One issue per device space and document, naming the first places found. The scan shares one
///         <see cref="PdfInterpreterBudget"/> (by default 20 million operations and 32 million parsed value units over the
///         document, and over its attachments when <see cref="PdfAChecker"/> passes the budget of the call); the limits of
///         one run are set to the totals of the budget, so that the budget is the effective limit. It never throws for
///         damaged content. Content that a limit keeps the scan from reaching (a spent budget, forms nested too deeply,
///         more than 100,000 queued content streams) is never passed silently: the scan adds one more
///         <see cref="PdfAIssueKind.DeviceColorSpace"/> issue that says the device colors could not be checked
///         completely. Single use, not thread-safe.
///     </para>
/// </remarks>
internal sealed class PdfADeviceColors : PdfContentDevice
{
    /// <summary>
    ///     A value indicating whether the content and the color space of a soft-mask group are scanned: ISO 19005 applies the
    ///     rule to all content, but veraPDF 1.30 does not look into soft-mask groups, so this is stricter than veraPDF. Set
    ///     to false to agree with veraPDF; no other code depends on it.
    /// </summary>
    internal const bool ReportSoftMaskGroups = true;

    /// <summary>
    ///     The most content streams (pattern cells, soft-mask groups, glyph procedures, appearance streams) the scan runs
    ///     in addition to the pages.
    /// </summary>
    internal const int DefaultMaxQueuedItems = 100_000;

    /// <summary>
    ///     The most places a message lists; the others are counted.
    /// </summary>
    private const int MaxListedPlaces = 4;

    /// <summary>
    ///     The most distinct places the scan remembers for one space, which bounds its memory.
    /// </summary>
    private const int MaxRememberedPlaces = 10_000;

    /// <summary>
    ///     The deepest nesting of color spaces that is followed (a base or an alternate inside another space).
    /// </summary>
    private const int MaxColorSpaceDepth = 8;

    /// <summary>
    ///     The signature of an RGB ICC profile.
    /// </summary>
    private const string RgbSignature = "RGB ";

    /// <summary>
    ///     The signature of a CMYK ICC profile.
    /// </summary>
    private const string CmykSignature = "CMYK";

    /// <summary>
    ///     The document.
    /// </summary>
    private readonly PdfDocument _document;

    /// <summary>
    ///     The profile of the level that is checked.
    /// </summary>
    private readonly PdfAProfile _profile;

    /// <summary>
    ///     Receives the problems.
    /// </summary>
    private readonly List<PdfAIssue> _issues;

    /// <summary>
    ///     The limits shared by every run of the scan.
    /// </summary>
    private readonly PdfInterpreterBudget _budget;

    /// <summary>
    ///     The most content streams that wait to be run at once.
    /// </summary>
    private readonly int _maxQueuedItems;

    /// <summary>
    ///     What kept the scan from reaching all the content (the first limit that was hit), or null when nothing did.
    /// </summary>
    private string? _incompleteReason;

    /// <summary>
    ///     The number of the page that was scanned when the first limit was hit.
    /// </summary>
    private int _incompletePage;

    /// <summary>
    ///     The content streams still to run.
    /// </summary>
    private readonly Queue<Work> _queue = new();

    /// <summary>
    ///     The streams and fonts that were queued or run, compared by reference, so that content that refers to itself, and
    ///     a pattern that is set many times, is scanned once.
    /// </summary>
    private readonly HashSet<object> _visited = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     What was found for <c>DeviceRGB</c> (index 0) and <c>DeviceCMYK</c> (index 1).
    /// </summary>
    private readonly Finding[] _findings = [new(), new()];

    /// <summary>
    ///     The color space signature of the output intent of the document.
    /// </summary>
    private string? _documentSpace;

    /// <summary>
    ///     The color space signature of the output intent of the current page, or null (PDF/A-4 only).
    /// </summary>
    private string? _pageSpace;

    /// <summary>
    ///     The signature the transparency blending space of the current page allows, or null (PDF/A-4 only).
    /// </summary>
    private string? _transparencySpace;

    /// <summary>
    ///     The number of the current page, from 1.
    /// </summary>
    private int _pageNumber;

    /// <summary>
    ///     The resolver of the current page.
    /// </summary>
    private IPdfObjectResolver? _resolver;

    /// <summary>
    ///     What the stream that is being run is, for messages.
    /// </summary>
    private string _context = "the page content";

    /// <summary>
    ///     The resources a stream without <c>/Resources</c> of its own takes when it is run on its own (the font resources
    ///     of a glyph procedure), or null.
    /// </summary>
    private PdfDictionary? _inheritedResources;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfADeviceColors"/> class.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="profile">The profile of the level that is checked.</param>
    /// <param name="issues">Receives the problems.</param>
    /// <param name="budget">The limits shared by every run of the scan (and by the scans of the attachments of a call of the checker), or null for a new budget with the default limits (see <see cref="CreateDefaultBudget"/>).</param>
    /// <param name="maxQueuedItems">The most content streams that wait to be run at once; the default is 100,000. A test lowers it to reach the limit with a small document.</param>
    internal PdfADeviceColors(
        PdfDocument document,
        PdfAProfile profile,
        List<PdfAIssue> issues,
        PdfInterpreterBudget? budget = null,
        int maxQueuedItems = DefaultMaxQueuedItems)
    {
        _document = document;
        _profile = profile;
        _issues = issues;
        _budget = budget ?? CreateDefaultBudget();
        _maxQueuedItems = maxQueuedItems;
    }

    /// <summary>
    ///     Creates a budget with the default limits of a scan: 20 million operations, 32 million parsed value units, 256
    ///     MiB of decoded content, 128 MiB of font data, 2 million glyphs, 500,000 images and shadings, and 20 million path
    ///     segments.
    /// </summary>
    /// <returns>A new budget with nothing used.</returns>
    internal static PdfInterpreterBudget CreateDefaultBudget() => new(
        maxContentBytes: 256L * 1024 * 1024,
        maxContentValues: 32L * 1024 * 1024,
        maxFontBytes: 128L * 1024 * 1024,
        maxOperations: 20_000_000,
        maxGlyphs: 2_000_000,
        maxImages: 500_000,
        maxShadings: 500_000,
        maxPathSegments: 20_000_000);

    /// <summary>
    ///     Scans the pages of the document and adds the problems found to the issue list.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal void Run()
    {
        _documentSpace = ReadOutputSpace(_document, _document.Catalog);
        if (_documentSpace is null)
        {
            // No usable output intent: the output intent check fails the document already
            return;
        }

        IReadOnlyList<PdfPage> pages;
        try
        {
            pages = _document.Pages;
        }
        catch (PdfException)
        {
            // A page tree that cannot be read is reported elsewhere; there is nothing to scan
            return;
        }

        var limits = _budget.Limits;
        var interpreter = new PdfContentInterpreter(
            this,
            new PdfInterpreterOptions
            {
                InterpretType3Glyphs = false,
                SharedBudget = _budget,

                // The limits of one run are the totals of the budget, so that the budget is the effective limit and the
                // smaller defaults of a single run do not cut a large page short
                MaxContentBytes = limits.ContentBytes,
                MaxContentValues = limits.ContentValues,
                MaxFontBytes = limits.FontBytes,
                MaxOperations = limits.Operations,
                MaxGlyphs = limits.Glyphs,
                MaxImages = limits.Images,
                MaxShadings = limits.Shadings,
                MaxPathSegments = limits.PathSegments,
            },
            new PdfInterpreterCache());
        for (var index = 0; index < pages.Count; index++)
        {
            try
            {
                ScanPage(interpreter, pages[index], index + 1);
            }
            catch (PdfException exception)
            {
                // Content that cannot be read is skipped; what was found before it stays found, but a limit is reported
                if (exception.Code.StartsWith("limit.", StringComparison.Ordinal))
                {
                    NoteIncomplete(exception.Code);
                }
            }
        }

        Report();
        ReportIncomplete();
    }

    /// <inheritdoc/>
    public override void ReportIssue(PdfContentIssue issue)
    {
        // A limit that stops a run or skips content means that content was not scanned; damage that is tolerated does not
        var isLimit = issue.Kind is PdfContentIssueKind.OperationLimitReached or PdfContentIssueKind.RecursionDepthExceeded ||
            (issue.Kind == PdfContentIssueKind.UnreadableContent &&
                (issue.LimitName is not null || issue.Code.StartsWith("limit.", StringComparison.Ordinal)));
        if (isLimit)
        {
            NoteIncomplete(issue.LimitName ?? issue.Code);
        }
    }

    /// <inheritdoc/>
    public override void BeginContent(in PdfContentScopeEvent e)
    {
        // The color space of a transparency group is a use of the space, whatever the group draws
        if (e.Scope.IsTransparencyGroup && e.Scope.RawGroupColorSpace is { } space)
        {
            UseColorSpace(space, e.Scope, "the color space of a transparency group");
        }
    }

    /// <inheritdoc/>
    public override void AfterOperation(in PdfOperationEvent e)
    {
        if (!e.IsExecuted)
        {
            return;
        }

        var scope = e.Location.Scope;
        switch (e.Operation.Operator)
        {
            case "rg" or "RG":
                Use(DeviceSpace.Rgb, scope, "a flat color");
                break;
            case "k" or "K":
                Use(DeviceSpace.Cmyk, scope, "a flat color");
                break;
            case "cs":
                UseColorSpace(e.State.FillColor.RawColorSpace, scope, "a color space");
                break;
            case "CS":
                UseColorSpace(e.State.StrokeColor.RawColorSpace, scope, "a color space");
                break;
            case "sc" or "scn":
                UsePattern(e.State.FillColor, scope);
                break;
            case "SC" or "SCN":
                UsePattern(e.State.StrokeColor, scope);
                break;
            case "gs":
                if (ReportSoftMaskGroups && e.State.SoftMask?.Group is { } group)
                {
                    Enqueue(group, "a soft mask group", null);
                }

                break;
            default:
                break;
        }
    }

    /// <inheritdoc/>
    public override void PaintShading(in PdfShadingEvent e) =>
        UseShading(e.Shading, e.Location.Scope, "a shading");

    /// <inheritdoc/>
    public override void PaintImage(in PdfImageEvent e)
    {
        if (!e.IsImageMask)
        {
            UseColorSpace(e.Dictionary.Get("ColorSpace"), e.Location.Scope, "an image");
        }
    }

    /// <inheritdoc/>
    public override void ShowGlyph(in PdfGlyphEvent e)
    {
        // veraPDF examines every glyph procedure of a Type 3 font that shows text, not only the glyphs that are shown
        if (e.Font.Kind != PdfDocumentFontKind.Type3 || !_visited.Add(e.Font.Dictionary))
        {
            return;
        }

        var resolver = _resolver;
        if (resolver is null || Resolve(resolver, e.Font.Dictionary.Get("CharProcs")) is not PdfDictionary procedures)
        {
            return;
        }

        var resources = Resolve(resolver, e.Font.Dictionary.Get("Resources")) as PdfDictionary;
        foreach (var key in procedures.Keys)
        {
            if (Resolve(resolver, procedures.Get(key)) is PdfStream procedure)
            {
                Enqueue(procedure, "a Type 3 glyph procedure", resources);
            }
        }
    }

    /// <summary>
    ///     Reads the color space signature of the first <c>GTS_PDFA1</c> output intent of a dictionary that has a readable
    ///     profile.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="holder">The catalog or a page.</param>
    /// <returns><c>RGB </c>, <c>CMYK</c>, or <c>GRAY</c> (ICC header bytes 16 to 19); null when there is none.</returns>
    private static string? ReadOutputSpace(PdfDocument document, PdfDictionary holder)
    {
        try
        {
            if (document.Resolve(holder.Get("OutputIntents")) is not PdfArray intents)
            {
                return null;
            }

            foreach (var item in intents)
            {
                if (document.Resolve(item) is not PdfDictionary intent ||
                    document.Resolve(intent.Get("S")) is not PdfName { Value: "GTS_PDFA1" } ||
                    document.Resolve(intent.Get("DestOutputProfile")) is not PdfStream profile)
                {
                    continue;
                }

                var data = profile.GetDecodedData(document);
                if (data.Length < 20)
                {
                    continue;
                }

                var signature = Encoding.ASCII.GetString(data, 16, 4);
                if (signature is RgbSignature or CmykSignature or "GRAY")
                {
                    return signature;
                }
            }
        }
        catch (PdfException)
        {
            // A profile that cannot be decoded gives no color space; the output intent check reports it
        }

        return null;
    }

    /// <summary>
    ///     Reads the signature that the transparency blending space of a page allows (PDF/A-4): an ICC-based space with 3 or
    ///     4 components or a <c>CalRGB</c> space in the <c>/CS</c> of the page group.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns><c>RGB </c> or <c>CMYK</c>; null when the page has no such blending space.</returns>
    private static string? ReadTransparencySpace(PdfPage page)
    {
        var resolver = page.Resolver;
        if (Resolve(resolver, page.Dictionary.Get("Group")) is not PdfDictionary group ||
            Resolve(resolver, group.Get("CS")) is not PdfArray { Count: > 0 } space ||
            Resolve(resolver, space[0]) is not PdfName family)
        {
            return null;
        }

        switch (family.Value)
        {
            case "CalRGB":
                return RgbSignature;
            case "ICCBased" when space.Count > 1 && Resolve(resolver, space[1]) is PdfStream profile:
                return Resolve(resolver, profile.Dictionary.Get("N")) is PdfInteger { Value: var count }
                    ? count switch { 3 => RgbSignature, 4 => CmykSignature, _ => null }
                    : null;
            default:
                return null;
        }
    }

    /// <summary>
    ///     Resolves a value, without throwing for a damaged object.
    /// </summary>
    /// <param name="resolver">The document.</param>
    /// <param name="value">The value, or null.</param>
    /// <returns>The resolved value; null when it is absent, null, or cannot be read.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static PdfObject? Resolve(IPdfObjectResolver resolver, PdfObject? value)
    {
        if (value is null)
        {
            return null;
        }

        try
        {
            var resolved = resolver.Resolve(value);
            return resolved is PdfNull ? null : resolved;
        }
        catch (PdfException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Scans one page: its content, its appearance streams, and every stream the content queued.
    /// </summary>
    /// <param name="interpreter">The interpreter.</param>
    /// <param name="page">The page.</param>
    /// <param name="number">The number of the page, from 1.</param>
    private void ScanPage(PdfContentInterpreter interpreter, PdfPage page, int number)
    {
        _pageNumber = number;
        _resolver = page.Resolver;
        _pageSpace = _profile.DeviceColorsUsePageContext ? ReadOutputSpace(_document, page.Dictionary) : null;
        _transparencySpace = _profile.DeviceColorsUsePageContext ? ReadTransparencySpace(page) : null;
        _context = "the page content";
        _inheritedResources = null;
        interpreter.Run(page);

        EnqueueAppearances(page);
        while (_queue.TryDequeue(out var work))
        {
            _context = work.Context;
            _inheritedResources = work.Resources;
            try
            {
                interpreter.RunForm(work.Stream, page.Resolver, null, work.Resources);
            }
            catch (PdfException exception)
            {
                // A stream that cannot be read is skipped, but a limit is reported
                if (exception.Code.StartsWith("limit.", StringComparison.Ordinal))
                {
                    NoteIncomplete(exception.Code);
                }
            }
        }
    }

    /// <summary>
    ///     Queues the appearance streams of the annotations of a page: every stream of <c>/N</c>, <c>/R</c>, and <c>/D</c>,
    ///     and every state of an appearance with states, as veraPDF examines them.
    /// </summary>
    /// <param name="page">The page.</param>
    private void EnqueueAppearances(PdfPage page)
    {
        var resolver = page.Resolver;
        if (Resolve(resolver, page.Dictionary.Get("Annots")) is not PdfArray annotations)
        {
            return;
        }

        foreach (var item in annotations)
        {
            if (Resolve(resolver, item) is not PdfDictionary annotation ||
                Resolve(resolver, annotation.Get("AP")) is not PdfDictionary appearance)
            {
                continue;
            }

            foreach (var key in new[] { "N", "R", "D" })
            {
                switch (Resolve(resolver, appearance.Get(key)))
                {
                    case PdfStream stream:
                        Enqueue(stream, "an annotation appearance", null);
                        break;
                    case PdfDictionary states:
                        foreach (var state in states.Keys)
                        {
                            if (Resolve(resolver, states.Get(state)) is PdfStream stateStream)
                            {
                                Enqueue(stateStream, "an annotation appearance", null);
                            }
                        }

                        break;
                    default:
                        break;
                }
            }
        }
    }

    /// <summary>
    ///     Queues a content stream to be run after the content that reached it, once.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <param name="context">What the stream is, for messages.</param>
    /// <param name="resources">The resources a stream without its own takes, or null.</param>
    private void Enqueue(PdfStream stream, string context, PdfDictionary? resources)
    {
        if (_visited.Contains(stream))
        {
            return;
        }

        if (_queue.Count >= _maxQueuedItems)
        {
            // The stream is not scanned, which must not pass silently
            NoteIncomplete($"more than {_maxQueuedItems.ToString(CultureInfo.InvariantCulture)} content streams waiting to be scanned");
            return;
        }

        _visited.Add(stream);
        _queue.Enqueue(new Work(stream, context, resources));
    }

    /// <summary>
    ///     Remembers that a limit kept the scan from reaching some content; the first one is reported.
    /// </summary>
    /// <param name="reason">What limit was reached, for the message.</param>
    private void NoteIncomplete(string reason)
    {
        if (_incompleteReason is null)
        {
            _incompleteReason = reason;
            _incompletePage = _pageNumber;
        }
    }

    /// <summary>
    ///     Records the use of the pattern a color names, if any.
    /// </summary>
    /// <param name="color">The color that an operator set.</param>
    /// <param name="scope">The content that set it.</param>
    private void UsePattern(PdfColorState color, PdfContentScope scope)
    {
        switch (color.Pattern)
        {
            case PdfStream cell:
                Enqueue(cell, "a tiling pattern cell", null);
                break;
            case PdfDictionary pattern:
                UseShading(Resolve(scope.Resolver, pattern.Get("Shading")), scope, "a shading pattern");
                break;
            default:
                break;
        }
    }

    /// <summary>
    ///     Records the use of the color space of a shading.
    /// </summary>
    /// <param name="shading">The shading dictionary or stream, or null.</param>
    /// <param name="scope">The content that uses it.</param>
    /// <param name="what">What the use is, for messages.</param>
    private void UseShading(PdfObject? shading, PdfContentScope scope, string what)
    {
        var dictionary = Resolve(scope.Resolver, shading) switch
        {
            PdfStream stream => stream.Dictionary,
            PdfDictionary plain => plain,
            _ => null,
        };
        if (dictionary is not null)
        {
            UseColorSpace(dictionary.Get("ColorSpace"), scope, what);
        }
    }

    /// <summary>
    ///     Records the use of the device spaces a color space reaches.
    /// </summary>
    /// <param name="colorSpace">The color space object (a name or an array), or null.</param>
    /// <param name="scope">The content that uses it.</param>
    /// <param name="what">What the use is, for messages.</param>
    private void UseColorSpace(PdfObject? colorSpace, PdfContentScope scope, string what)
    {
        var found = new bool[2];
        Collect(colorSpace, scope, 0, new HashSet<PdfObject>(ReferenceEqualityComparer.Instance), found);
        if (found[(int)DeviceSpace.Rgb])
        {
            Use(DeviceSpace.Rgb, scope, what);
        }

        if (found[(int)DeviceSpace.Cmyk])
        {
            Use(DeviceSpace.Cmyk, scope, what);
        }
    }

    /// <summary>
    ///     Collects the device spaces a color space is or contains: the space itself, the base of an indexed space, and the
    ///     alternate of a separation or DeviceN space. A name that the resources define is followed.
    /// </summary>
    /// <param name="value">The color space object, possibly a reference, or null.</param>
    /// <param name="scope">The content whose resources define names.</param>
    /// <param name="depth">The nesting depth.</param>
    /// <param name="open">The arrays being read, which detects a space that contains itself.</param>
    /// <param name="found">Receives true for each device space reached, by <see cref="DeviceSpace"/>.</param>
    private void Collect(PdfObject? value, PdfContentScope scope, int depth, HashSet<PdfObject> open, bool[] found)
    {
        if (depth > MaxColorSpaceDepth || Resolve(scope.Resolver, value) is not { } resolved)
        {
            return;
        }

        switch (resolved)
        {
            case PdfName { Value: "DeviceRGB" or "RGB" }:
                found[(int)DeviceSpace.Rgb] = true;
                break;
            case PdfName { Value: "DeviceCMYK" or "CMYK" }:
                found[(int)DeviceSpace.Cmyk] = true;
                break;
            case PdfName { Value: "DeviceGray" or "G" or "Pattern" }:
                break;
            case PdfName name:
                // A name of the resources (an inline image or a color operator names its space this way)
                if (scope.GetResource("ColorSpace", name) is { } defined && !ReferenceEquals(defined, resolved))
                {
                    Collect(defined, scope, depth + 1, open, found);
                }

                break;
            case PdfArray { Count: > 0 } array when open.Add(array):
                var family = Resolve(scope.Resolver, array[0]) is PdfName { Value: var familyName } ? familyName : string.Empty;
                if (family is "Indexed" or "I" && array.Count > 1)
                {
                    Collect(array[1], scope, depth + 1, open, found);
                }
                else if (family is "Separation" or "DeviceN" && array.Count > 2)
                {
                    Collect(array[2], scope, depth + 1, open, found);
                }

                open.Remove(array);
                break;
            default:
                break;
        }
    }

    /// <summary>
    ///     Records the use of a device space, unless the output intent, the page, or a default color space allows it.
    /// </summary>
    /// <param name="space">The device space.</param>
    /// <param name="scope">The content that uses it.</param>
    /// <param name="what">What the use is, for messages.</param>
    private void Use(DeviceSpace space, PdfContentScope scope, string what)
    {
        if (IsAllowed(space, scope))
        {
            return;
        }

        var finding = _findings[(int)space];
        var context = scope.Kind == PdfContentScopeKind.Form && scope.Parent is not null ? "a form XObject" : _context;
        var place = $"{what} in {context} (page {_pageNumber.ToString(CultureInfo.InvariantCulture)})";
        if (finding.Seen.Count >= MaxRememberedPlaces || !finding.Seen.Add(place))
        {
            return;
        }

        if (finding.Listed.Count < MaxListedPlaces)
        {
            finding.Listed.Add(place);
        }
        else
        {
            finding.Unlisted++;
        }
    }

    /// <summary>
    ///     Determines whether a device space may be used by the content of a scope.
    /// </summary>
    /// <param name="space">The device space.</param>
    /// <param name="scope">The content that uses it.</param>
    /// <returns><see langword="true"/> when the output intent (of the page in PDF/A-4), the blending space (PDF/A-4), or a default color space allows it.</returns>
    private bool IsAllowed(DeviceSpace space, PdfContentScope scope)
    {
        var signature = space == DeviceSpace.Rgb ? RgbSignature : CmykSignature;
        var intent = _profile.DeviceColorsUsePageContext ? _pageSpace ?? _documentSpace : _documentSpace;
        if (intent == signature || (_profile.DeviceColorsUsePageContext && _transparencySpace == signature))
        {
            return true;
        }

        // A default color space has to be device independent and in the resources of the content that uses the color
        var resources = GetOwnResources(scope);
        var colorSpaces = resources is null ? null : Resolve(scope.Resolver, resources.Get("ColorSpace")) as PdfDictionary;
        return Resolve(scope.Resolver, colorSpaces?.Get(space == DeviceSpace.Rgb ? "DefaultRGB" : "DefaultCMYK")) is PdfArray { Count: > 0 } array &&
            Resolve(scope.Resolver, array[0]) is PdfName { Value: "ICCBased" or "CalRGB" or "CalGray" or "Lab" };
    }

    /// <summary>
    ///     Gets the resources that belong to the content of a scope: the page's, or the stream's own <c>/Resources</c> (a
    ///     stream without them does not take those of the content that draws it, which is how veraPDF reads the default
    ///     color spaces).
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <returns>The resources, or null.</returns>
    private PdfDictionary? GetOwnResources(PdfContentScope scope)
    {
        if (scope.Kind is PdfContentScopeKind.Page or PdfContentScopeKind.Operations)
        {
            return scope.Resources;
        }

        if (scope.Stream is { } stream && Resolve(scope.Resolver, stream.Dictionary.Get("Resources")) is PdfDictionary own)
        {
            return own;
        }

        return scope.Parent is null ? _inheritedResources : null;
    }

    /// <summary>
    ///     Adds one issue for each device space that was found.
    /// </summary>
    private void Report()
    {
        for (var index = 0; index < _findings.Length; index++)
        {
            var finding = _findings[index];
            if (finding.Listed.Count == 0)
            {
                continue;
            }

            var space = (DeviceSpace)index;
            var name = space == DeviceSpace.Rgb ? "DeviceRGB" : "DeviceCMYK";
            var kind = space == DeviceSpace.Rgb ? "RGB" : "CMYK";
            var places = string.Join(", ", finding.Listed);
            if (finding.Unlisted > 0)
            {
                places += $", and {finding.Unlisted.ToString(CultureInfo.InvariantCulture)} more";
            }

            var intent = _documentSpace switch { RgbSignature => "an RGB", CmykSignature => "a CMYK", _ => "a gray" };
            var allowance = _profile.DeviceColorsUsePageContext
                ? $"a {kind} output intent (of the page, or of the document when the page has none), a {kind} transparency blending space of the page, or a Default{kind} color space in the resources of the content"
                : $"a {kind} output intent or a Default{kind} color space in the resources of the content";
            _issues.Add(new PdfAIssue(
                PdfAIssueKind.DeviceColorSpace,
                $"The document uses {name} ({places}), but its output intent has {intent} color space; {_profile.PartName} allows {name} only with {allowance} ({_profile.DeviceColorClause})."));
        }
    }

    /// <summary>
    ///     Adds one issue when a limit kept the scan from reaching all the content, because content that was not scanned
    ///     may use a device space the output intent does not allow.
    /// </summary>
    private void ReportIncomplete()
    {
        if (_incompleteReason is null)
        {
            return;
        }

        _issues.Add(new PdfAIssue(
            PdfAIssueKind.DeviceColorSpace,
            $"The device colors of the document could not be checked completely, because a limit was reached ({_incompleteReason}; page {_incompletePage.ToString(CultureInfo.InvariantCulture)}); content that was not scanned may use a device color space that the output intent does not allow, so the document is not reported as clean ({_profile.DeviceColorClause})."));
    }

    /// <summary>
    ///     The device color spaces the rule examines; the value is the index into <see cref="_findings"/>.
    /// </summary>
    private enum DeviceSpace
    {
        /// <summary><c>DeviceRGB</c>.</summary>
        Rgb = 0,

        /// <summary><c>DeviceCMYK</c>.</summary>
        Cmyk = 1,
    }

    /// <summary>
    ///     A content stream that is run after the content that reached it.
    /// </summary>
    /// <param name="Stream">The stream.</param>
    /// <param name="Context">What the stream is, for messages.</param>
    /// <param name="Resources">The resources a stream without its own takes, or null.</param>
    private readonly record struct Work(PdfStream Stream, string Context, PdfDictionary? Resources);

    /// <summary>
    ///     The places where one device space was used.
    /// </summary>
    private sealed class Finding
    {
        /// <summary>
        ///     Gets the first places found, in the order of discovery.
        /// </summary>
        public List<string> Listed { get; } = [];

        /// <summary>
        ///     Gets the places remembered, so that a place counts once.
        /// </summary>
        public HashSet<string> Seen { get; } = new(StringComparer.Ordinal);

        /// <summary>
        ///     Gets or sets the number of places found beyond those listed.
        /// </summary>
        public int Unlisted { get; set; }
    }
}
