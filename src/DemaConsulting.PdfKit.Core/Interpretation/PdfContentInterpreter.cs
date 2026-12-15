using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using DemaConsulting.PdfKit.Interpretation;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Executes content-stream operations, tracking the device-independent graphics state, and reports what the
///     content draws to a <see cref="PdfContentDevice"/>: glyphs, paths, clips, images, shadings, marked content, and
///     every raw operation.
/// </summary>
/// <remarks>
///     <para>
///         The interpreter is the common engine of text extraction, image listing, rendering, and content analysis: it
///         runs a page (all its content streams), a form XObject, or any operation list with its resources; follows
///         the graphics state (<c>q</c>/<c>Q</c>, <c>cm</c>, line style, colors as stated, <c>gs</c>), the text state
///         and matrices with the arithmetic of ISO 32000-2 §9.4, path construction, clipping, and marked content;
///         draws form XObjects with their matrix, bounding box, and resources; and interprets Type 3 glyph procedures
///         with the font matrix. Fonts are decoded with <see cref="PdfDocumentFont"/>.
///     </para>
///     <para>
///         <b>Boundary.</b> Colors are passed through without conversion; shadings and functions are not evaluated;
///         image data is passed as stored, not decoded; glyph outlines are not read (glyph boxes come from the font's
///         metrics); glyphs are reported one at a time, without grouping into words or lines.
///     </para>
///     <para>
///         <b>Tolerance.</b> Malformed content never makes a run throw: every defect is reported to
///         <see cref="PdfContentDevice.ReportIssue"/> with its location, and the run continues. Operations with more
///         operands than their operator takes use the last ones; operations with too few or wrongly typed operands are
///         skipped; operators ISO 32000-2 does not define are passed through (reported as issues outside
///         <c>BX</c>/<c>EX</c>); text-positioning and text-showing operators outside <c>BT</c>/<c>ET</c> execute with
///         the current text matrices; a <c>Q</c> without <c>q</c> is ignored; a missing font is replaced by
///         <see cref="PdfDocumentFont.Fallback"/>. The limits of <see cref="PdfInterpreterOptions"/> bound the work on
///         hostile content.
///     </para>
///     <para>
///         <b>Cancellation.</b> The run methods have overloads that take a <see cref="CancellationToken"/>, which a
///         caller that must stay responsive passes: the token is polled before the run, at the start of every content
///         stream, every 64 units of work, and before fonts are loaded, and a cancelled run ends its open content runs
///         (<c>EndContent</c> for each, innermost first, as a stop requested by the device does) and then throws
///         <see cref="OperationCanceledException"/> (see <see cref="Run(PdfPage, PdfMatrix?, CancellationToken)"/>).
///     </para>
///     <para>
///         <b>Reuse.</b> Decoded fonts are cached by the interpreter (or by the <see cref="PdfInterpreterCache"/> it
///         shares with other interpreters), keyed by the font object, so one interpreter should run all pages of a
///         document. An interpreter is not thread-safe and runs one content at a time; a device that needs a nested
///         run from one of its callbacks creates a second interpreter with the same cache.
///     </para>
/// </remarks>
/// <example>
///     Run a page with options and a device that stops the run once it has what it needs, and interpret an edited operation
///     list instead of a page:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("report.pdf");
///
///     // One interpreter should run all the pages of a document: it caches the decoded fonts
///     var firstLine = new FirstLineDevice();
///     var interpreter = new PdfContentInterpreter(firstLine, new PdfInterpreterOptions { SkipInvisibleText = true });
///     foreach (var page in document.Pages)
///     {
///         interpreter.Run(page);
///         Console.WriteLine($"Page {page.Index + 1} starts with \"{firstLine.Text}\"");
///     }
///
///     // An operation list (for example an edited copy of a page's content) runs with the resources it uses and the
///     // transformation that maps its space to the space you want to report in
///     var page1 = document.Pages[0];
///     var operations = page1.GetContentOperations();
///     interpreter.Run(operations, page1.Resources, document, PdfMatrix.Identity);
///
///     sealed class FirstLineDevice : PdfContentDevice
///     {
///         private readonly System.Text.StringBuilder _text = new();
///
///         public string Text =&gt; _text.ToString();
///
///         public override void BeginContent(in PdfContentScopeEvent e)
///         {
///             // Every run starts afresh, also the runs of the forms a page draws; clear only for the page itself
///             if (e.Scope.Parent is null)
///             {
///                 _text.Clear();
///             }
///         }
///
///         public override void ShowGlyph(in PdfGlyphEvent e)
///         {
///             _text.Append(e.Unicode);
///             if (_text.Length &gt;= 40)
///             {
///                 RequestStop();   // ends the run before the next glyph, without an issue
///             }
///         }
///     }
///     </code>
/// </example>
public sealed partial class PdfContentInterpreter
{
    /// <summary>
    ///     The longest name operand an operation may use, in characters: 255, twice the 127-byte name limit of
    ///     ISO 32000-1 Annex C. An operation with a longer name operand is skipped.
    /// </summary>
    internal const int MaxNameLength = 255;

    /// <summary>
    ///     The largest number of elements of a dash array: 1,024. A longer dash array is ignored.
    /// </summary>
    internal const int MaxDashLength = 1024;

    /// <summary>
    ///     The number of units of work (operations, elements of <c>TJ</c> arrays, shown glyphs) between polls of the
    ///     cancellation token: 64, so that polling costs next to nothing while a cancelled run still ends within
    ///     microseconds of work.
    /// </summary>
    internal const int CancellationCheckInterval = 64;

    /// <summary>
    ///     The device that receives the events.
    /// </summary>
    private readonly PdfContentDevice _device;

    /// <summary>
    ///     The options of every run.
    /// </summary>
    private readonly PdfInterpreterOptions _options;

    /// <summary>
    ///     The cache of decoded fonts and font streams: the interpreter's own, or one shared with other interpreters.
    /// </summary>
    private readonly PdfInterpreterCache _cache;

    /// <summary>
    ///     The budget of bytes the current run decodes from font streams
    ///     (<see cref="PdfInterpreterOptions.MaxFontBytes"/>); charged through the cache while this interpreter loads
    ///     a font, so another interpreter sharing the cache cannot replace it.
    /// </summary>
    private Filters.FilterPipeline.DecodeBudget _fontBytes = new(0);

    /// <summary>
    ///     The graphics states saved by <c>q</c> and by the content runs of forms and glyphs.
    /// </summary>
    private readonly Stack<PdfGraphicsState> _savedStates = new();

    /// <summary>
    ///     The parsed operations of the form XObjects and glyph procedures of the current run, keyed by stream, so a
    ///     form drawn many times is parsed once; a stream that cannot be read is kept with the reason, so it is not
    ///     decoded again.
    /// </summary>
    private readonly Dictionary<PdfStream, ParsedContent> _parsedStreams = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The expanded parameters of the inline images of the current run, keyed by operation, so an inline image
    ///     painted many times is expanded once.
    /// </summary>
    private readonly Dictionary<PdfContentOperation, PdfDictionary> _inlineImageParameters = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The source of the image descriptions that <see cref="PdfImageEvent.GetImage"/> answers from, shared by every
    ///     image event of the current run; created when the first image is painted and null outside a run.
    /// </summary>
    private ImageInfoSource? _imageInfo;

    /// <summary>
    ///     The dash patterns read in the current run, keyed by dash array (null for an array that is not a pattern),
    ///     so a dash array set many times is read once.
    /// </summary>
    private readonly Dictionary<PdfArray, PdfDashPattern?> _dashPatterns = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The changes of the graphics state parameter dictionaries applied in the current run, keyed by dictionary,
    ///     so a dictionary applied many times is read once.
    /// </summary>
    private readonly Dictionary<PdfDictionary, ExtGStateEffect> _extGStates = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The named resources looked up in the current run, keyed by resource dictionary, category, and name.
    /// </summary>
    private readonly Dictionary<ResourceKey, ResourceLookup.Entry> _resources = [];

    /// <summary>
    ///     The drawing parameters of the form XObjects drawn in the current run, keyed by stream.
    /// </summary>
    private readonly Dictionary<PdfStream, FormSetup> _forms = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The budget of bytes the current run decodes from content streams.
    /// </summary>
    private Filters.FilterPipeline.DecodeBudget _contentBytes = new(0);

    /// <summary>
    ///     The value budget units of parsed content the current run holds.
    /// </summary>
    private long _contentValues;

    /// <summary>
    ///     The current graphics state.
    /// </summary>
    private PdfGraphicsState _state = PdfGraphicsState.Initial;

    /// <summary>
    ///     The content stream being run.
    /// </summary>
    private ExecutionFrame? _frame;

    /// <summary>
    ///     The number of operations executed in the current run.
    /// </summary>
    private long _operationCount;

    /// <summary>
    ///     The number of glyphs shown in the current run.
    /// </summary>
    private long _glyphCount;

    /// <summary>
    ///     The number of images painted in the current run.
    /// </summary>
    private long _imageCount;

    /// <summary>
    ///     The number of shadings painted in the current run.
    /// </summary>
    private long _shadingCount;

    /// <summary>
    ///     The number of path segments reported in the current run.
    /// </summary>
    private long _pathSegmentCount;

    /// <summary>
    ///     The number of issues reported in the current run.
    /// </summary>
    private int _issueCount;

    /// <summary>
    ///     Whether the issue limit has been reported in the current run.
    /// </summary>
    private bool _issueLimitReported;

    /// <summary>
    ///     Whether the current run stopped at a run limit (operations, glyphs, images, shadings, or path segments).
    /// </summary>
    private bool _stopped;

    /// <summary>
    ///     Whether the state depth limit has been reported in the current run.
    /// </summary>
    private bool _stateDepthReported;

    /// <summary>
    ///     Whether the marked-content depth limit has been reported in the current run.
    /// </summary>
    private bool _markedContentDepthReported;

    /// <summary>
    ///     Whether the use of <c>sc</c> or <c>SC</c> with a color space ISO 32000-2 reserves for <c>scn</c> and
    ///     <c>SCN</c> has been reported in the current run.
    /// </summary>
    private bool _simpleColorOperatorReported;

    /// <summary>
    ///     Whether a run is in progress.
    /// </summary>
    private bool _running;

    /// <summary>
    ///     The cancellation token of the current run; <see cref="CancellationToken.None"/> outside a run.
    /// </summary>
    private CancellationToken _cancellationToken;

    /// <summary>
    ///     The units of work counted since the token was last polled in the current run.
    /// </summary>
    private long _workSinceCancellationCheck;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfContentInterpreter"/> class.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Pass a <see cref="PdfInterpreterCache"/> to share the decoded fonts with other interpreters. This is
    ///         for content that needs fresh runs while a run is in progress: a device that interprets a pattern cell,
    ///         a soft-mask group, an annotation appearance, or a nested form from inside one of its callbacks creates
    ///         a second interpreter with the same cache, so the fonts the outer run loaded are not decoded again (a
    ///         nested run of a new interpreter without the cache loads every font afresh). The interpreters keep
    ///         their own options and per-run state; only the decoded fonts and the font streams they read are
    ///         shared, and a font a nested run loads is found by the outer run afterwards.
    ///     </para>
    ///     <para>
    ///         The cache is not thread-safe: interpreters that share it must not run at the same time on different
    ///         threads, and one cache serves the documents of one thread at a time. Use one cache per thread.
    ///     </para>
    /// </remarks>
    /// <param name="device">The device that receives the events; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfInterpreterOptions.Default"/>.</param>
    /// <param name="cache">The cache of decoded fonts to share, or null for a cache of this interpreter alone.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="device"/> is null.</exception>
    public PdfContentInterpreter(PdfContentDevice device, PdfInterpreterOptions? options = null, PdfInterpreterCache? cache = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        _device = device;
        _options = options ?? PdfInterpreterOptions.Default;
        _cache = cache ?? new PdfInterpreterCache();
    }

    /// <summary>
    ///     Gets the options of the interpreter.
    /// </summary>
    public PdfInterpreterOptions Options => _options;

    /// <summary>
    ///     Gets what the current or latest run consumed of each counted limit: exact counts of the work done.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The statistics are those of the latest run; every run starts them at zero, like the limits, so a
    ///         caller that runs the interpreter several times adds up the value after each run (or shares a
    ///         <see cref="PdfInterpreterBudget"/>, which totals every run of every interpreter). They are final when
    ///         the run returns or throws, and are zero before the first run. A device may read them from its callbacks
    ///         during a run, which gives what the run has consumed so far.
    ///     </para>
    ///     <para>
    ///         The counts are those described by <see cref="PdfRunStatistics"/>: the event that would exceed a limit is
    ///         not counted, a font that an earlier run already loaded into a shared cache costs nothing again, and a
    ///         font stream refused by the font limit is charged only what its decode produced before it stopped.
    ///     </para>
    /// </remarks>
    public PdfRunStatistics Statistics =>
        new(
            _contentBytes.Used,
            _contentValues,
            _fontBytes.Used,
            _operationCount,
            _glyphCount,
            _imageCount,
            _shadingCount,
            _pathSegmentCount);

    /// <summary>
    ///     Runs the content of a page with an optional initial transformation, which maps the page's default user
    ///     space to the space the events are reported in, honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The page's operations are <see cref="PdfPage.ReadContentOperations(long?)"/> (all content streams
    ///         joined), so the operation index of every event at the page level is an index into that list. The
    ///         page's effective resources are used. Page space is the page's default user space (y up, crop box and
    ///         rotation not applied). The page's content counts against
    ///         <see cref="PdfInterpreterOptions.MaxContentBytes"/> and <see cref="PdfInterpreterOptions.MaxContentValues"/>;
    ///         content beyond them is reported and runs as empty content. A <c>/Contents</c> entry that is a dangling
    ///         reference or not a stream is skipped and reported as one <see cref="PdfContentIssueKind.UnreadableContent"/>
    ///         issue (operation index -1) per entry, before the issues of the content itself.
    ///     </para>
    ///     <para>
    ///         Hostile or huge content can keep a run busy for a long time within the interpreter limits, so a caller
    ///         that must stay responsive (a service with a deadline, a user interface) passes a token. The token is
    ///         polled before the run starts (a token that is already cancelled makes the run throw before any event
    ///         is delivered), at the start of every content stream (the page, each form XObject, each Type 3 glyph
    ///         procedure), every 64 units of work (operations and elements of <c>TJ</c> arrays) and every 64 shown
    ///         glyphs, and before a font is loaded. A single filter decode or font parse cannot be interrupted.
    ///     </para>
    ///     <para>
    ///         Cancellation throws <see cref="OperationCanceledException"/> (never an issue, and it is never
    ///         swallowed); the events delivered so far stay delivered. Before the exception leaves the run, every
    ///         content run that is open when the cancellation is noticed (the page and the forms or glyph procedures
    ///         being drawn, nested ones included) is ended, innermost first, exactly as when
    ///         <see cref="PdfContentDevice.RequestStop"/> is called: the marked content and saved graphics states a
    ///         stream left open are closed with their events, and <see cref="PdfContentDevice.EndContent"/> is raised
    ///         for each scope with the state restored, so a device that pairs <c>BeginContent</c> and
    ///         <c>EndContent</c> sees them balanced. A device that raises an exception from one of these events replaces
    ///         the cancellation. A token that is already cancelled when the run starts throws before any event,
    ///         including <c>BeginContent</c>, is delivered. The interpreter is reusable afterwards.
    ///     </para>
    /// </remarks>
    /// <param name="page">The page; must not be null.</param>
    /// <param name="initialTransform">The initial CTM, for example a scaling to device pixels; null for <see cref="PdfMatrix.Identity"/>.</param>
    /// <param name="cancellationToken">The token that cancels the run.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the page's document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">Thrown when called while the interpreter is running (from a device).</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters",
        Justification = "The overloads differ in the type of their first parameter, so a call can never match two of them; the optional tail is the same on each (see the API design standard).")]
    [SuppressMessage("ApiDesign", "RS0027:API with optional parameter(s) should have the most parameters among its public overloads",
        Justification = "The overloads are alternatives for different kinds of input, not successive extensions of one another.")]
    public void Run(PdfPage page, PdfMatrix? initialTransform = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        BeginRun(cancellationToken);
        try
        {
            // Read the page's operations, charged to the run's content budgets; content that cannot be decoded or
            // parsed is reported and runs as empty content
            SelectOptionalContent(page.Resolver);
            var group = TryGetEntry<PdfDictionary>(page.Dictionary, "Group", page.Resolver);
            var groupInfo = ReadTransparencyGroup(group, page.Resolver);
            var scope = new PdfContentScope(PdfContentScopeKind.Page, null, -1, null, page.ObjectId, null, page.Resources, page.Resolver)
            {
                Page = page,
                IsTransparencyGroup = groupInfo.IsGroup,
                IsIsolated = groupInfo.IsIsolated,
                IsKnockout = groupInfo.IsKnockout,
                RawGroupColorSpace = groupInfo.ColorSpace,
            };
            ParsedContent content;
            var problems = new List<PdfIssue>();
            try
            {
                content = ParseCharged(page.GetContentData(_contentBytes, problems));
            }
            catch (PdfException ex)
            {
                var failure = DescribeFailure("The page content cannot be read and is skipped", ex);
                content = new ParsedContent([], [ApplyFailure(new PdfContentIssue(PdfContentIssueKind.UnreadableContent, failure.Message, -1, -1), failure, null)]);
            }

            // Each /Contents entry that is a dangling reference or not a stream is reported before the parser's issues
            if (problems.Count > 0)
            {
                var skipped = problems
                    .Select(problem => new PdfContentIssue(PdfContentIssueKind.UnreadableContent, problem.Message, -1, -1))
                    .ToList();
                content = content with { Issues = [.. skipped, .. content.Issues] };
            }

            RunRoot(scope, content, page.Resources, page.Resolver, initialTransform ?? PdfMatrix.Identity, page.CropBox, group);
        }
        finally
        {
            EndRun();
        }
    }

    /// <summary>
    ///     Runs a list of operations with the given resources, honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     For content the caller holds as operations: an edited page before it is stored, a content stream read by
    ///     other means, or synthetic content. Operation indexes in the events are indexes into
    ///     <paramref name="operations"/>. The cancellation behavior is that of
    ///     <see cref="Run(PdfPage, PdfMatrix?, CancellationToken)"/>.
    /// </remarks>
    /// <param name="operations">The operations; must not be null and must not hold null.</param>
    /// <param name="resources">The resource dictionary the operations name resources in, or null for none.</param>
    /// <param name="resolver">The document the resources belong to; must not be null.</param>
    /// <param name="initialTransform">The initial CTM; null for <see cref="PdfMatrix.Identity"/>.</param>
    /// <param name="cancellationToken">The token that cancels the run.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="operations"/> holds null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">Thrown when called while the interpreter is running (from a device).</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters",
        Justification = "The overloads differ in the type of their first parameter, so a call can never match two of them; the optional tail is the same on each (see the API design standard).")]
    [SuppressMessage("ApiDesign", "RS0027:API with optional parameter(s) should have the most parameters among its public overloads",
        Justification = "The overloads are alternatives for different kinds of input, not successive extensions of one another.")]
    public void Run(
        IReadOnlyList<PdfContentOperation> operations,
        PdfDictionary? resources,
        IPdfObjectResolver resolver,
        PdfMatrix? initialTransform = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operations);
        ArgumentNullException.ThrowIfNull(resolver);
        if (operations.Any(operation => operation is null))
        {
            throw new ArgumentException("The operation list holds null.", nameof(operations));
        }

        BeginRun(cancellationToken);
        try
        {
            SelectOptionalContent(resolver);
            var scope = new PdfContentScope(PdfContentScopeKind.Operations, null, -1, null, null, null, resources, resolver);
            RunRoot(scope, new ParsedContent(operations, []), resources, resolver, initialTransform ?? PdfMatrix.Identity, null, null);
        }
        finally
        {
            EndRun();
        }
    }

    /// <summary>
    ///     Runs the content of a form XObject on its own, as if it were drawn by <c>Do</c> with the given CTM,
    ///     honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The form's <c>/Matrix</c> is applied after <paramref name="initialTransform"/>, its <c>/BBox</c> is reported
    ///         as a clip, and its <c>/Resources</c> are used. A form that has none uses <paramref name="inheritedResources"/>,
    ///         the way a form drawn by <c>Do</c> uses the resources of the content that draws it (ISO 32000-2 §8.10.2): pass
    ///         the resources of the page, or of the form that would have drawn it, so that a form run on its own finds its
    ///         fonts and images without building a copy of its stream. The form's own <c>/Resources</c> always win, and
    ///         without both there are none. The cancellation behavior is that of
    ///         <see cref="Run(PdfPage, PdfMatrix?, CancellationToken)"/>.
    ///     </para>
    /// </remarks>
    /// <param name="form">The form XObject stream; must not be null.</param>
    /// <param name="resolver">The document the form belongs to; must not be null.</param>
    /// <param name="initialTransform">The CTM the form is drawn with; null for <see cref="PdfMatrix.Identity"/>.</param>
    /// <param name="inheritedResources">
    ///     The resources used when the form has no <c>/Resources</c> of its own, normally those of the page or the form
    ///     that draws it; null for none.
    /// </param>
    /// <param name="cancellationToken">The token that cancels the run.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="form"/> or <paramref name="resolver"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">Thrown when called while the interpreter is running (from a device).</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public void RunForm(
        PdfStream form,
        IPdfObjectResolver resolver,
        PdfMatrix? initialTransform = null,
        PdfDictionary? inheritedResources = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(resolver);
        BeginRun(cancellationToken);
        try
        {
            // A form run on its own is the root scope; a placeholder frame with no operations holds its resolver so
            // that defects found before its operations run are reported at the form's scope
            var setup = GetFormSetup(form, resolver);
            SelectOptionalContent(resolver);

            // A form with an /OC entry that is off is hidden; with SkipHiddenOptionalContent it is not run
            var formHidden = IsHiddenByOptionalContent(setup.OptionalContent, resolver);
            var scope = new PdfContentScope(PdfContentScopeKind.Form, null, -1, null, null, form, setup.Resources ?? inheritedResources, resolver)
            {
                IsTransparencyGroup = setup.Transparency.IsGroup,
                IsIsolated = setup.Transparency.IsIsolated,
                IsKnockout = setup.Transparency.IsKnockout,
                RawGroupColorSpace = setup.Transparency.ColorSpace,
                IsOptionalContentHidden = formHidden,
            };
            if (SkipsHiddenContent(formHidden))
            {
                return;
            }

            _state = PdfGraphicsState.Initial with { Transform = initialTransform ?? PdfMatrix.Identity };
            _frame = new ExecutionFrame(scope, [], null, resolver, 0, null);

            // The cell of an uncolored tiling pattern (/PaintType 2) takes the color of the pattern's use
            var uncolored = TryResolve(resolver, form.Dictionary.Get("PatternType")) is PdfInteger { Value: 1 } &&
                TryResolve(resolver, form.Dictionary.Get("PaintType")) is PdfInteger { Value: 2 };
            RunFormContent(scope, form, setup, uncolored);
        }
        finally
        {
            EndRun();
        }
    }

    /// <summary>
    ///     Prepares the per-run state.
    /// </summary>
    /// <param name="cancellationToken">The token that cancels the run.</param>
    /// <exception cref="InvalidOperationException">Thrown when a run is already in progress.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Thrown when the token is already cancelled; the interpreter stays idle and no event is delivered.
    /// </exception>
    private void BeginRun(CancellationToken cancellationToken)
    {
        if (_running)
        {
            throw new InvalidOperationException(
                "The interpreter is already running content; a device cannot start another run of the same interpreter. " +
                "Create a second PdfContentInterpreter that shares a PdfInterpreterCache to run content from a device callback.");
        }

        // A token that is already cancelled stops the run before anything is delivered or any state is touched
        cancellationToken.ThrowIfCancellationRequested();
        _cancellationToken = cancellationToken;
        _workSinceCancellationCheck = 0;
        _running = true;
        _device.ClearStopRequest();
        _savedStates.Clear();
        _parsedStreams.Clear();
        _inlineImageParameters.Clear();
        _imageInfo = null;
        _dashPatterns.Clear();
        _extGStates.Clear();
        _resources.Clear();
        _forms.Clear();
        _hiddenByOptionalContent.Clear();
        _contentBytes = new Filters.FilterPipeline.DecodeBudget(_options.MaxContentBytes, _options.SharedBudget?.ContentBytes);
        _contentValues = 0;
        _fontBytes = new Filters.FilterPipeline.DecodeBudget(_options.MaxFontBytes, _options.SharedBudget?.FontBytes);

        // Fonts loaded without a stream the limit of an earlier run refused load again with this run's limit
        _cache.RemoveLimitedFonts();
        _state = PdfGraphicsState.Initial;
        _frame = null;
        _operationCount = 0;
        _glyphCount = 0;
        _imageCount = 0;
        _shadingCount = 0;
        _pathSegmentCount = 0;
        _issueCount = 0;
        _issueLimitReported = false;
        _stopped = false;
        _stateDepthReported = false;
        _markedContentDepthReported = false;
        _simpleColorOperatorReported = false;
    }

    /// <summary>
    ///     Releases the per-run state, keeping the font cache.
    /// </summary>
    private void EndRun()
    {
        _savedStates.Clear();
        _parsedStreams.Clear();
        _inlineImageParameters.Clear();
        _imageInfo = null;
        _dashPatterns.Clear();
        _extGStates.Clear();
        _resources.Clear();
        _forms.Clear();
        ReleaseOptionalContent();
        _frame = null;
        _cancellationToken = CancellationToken.None;
        _running = false;
    }

    /// <summary>
    ///     Runs the content a run starts with: a page or an operation list.
    /// </summary>
    /// <param name="scope">The root scope.</param>
    /// <param name="content">The operations and the issues found parsing them.</param>
    /// <param name="resources">The resources, or null.</param>
    /// <param name="resolver">The document.</param>
    /// <param name="initialTransform">The initial CTM.</param>
    /// <param name="boundingBox">The page's crop box, or null.</param>
    /// <param name="group">The page's transparency group, or null.</param>
    private void RunRoot(
        PdfContentScope scope,
        ParsedContent content,
        PdfDictionary? resources,
        IPdfObjectResolver resolver,
        PdfMatrix initialTransform,
        PdfRectangle? boundingBox,
        PdfDictionary? group)
    {
        _state = PdfGraphicsState.Initial with { Transform = initialTransform };
        var frame = new ExecutionFrame(scope, content.Operations, resources, resolver, 0, null);
        var scopeEvent = new PdfContentScopeEvent
        {
            Scope = scope,
            Matrix = initialTransform,
            BoundingBox = boundingBox,
            Group = group,
            Location = new PdfContentLocation(scope, -1),
            State = _state,
        };
        _device.BeginContent(in scopeEvent);
        try
        {
            RunFrame(frame, content);
        }
        catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
        {
            // End the root scope, as a stop does, before the cancellation leaves the run
            _device.EndContent(scopeEvent with { State = _state });
            throw;
        }

        _device.EndContent(scopeEvent with { State = _state });
    }

    /// <summary>
    ///     Runs the operations of one content stream, then closes what the content left open.
    /// </summary>
    /// <remarks>
    ///     When the run is cancelled while the stream runs, what the stream left open is closed first (marked content
    ///     ended and saved states restored, each reported) exactly as when a stop is requested, and the cancellation
    ///     then passes on, so the scopes that enclose the stream can end in their turn, innermost first.
    /// </remarks>
    /// <param name="frame">The content stream's execution state.</param>
    /// <param name="content">
    ///     The parsed content, whose parser issues are reported first, on the content's first execution in the run only.
    /// </param>
    private void RunFrame(ExecutionFrame frame, ParsedContent content)
    {
        // Every content stream (the page, a form, a Type 3 glyph procedure) starts with a poll, so cancellation also
        // ends fan-outs of forms that do little work in each
        _cancellationToken.ThrowIfCancellationRequested();
        var outer = _frame;
        _frame = frame;
        try
        {
            ExecuteFrame(frame, content);
        }
        catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
        {
            CloseFrame(frame);
            _frame = outer;
            throw;
        }

        CloseFrame(frame);
        _frame = outer;
    }

    /// <summary>
    ///     Reports the parser's issues of a content stream and executes its operations until the end or a stop.
    /// </summary>
    /// <param name="frame">The content stream's execution state.</param>
    /// <param name="content">
    ///     The parsed content, whose parser issues are reported first, on the content's first execution in the run only.
    /// </param>
    private void ExecuteFrame(ExecutionFrame frame, ParsedContent content)
    {
        // The parser's issues belong to this content; give them their location. A form drawn many times reports them
        // once, so that a fan-out of forms cannot multiply them
        if (!content.IssuesReported)
        {
            content.IssuesReported = true;
            foreach (var issue in content.Issues)
            {
                DeliverIssue(issue with { Location = new PdfContentLocation(frame.Scope, issue.OperationIndex) });
            }
        }

        for (var index = 0; index < frame.Operations.Count && !_stopped; index++)
        {
            Step(frame, index);
        }
    }

    /// <summary>
    ///     Closes what a content stream left open: marked content it did not end and states it saved without
    ///     restoring.
    /// </summary>
    /// <param name="frame">The content stream's execution state.</param>
    private void CloseFrame(ExecutionFrame frame)
    {
        // Close marked content the stream left open and restore states it saved without restoring; each restored
        // state is reported, so a device that mirrors the saves sees the stack unwind
        frame.OperationIndex = -1;
        CloseOpenMarkedContent(frame);
        while (_savedStates.Count > frame.StateBaseDepth)
        {
            var restored = _savedStates.Pop();
            _state = restored;
            RaiseStateEvent(restored, restore: true, stored: false, applied: true, PdfStateEventCause.FrameEnd);
        }
    }

    /// <summary>
    ///     Executes one operation: counts it against the limit, reports it, checks its operands, dispatches it, and
    ///     reports the result.
    /// </summary>
    /// <param name="frame">The running content.</param>
    /// <param name="index">The index of the operation.</param>
    private void Step(ExecutionFrame frame, int index)
    {
        frame.OperationIndex = index;
        if (!TryCountOperation())
        {
            return;
        }

        // Pass the raw operation on before anything happens, so a device sees every operation
        var operation = frame.Operations[index];
        var known = OperatorTable.TryGet(operation.Operator, out var info);
        var reportOperations = _options.ReportOperations;
        if (reportOperations)
        {
            var operationEvent = new PdfOperationEvent
            {
                Operation = operation,
                IsKnown = known,
                Location = CurrentLocation,
                State = _state,
                MarkedContent = frame.MarkedContent,
            };
            _device.BeforeOperation(in operationEvent);
        }

        var executed = TryExecute(frame, operation, info);

        // Tell a device that asked for it what the operation did; a device that did not ask costs one flag test. An
        // exception of the operation (a device's, or a cancellation) leaves the step without this event
        if (reportOperations && _device.ObservesExecutedOperations)
        {
            var executedEvent = new PdfOperationEvent
            {
                Operation = operation,
                IsKnown = known,
                IsExecuted = executed,
                Location = new PdfContentLocation(frame.Scope, index),
                State = _state,
                MarkedContent = frame.MarkedContent,
            };
            _device.AfterOperation(in executedEvent);
        }
    }

    /// <summary>
    ///     Checks the operands of an operation and dispatches it.
    /// </summary>
    /// <param name="frame">The running content.</param>
    /// <param name="operation">The operation.</param>
    /// <param name="info">The operator's signature, or null when ISO 32000-2 does not define the operator.</param>
    /// <returns><see langword="true"/> when the operation was executed; <see langword="false"/> when it was skipped.</returns>
    private bool TryExecute(ExecutionFrame frame, PdfContentOperation operation, OperatorInfo? info)
    {
        if (info is null)
        {
            // Unknown operators are expected inside a compatibility section and reported elsewhere
            if (frame.CompatibilityDepth == 0)
            {
                Report(PdfContentIssueKind.UnknownOperator, $"The operator {operation.Operator} is not defined by ISO 32000-2; it is passed through.");
            }

            return false;
        }

        // Apply the operand rules: extra leading operands are ignored, missing or mistyped ones skip the operation
        switch (OperatorTable.Check(info, operation.Operands, out var start, GetColorOperandLimit(info, operation.Operator)))
        {
            case OperandCheck.Invalid:
                Report(PdfContentIssueKind.OperandMismatch, $"The operands of {operation.Operator} do not match its signature; the operation is skipped.");
                return false;

            case OperandCheck.TooMany:
                Report(PdfContentIssueKind.OperandMismatch, $"{operation.Operator} has {start} more operands than it takes; the first ones are ignored.");
                break;
        }

        // A long name would make every lookup and every report of the operation cost its length, on each execution
        if (HasLongName(operation.Operands, start))
        {
            Report(PdfContentIssueKind.OperandMismatch, $"{operation.Operator} has a name operand longer than {MaxNameLength} characters; the operation is skipped.");
            return false;
        }

        Execute(info.Family, operation, new Operands(operation.Operands, start));
        return true;
    }

    /// <summary>
    ///     Tells whether an operation uses a name operand longer than <see cref="MaxNameLength"/>.
    /// </summary>
    /// <param name="operands">All operands of the operation.</param>
    /// <param name="start">The index of the first operand used; the signature bounds the number used.</param>
    /// <returns><see langword="true"/> when a used operand is a name longer than the limit.</returns>
    private static bool HasLongName(IReadOnlyList<PdfObject> operands, int start)
    {
        for (var index = start; index < operands.Count; index++)
        {
            if (operands[index] is PdfName { Value.Length: > MaxNameLength })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Counts one unit of work (an operation or an element of a <c>TJ</c> array) against the operation limit,
    ///     stopping the run when the limit is exceeded.
    /// </summary>
    /// <returns><see langword="true"/> when the work may be done; <see langword="false"/> when the run stops.</returns>
    private bool TryCountOperation() => TryCountWork(1);

    /// <summary>
    ///     Counts units of work against the operation limit, stopping the run when the limit is exceeded: an
    ///     operation, an element of a <c>TJ</c> array, or the elements of a dash array or the entries of inline image
    ///     parameters when they are first read in the run.
    /// </summary>
    /// <param name="amount">The number of units.</param>
    /// <returns><see langword="true"/> when the work may be done; <see langword="false"/> when the run stops.</returns>
    private bool TryCountWork(long amount)
    {
        PollCancellation(amount);
        return TryCount(ref _operationCount, amount, _options.MaxOperations, _options.SharedBudget?.Operations, nameof(PdfInterpreterOptions.MaxOperations), "operations (counting the elements of TJ arrays, dash arrays, and inline image parameters) were executed");
    }

    /// <summary>
    ///     Polls the cancellation token once every <see cref="CancellationCheckInterval"/> units of work.
    /// </summary>
    /// <param name="amount">The units of work about to be done.</param>
    /// <exception cref="OperationCanceledException">Thrown when the token of the run is cancelled.</exception>
    private void PollCancellation(long amount)
    {
        _workSinceCancellationCheck += amount;
        if (_workSinceCancellationCheck >= CancellationCheckInterval)
        {
            _workSinceCancellationCheck = 0;
            _cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>
    ///     Counts one shown glyph against the glyph limit, stopping the run when the limit is exceeded.
    /// </summary>
    /// <returns><see langword="true"/> when the glyph may be shown; <see langword="false"/> when the run stops.</returns>
    private bool TryCountGlyph()
    {
        PollCancellation(1);
        return TryCount(ref _glyphCount, 1, _options.MaxGlyphs, _options.SharedBudget?.Glyphs, nameof(PdfInterpreterOptions.MaxGlyphs), "glyphs were shown");
    }

    /// <summary>
    ///     Counts one painted image (XObject or inline) against the image limit, stopping the run when the limit is
    ///     exceeded.
    /// </summary>
    /// <returns><see langword="true"/> when the image may be painted; <see langword="false"/> when the run stops.</returns>
    private bool TryCountImage() => TryCount(ref _imageCount, 1, _options.MaxImages, _options.SharedBudget?.Images, nameof(PdfInterpreterOptions.MaxImages), "images were painted");

    /// <summary>
    ///     Counts one painted shading against the shading limit, stopping the run when the limit is exceeded.
    /// </summary>
    /// <returns><see langword="true"/> when the shading may be painted; <see langword="false"/> when the run stops.</returns>
    private bool TryCountShading() => TryCount(ref _shadingCount, 1, _options.MaxShadings, _options.SharedBudget?.Shadings, nameof(PdfInterpreterOptions.MaxShadings), "shadings were painted");

    /// <summary>
    ///     Counts the segments of a path about to be reported (painted or clipped) against the path segment limit,
    ///     stopping the run when the limit is exceeded.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns><see langword="true"/> when the path may be reported; <see langword="false"/> when the run stops.</returns>
    private bool TryCountPathSegments(PdfPath path) =>
        TryCount(ref _pathSegmentCount, path.Segments.Count, _options.MaxPathSegments, _options.SharedBudget?.PathSegments, nameof(PdfInterpreterOptions.MaxPathSegments), "path segments were reported");

    /// <summary>
    ///     Counts work against a run limit, stopping the run, with one issue naming the limit, when the limit is
    ///     exceeded.
    /// </summary>
    /// <param name="counter">The counter of the limit.</param>
    /// <param name="amount">The amount of work to count.</param>
    /// <param name="limit">The limit.</param>
    /// <param name="shared">The counter of the same limit in the shared budget, or null.</param>
    /// <param name="limitName">The name of the <see cref="PdfInterpreterOptions"/> property that sets the limit.</param>
    /// <param name="what">What is counted, as the end of the sentence "More than <i>limit</i> …".</param>
    /// <returns><see langword="true"/> when the work may be done; <see langword="false"/> when the run stops.</returns>
    private bool TryCount(ref long counter, long amount, long limit, BudgetCounter? shared, string limitName, string what)
    {
        // Once stopped, nothing more is done or reported; a device that asks to stop ends the run without an issue
        if (_stopped)
        {
            return false;
        }

        if (_device.IsStopRequested)
        {
            _stopped = true;
            return false;
        }

        // The run limit is checked first, so work it refuses is not taken from the shared budget; work that is refused
        // is not counted, so the counters are what was done
        var withinRunLimit = counter + amount <= limit;
        if (withinRunLimit && (shared is null || shared.TryTake(amount)))
        {
            counter += amount;
            return true;
        }

        // The stop is reported even past the issue limit, so the caller always learns that the run is incomplete
        _stopped = true;
        var reported = withinRunLimit ? shared!.Total : limit;
        var scope = withinRunLimit ? " in the shared budget" : string.Empty;
        DeliverIssue(
            CreateIssue(PdfContentIssueKind.OperationLimitReached, $"More than {reported} {what}{scope}; the run stops here.") with
            {
                LimitName = limitName,
                LimitValue = reported,
            },
            always: true);
        return false;
    }

    /// <summary>
    ///     Dispatches an operation to the handler of its family.
    /// </summary>
    /// <param name="family">The operator family.</param>
    /// <param name="operation">The operation.</param>
    /// <param name="operands">The operands to use.</param>
    private void Execute(OperatorFamily family, PdfContentOperation operation, Operands operands)
    {
        switch (family)
        {
            case OperatorFamily.GraphicsState:
                ExecuteGraphicsState(operation.Operator, operands);
                break;

            case OperatorFamily.Color:
                // Uncolored content (after d1, in a PaintType 2 cell) takes its color from the invoker: the
                // operators are ignored by definition, not as a defect
                if (!Frame.ColorsLocked)
                {
                    ExecuteColor(operation.Operator, operands);
                }

                break;

            case OperatorFamily.PathConstruction:
                ExecutePathConstruction(operation.Operator, operands);
                break;

            case OperatorFamily.PathPainting:
                ExecutePathPainting(operation.Operator);
                break;

            case OperatorFamily.Clipping:
                Frame.PendingClip = operation.Operator == "W*" ? PdfFillRule.EvenOdd : PdfFillRule.NonZeroWinding;
                break;

            case OperatorFamily.TextObject:
                ExecuteTextObject(operation.Operator);
                break;

            case OperatorFamily.TextState:
                ExecuteTextState(operation.Operator, operands);
                break;

            case OperatorFamily.TextPositioning:
                ExecuteTextPositioning(operation.Operator, operands);
                break;

            case OperatorFamily.TextShowing:
                ExecuteTextShowing(operation.Operator, operands);
                break;

            case OperatorFamily.Type3Glyph:
                ExecuteGlyphMetrics(operation.Operator);
                break;

            case OperatorFamily.XObject:
                ExecuteXObject(operands.Name(0));
                break;

            case OperatorFamily.InlineImage:
                ExecuteInlineImage(operation);
                break;

            case OperatorFamily.Shading:
                ExecuteShading(operands.Name(0));
                break;

            case OperatorFamily.MarkedContent:
                ExecuteMarkedContent(operation.Operator, operands);
                break;

            default:
                ExecuteCompatibility(operation.Operator);
                break;
        }
    }

    /// <summary>
    ///     Gets the running content stream.
    /// </summary>
    private ExecutionFrame Frame => _frame ?? throw new InvalidOperationException("No content is running.");

    /// <summary>
    ///     Gets the location of the operation being executed.
    /// </summary>
    private PdfContentLocation CurrentLocation => new(Frame.Scope, Frame.OperationIndex);

    /// <summary>
    ///     Reports an issue at the operation being executed.
    /// </summary>
    /// <param name="kind">The kind of defect.</param>
    /// <param name="message">The description and how it was handled.</param>
    private void Report(PdfContentIssueKind kind, string message) => DeliverIssue(CreateIssue(kind, message));

    /// <summary>
    ///     Reports an issue at the operation being executed, with a code finer than its kind.
    /// </summary>
    /// <param name="kind">The kind of defect.</param>
    /// <param name="message">The description and how it was handled.</param>
    /// <param name="code">The code, one of the constants of <see cref="PdfErrorCodes"/>.</param>
    private void Report(PdfContentIssueKind kind, string message, string code) =>
        DeliverIssue(CreateIssue(kind, message) with { Code = code });

    /// <summary>
    ///     Reports an issue at the operation being executed that is about an exhausted option limit.
    /// </summary>
    /// <param name="kind">The kind of defect.</param>
    /// <param name="message">The description and how it was handled.</param>
    /// <param name="limitName">The name of the option that holds the limit.</param>
    /// <param name="limitValue">The configured value of the limit.</param>
    private void ReportLimit(PdfContentIssueKind kind, string message, string limitName, long limitValue) =>
        DeliverIssue(CreateIssue(kind, message) with { LimitName = limitName, LimitValue = limitValue });

    /// <summary>
    ///     Reports an issue about a named resource at the operation being executed.
    /// </summary>
    /// <param name="kind">The kind of defect.</param>
    /// <param name="message">The description and how it was handled.</param>
    /// <param name="code">The code, one of the constants of <see cref="PdfErrorCodes"/>.</param>
    /// <param name="category">The resource category, such as <c>Font</c> or <c>XObject</c>.</param>
    /// <param name="name">The resource name.</param>
    private void ReportResource(PdfContentIssueKind kind, string message, string code, string category, PdfName name) =>
        DeliverIssue(CreateIssue(kind, message) with { Code = code, ResourceCategory = category, ResourceName = name });

    /// <summary>
    ///     Creates an issue located at the operation being executed.
    /// </summary>
    /// <param name="kind">The kind of defect.</param>
    /// <param name="message">The description and how it was handled.</param>
    /// <returns>The issue.</returns>
    private PdfContentIssue CreateIssue(PdfContentIssueKind kind, string message)
    {
        var frame = Frame;
        var index = frame.OperationIndex;
        var offset = index >= 0 && index < frame.Operations.Count ? frame.Operations[index].Offset : -1;
        return new PdfContentIssue(kind, message, offset, index) { Location = new PdfContentLocation(frame.Scope, index) };
    }

    /// <summary>
    ///     Passes an issue to the device, counting it against the issue limit: past the limit, the limit is reported
    ///     once and later issues are dropped.
    /// </summary>
    /// <param name="issue">The located issue.</param>
    /// <param name="always">Whether the issue is passed on even past the limit (the stop of the run).</param>
    private void DeliverIssue(PdfContentIssue issue, bool always = false)
    {
        if (always || _issueCount < _options.MaxIssues)
        {
            _issueCount++;
            _device.ReportIssue(issue);
            return;
        }

        if (!_issueLimitReported)
        {
            _issueLimitReported = true;
            _device.ReportIssue(issue with
            {
                Kind = PdfContentIssueKind.IssueLimitReached,
                Code = PdfErrorCodes.LimitIssues,
                Message = $"More than {_options.MaxIssues} issues were found; later issues are not reported.",
                Font = null,
                FontResourceName = null,
                ResourceCategory = null,
                ResourceName = null,
                LimitName = nameof(PdfInterpreterOptions.MaxIssues),
                LimitValue = _options.MaxIssues,
            });
        }
    }

    /// <summary>
    ///     Reads an entry of a dictionary as a given type, following references, without throwing for damaged
    ///     objects.
    /// </summary>
    /// <typeparam name="T">The expected type.</typeparam>
    /// <param name="dictionary">The dictionary, or null.</param>
    /// <param name="key">The key.</param>
    /// <param name="resolver">The document.</param>
    /// <returns>The value, or null when absent, of another type, or unreadable.</returns>
    private static T? TryGetEntry<T>(PdfDictionary? dictionary, string key, IPdfObjectResolver resolver)
        where T : PdfObject
    {
        try
        {
            return dictionary?.Get<T>(key, resolver);
        }
        catch (PdfException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Resolves a value, without throwing for damaged objects.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <returns>The resolved value, or <see cref="PdfNull.Instance"/> when it is absent or unreadable.</returns>
    private PdfObject TryResolve(PdfObject? value) => TryResolve(Frame.Resolver, value);

    /// <summary>
    ///     Resolves a value through a given document, without throwing for damaged objects.
    /// </summary>
    /// <param name="resolver">The document.</param>
    /// <param name="value">The value, or null.</param>
    /// <returns>The resolved value, or <see cref="PdfNull.Instance"/> when it is absent or unreadable.</returns>
    private static PdfObject TryResolve(IPdfObjectResolver resolver, PdfObject? value)
    {
        try
        {
            return resolver.Resolve(value);
        }
        catch (PdfException)
        {
            return PdfNull.Instance;
        }
    }

    /// <summary>
    ///     Looks up a named resource of the running content, reporting a missing or unreadable one.
    /// </summary>
    /// <remarks>
    ///     A resource is looked up once per resource dictionary, category, and name in a run, so an operation that
    ///     names a resource and runs many times costs one cache lookup each time; a missing resource is reported on
    ///     each execution.
    /// </remarks>
    /// <param name="category">The resource category, such as <c>Font</c> or <c>XObject</c>.</param>
    /// <param name="name">The resource name.</param>
    /// <param name="objectId">The identifier of the resource object when the entry is a reference; otherwise null.</param>
    /// <returns>The resource with its references resolved, or null when it is missing (an issue is reported).</returns>
    private PdfObject? LookupResource(string category, PdfName name, out PdfObjectId? objectId)
    {
        var frame = Frame;
        var key = new ResourceKey(frame.Resources, category, name);
        if (!_resources.TryGetValue(key, out var resource))
        {
            resource = ResourceLookup.Read(frame.Resources, frame.Resolver, category, name);
            _resources[key] = resource;
        }

        objectId = resource.ObjectId;
        if (resource.Value is not null)
        {
            return resource.Value;
        }

        ReportResource(PdfContentIssueKind.MissingResource, resource.Problem!, resource.Code, category, name);
        return null;
    }

    /// <summary>
    ///     The key of a resource lookup: the resource dictionary (by identity), the category, and the name.
    /// </summary>
    /// <param name="Resources">The resource dictionary, or null.</param>
    /// <param name="Category">The category.</param>
    /// <param name="Name">The name.</param>
    private readonly record struct ResourceKey(PdfDictionary? Resources, string Category, PdfName Name)
    {
        /// <summary>
        ///     Compares two keys: the same dictionary instance, category, and name.
        /// </summary>
        /// <param name="other">The other key.</param>
        /// <returns><see langword="true"/> when the keys are equal.</returns>
        public bool Equals(ResourceKey other) =>
            ReferenceEquals(Resources, other.Resources) && string.Equals(Category, other.Category, StringComparison.Ordinal) && Name.Equals(other.Name);

        /// <summary>
        ///     Gets a hash code from the dictionary's identity, the category, and the name.
        /// </summary>
        /// <returns>The hash code.</returns>
        public override int GetHashCode() =>
            HashCode.Combine(Resources is null ? 0 : RuntimeHelpers.GetHashCode(Resources), StringComparer.Ordinal.GetHashCode(Category), Name);
    }

    /// <summary>
    ///     Gets the operations of a form XObject or glyph procedure, parsing the stream once per run.
    /// </summary>
    /// <param name="stream">The content stream.</param>
    /// <param name="category">The resource category of the stream (<c>XObject</c> for a form), or null.</param>
    /// <param name="content">The operations and parser issues.</param>
    /// <returns><see langword="true"/> when the stream could be decoded and parsed; false after reporting why not.</returns>
    private bool TryGetContent(PdfStream stream, string? category, out ParsedContent content)
    {
        if (_parsedStreams.TryGetValue(stream, out content!))
        {
            if (content.Failure is null)
            {
                return true;
            }

            DeliverIssue(ApplyFailure(CreateIssue(PdfContentIssueKind.UnreadableContent, content.Failure.Message), content.Failure, category));
            return false;
        }

        // Decode and parse once per run, charged to the run's content budgets; a failure is kept, so a stream drawn
        // many times is not decoded again
        try
        {
            content = ParseCharged(stream.DecodeCompletely(Frame.Resolver, _contentBytes));
            _parsedStreams[stream] = content;
            return true;
        }
        catch (PdfException ex)
        {
            var failure = DescribeFailure("The content stream cannot be read and is skipped", ex);
            _parsedStreams[stream] = new ParsedContent([], []) { Failure = failure };
            DeliverIssue(ApplyFailure(CreateIssue(PdfContentIssueKind.UnreadableContent, failure.Message), failure, category));
            content = new ParsedContent([], []);
            return false;
        }
    }

    /// <summary>
    ///     Parses decoded content, charging its parsed values to the run's parsed content budget.
    /// </summary>
    /// <param name="data">The decoded content.</param>
    /// <returns>The operations and the parser's issues.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the operations exceed what the budget has left (which is then spent), or the calling thread
    ///     runs out of stack space for nested operands.
    /// </exception>
    private ParsedContent ParseCharged(ReadOnlyMemory<byte> data)
    {
        var shared = _options.SharedBudget?.ContentValues;
        var remaining = shared is null
            ? _options.MaxContentValues - _contentValues
            : Math.Min(_options.MaxContentValues - _contentValues, shared.Remaining);
        var parser = new PdfContentParser(data, remaining);
        ParsedContent content;
        try
        {
            content = new ParsedContent(parser.ReadAll(), parser.Issues);
        }
        catch (PdfFormatException) when (parser.IsValueLimitExceeded)
        {
            // The content needs more than the run has left: what is left is spent, so later streams do not parse
            // up to the limit again
            ChargeContentValues(remaining);
            throw CreateContentValuesException(remaining);
        }

        // Another thread sharing the budget may have taken what the content needed since the limit was read
        if (!ChargeContentValues(parser.ValuesUsed))
        {
            throw CreateContentValuesException(remaining);
        }

        return content;
    }

    /// <summary>
    ///     Charges parsed value units to the run and to the shared budget.
    /// </summary>
    /// <param name="units">The units.</param>
    /// <returns><see langword="true"/> when all the units were charged; <see langword="false"/> when the shared budget had less left.</returns>
    private bool ChargeContentValues(long units)
    {
        var granted = _options.SharedBudget?.ContentValues.TakeUpTo(units) ?? units;
        _contentValues += granted;
        return granted == units;
    }

    /// <summary>
    ///     Creates the exception of content whose operations need more parsed value units than are left.
    /// </summary>
    /// <param name="remaining">The units that were left.</param>
    /// <returns>The exception.</returns>
    private PdfFormatException CreateContentValuesException(long remaining) =>
        new(
            IsContentValuesSharedSpent
                ? $"Its operations need more than the {remaining} parsed value units left of the shared budget's {_options.SharedBudget!.ContentValues.Total} (MaxContentValues)."
                : $"Its operations need more than the {remaining} parsed value units left of the run's limit of {_options.MaxContentValues} (MaxContentValues).")
        {
            Code = PdfErrorCodes.LimitExceeded,
        };

    /// <summary>
    ///     Gets a value indicating whether the parsed value units of the shared budget, not the run's own limit, are spent.
    /// </summary>
    private bool IsContentValuesSharedSpent =>
        _contentValues < _options.MaxContentValues && _options.SharedBudget?.ContentValues.Remaining == 0;

    /// <summary>
    ///     The operations of a content stream with the issues found parsing them.
    /// </summary>
    /// <param name="Operations">The operations.</param>
    /// <param name="Issues">The parser's issues, without locations.</param>
    private sealed record ParsedContent(IReadOnlyList<PdfContentOperation> Operations, IReadOnlyList<PdfContentIssue> Issues)
    {
        /// <summary>
        ///     Gets or sets a value indicating whether the parser's issues have been reported in the current run.
        /// </summary>
        public bool IssuesReported { get; set; }

        /// <summary>
        ///     Gets the reason the stream cannot be read, or null when it was read.
        /// </summary>
        public ContentFailure? Failure { get; init; }
    }

    /// <summary>
    ///     Why content cannot be read: the message, and the code and limit when a limit was spent.
    /// </summary>
    /// <param name="Message">The description.</param>
    /// <param name="Code">The code of the failure when it is finer than <see cref="PdfErrorCodes.ContentUnreadable"/>, or null.</param>
    /// <param name="LimitName">The name of the option whose limit was spent, or null.</param>
    /// <param name="LimitValue">The configured value of the limit, or null.</param>
    private sealed record ContentFailure(string Message, string? Code, string? LimitName, long? LimitValue);

    /// <summary>
    ///     Describes why content cannot be read, naming the limit when the cause is a spent budget.
    /// </summary>
    /// <param name="prefix">The start of the message.</param>
    /// <param name="exception">The exception that stopped decoding or parsing.</param>
    /// <returns>The failure; a decoded-size overflow has <see cref="PdfErrorCodes.LimitDecodedSize"/> and the limit
    /// <c>MaxContentBytes</c>, and a spent parsed-value budget <see cref="PdfErrorCodes.LimitExceeded"/> and <c>MaxContentValues</c>.</returns>
    private ContentFailure DescribeFailure(string prefix, PdfException exception)
    {
        var message = $"{prefix}: {exception.Message}{DescribeSpentBudget()}";
        if (exception.Code == PdfErrorCodes.LimitDecodedSize)
        {
            var bytesLimit = _contentBytes.IsSharedSpent ? _options.SharedBudget!.ContentBytes.Total : _options.MaxContentBytes;
            return new ContentFailure(message, exception.Code, nameof(PdfInterpreterOptions.MaxContentBytes), bytesLimit);
        }

        if (exception.Code != PdfErrorCodes.LimitExceeded)
        {
            return new ContentFailure(message, null, null, null);
        }

        if (_contentValues >= _options.MaxContentValues)
        {
            return new ContentFailure(message, exception.Code, nameof(PdfInterpreterOptions.MaxContentValues), _options.MaxContentValues);
        }

        return IsContentValuesSharedSpent
            ? new ContentFailure(message, exception.Code, nameof(PdfInterpreterOptions.MaxContentValues), _options.SharedBudget!.ContentValues.Total)
            : new ContentFailure(message, null, null, null);
    }

    /// <summary>
    ///     Sets the code, limit, and resource category of a failure on an issue about content that cannot be read.
    /// </summary>
    /// <param name="issue">The issue.</param>
    /// <param name="failure">The failure.</param>
    /// <param name="category">The resource category of the stream, or null.</param>
    /// <returns>The issue with the failure's code and limit.</returns>
    private static PdfContentIssue ApplyFailure(PdfContentIssue issue, ContentFailure failure, string? category)
    {
        var result = issue with { LimitName = failure.LimitName, LimitValue = failure.LimitValue, ResourceCategory = category };
        return failure.Code is { } code ? result with { Code = code } : result;
    }

    /// <summary>
    ///     Describes a spent content budget, for the issue of content that cannot be read.
    /// </summary>
    /// <returns>A sentence naming the spent limit, or an empty string when neither limit is spent.</returns>
    private string DescribeSpentBudget()
    {
        if (_contentBytes.Remaining == 0)
        {
            return _contentBytes.IsSharedSpent
                ? $" The shared budget's {_options.SharedBudget!.ContentBytes.Total} decoded content bytes (MaxContentBytes) are spent."
                : $" The run's limit of {_options.MaxContentBytes} decoded content bytes (MaxContentBytes) is spent.";
        }

        if (_contentValues >= _options.MaxContentValues)
        {
            return $" The run's limit of {_options.MaxContentValues} parsed content value units (MaxContentValues) is spent.";
        }

        return IsContentValuesSharedSpent
            ? $" The shared budget's {_options.SharedBudget!.ContentValues.Total} parsed content value units (MaxContentValues) are spent."
            : string.Empty;
    }

    /// <summary>
    ///     The operands of an operation that the operand rules selected.
    /// </summary>
    /// <param name="list">All operands of the operation.</param>
    /// <param name="start">The index of the first operand used.</param>
    private readonly struct Operands(IReadOnlyList<PdfObject> list, int start)
    {
        /// <summary>
        ///     Gets the number of operands used.
        /// </summary>
        public int Count => list.Count - start;

        /// <summary>
        ///     Gets an operand.
        /// </summary>
        /// <param name="index">The index among the operands used.</param>
        /// <returns>The operand.</returns>
        public PdfObject Get(int index) => list[start + index];

        /// <summary>
        ///     Gets an operand the signature guarantees to be a number.
        /// </summary>
        /// <param name="index">The index among the operands used.</param>
        /// <returns>The value.</returns>
        public double Number(int index) => ((PdfNumber)list[start + index]).ToDouble();

        /// <summary>
        ///     Gets an operand the signature guarantees to be a name.
        /// </summary>
        /// <param name="index">The index among the operands used.</param>
        /// <returns>The name.</returns>
        public PdfName Name(int index) => (PdfName)list[start + index];

        /// <summary>
        ///     Copies the operands used.
        /// </summary>
        /// <returns>A new array.</returns>
        public PdfObject[] ToArray()
        {
            var values = new PdfObject[Count];
            for (var index = 0; index < values.Length; index++)
            {
                values[index] = Get(index);
            }

            return values;
        }
    }

    /// <summary>
    ///     The execution state of one running content stream: what is not part of the graphics state.
    /// </summary>
    /// <param name="scope">The content's scope.</param>
    /// <param name="operations">The operations.</param>
    /// <param name="resources">The resources, or null.</param>
    /// <param name="resolver">The document.</param>
    /// <param name="stateBaseDepth">The number of saved states when the content starts; <c>Q</c> cannot restore below it.</param>
    /// <param name="markedContent">The marked content open when the content starts; <c>EMC</c> cannot close it.</param>
    private sealed class ExecutionFrame(
        PdfContentScope scope,
        IReadOnlyList<PdfContentOperation> operations,
        PdfDictionary? resources,
        IPdfObjectResolver resolver,
        int stateBaseDepth,
        PdfMarkedContent? markedContent)
    {
        /// <summary>
        ///     Gets the content's scope.
        /// </summary>
        public PdfContentScope Scope { get; } = scope;

        /// <summary>
        ///     Gets the operations.
        /// </summary>
        public IReadOnlyList<PdfContentOperation> Operations { get; } = operations;

        /// <summary>
        ///     Gets the resources, or null.
        /// </summary>
        public PdfDictionary? Resources { get; } = resources;

        /// <summary>
        ///     Gets the document.
        /// </summary>
        public IPdfObjectResolver Resolver { get; } = resolver;

        /// <summary>
        ///     Gets the number of saved states when the content started.
        /// </summary>
        public int StateBaseDepth { get; } = stateBaseDepth;

        /// <summary>
        ///     Gets the marked content open when the content started.
        /// </summary>
        public PdfMarkedContent? MarkedContentBase { get; } = markedContent;

        /// <summary>
        ///     Gets or sets the innermost open marked content.
        /// </summary>
        public PdfMarkedContent? MarkedContent { get; set; } = markedContent;

        /// <summary>
        ///     Gets the current path.
        /// </summary>
        public PathBuilder Path { get; } = new();

        /// <summary>
        ///     Gets the text matrices.
        /// </summary>
        public TextPositioner Text { get; } = new();

        /// <summary>
        ///     Gets or sets the index of the operation being executed (-1 outside operations).
        /// </summary>
        public int OperationIndex { get; set; } = -1;

        /// <summary>
        ///     Gets or sets a value indicating whether a text object (<c>BT</c>) is open.
        /// </summary>
        public bool InText { get; set; }

        /// <summary>
        ///     Gets or sets the clipping rule <c>W</c> or <c>W*</c> marked for the next painting operator, or null.
        /// </summary>
        public PdfFillRule? PendingClip { get; set; }

        /// <summary>
        ///     Gets the glyph events of text shown in a clipping rendering mode in the current text object.
        /// </summary>
        public List<PdfGlyphEvent> TextClip { get; } = [];

        /// <summary>
        ///     Gets or sets the number of <c>q</c> beyond the depth limit not yet restored.
        /// </summary>
        public int ExcessSaves { get; set; }

        /// <summary>
        ///     Gets or sets a value indicating whether the color operators are ignored: after <c>d1</c> in a Type 3
        ///     glyph procedure and in an uncolored tiling pattern cell run directly (ISO 32000-2 §9.6.5, §8.7.3.3).
        /// </summary>
        public bool ColorsLocked { get; set; }

        /// <summary>
        ///     Gets or sets the number of marked-content sequences beyond the depth limit not yet ended.
        /// </summary>
        public int ExcessMarkedContent { get; set; }

        /// <summary>
        ///     Gets or sets the nesting of compatibility sections (<c>BX</c>).
        /// </summary>
        public int CompatibilityDepth { get; set; }
    }
}
