using System.Globalization;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     The reference implementation of the device color scan that <c>PdfADeviceColors</c> replaced: a device of the full
///     <see cref="PdfContentInterpreter"/> that records which device spaces the content of a document reaches. It is kept
///     as an oracle: the parity tests compare what the lean scan finds with what this finds, over every probe and sample.
/// </summary>
/// <remarks>
///     <para>
///         This is the logic of the interpreter-based scan as it was validated against veraPDF 1.30.4, without its message
///         text, and with the places recorded in a list per space. The scan of the pages, the queue, and the use
///         rules are unchanged; only what is not about which spaces are found (the issue text) and the limit handling
///         (every limit is the total of the budget) is reduced. It is slow, which is the reason it was replaced, and exact,
///         which is the reason it is kept.
///     </para>
///     <para>
///         Single use, not thread-safe.
///     </para>
/// </remarks>
internal sealed class DeviceColorsOracle : PdfContentDevice
{
    /// <summary>
    ///     The most content streams the oracle runs in addition to the pages.
    /// </summary>
    private const int MaxQueuedItems = 100_000;

    /// <summary>
    ///     The deepest nesting of color spaces that is followed.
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
    ///     Whether the profile has page rules (PDF/A-4).
    /// </summary>
    private readonly bool _usePageContext;

    /// <summary>
    ///     The content streams still to run.
    /// </summary>
    private readonly Queue<(PdfStream Stream, string Context, PdfDictionary? Resources)> _queue = new();

    /// <summary>
    ///     The streams and fonts that were queued, by reference.
    /// </summary>
    private readonly HashSet<object> _visited = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The places found for <c>DeviceRGB</c> and <c>DeviceCMYK</c>, without page numbers.
    /// </summary>
    private readonly HashSet<string>[] _places = [new(StringComparer.Ordinal), new(StringComparer.Ordinal)];

    /// <summary>
    ///     The color space signature of the output intent of the document.
    /// </summary>
    private string? _documentSpace;

    /// <summary>
    ///     The color space signature of the output intent of the current page, or null.
    /// </summary>
    private string? _pageSpace;

    /// <summary>
    ///     The signature the transparency blending space of the current page allows, or null.
    /// </summary>
    private string? _transparencySpace;

    /// <summary>
    ///     The resolver of the current page.
    /// </summary>
    private IPdfObjectResolver? _resolver;

    /// <summary>
    ///     What the stream that is being run is, for messages.
    /// </summary>
    private string _context = "the page content";

    /// <summary>
    ///     The resources a stream without its own takes when it is run on its own.
    /// </summary>
    private PdfDictionary? _inheritedResources;

    /// <summary>
    ///     Initializes a new instance of the <see cref="DeviceColorsOracle"/> class.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="usePageContext">Whether the page rules of PDF/A-4 apply.</param>
    public DeviceColorsOracle(PdfDocument document, bool usePageContext)
    {
        _document = document;
        _usePageContext = usePageContext;
    }

    /// <summary>
    ///     Gets a value indicating whether the oracle hit a limit that kept it from running everything.
    /// </summary>
    public bool IsIncomplete { get; private set; }

    /// <summary>
    ///     Gets the places where <c>DeviceRGB</c> was used, as <c>what in context</c>.
    /// </summary>
    public IReadOnlySet<string> Rgb => _places[0];

    /// <summary>
    ///     Gets the places where <c>DeviceCMYK</c> was used, as <c>what in context</c>.
    /// </summary>
    public IReadOnlySet<string> Cmyk => _places[1];

    /// <summary>
    ///     Runs the pages through the interpreter and records the uses of device spaces.
    /// </summary>
    public void Run()
    {
        _documentSpace = PdfADeviceColors.ReadOutputSpace(_document, _document.Catalog);
        if (_documentSpace is null && !_usePageContext)
        {
            return;
        }

        var budget = PdfADeviceColors.CreateDefaultBudget();
        var limits = budget.Limits;
        var interpreter = new PdfContentInterpreter(
            this,
            new PdfInterpreterOptions
            {
                InterpretType3Glyphs = false,
                SharedBudget = budget,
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
        var pages = _document.Pages;
        for (var index = 0; index < pages.Count; index++)
        {
            try
            {
                ScanPage(interpreter, pages[index]);
            }
            catch (PdfException exception) when (exception.Code.StartsWith("limit.", StringComparison.Ordinal))
            {
                IsIncomplete = true;
            }
            catch (PdfException)
            {
                // Content that cannot be read is skipped
            }
        }
    }

    /// <inheritdoc/>
    public override void ReportIssue(PdfContentIssue issue)
    {
        var isLimit = issue.Kind is PdfContentIssueKind.OperationLimitReached or PdfContentIssueKind.RecursionDepthExceeded ||
            (issue.Kind == PdfContentIssueKind.UnreadableContent &&
                (issue.LimitName is not null || issue.Code.StartsWith("limit.", StringComparison.Ordinal)));
        if (isLimit)
        {
            IsIncomplete = true;
        }
    }

    /// <inheritdoc/>
    public override void BeginContent(in PdfContentScopeEvent e)
    {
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
                Use(0, scope, "a flat color");
                break;
            case "k" or "K":
                Use(1, scope, "a flat color");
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
    ///     Resolves a value without throwing for a damaged object.
    /// </summary>
    /// <param name="resolver">The document.</param>
    /// <param name="value">The value, or null.</param>
    /// <returns>The resolved value; null when absent, null, or unreadable.</returns>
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
    private void ScanPage(PdfContentInterpreter interpreter, PdfPage page)
    {
        _resolver = page.Resolver;
        _pageSpace = _usePageContext ? PdfADeviceColors.ReadOutputSpace(_document, page.Dictionary) : null;
        _transparencySpace = _usePageContext ? PdfADeviceColors.ReadTransparencySpace(page) : null;
        if ((_pageSpace ?? _documentSpace) is null)
        {
            // No output intent applies to the page (PDF/A-4; the other levels returned in Run)
            return;
        }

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
            catch (PdfException exception) when (exception.Code.StartsWith("limit.", StringComparison.Ordinal))
            {
                IsIncomplete = true;
            }
            catch (PdfException)
            {
                // A stream that cannot be read is skipped
            }
        }
    }

    /// <summary>
    ///     Queues the appearance streams of the annotations of a page.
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
    /// <param name="context">What the stream is.</param>
    /// <param name="resources">The resources a stream without its own takes, or null.</param>
    private void Enqueue(PdfStream stream, string context, PdfDictionary? resources)
    {
        if (_visited.Contains(stream))
        {
            return;
        }

        if (_queue.Count >= MaxQueuedItems)
        {
            IsIncomplete = true;
            return;
        }

        _visited.Add(stream);
        _queue.Enqueue((stream, context, resources));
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
    /// <param name="what">What the use is.</param>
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
    /// <param name="colorSpace">The color space object, or null.</param>
    /// <param name="scope">The content that uses it.</param>
    /// <param name="what">What the use is.</param>
    private void UseColorSpace(PdfObject? colorSpace, PdfContentScope scope, string what)
    {
        var found = new bool[2];
        Collect(colorSpace, scope, 0, new HashSet<PdfObject>(ReferenceEqualityComparer.Instance), found);
        for (var space = 0; space < 2; space++)
        {
            if (found[space])
            {
                Use(space, scope, what);
            }
        }
    }

    /// <summary>
    ///     Collects the device spaces a color space is or contains.
    /// </summary>
    /// <param name="value">The color space object, or null.</param>
    /// <param name="scope">The content whose resources define names.</param>
    /// <param name="depth">The nesting depth.</param>
    /// <param name="open">The arrays being read.</param>
    /// <param name="found">Receives true for each device space reached.</param>
    private static void Collect(PdfObject? value, PdfContentScope scope, int depth, HashSet<PdfObject> open, bool[] found)
    {
        if (depth > MaxColorSpaceDepth || Resolve(scope.Resolver, value) is not { } resolved)
        {
            return;
        }

        switch (resolved)
        {
            case PdfName { Value: "DeviceRGB" or "RGB" }:
                found[0] = true;
                break;
            case PdfName { Value: "DeviceCMYK" or "CMYK" }:
                found[1] = true;
                break;
            case PdfName { Value: "DeviceGray" or "G" or "Pattern" }:
                break;
            case PdfName name:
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
    /// <param name="space">The device space: 0 for RGB, 1 for CMYK.</param>
    /// <param name="scope">The content that uses it.</param>
    /// <param name="what">What the use is.</param>
    private void Use(int space, PdfContentScope scope, string what)
    {
        if (IsAllowed(space, scope))
        {
            return;
        }

        var context = scope.Kind == PdfContentScopeKind.Form && scope.Parent is not null ? "a form XObject" : _context;
        _places[space].Add(string.Create(CultureInfo.InvariantCulture, $"{what} in {context}"));
    }

    /// <summary>
    ///     Determines whether a device space may be used by the content of a scope.
    /// </summary>
    /// <param name="space">The device space: 0 for RGB, 1 for CMYK.</param>
    /// <param name="scope">The content that uses it.</param>
    /// <returns><see langword="true"/> when the output intent, the blending space, or a default color space allows it.</returns>
    private bool IsAllowed(int space, PdfContentScope scope)
    {
        var signature = space == 0 ? RgbSignature : CmykSignature;
        var intent = _usePageContext ? _pageSpace ?? _documentSpace : _documentSpace;
        if (intent == signature || (_usePageContext && _transparencySpace == signature))
        {
            return true;
        }

        var resources = GetOwnResources(scope);
        var colorSpaces = resources is null ? null : Resolve(scope.Resolver, resources.Get("ColorSpace")) as PdfDictionary;
        return Resolve(scope.Resolver, colorSpaces?.Get(space == 0 ? "DefaultRGB" : "DefaultCMYK")) is PdfArray { Count: > 0 } array &&
            Resolve(scope.Resolver, array[0]) is PdfName { Value: "ICCBased" or "CalRGB" or "CalGray" or "Lab" };
    }

    /// <summary>
    ///     Gets the resources that belong to the content of a scope.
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
}
