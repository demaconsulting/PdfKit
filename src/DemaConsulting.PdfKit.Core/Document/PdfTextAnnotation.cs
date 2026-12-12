using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A text annotation (<c>/Subtype /Text</c>): a "sticky note" attached to a point of the page, or a hidden state
///     change that records a reviewer's decision about another annotation.
/// </summary>
/// <remarks>
///     <para>
///         The note's text is <see cref="PdfAnnotation.Contents"/>, its author <see cref="PdfAnnotation.Title"/>, and
///         its creation date <see cref="PdfAnnotation.CreationDate"/>. <see cref="IsOpen"/> tells whether a viewer
///         shows it open and <see cref="Icon"/> which icon it draws (<c>Comment</c>, <c>Key</c>, <c>Note</c>,
///         <c>Help</c>, <c>NewParagraph</c>, <c>Paragraph</c>, or <c>Insert</c> are the standard ones; other names are
///         kept as written).
///     </para>
///     <para>
///         <b>State changes.</b> A text annotation with a <see cref="State"/> that replies to another annotation (see
///         <see cref="PdfAnnotation.InReplyTo"/>) records a new state of that annotation, in the state model
///         <see cref="StateModel"/>: <c>Review</c> (<c>None</c>, <c>Accepted</c>, <c>Rejected</c>, <c>Cancelled</c>,
///         <c>Completed</c>) or <c>Marked</c> (<c>Marked</c>, <c>Unmarked</c>). <see cref="PdfAnnotation.GetReviewState"/>
///         of the annotation that was replied to resolves the latest of them.
///     </para>
///     <para>
///         Thread-safe snapshot; see <see cref="PdfAnnotation"/>.
///     </para>
/// </remarks>
public sealed class PdfTextAnnotation : PdfAnnotation
{
    /// <summary>
    ///     The icon of a text annotation without a name.
    /// </summary>
    internal const string DefaultIcon = "Note";

    /// <summary>
    ///     The name of the open flag entry.
    /// </summary>
    private static readonly PdfName OpenKey = new("Open");

    /// <summary>
    ///     The name of the icon entry.
    /// </summary>
    private static readonly PdfName IconKey = new("Name");

    /// <summary>
    ///     The name of the state entry.
    /// </summary>
    private static readonly PdfName StateKey = new("State");

    /// <summary>
    ///     The name of the state model entry.
    /// </summary>
    private static readonly PdfName StateModelKey = new("StateModel");

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfTextAnnotation"/> class.
    /// </summary>
    /// <param name="source">The annotation dictionary with its position, rectangles, and reading context.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfTextAnnotation(AnnotationSource source)
        : base(source)
    {
        IsOpen = (source.Resolve(OpenKey) as PdfBoolean)?.Value ?? false;
        Icon = (source.Resolve(IconKey) as PdfName)?.Value ?? DefaultIcon;
        State = source.ReadText(StateKey);
        StateModel = source.ReadText(StateModelKey) ?? DefaultStateModel(State);
    }

    /// <summary>
    ///     Gets a value indicating whether the note is initially shown open (<c>/Open</c>); <see langword="false"/> when
    ///     absent.
    /// </summary>
    public bool IsOpen { get; }

    /// <summary>
    ///     Gets the name of the icon (<c>/Name</c>), for example <c>Comment</c> or <c>Help</c>; <c>Note</c> when absent
    ///     or not a name.
    /// </summary>
    public string Icon { get; }

    /// <summary>
    ///     Gets the state the annotation gives to the annotation it replies to (<c>/State</c>), for example
    ///     <c>Accepted</c> or <c>Marked</c>; <see langword="null"/> when the annotation records no state.
    /// </summary>
    public string? State { get; }

    /// <summary>
    ///     Gets the state model of <see cref="State"/> (<c>/StateModel</c>), <c>Review</c> or <c>Marked</c>; when the
    ///     entry is absent but a state is present, the model the standard implies (ISO 32000-2 §12.5.6.4):
    ///     <c>Marked</c> for the states <c>Marked</c> and <c>Unmarked</c>, <c>Review</c> otherwise. <see langword="null"/>
    ///     when neither is present.
    /// </summary>
    public string? StateModel { get; }

    /// <summary>
    ///     Gets the state model implied by a state when <c>/StateModel</c> is missing.
    /// </summary>
    /// <param name="state">The state, or <see langword="null"/>.</param>
    /// <returns>The implied model; <see langword="null"/> when there is no state.</returns>
    private static string? DefaultStateModel(string? state) => state switch
    {
        null => null,
        "Marked" or "Unmarked" => "Marked",
        _ => "Review",
    };
}
