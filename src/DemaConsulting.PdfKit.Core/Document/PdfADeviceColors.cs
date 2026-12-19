using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Filters;
using DemaConsulting.PdfKit.Interpretation;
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
///         output intent check already fails it; in PDF/A-4 this holds for each page: a page without an output intent of
///         its own or of the document is not scanned, and a page with one is scanned even when the catalog has none (veraPDF
///         uses the intent of the page as it is).
///     </para>
///     <para>
///         <b>Use, not presence.</b> The scan reads the content with the lean scan mode of <see cref="PdfContentParser"/>
///         (no interpreter: it builds no operands, operations, glyphs, or graphics state) and keeps only the names the
///         operators use, so a space counts when content reaches it: a color operator (<c>rg RG k K cs CS</c>), a pattern
///         that <c>scn</c> or <c>SCN</c> selects (tiling cells are scanned as content, shading patterns count their
///         shading), <c>sh</c>, an image that is drawn (including inline images), the color space of a transparency group
///         that starts, the glyph procedures of a Type 3 font that shows text, annotation appearance streams (all of them,
///         whatever the state). The only graphics state that is followed is the current Type 3 font, which <c>q</c> and
///         <c>Q</c> save and restore, and which a form that is drawn inherits. A color space is examined
///         through <c>Indexed</c> bases and <c>Separation</c> and <c>DeviceN</c> alternates; <c>ICCBased</c> alternates and
///         the base of an uncolored pattern are not examined, as veraPDF does not. A resource that nothing reaches is not
///         reported.
///     </para>
///     <para>
///         <b>Where it differs.</b> A <c>Default</c> space counts only in the resources of the content that uses the
///         color (a form, cell, or appearance stream without its own <c>/Resources</c> has none, and a default must be
///         an ICC-based or calibrated space; like veraPDF 1.30, the scan does not verify that the default has the
///         component count of the device space it replaces, which ISO 32000-1, 8.6.5.6 requires and the author has to
///         make sure of), as veraPDF reads it. PDF/A-4 also lets the output intent of the page replace
///         the one of the document and lets an ICC-based or calibrated blending space of the page allow the device space of
///         the same kind. The group of a soft mask is not scanned, as in veraPDF 1.30: ISO 19005 applies the rule to it, so a
///         strict reading would report a device color there, which is a documented limit of the check.
///     </para>
///     <para>
///         <b>Limits.</b> One issue per device space and document, naming the first places found. The streams to scan
///         (forms, pattern cells, glyph procedures, appearance streams) wait in a queue and are scanned one after another,
///         not nested, so no depth limit applies; a stream is scanned once for the resources it takes names from (and, in
///         PDF/A-4, for the page rules that apply to it), however often it is drawn. The scan shares one
///         <see cref="PdfInterpreterBudget"/> (by default 20 million operations, 32 million parsed value units, and 256 MiB
///         of decoded content over the document, and over its attachments when <see cref="PdfAChecker"/> passes the
///         budget of the call); it charges the decoded content bytes, the parsed values, and one operation for each
///         operator. It never throws for damaged content. Content that a limit keeps the scan from reaching (a spent
///         budget, more than 100,000 queued content streams) is never passed silently: the scan adds one more
///         <see cref="PdfAIssueKind.DeviceColorSpace"/> issue that says the device colors could not be checked
///         completely. Single use, not thread-safe.
///     </para>
/// </remarks>
internal sealed class PdfADeviceColors
{
    /// <summary>
    ///     The most content streams (pattern cells, glyph procedures, appearance streams, forms) that wait to be
    ///     scanned at once.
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
    ///     The deepest nesting of saved graphics states that the scan follows for the current font, the limit of the
    ///     interpreter; deeper saves are counted and matched by restores but not stored.
    /// </summary>
    private const int MaxStateDepth = 256;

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
    ///     The limits shared by every scan of the call.
    /// </summary>
    private readonly PdfInterpreterBudget _budget;

    /// <summary>
    ///     The most content streams that wait to be scanned at once.
    /// </summary>
    private readonly int _maxQueuedItems;

    /// <summary>
    ///     The content streams still to scan.
    /// </summary>
    private readonly Queue<Work> _queue = new();

    /// <summary>
    ///     The streams and fonts that were queued or scanned, with what makes a second scan give another result, so that
    ///     content that refers to itself, and a form or pattern that is used many times, is scanned once.
    /// </summary>
    private readonly HashSet<VisitKey> _visited = [];

    /// <summary>
    ///     The numbers of the page rules (PDF/A-4) the scan has met, so that a stream is scanned again where another rule
    ///     applies.
    /// </summary>
    private readonly Dictionary<(string?, string?), int> _contexts = [];

    /// <summary>
    ///     What was found for <c>DeviceRGB</c> (index 0) and <c>DeviceCMYK</c> (index 1).
    /// </summary>
    private readonly Finding[] _findings = [new(), new()];

    /// <summary>
    ///     What kept the scan from reaching all the content (the first limit that was hit), or null when nothing did.
    /// </summary>
    private string? _incompleteReason;

    /// <summary>
    ///     The number of the page that was scanned when the first limit was hit.
    /// </summary>
    private int _incompletePage;

    /// <summary>
    ///     The budget the decoded content bytes are charged to.
    /// </summary>
    private FilterPipeline.DecodeBudget? _decode;

    /// <summary>
    ///     A value indicating whether the operation budget is spent, which ends all scanning of content.
    /// </summary>
    private bool _stopped;

    /// <summary>
    ///     The Type 3 font that was current at each saved graphics state of the stream that is scanned.
    /// </summary>
    private PdfDictionary?[]? _savedFonts;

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
    ///     The number of the page rules that apply to the current page; 0 unless the profile has page rules.
    /// </summary>
    private int _contextId;

    /// <summary>
    ///     The number of the current page, from 1.
    /// </summary>
    private int _pageNumber;

    /// <summary>
    ///     The resolver of the current page.
    /// </summary>
    private IPdfObjectResolver _resolver;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfADeviceColors"/> class.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="profile">The profile of the level that is checked.</param>
    /// <param name="issues">Receives the problems.</param>
    /// <param name="budget">The limits shared by every scan of the call (and by the scans of the attachments of a call of the checker), or null for a new budget with the default limits (see <see cref="CreateDefaultBudget"/>).</param>
    /// <param name="maxQueuedItems">The most content streams that wait to be scanned at once; the default is 100,000. A test lowers it to reach the limit with a small document.</param>
    internal PdfADeviceColors(
        PdfDocument document,
        PdfAProfile profile,
        List<PdfAIssue> issues,
        PdfInterpreterBudget? budget = null,
        int maxQueuedItems = DefaultMaxQueuedItems)
    {
        _document = document;
        _resolver = document;
        _profile = profile;
        _issues = issues;
        _budget = budget ?? CreateDefaultBudget();
        _maxQueuedItems = maxQueuedItems;
    }

    /// <summary>
    ///     Creates a budget with the default limits of a scan: 20 million operations, 32 million parsed value units, and
    ///     256 MiB of decoded content (the scan charges nothing else).
    /// </summary>
    /// <returns>A new budget with nothing used.</returns>
    internal static PdfInterpreterBudget CreateDefaultBudget() => new(
        maxContentBytes: 256L * 1024 * 1024,
        maxContentValues: 32L * 1024 * 1024,
        maxOperations: 20_000_000);

    /// <summary>
    ///     Scans the pages of the document and adds the problems found to the issue list.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal void Run()
    {
        _documentSpace = ReadOutputSpace(_document, _document.Catalog);
        if (_documentSpace is null && !_profile.DeviceColorsUsePageContext)
        {
            // No usable output intent: the output intent check fails the document already. A profile with page rules
            // (PDF/A-4) goes on, because a page can have an output intent of its own, which veraPDF uses for that page
            // without any intent in the catalog; each page without an effective intent is skipped in ScanPage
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

        _decode = new FilterPipeline.DecodeBudget(_budget.Limits.ContentBytes, _budget.ContentBytes);
        for (var index = 0; index < pages.Count; index++)
        {
            try
            {
                ScanPage(pages[index], index + 1);
            }
            catch (PdfException exception)
            {
                // Content that cannot be read is skipped; what was found before it stays found, but a limit is reported
                NoteIfLimit(exception);
            }
        }

        Report();
        ReportIncomplete();
    }

    /// <summary>
    ///     Gets every place where a device space was used, which the issue lists only in part (the first four).
    /// </summary>
    /// <remarks>
    ///     The places are <c>what in context (page n)</c>, as the issue names them. The parity tests compare them with
    ///     the places of the reference implementation.
    /// </remarks>
    /// <param name="cmyk"><see langword="true"/> for <c>DeviceCMYK</c>, <see langword="false"/> for <c>DeviceRGB</c>.</param>
    /// <returns>The places found, up to 10,000.</returns>
    internal IReadOnlyCollection<string> GetPlaces(bool cmyk) => _findings[cmyk ? 1 : 0].Seen;

    /// <summary>
    ///     Reads the color space signature of the first <c>GTS_PDFA1</c> output intent of a dictionary that has a readable
    ///     profile.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="holder">The catalog or a page.</param>
    /// <returns><c>RGB </c>, <c>CMYK</c>, or <c>GRAY</c> (ICC header bytes 16 to 19); null when there is none.</returns>
    internal static string? ReadOutputSpace(PdfDocument document, PdfDictionary holder)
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
    internal static string? ReadTransparencySpace(PdfPage page)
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
    /// <param name="page">The page.</param>
    /// <param name="number">The number of the page, from 1.</param>
    private void ScanPage(PdfPage page, int number)
    {
        _pageNumber = number;
        _resolver = page.Resolver;
        _pageSpace = _profile.DeviceColorsUsePageContext ? ReadOutputSpace(_document, page.Dictionary) : null;
        _transparencySpace = _profile.DeviceColorsUsePageContext ? ReadTransparencySpace(page) : null;
        if (GetIntent() is null)
        {
            // Only a PDF/A-4 page can get here (Run returns early for the other profiles): neither the page nor the
            // catalog has a usable output intent, which the output intent check reports for the document
            return;
        }

        _contextId = GetContextId();

        // The color space of the transparency group of the page is a use of the space, whatever the page draws
        var pageWork = new Work(null, page, "the page content", page.Resources, page.Resources, null, false);
        UseGroup(page.Dictionary, pageWork);
        ScanContent(pageWork);
        EnqueueAppearances(page);
        while (_queue.TryDequeue(out var work))
        {
            ScanContent(work);
        }
    }

    /// <summary>
    ///     Gets the color space signature of the output intent that applies to the current page: the one of the page, else
    ///     the one of the document in PDF/A-4 (which has page rules), and the one of the document alone for the other
    ///     levels. The one definition of "the intent that applies", shared by the allowance check and by the message.
    /// </summary>
    /// <returns><c>RGB </c>, <c>CMYK</c>, or <c>GRAY</c>; null when no usable output intent applies.</returns>
    private string? GetIntent() => _profile.DeviceColorsUsePageContext ? _pageSpace ?? _documentSpace : _documentSpace;

    /// <summary>
    ///     Gets the number of the page rules (the output intent and blending space of the page) that apply to the
    ///     current page, so that a stream that two pages share is scanned for each rule; 0 when the profile has none.
    /// </summary>
    /// <returns>The number.</returns>
    private int GetContextId()
    {
        if (!_profile.DeviceColorsUsePageContext)
        {
            return 0;
        }

        var key = (_pageSpace, _transparencySpace);
        if (!_contexts.TryGetValue(key, out var id))
        {
            id = _contexts.Count + 1;
            _contexts[key] = id;
        }

        return id;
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
                        EnqueueStream(stream, "an annotation appearance", null);
                        break;
                    case PdfDictionary states:
                        foreach (var state in states.Keys)
                        {
                            if (Resolve(resolver, states.Get(state)) is PdfStream stateStream)
                            {
                                EnqueueStream(stateStream, "an annotation appearance", null);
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
    ///     Scans the content of one work item: decodes it and reads its operators with the lean scan reader.
    /// </summary>
    /// <param name="work">The work item.</param>
    private void ScanContent(Work work)
    {
        if (_stopped)
        {
            return;
        }

        // Decode the content within the budget; content that cannot be decoded is skipped, but a limit is reported
        ReadOnlyMemory<byte> data;
        try
        {
            data = work.Page is { } page
                ? page.GetContentData(_decode!, null)
                : work.Stream!.DecodeCompletely(_resolver, _decode!);
        }
        catch (PdfException exception)
        {
            NoteIfLimit(exception);
            return;
        }

        // A stream that starts is a use of the color space of its transparency group; the page did that before
        if (work.Stream is { } stream)
        {
            UseGroup(stream.Dictionary, work);
        }

        ScanOperators(work, data);
    }

    /// <summary>
    ///     Reads the operators of decoded content and records the uses of device spaces, and the streams to scan next.
    /// </summary>
    /// <param name="work">The work item.</param>
    /// <param name="data">The decoded content.</param>
    private void ScanOperators(Work work, ReadOnlyMemory<byte> data)
    {
        // The only graphics state followed is the Type 3 font: the current one, and the one of every saved state
        var remaining = _budget.ContentValues.Remaining;
        var parser = new PdfContentParser(data, remaining);
        var font = work.Font;
        var depth = 0;
        var excess = 0;
        var valuesSpent = false;
        try
        {
            while (parser.TryReadScan(out var operation))
            {
                // Every operator is one operation of the shared budget
                if (!_budget.Operations.TryTake(1))
                {
                    NoteIncomplete("MaxOperations");
                    _stopped = true;
                    break;
                }

                switch (operation.Operator)
                {
                    case PdfContentParser.ScanOperator.FlatRgb:
                        Use(DeviceSpace.Rgb, work, ColorUse.FlatColor);
                        break;
                    case PdfContentParser.ScanOperator.FlatCmyk:
                        Use(DeviceSpace.Cmyk, work, ColorUse.FlatColor);
                        break;
                    case PdfContentParser.ScanOperator.ColorSpace when !work.ColorsLocked:
                        UseNamedColorSpace(work, operation.Name!);
                        break;
                    case PdfContentParser.ScanOperator.PatternColor when !work.ColorsLocked:
                        UsePattern(work, operation.Name!);
                        break;
                    case PdfContentParser.ScanOperator.Shading:
                        UseShadingResource(work, operation.Name!);
                        break;
                    case PdfContentParser.ScanOperator.XObject:
                        UseXObject(work, operation.Name!, font);
                        break;
                    case PdfContentParser.ScanOperator.InlineImage:
                        UseImage(operation.Image!, work);
                        break;
                    case PdfContentParser.ScanOperator.SelectFont:
                        // The first operand of Tf names the font; any other first operand, or none, clears it
                        font = operation.Name is null ? null : GetType3Font(work, operation.Name);
                        break;
                    case PdfContentParser.ScanOperator.Save:
                        _savedFonts ??= new PdfDictionary?[MaxStateDepth];
                        if (depth >= MaxStateDepth)
                        {
                            excess++;
                        }
                        else
                        {
                            _savedFonts[depth++] = font;
                        }

                        break;
                    case PdfContentParser.ScanOperator.Restore:
                        if (excess > 0)
                        {
                            excess--;
                        }
                        else if (depth > 0)
                        {
                            font = _savedFonts![--depth];
                        }

                        break;
                    case PdfContentParser.ScanOperator.ShowText when font is not null:
                        UseType3Glyphs(font);
                        break;
                    default:
                        break;
                }
            }
        }
        catch (PdfFormatException) when (parser.IsValueLimitExceeded)
        {
            // The content needs more than the budget has left: what is left is spent, so later streams do not parse up
            // to the limit again
            valuesSpent = true;
            _budget.ContentValues.TakeUpTo(remaining);
            NoteIncomplete("MaxContentValues");
        }
        catch (PdfException exception)
        {
            NoteIfLimit(exception);
        }

        if (!valuesSpent)
        {
            _budget.ContentValues.TakeUpTo(parser.ValuesUsed);
        }
    }

    /// <summary>
    ///     Records the use of the color space of the transparency group of a page or form, if it has one.
    /// </summary>
    /// <param name="holder">The page dictionary or the stream dictionary of the form.</param>
    /// <param name="work">The content that starts.</param>
    private void UseGroup(PdfDictionary holder, Work work)
    {
        if (Resolve(_resolver, holder.Get("Group")) is PdfDictionary group &&
            Resolve(_resolver, group.Get("S")) is PdfName { Value: "Transparency" } &&
            Resolve(_resolver, group.Get("CS")) is { } space)
        {
            UseColorSpace(space, work, ColorUse.GroupColorSpace);
        }
    }

    /// <summary>
    ///     Records the use of the color space a color space operator names.
    /// </summary>
    /// <param name="work">The content that uses it.</param>
    /// <param name="name">The name operand.</param>
    private void UseNamedColorSpace(Work work, PdfName name)
    {
        // The same name gives the same space in the same content
        if (!(work.ColorSpaces ??= []).Add(name))
        {
            return;
        }

        // A device space is named directly, and any other name is a resource (ISO 32000-1, 8.6.3: only DeviceGray,
        // DeviceRGB, DeviceCMYK, and Pattern identify a space for cs and CS; the abbreviations G, RGB, and CMYK of Table
        // 94 are a feature of inline images, so "/CMYK cs" looks up a resource called CMYK). veraPDF 1.30.4 reads the
        // operators the same way (verified with probes): a name without a resource is no use of a device space, and a
        // resource called CMYK counts for what it holds. Collect, which also serves the inline images, honors the
        // abbreviations wherever a color space is read, which is stricter than veraPDF and never lenient (see there)
        if (name.Value is "DeviceGray" or "DeviceRGB" or "DeviceCMYK" or "Pattern")
        {
            UseColorSpace(name, work, ColorUse.ColorSpace);
        }
        else if (LookupResource(work, "ColorSpace", name) is { } space)
        {
            UseColorSpace(space, work, ColorUse.ColorSpace);
        }
    }

    /// <summary>
    ///     Records the use of the pattern a color operator names: a tiling cell is queued, and a shading pattern counts the
    ///     color space of its shading. The base of an uncolored pattern is not examined.
    /// </summary>
    /// <param name="work">The content that uses it.</param>
    /// <param name="name">The pattern name operand.</param>
    private void UsePattern(Work work, PdfName name)
    {
        if (!(work.Patterns ??= []).Add(name))
        {
            return;
        }

        switch (LookupResource(work, "Pattern", name))
        {
            case PdfStream cell:
                EnqueueStream(cell, "a tiling pattern cell", null);
                break;
            case PdfDictionary pattern:
                UseShading(Resolve(_resolver, pattern.Get("Shading")), work, ColorUse.ShadingPattern);
                break;
            default:
                break;
        }
    }

    /// <summary>
    ///     Records the use of the shading <c>sh</c> names.
    /// </summary>
    /// <param name="work">The content that uses it.</param>
    /// <param name="name">The shading name operand.</param>
    private void UseShadingResource(Work work, PdfName name)
    {
        if ((work.Shadings ??= []).Add(name) && LookupResource(work, "Shading", name) is { } shading)
        {
            UseShading(shading, work, ColorUse.Shading);
        }
    }

    /// <summary>
    ///     Records the use of the color space of a shading.
    /// </summary>
    /// <param name="shading">The shading dictionary or stream, or null.</param>
    /// <param name="work">The content that uses it.</param>
    /// <param name="use">What the use is.</param>
    private void UseShading(PdfObject? shading, Work work, ColorUse use)
    {
        var dictionary = Resolve(_resolver, shading) switch
        {
            PdfStream stream => stream.Dictionary,
            PdfDictionary plain => plain,
            _ => null,
        };
        if (dictionary is not null)
        {
            UseColorSpace(dictionary.Get("ColorSpace"), work, use);
        }
    }

    /// <summary>
    ///     Records what <c>Do</c> draws: the color space of an image, or a form, which is queued.
    /// </summary>
    /// <param name="work">The content that draws it.</param>
    /// <param name="name">The XObject name operand.</param>
    /// <param name="font">The Type 3 font that is current, which a form inherits, or null.</param>
    private void UseXObject(Work work, PdfName name, PdfDictionary? font)
    {
        if (LookupResource(work, "XObject", name) is not PdfStream stream)
        {
            return;
        }

        switch (Resolve(_resolver, stream.Dictionary.Get("Subtype")))
        {
            case PdfName { Value: "Image" }:
                if ((work.Images ??= new HashSet<object>(ReferenceEqualityComparer.Instance)).Add(stream))
                {
                    UseImage(stream.Dictionary, work);
                }

                break;
            case PdfName { Value: "Form" }:
                EnqueueForm(stream, work, font);
                break;
            default:
                break;
        }
    }

    /// <summary>
    ///     Records the use of the color space of an image that is drawn; an image mask has none.
    /// </summary>
    /// <param name="image">The image dictionary (expanded for an inline image).</param>
    /// <param name="work">The content that draws it.</param>
    private void UseImage(PdfDictionary image, Work work)
    {
        if (Resolve(_resolver, image.Get("ImageMask")) is not PdfBoolean { Value: true })
        {
            UseColorSpace(image.Get("ColorSpace"), work, ColorUse.Image);
        }
    }

    /// <summary>
    ///     Gets the font a <c>Tf</c> operator selects, if it is a Type 3 font; no other font matters.
    /// </summary>
    /// <param name="work">The content that selects it.</param>
    /// <param name="name">The font name operand.</param>
    /// <returns>The font dictionary of a Type 3 font; null for any other font or none.</returns>
    private PdfDictionary? GetType3Font(Work work, PdfName name)
    {
        var cache = work.Fonts ??= [];
        if (!cache.TryGetValue(name, out var font))
        {
            font = LookupResource(work, "Font", name) is PdfDictionary dictionary &&
                Resolve(_resolver, dictionary.Get("Subtype")) is PdfName { Value: "Type3" }
                    ? dictionary
                    : null;
            cache[name] = font;
        }

        return font;
    }

    /// <summary>
    ///     Queues every glyph procedure of a Type 3 font that shows text: veraPDF examines them all, not only those of
    ///     the glyphs that are shown.
    /// </summary>
    /// <param name="font">The font dictionary.</param>
    private void UseType3Glyphs(PdfDictionary font)
    {
        if (!_visited.Add(new VisitKey(font, null, null, _contextId, false)))
        {
            return;
        }

        if (Resolve(_resolver, font.Get("CharProcs")) is not PdfDictionary procedures)
        {
            return;
        }

        var resources = Resolve(_resolver, font.Get("Resources")) as PdfDictionary;
        foreach (var key in procedures.Keys)
        {
            if (Resolve(_resolver, procedures.Get(key)) is PdfStream procedure)
            {
                EnqueueStream(procedure, "a Type 3 glyph procedure", resources);
            }
        }
    }

    /// <summary>
    ///     Looks up a named resource of the resources the content takes names from.
    /// </summary>
    /// <param name="work">The content.</param>
    /// <param name="category">The resource category, such as <c>Font</c> or <c>XObject</c>.</param>
    /// <param name="name">The resource name.</param>
    /// <returns>The resource with its references resolved; null when it is missing or cannot be read.</returns>
    private PdfObject? LookupResource(Work work, string category, PdfName name) =>
        ResourceLookup.Read(work.Lookup, _resolver, category, name).Value;

    /// <summary>
    ///     Queues a form that content draws, to be scanned after the content: with its own resources else the resources of
    ///     the content that draws it for names, and the Type 3 font that is current.
    /// </summary>
    /// <param name="stream">The form stream.</param>
    /// <param name="work">The content that draws it.</param>
    /// <param name="font">The Type 3 font that is current, or null.</param>
    private void EnqueueForm(PdfStream stream, Work work, PdfDictionary? font)
    {
        // A form takes the Default color spaces from its own resources only, and names from the resources of the content
        // that draws it when it has none
        var own = Resolve(_resolver, stream.Dictionary.Get("Resources")) as PdfDictionary;
        Enqueue(new Work(stream, null, "a form XObject", own, own ?? work.Lookup, font, false), viaDo: true);
    }

    /// <summary>
    ///     Queues a content stream that is not drawn by content (a pattern cell, a glyph procedure, an appearance stream):
    ///     scanned with its own resources, else the given ones, and no font.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <param name="context">What the stream is, for messages.</param>
    /// <param name="inherited">The resources a stream without its own takes, or null.</param>
    private void EnqueueStream(PdfStream stream, string context, PdfDictionary? inherited)
    {
        var resources = Resolve(_resolver, stream.Dictionary.Get("Resources")) as PdfDictionary ?? inherited;

        // The cell of an uncolored tiling pattern takes the color of its use, so its color operators are ignored
        var uncolored = Resolve(_resolver, stream.Dictionary.Get("PatternType")) is PdfInteger { Value: 1 } &&
            Resolve(_resolver, stream.Dictionary.Get("PaintType")) is PdfInteger { Value: 2 };
        Enqueue(new Work(stream, null, context, resources, resources, null, uncolored), viaDo: false);
    }

    /// <summary>
    ///     Queues a work item once, unless the queue is full.
    /// </summary>
    /// <param name="work">The work item.</param>
    /// <param name="viaDo">Whether content draws the stream (<c>Do</c>), which takes names from the content that draws it.</param>
    private void Enqueue(Work work, bool viaDo)
    {
        var key = new VisitKey(work.Stream!, work.Lookup, work.Font, _contextId, viaDo);
        if (_visited.Contains(key))
        {
            return;
        }

        if (_queue.Count >= _maxQueuedItems)
        {
            // The stream is not scanned, which must not pass silently
            NoteIncomplete($"more than {_maxQueuedItems.ToString(CultureInfo.InvariantCulture)} content streams waiting to be scanned");
            return;
        }

        _visited.Add(key);
        _queue.Enqueue(work);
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
    ///     Remembers that content could not be read when a limit or the stack was the cause; damage that is tolerated is not.
    /// </summary>
    /// <param name="exception">What stopped the reading.</param>
    private void NoteIfLimit(PdfException exception)
    {
        if (exception.Code == PdfErrorCodes.LimitDecodedSize)
        {
            NoteIncomplete("MaxContentBytes");
        }
        else if (exception.Code == PdfErrorCodes.LimitExceeded)
        {
            NoteIncomplete("MaxContentValues");
        }
        else if (exception.Code.StartsWith("limit.", StringComparison.Ordinal) || exception is PdfFormatException { IsRefusal: true })
        {
            NoteIncomplete(exception.Code);
        }
    }

    /// <summary>
    ///     Records the use of the device spaces a color space reaches.
    /// </summary>
    /// <param name="colorSpace">The color space object (a name or an array), or null.</param>
    /// <param name="work">The content that uses it.</param>
    /// <param name="use">What the use is.</param>
    private void UseColorSpace(PdfObject? colorSpace, Work work, ColorUse use)
    {
        var found = DeviceSpaces.None;
        HashSet<PdfObject>? open = null;
        Collect(colorSpace, work, 0, ref open, ref found);
        if ((found & DeviceSpaces.Rgb) != 0)
        {
            Use(DeviceSpace.Rgb, work, use);
        }

        if ((found & DeviceSpaces.Cmyk) != 0)
        {
            Use(DeviceSpace.Cmyk, work, use);
        }
    }

    /// <summary>
    ///     Collects the device spaces a color space is or contains: the space itself, the base of an indexed space, and the
    ///     alternate of a separation or DeviceN space. A name that the resources define is followed.
    /// </summary>
    /// <param name="value">The color space object, possibly a reference, or null.</param>
    /// <param name="work">The content whose resources define names.</param>
    /// <param name="depth">The nesting depth.</param>
    /// <param name="open">The arrays being read, which detects a space that contains itself; created when needed.</param>
    /// <param name="found">Receives the device spaces reached.</param>
    private void Collect(PdfObject? value, Work work, int depth, ref HashSet<PdfObject>? open, ref DeviceSpaces found)
    {
        if (depth > MaxColorSpaceDepth || Resolve(_resolver, value) is not { } resolved)
        {
            return;
        }

        switch (resolved)
        {
            case PdfName { Value: "DeviceRGB" or "RGB" }:
                // The abbreviations are inline image names (ISO 32000-1, Table 94), which the color space operators do
                // not use (UseNamedColorSpace); honoring them wherever a space is read, in an image or shading
                // dictionary and in the base of an indexed space too, reports at least what veraPDF reports, and a
                // reader that is lenient about them would draw the device space, so the scan fails closed here
                found |= DeviceSpaces.Rgb;
                break;
            case PdfName { Value: "DeviceCMYK" or "CMYK" }:
                found |= DeviceSpaces.Cmyk;
                break;
            case PdfName { Value: "DeviceGray" or "G" or "Pattern" }:
                break;
            case PdfName name:
                // A name that is not a device space: a resource of the content (reached by a color space operator or an
                // inline image), which is followed
                if (LookupResource(work, "ColorSpace", name) is { } defined && !ReferenceEquals(defined, resolved))
                {
                    Collect(defined, work, depth + 1, ref open, ref found);
                }

                break;
            case PdfArray { Count: > 0 } array when (open ??= new HashSet<PdfObject>(ReferenceEqualityComparer.Instance)).Add(array):
                var family = Resolve(_resolver, array[0]) is PdfName { Value: var familyName } ? familyName : string.Empty;
                if (family is "Indexed" or "I" && array.Count > 1)
                {
                    Collect(array[1], work, depth + 1, ref open, ref found);
                }
                else if (family is "Separation" or "DeviceN" && array.Count > 2)
                {
                    Collect(array[2], work, depth + 1, ref open, ref found);
                }

                open?.Remove(array);
                break;
            default:
                break;
        }
    }

    /// <summary>
    ///     Records the use of a device space, unless the output intent, the page, or a default color space allows it.
    /// </summary>
    /// <param name="space">The device space.</param>
    /// <param name="work">The content that uses it.</param>
    /// <param name="use">What the use is.</param>
    private void Use(DeviceSpace space, Work work, ColorUse use)
    {
        // The same use in the same content gives the same result, so it is looked at once
        var bit = 1 << (((int)space * 8) + (int)use);
        if ((work.Used & bit) != 0)
        {
            return;
        }

        work.Used |= bit;
        if (IsAllowed(space, work))
        {
            return;
        }

        var what = use switch
        {
            ColorUse.FlatColor => "a flat color",
            ColorUse.ColorSpace => "a color space",
            ColorUse.Shading => "a shading",
            ColorUse.Image => "an image",
            ColorUse.ShadingPattern => "a shading pattern",
            _ => "the color space of a transparency group",
        };
        var finding = _findings[(int)space];

        // Remember which output intent applied to the place, for the message: the pages of a PDF/A-4 document can have
        // different ones, and the document's is not the one of a page that has its own
        finding.Intents |= GetIntent() switch { RgbSignature => OutputIntents.Rgb, CmykSignature => OutputIntents.Cmyk, _ => OutputIntents.Gray };
        var place = $"{what} in {work.Context} (page {_pageNumber.ToString(CultureInfo.InvariantCulture)})";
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
    ///     Determines whether a device space may be used by some content.
    /// </summary>
    /// <param name="space">The device space.</param>
    /// <param name="work">The content that uses it.</param>
    /// <returns><see langword="true"/> when the output intent (of the page in PDF/A-4), the blending space (PDF/A-4), or a default color space allows it.</returns>
    private bool IsAllowed(DeviceSpace space, Work work)
    {
        var signature = space == DeviceSpace.Rgb ? RgbSignature : CmykSignature;
        var intent = GetIntent();
        if (intent == signature || (_profile.DeviceColorsUsePageContext && _transparencySpace == signature))
        {
            return true;
        }

        // A default color space has to be device independent and in the resources of the content that uses the color: a
        // stream without /Resources of its own has none (the page's are its own). Its component count is not compared
        // with the device space it replaces (ISO 32000-1, 8.6.5.6), because veraPDF 1.30 accepts every count (verified
        // with probes) and the checker agrees with veraPDF by default
        var colorSpaces = work.Own is null ? null : Resolve(_resolver, work.Own.Get("ColorSpace")) as PdfDictionary;
        return Resolve(_resolver, colorSpaces?.Get(space == DeviceSpace.Rgb ? "DefaultRGB" : "DefaultCMYK")) is PdfArray { Count: > 0 } array &&
            Resolve(_resolver, array[0]) is PdfName { Value: "ICCBased" or "CalRGB" or "CalGray" or "Lab" };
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

            var intent = DescribeIntents(finding.Intents);
            var allowance = _profile.DeviceColorsUsePageContext
                ? $"a {kind} output intent (of the page, or of the document when the page has none), a {kind} transparency blending space of the page, or a Default{kind} color space in the resources of the content"
                : $"a {kind} output intent or a Default{kind} color space in the resources of the content";
            _issues.Add(new PdfAIssue(
                PdfAIssueKind.DeviceColorSpace,
                $"The document uses {name} ({places}), but {intent}; {_profile.PartName} allows {name} only with {allowance} ({_profile.DeviceColorClause})."));
        }
    }

    /// <summary>
    ///     Describes the output intents that applied to the places of a finding, for the message.
    /// </summary>
    /// <remarks>
    ///     One intent reads as before (<c>its output intent has a CMYK color space</c>). When the pages of a PDF/A-4
    ///     document have different intents, the phrase lists them, so that the message never names a color space that no
    ///     reported place used.
    /// </remarks>
    /// <param name="intents">The intents that applied to the reported places; at least one.</param>
    /// <returns>The phrase that follows <c>but</c> in the message.</returns>
    private static string DescribeIntents(OutputIntents intents)
    {
        var names = new List<string>(3);
        if ((intents & OutputIntents.Rgb) != 0)
        {
            names.Add("RGB");
        }

        if ((intents & OutputIntents.Cmyk) != 0)
        {
            names.Add("CMYK");
        }

        if ((intents & OutputIntents.Gray) != 0)
        {
            names.Add("gray");
        }

        if (names.Count == 1)
        {
            // "an RGB", "a CMYK", "a gray": the article follows the sound of the first letter
            var article = names[0] == "RGB" ? "an" : "a";
            return $"its output intent has {article} {names[0]} color space";
        }

        var list = names.Count == 2 ? $"{names[0]} and {names[1]}" : $"{names[0]}, {names[1]}, and {names[2]}";
        return $"the output intents that apply (of the document and of its pages) have {list} color spaces";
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
    ///     The kinds of output intent (by the color space of the profile) that applied to the reported places.
    /// </summary>
    [Flags]
    private enum OutputIntents
    {
        /// <summary>No intent.</summary>
        None = 0,

        /// <summary>An RGB intent.</summary>
        Rgb = 1,

        /// <summary>A CMYK intent.</summary>
        Cmyk = 2,

        /// <summary>A gray intent.</summary>
        Gray = 4,
    }

    /// <summary>
    ///     A set of device color spaces.
    /// </summary>
    [Flags]
    private enum DeviceSpaces
    {
        /// <summary>No device space.</summary>
        None = 0,

        /// <summary><c>DeviceRGB</c>.</summary>
        Rgb = 1,

        /// <summary><c>DeviceCMYK</c>.</summary>
        Cmyk = 2,
    }

    /// <summary>
    ///     What content does with a color space, for messages; the value is below 8, so that a use and a space fit in a bit
    ///     mask.
    /// </summary>
    private enum ColorUse
    {
        /// <summary>A flat color operator.</summary>
        FlatColor = 0,

        /// <summary>A color space operator.</summary>
        ColorSpace = 1,

        /// <summary>A shading that <c>sh</c> paints.</summary>
        Shading = 2,

        /// <summary>An image that is drawn.</summary>
        Image = 3,

        /// <summary>A shading pattern that is selected.</summary>
        ShadingPattern = 4,

        /// <summary>The color space of a transparency group.</summary>
        GroupColorSpace = 5,
    }

    /// <summary>
    ///     Identifies a scan of a stream: the stream (or a Type 3 font), the resources it takes names from, the Type 3 font
    ///     it inherits, the page rules that apply, and whether content draws it; two scans of the same key give the same
    ///     result. Objects are compared by reference.
    /// </summary>
    private readonly struct VisitKey : IEquatable<VisitKey>
    {
        /// <summary>
        ///     The stream or font.
        /// </summary>
        private readonly object _primary;

        /// <summary>
        ///     The resources the stream takes names from, or null.
        /// </summary>
        private readonly object? _lookup;

        /// <summary>
        ///     The Type 3 font the stream inherits, or null.
        /// </summary>
        private readonly object? _font;

        /// <summary>
        ///     The number of the page rules.
        /// </summary>
        private readonly int _context;

        /// <summary>
        ///     Whether content draws the stream.
        /// </summary>
        private readonly bool _viaDo;

        /// <summary>
        ///     Initializes a new instance of the <see cref="VisitKey"/> struct.
        /// </summary>
        /// <param name="primary">The stream or font.</param>
        /// <param name="lookup">The resources the stream takes names from, or null.</param>
        /// <param name="font">The Type 3 font the stream inherits, or null.</param>
        /// <param name="context">The number of the page rules.</param>
        /// <param name="viaDo">Whether content draws the stream.</param>
        public VisitKey(object primary, object? lookup, object? font, int context, bool viaDo)
        {
            _primary = primary;
            _lookup = lookup;
            _font = font;
            _context = context;
            _viaDo = viaDo;
        }

        /// <inheritdoc/>
        public bool Equals(VisitKey other) =>
            ReferenceEquals(_primary, other._primary) && ReferenceEquals(_lookup, other._lookup) &&
            ReferenceEquals(_font, other._font) && _context == other._context && _viaDo == other._viaDo;

        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is VisitKey other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(
            System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_primary),
            _lookup is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_lookup),
            _font is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_font),
            _context,
            _viaDo);
    }

    /// <summary>
    ///     A content stream to scan and what is known about the content while it is scanned.
    /// </summary>
    /// <param name="stream">The stream, or null for the content of a page.</param>
    /// <param name="page">The page, or null.</param>
    /// <param name="context">What the content is, for messages.</param>
    /// <param name="own">The resources of the content itself, where a Default color space counts (null for none).</param>
    /// <param name="lookup">The resources the content takes names from (its own, else those of the content that draws it).</param>
    /// <param name="font">The Type 3 font that is current when the content starts, or null.</param>
    /// <param name="colorsLocked">Whether the color space operators are ignored (the cell of an uncolored tiling pattern).</param>
    private sealed class Work(PdfStream? stream, PdfPage? page, string context, PdfDictionary? own, PdfDictionary? lookup, PdfDictionary? font, bool colorsLocked)
    {
        /// <summary>
        ///     Gets the stream, or null for the content of a page.
        /// </summary>
        public PdfStream? Stream { get; } = stream;

        /// <summary>
        ///     Gets the page, or null.
        /// </summary>
        public PdfPage? Page { get; } = page;

        /// <summary>
        ///     Gets what the content is, for messages.
        /// </summary>
        public string Context { get; } = context;

        /// <summary>
        ///     Gets the resources of the content itself, where a Default color space counts.
        /// </summary>
        public PdfDictionary? Own { get; } = own;

        /// <summary>
        ///     Gets the resources the content takes names from.
        /// </summary>
        public PdfDictionary? Lookup { get; } = lookup;

        /// <summary>
        ///     Gets the Type 3 font that is current when the content starts, or null.
        /// </summary>
        public PdfDictionary? Font { get; } = font;

        /// <summary>
        ///     Gets a value indicating whether the color space operators are ignored.
        /// </summary>
        public bool ColorsLocked { get; } = colorsLocked;

        /// <summary>
        ///     Gets or sets the uses that were looked at (bit mask of <see cref="ColorUse"/> and device space).
        /// </summary>
        public int Used { get; set; }

        /// <summary>
        ///     Gets or sets the names of the color spaces that operators of this content named.
        /// </summary>
        public HashSet<PdfName>? ColorSpaces { get; set; }

        /// <summary>
        ///     Gets or sets the names of the patterns that operators of this content named.
        /// </summary>
        public HashSet<PdfName>? Patterns { get; set; }

        /// <summary>
        ///     Gets or sets the names of the shadings that operators of this content named.
        /// </summary>
        public HashSet<PdfName>? Shadings { get; set; }

        /// <summary>
        ///     Gets or sets the images this content drew.
        /// </summary>
        public HashSet<object>? Images { get; set; }

        /// <summary>
        ///     Gets or sets the Type 3 fonts (or null for another font) by the name this content selected them with.
        /// </summary>
        public Dictionary<PdfName, PdfDictionary?>? Fonts { get; set; }
    }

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

        /// <summary>
        ///     Gets or sets the output intents that applied to the places that were found (not only those listed).
        /// </summary>
        public OutputIntents Intents { get; set; }
    }
}
