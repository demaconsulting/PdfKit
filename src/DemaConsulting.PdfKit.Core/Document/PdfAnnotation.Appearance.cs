using DemaConsulting.PdfKit.Interpretation;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The appearance member of <see cref="PdfAnnotation"/>: selecting the appearance stream of an annotation and
///     mapping it into the annotation's rectangle (ISO 32000-2 §12.5.5).
/// </summary>
public partial class PdfAnnotation
{
    /// <summary>
    ///     The name of the appearance dictionary entry.
    /// </summary>
    private static readonly PdfName AppearanceKey = new("AP");

    /// <summary>
    ///     The name of the appearance state entry.
    /// </summary>
    private static readonly PdfName AppearanceStateKey = new("AS");

    /// <summary>
    ///     The name of the appearance state that means "not on", which viewers draw as nothing when it has no stream.
    /// </summary>
    private const string OffState = "Off";

    /// <summary>
    ///     Selects the appearance stream the annotation shows and maps it into the annotation's rectangle.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Selection follows the standard: the annotation's <c>/AP</c> dictionary has an entry for each kind
    ///         (<c>/N</c> normal, <c>/R</c> rollover, <c>/D</c> down). An entry that is a stream is the appearance. An
    ///         entry that is a dictionary of states is indexed by the annotation's <c>/AS</c> name. Without
    ///         <c>/AS</c>, a widget of a form field takes the state its field's value names, and any annotation then
    ///         falls back to the state <c>Off</c>; an annotation whose states offer none of these has no usable
    ///         appearance. A rollover or down appearance that is missing is replaced by the normal one
    ///         (<see cref="PdfAppearance.IsFallback"/>). An annotation in the state <c>Off</c> that has no <c>Off</c>
    ///         stream shows nothing, which is "no appearance", not a defect.
    ///     </para>
    ///     <para>
    ///         The geometry is Algorithm 8.1 of the standard: the corners of the form's <c>/BBox</c> are transformed by
    ///         its <c>/Matrix</c>, the smallest upright rectangle that contains them is fitted to the annotation's
    ///         <c>/Rect</c> by a translation and a scaling (<see cref="PdfAppearance.FitMatrix"/>), and the form's
    ///         matrix followed by that fit is the map from the form's space to the page
    ///         (<see cref="PdfAppearance.FormToPageMatrix"/>). A bounding box or rectangle without area, a missing or
    ///         invalid <c>/BBox</c>, and coordinates that overflow make the appearance unusable instead of dividing by
    ///         zero. <see cref="PdfAnnotationFlags.NoRotate"/> and <see cref="PdfAnnotationFlags.NoZoom"/> are not
    ///         applied.
    ///     </para>
    ///     <para>
    ///         Reading never throws for malformed data. Reads the annotation's dictionaries from its document, and its
    ///         form field when the annotation is a widget without <c>/AS</c>; nothing is cached. Thread-safe as far as
    ///         the document is.
    ///     </para>
    /// </remarks>
    /// <param name="kind">The kind of appearance; <see cref="PdfAppearanceKind.Normal"/> by default.</param>
    /// <returns>The appearance, or null when the annotation has none or it cannot be used.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="kind"/> is not a defined value.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfAppearance? GetAppearance(PdfAppearanceKind kind = PdfAppearanceKind.Normal) =>
        SelectAppearance(kind, out _);

    /// <summary>
    ///     Selects the appearance stream the annotation shows, maps it into the annotation's rectangle, and says why an
    ///     appearance that exists cannot be used.
    /// </summary>
    /// <remarks>
    ///     Everything is as in <see cref="GetAppearance"/>. The issue tells a defect (an appearance whose state is
    ///     missing, whose <c>/BBox</c> is invalid or without area, or whose rectangle has no area) from "this annotation
    ///     simply has no appearance" (no <c>/AP</c> entry for the kind), which a caller that audits a document wants to
    ///     report differently: the result has no issue when an appearance is returned or when the annotation has no
    ///     appearance entry for the kind (and no normal one to fall back to), and one
    ///     <see cref="PdfIssueKind.AnnotationAppearance"/> issue otherwise. The issue names the annotation by its
    ///     <see cref="ObjectId"/> and, in its context, <c>annotationIndex</c>; it has no page index, because an
    ///     annotation does not know its page.
    /// </remarks>
    /// <param name="kind">The kind of appearance; <see cref="PdfAppearanceKind.Normal"/> by default.</param>
    /// <returns>
    ///     The appearance, or null when the annotation has none or it cannot be used, and the issue that says why when
    ///     an existing appearance is unusable.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="kind"/> is not a defined value.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfReadResult<PdfAppearance?, PdfIssue> ReadAppearance(PdfAppearanceKind kind = PdfAppearanceKind.Normal)
    {
        var appearance = SelectAppearance(kind, out var problem);
        IReadOnlyList<PdfIssue> issues = problem is null ? [] : [CreateDefect(null, problem)];
        return new PdfReadResult<PdfAppearance?, PdfIssue>(appearance, issues);
    }

    /// <summary>
    ///     Creates the issue for an appearance of this annotation that cannot be used or run.
    /// </summary>
    /// <param name="pageIndex">The zero-based index of the page, or null when the caller does not know it.</param>
    /// <param name="problem">What is wrong with its appearance.</param>
    /// <returns>An <see cref="PdfIssueKind.AnnotationAppearance"/> warning that names the annotation.</returns>
    internal PdfIssue CreateDefect(int? pageIndex, string problem)
    {
        var index = Index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return new PdfIssue(
            PdfIssueKind.AnnotationAppearance,
            PdfIssueSeverity.Warning,
            $"{Subtype?.Value ?? "untyped"} annotation {index}: {problem}")
        {
            PageIndex = pageIndex,
            ObjectId = ObjectId,
            Context = IssueFactory.CreateContext("annotationIndex", index),
        };
    }

    /// <summary>
    ///     Selects the appearance stream and maps it into the annotation's rectangle.
    /// </summary>
    /// <param name="kind">The kind of appearance.</param>
    /// <param name="problem">
    ///     Receives null when an appearance is returned or when the annotation has no appearance entry for the kind;
    ///     otherwise a description of why the existing appearance is unusable.
    /// </param>
    /// <returns>The appearance, or null when the annotation has none or it cannot be used.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="kind"/> is not a defined value.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfAppearance? SelectAppearance(PdfAppearanceKind kind, out string? problem)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "The appearance kind is not a defined value.");
        }

        problem = null;

        // The appearance dictionary; an annotation without one has no appearance
        if (NameTreeReader.TryResolve(Dictionary.Get(AppearanceKey), _resolver) is not PdfDictionary appearances)
        {
            return null;
        }

        // The requested kind first; a missing rollover or down appearance is replaced by the normal one
        var selection = Select(appearances, kind, out var reason);
        var isFallback = false;
        if (selection is null && kind != PdfAppearanceKind.Normal)
        {
            selection = Select(appearances, PdfAppearanceKind.Normal, out var normalReason);
            isFallback = selection is not null;
            reason ??= normalReason;
        }

        if (selection is not { } chosen)
        {
            problem = reason;
            return null;
        }

        // Map the form into the rectangle
        return Fit(chosen, isFallback ? PdfAppearanceKind.Normal : kind, isFallback, out problem);
    }

    /// <summary>
    ///     Selects the stream of one kind of appearance.
    /// </summary>
    /// <param name="appearances">The <c>/AP</c> dictionary.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="reason">Receives why an existing entry cannot be used, or null.</param>
    /// <returns>The stream with its identifier and state, or null when the kind has no usable stream.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private Selection? Select(PdfDictionary appearances, PdfAppearanceKind kind, out string? reason)
    {
        reason = null;
        var key = kind switch
        {
            PdfAppearanceKind.Rollover => "R",
            PdfAppearanceKind.Down => "D",
            _ => "N",
        };

        // The entry is a stream, or a dictionary of states
        if (appearances.Get(key) is not { } entry)
        {
            return null;
        }

        switch (NameTreeReader.TryResolve(entry, _resolver))
        {
            case PdfStream stream:
                return new Selection(stream, (entry as PdfReference)?.Id, null);
            case PdfDictionary states:
                return SelectState(states, key, out reason);
            default:
                reason = $"The /{key} appearance is neither a stream nor a dictionary of states.";
                return null;
        }
    }

    /// <summary>
    ///     Selects the stream of the state an annotation shows from a dictionary of states.
    /// </summary>
    /// <param name="states">The dictionary of states.</param>
    /// <param name="key">The name of the appearance entry, for messages.</param>
    /// <param name="reason">Receives why no state can be used, or null.</param>
    /// <returns>The stream with its identifier and state, or null when there is none.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private Selection? SelectState(PdfDictionary states, string key, out string? reason)
    {
        reason = null;

        // /AS names the state; the state Off without a stream is how a check box is drawn as nothing
        if (NameTreeReader.TryResolve(Dictionary.Get(AppearanceStateKey), _resolver) is PdfName { Value: var name })
        {
            if (TryGetState(states, name) is { } named)
            {
                return named;
            }

            reason = name == OffState ? null : $"The appearance state /{name} has no stream in the /{key} dictionary.";
            return null;
        }

        // Without /AS: the state the field's value names (a widget of a form field), then Off
        var fieldState = (_document?.Form?.FindWidgetByDictionary(Dictionary))?.Field.ButtonState;
        if (fieldState is not null && TryGetState(states, fieldState) is { } byValue)
        {
            return byValue;
        }

        if (TryGetState(states, OffState) is { } off)
        {
            return off;
        }

        reason = $"The annotation has no /AS and the /{key} dictionary has no state its field names or Off.";
        return null;
    }

    /// <summary>
    ///     Finds the stream of one state of a dictionary of states.
    /// </summary>
    /// <param name="states">The dictionary of states.</param>
    /// <param name="state">The state name.</param>
    /// <returns>The stream with its identifier and the state, or null when the state is missing or not a stream.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private Selection? TryGetState(PdfDictionary states, string state) =>
        states.Get(state) is { } entry && NameTreeReader.TryResolve(entry, _resolver) is PdfStream stream
            ? new Selection(stream, (entry as PdfReference)?.Id, state)
            : null;

    /// <summary>
    ///     Maps a selected appearance stream into the annotation's rectangle (Algorithm 8.1 of ISO 32000-2 §12.5.5).
    /// </summary>
    /// <param name="selection">The selected stream.</param>
    /// <param name="kind">The kind the appearance belongs to.</param>
    /// <param name="isFallback">Whether the appearance stands in for a missing kind.</param>
    /// <param name="problem">Receives why the appearance cannot be mapped, or null.</param>
    /// <returns>The appearance, or null when its geometry is unusable.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfAppearance? Fit(Selection selection, PdfAppearanceKind kind, bool isFallback, out string? problem)
    {
        problem = null;
        var form = selection.Stream.Dictionary;

        // The bounding box is required and must be four finite numbers
        PdfRectangle box;
        try
        {
            if (!PdfRectangle.TryRead(form.Get("BBox"), _resolver, out box))
            {
                problem = "The appearance has no valid /BBox of four numbers.";
                return null;
            }
        }
        catch (Exception exception) when (exception is PdfException or ArgumentException)
        {
            problem = "The appearance has no valid /BBox of four numbers.";
            return null;
        }

        // Step 1 of the algorithm: the bounding box after the form's matrix, and the upright box around it
        var matrix = PdfContentInterpreter.ReadMatrixEntry(form.Get("Matrix"), _resolver);
        if (!PdfQuadrilateral.TryCreate(matrix, box.Left, box.Bottom, box.Right, box.Top, out var transformed))
        {
            problem = "The appearance matrix moves the bounding box out of range.";
            return null;
        }

        var upright = transformed.GetBounds();
        if (!HasArea(upright))
        {
            problem = "The appearance bounding box has no area after its matrix.";
            return null;
        }

        if (!HasArea(Rectangle))
        {
            problem = "The annotation rectangle has no area.";
            return null;
        }

        // Step 2: translate the upright box to the origin, scale it to the rectangle, and translate it to the rectangle
        var scaleX = Rectangle.Width / upright.Width;
        var scaleY = Rectangle.Height / upright.Height;
        if (!TextPositioner.TryCreate(scaleX, 0, 0, scaleY, Rectangle.Left - (upright.Left * scaleX), Rectangle.Bottom - (upright.Bottom * scaleY), out var fit) ||
            !TextPositioner.TryMultiply(matrix, fit, out var formToPage))
        {
            problem = "The appearance cannot be fitted to the annotation rectangle without overflow.";
            return null;
        }

        return new PdfAppearance(
            selection.Stream,
            selection.Id,
            kind,
            isFallback,
            selection.State,
            new PdfAppearance.FitGeometry(box, matrix, Rectangle, fit, formToPage, transformed));
    }

    /// <summary>
    ///     Tells whether a rectangle has a positive, finite width and height.
    /// </summary>
    /// <param name="rectangle">The rectangle.</param>
    /// <returns><see langword="true"/> when both sizes are positive and finite.</returns>
    private static bool HasArea(PdfRectangle rectangle) =>
        double.IsFinite(rectangle.Width) && double.IsFinite(rectangle.Height) && rectangle.Width > 0 && rectangle.Height > 0;

    /// <summary>
    ///     An appearance stream selected from the <c>/AP</c> dictionary.
    /// </summary>
    /// <param name="Stream">The stream.</param>
    /// <param name="Id">The identifier of the stream object, or null when it is direct.</param>
    /// <param name="State">The state the stream was selected by, or null for a single stream.</param>
    private readonly record struct Selection(PdfStream Stream, PdfObjectId? Id, string? State);
}
