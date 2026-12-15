using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The optional content (layers) support of <see cref="PdfContentInterpreter"/>: evaluating the <c>/OC</c> entries
///     of marked content, forms, and images against the document's optional content, and deciding what to skip.
/// </summary>
public sealed partial class PdfContentInterpreter
{
    /// <summary>
    ///     The optional content of the document the current run's resolver is, or null when it has none or the
    ///     resolver is not a document.
    /// </summary>
    private PdfOptionalContent? _optionalContent;

    /// <summary>
    ///     The context optional content is evaluated in during the current run.
    /// </summary>
    private PdfOptionalContentContext _optionalContentContext = PdfOptionalContentContext.Default;

    /// <summary>
    ///     Whether each group or membership dictionary was hidden when first evaluated in the current run, keyed by
    ///     the identity of its dictionary, so that content that names the same layer many times evaluates it once.
    /// </summary>
    private readonly Dictionary<PdfDictionary, bool> _hiddenByOptionalContent = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     Selects the optional content of a run from the document its content belongs to.
    /// </summary>
    /// <remarks>
    ///     Optional content lives in the document's catalog, so only a run whose resolver is a
    ///     <see cref="PdfDocument"/> can evaluate it; for any other resolver (an in-memory object table) nothing is
    ///     hidden. Called after <c>BeginRun</c> by every run method.
    /// </remarks>
    /// <param name="resolver">The resolver of the run's content.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private void SelectOptionalContent(IPdfObjectResolver resolver)
    {
        _optionalContent = (resolver as PdfDocument)?.OptionalContent is { IsPresent: true } optionalContent ? optionalContent : null;
        _optionalContentContext = _options.OptionalContent ?? PdfOptionalContentContext.Default;
    }

    /// <summary>
    ///     Releases the optional content of the finished run.
    /// </summary>
    private void ReleaseOptionalContent()
    {
        _optionalContent = null;
        _hiddenByOptionalContent.Clear();
    }

    /// <summary>
    ///     Determines whether an <c>/OC</c> value (a group or membership dictionary, or a reference to one) is hidden.
    /// </summary>
    /// <remarks>
    ///     A value that cannot be resolved, a group the document does not list, and a document without optional
    ///     content are visible: content is never hidden by a defect.
    /// </remarks>
    /// <param name="oc">The value, or null.</param>
    /// <param name="resolver">The resolver of the content the value belongs to.</param>
    /// <returns><see langword="true"/> when the content that carries the value is hidden.</returns>
    private bool IsHiddenByOptionalContent(PdfObject? oc, IPdfObjectResolver resolver)
    {
        if (_optionalContent is not { } optionalContent || oc is null || TryResolve(resolver, oc) is not PdfDictionary dictionary)
        {
            return false;
        }

        if (!_hiddenByOptionalContent.TryGetValue(dictionary, out var hidden))
        {
            hidden = !optionalContent.IsVisible(dictionary, _optionalContentContext);
            _hiddenByOptionalContent[dictionary] = hidden;
        }

        return hidden;
    }

    /// <summary>
    ///     Gets a value indicating whether the content now running is inside optional content that is off: its scope
    ///     (a hidden form) or its innermost marked-content sequence (a hidden <c>BDC /OC</c>, which inherits from the
    ///     sequences around it) is hidden.
    /// </summary>
    private bool InHiddenOptionalContent
    {
        get
        {
            var frame = Frame;
            return frame.Scope.IsOptionalContentHidden || (frame.MarkedContent?.IsOptionalContentHidden ?? false);
        }
    }

    /// <summary>
    ///     Determines whether the paint events of the content now running are to be skipped: it is hidden and the
    ///     options ask for hidden content to be skipped.
    /// </summary>
    /// <param name="hidden">Whether the content is hidden, from <see cref="InHiddenOptionalContent"/> and the content's own <c>/OC</c>.</param>
    /// <returns><see langword="true"/> when the event is not delivered.</returns>
    private bool SkipsHiddenContent(bool hidden) => hidden && _options.SkipHiddenOptionalContent;
}
