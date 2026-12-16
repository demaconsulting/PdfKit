namespace DemaConsulting.PdfKit;

/// <summary>
///     The options of a note (a text annotation) added with <see cref="PdfPage.AddTextAnnotation"/>: its icon, whether
///     it is open, and the review state it records.
/// </summary>
/// <remarks>
///     <para>
///         The values are what <see cref="PdfTextAnnotation"/> reads back: <see cref="Icon"/> as
///         <see cref="PdfTextAnnotation.Icon"/>, <see cref="IsOpen"/> as <see cref="PdfTextAnnotation.IsOpen"/>, and
///         <see cref="State"/> and <see cref="StateModel"/> as <see cref="PdfTextAnnotation.State"/> and
///         <see cref="PdfTextAnnotation.StateModel"/>. The entries every markup annotation has (author, dates, color,
///         reply, popup) are in <see cref="Markup"/>.
///     </para>
///     <para>
///         <b>Review states.</b> A note with a <see cref="State"/> is a state change that records the decision of a
///         reviewer about the annotation it replies to (<c>Markup.InReplyTo</c>, required): <c>Accepted</c>,
///         <c>Rejected</c>, <c>Cancelled</c>, <c>Completed</c>, or <c>None</c> of the <c>Review</c> model, or
///         <c>Marked</c> or <c>Unmarked</c> of the <c>Marked</c> model. <see cref="PdfAnnotation.GetReviewState"/> of
///         the annotation that was replied to resolves the latest of them. A state change is written hidden
///         (<see cref="PdfAnnotationFlags.Hidden"/>), as it is not a note a viewer draws on the page; PDF/A forbids
///         hidden annotations, so a document that must conform to PDF/A does not record review states.
///     </para>
///     <para>
///         An immutable record, thread-safe to read; use <see langword="with"/> to change a copy.
///     </para>
/// </remarks>
public sealed record PdfTextAnnotationOptions
{
    /// <summary>
    ///     The state models and their states (ISO 32000-2 §12.5.6.4, Table 182).
    /// </summary>
    private static readonly Dictionary<string, string[]> StateModels = new(StringComparer.Ordinal)
    {
        ["Review"] = ["None", "Accepted", "Rejected", "Cancelled", "Completed"],
        ["Marked"] = ["Marked", "Unmarked"],
    };

    /// <summary>
    ///     The entries every markup annotation has.
    /// </summary>
    private PdfMarkupAnnotationOptions _markup = PdfMarkupAnnotationOptions.Default;

    /// <summary>
    ///     The icon.
    /// </summary>
    private string _icon = PdfTextAnnotation.DefaultIcon;

    /// <summary>
    ///     Gets the default options: a closed <c>Note</c> icon that records no state.
    /// </summary>
    public static PdfTextAnnotationOptions Default { get; } = new();

    /// <summary>
    ///     Gets the entries every markup annotation has: author, dates, color, reply, and popup.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown on init when the value is null.</exception>
    public PdfMarkupAnnotationOptions Markup
    {
        get => _markup;
        init => _markup = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    ///     Gets the name of the icon (<c>/Name</c>), for example <c>Note</c> (the default), <c>Comment</c>, <c>Help</c>,
    ///     or <c>Key</c>.
    /// </summary>
    /// <remarks>
    ///     The name is written as given. The generated appearance draws a page with a folded corner for <c>Note</c> and
    ///     every name other than <c>Comment</c>, and a speech bubble for <c>Comment</c>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown on init when the value is null.</exception>
    /// <exception cref="ArgumentException">Thrown on init when the value is empty.</exception>
    public string Icon
    {
        get => _icon;
        init
        {
            ArgumentException.ThrowIfNullOrEmpty(value);
            _icon = value;
        }
    }

    /// <summary>
    ///     Gets a value indicating whether a viewer shows the note open (<c>/Open</c>); <see langword="false"/> by
    ///     default. An open note with a popup opens its popup.
    /// </summary>
    public bool IsOpen { get; init; }

    /// <summary>
    ///     Gets the state the note gives to the annotation it replies to (<c>/State</c>); <see langword="null"/> for a
    ///     note that records no state. Requires <c>Markup.InReplyTo</c>.
    /// </summary>
    public string? State { get; init; }

    /// <summary>
    ///     Gets the state model of <see cref="State"/> (<c>/StateModel</c>), <c>Review</c> or <c>Marked</c>;
    ///     <see langword="null"/> for the model of the state (<c>Marked</c> for <c>Marked</c> and <c>Unmarked</c>,
    ///     <c>Review</c> otherwise).
    /// </summary>
    public string? StateModel { get; init; }

    /// <summary>
    ///     Gets the state model written for the options: the given one, or the one the state implies.
    /// </summary>
    internal string? EffectiveStateModel => State switch
    {
        null => null,
        "Marked" or "Unmarked" => StateModel ?? "Marked",
        _ => StateModel ?? "Review",
    };

    /// <summary>
    ///     Checks the values that depend on one another.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when the state is not one of its model, a model is given without a state, or a state change replies to nothing.</exception>
    internal void Validate()
    {
        Markup.Validate();
        if (State is null)
        {
            if (StateModel is not null)
            {
                throw new ArgumentException("A state model needs a state.");
            }

            return;
        }

        if (Markup.InReplyTo is null)
        {
            throw new ArgumentException("A state change needs the annotation it replies to (Markup.InReplyTo).");
        }

        if (!StateModels.TryGetValue(EffectiveStateModel!, out var states) || !states.Contains(State, StringComparer.Ordinal))
        {
            throw new ArgumentException($"The state '{State}' is not a state of the model '{EffectiveStateModel}'.");
        }
    }
}
