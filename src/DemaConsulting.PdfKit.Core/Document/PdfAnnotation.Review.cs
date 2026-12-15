namespace DemaConsulting.PdfKit;

/// <summary>
///     The review members of <see cref="PdfAnnotation"/>: the replies that refer to an annotation and the review
///     state resolved from them (ISO 32000-2 §12.5.6.3 and §12.5.6.4).
/// </summary>
public partial class PdfAnnotation
{
    /// <summary>
    ///     The state model of review states.
    /// </summary>
    private const string ReviewModel = "Review";

    /// <summary>
    ///     The state model of marked states.
    /// </summary>
    private const string MarkedModel = "Marked";

    /// <summary>
    ///     Gets the annotations of the same page that reply to this one (<c>/IRT</c> refers to it), in the order of
    ///     <c>/Annots</c>; empty when there are none.
    /// </summary>
    /// <remarks>
    ///     The list is built once for the page, so it costs nothing to ask for each annotation of a page with many
    ///     replies. It includes comments, state changes, and grouped annotations alike; see <see cref="ReplyType"/>.
    /// </remarks>
    public IReadOnlyList<PdfAnnotation> Replies { get; private set; } = [];

    /// <summary>
    ///     Gets the review state of the annotation: the latest <c>Review</c> state and <c>Marked</c> state given by its
    ///     state-change replies, with their authors and dates.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The candidates are the <see cref="Replies"/> that are text annotations with a state
    ///         (<see cref="PdfTextAnnotation.State"/>), taken per state model (<see cref="PdfTextAnnotation.StateModel"/>,
    ///         which defaults as the standard says); replies of any other state model are ignored. Of the candidates of
    ///         a model the latest wins: the one with the later date (the modification date, else the creation date) when
    ///         both have one, and otherwise the one that comes later in <c>/Annots</c>; of equal dates the later in
    ///         <c>/Annots</c> wins. The result is computed from the replies indexed once for the page, so it is cheap
    ///         for every annotation of a large page.
    ///     </para>
    ///     <para>
    ///         An annotation without state-change replies has a state without any value
    ///         (<see cref="PdfAnnotationReviewState.HasState"/> is <see langword="false"/>); the result is never
    ///         <see langword="null"/>.
    ///     </para>
    /// </remarks>
    /// <returns>The review state.</returns>
    public PdfAnnotationReviewState GetReviewState()
    {
        PdfTextAnnotation? review = null;
        PdfTextAnnotation? marked = null;
        foreach (var reply in Replies)
        {
            if (reply is not PdfTextAnnotation { State: not null } change)
            {
                continue;
            }

            switch (change.StateModel)
            {
                case ReviewModel:
                    review = Later(review, change);
                    break;
                case MarkedModel:
                    marked = Later(marked, change);
                    break;
            }
        }

        return review is null && marked is null ? PdfAnnotationReviewState.Empty : new PdfAnnotationReviewState(review, marked);
    }

    /// <summary>
    ///     Gets the date a state change is ordered by: its modification date, else its creation date.
    /// </summary>
    /// <param name="change">The state-change annotation.</param>
    /// <returns>The date, or <see langword="null"/> when it has none.</returns>
    internal static DateTimeOffset? GetStateDate(PdfAnnotation change) => change.ModificationDate ?? change.CreationDate;

    /// <summary>
    ///     Chooses the later of two state changes of one model, the candidate coming later in <c>/Annots</c>.
    /// </summary>
    /// <param name="current">The latest so far, or <see langword="null"/>.</param>
    /// <param name="candidate">The candidate.</param>
    /// <returns>The candidate unless it has an earlier date than the current one.</returns>
    private static PdfTextAnnotation Later(PdfTextAnnotation? current, PdfTextAnnotation candidate) =>
        current is not null && GetStateDate(candidate) is { } candidateDate && GetStateDate(current) is { } currentDate && candidateDate < currentDate
            ? current
            : candidate;
}
