namespace DemaConsulting.PdfKit;

/// <summary>
///     The review and marked state of an annotation, resolved from the state-change replies that refer to it: the
///     latest state of each state model with its author and date.
/// </summary>
/// <remarks>
///     <para>
///         A reviewer's decision about a comment is not written in the comment itself but in replies (ISO 32000-2
///         §12.5.6.3 and §12.5.6.4): hidden Text annotations whose <c>/IRT</c> is the comment and whose <c>/State</c>
///         and <c>/StateModel</c> give the new state. The <c>Review</c> state model has the states <c>None</c>,
///         <c>Accepted</c>, <c>Rejected</c>, <c>Cancelled</c>, and <c>Completed</c>; the <c>Marked</c> model has
///         <c>Marked</c> and <c>Unmarked</c>. <see cref="PdfAnnotation.GetReviewState"/> returns this snapshot.
///     </para>
///     <para>
///         The review state is the state of the latest <c>Review</c> reply and <see cref="IsMarked"/> that of the latest
///         <c>Marked</c> reply; a model that has no reply is <see langword="null"/>. The state is kept as written, so a
///         producer's own state name is returned unchanged (compare with the constants of this class using ordinal comparison).
///         <see cref="Author"/> and <see cref="ChangeTime"/> are those of the most recent change of either model: a dated
///         change beats an undated one, the later date wins, and the review wins a tie or when neither has a date.
///         See <see cref="PdfAnnotation.GetReviewState"/> for how the latest reply is chosen.
///     </para>
///     <para>
///         Immutable and thread-safe. Instances are created only by the library.
///     </para>
/// </remarks>
public sealed class PdfAnnotationReviewState
{
    /// <summary>
    ///     The review state <c>None</c>: the reviewer has not acted on the annotation.
    /// </summary>
    public const string None = "None";

    /// <summary>
    ///     The review state <c>Accepted</c>.
    /// </summary>
    public const string Accepted = "Accepted";

    /// <summary>
    ///     The review state <c>Rejected</c>.
    /// </summary>
    public const string Rejected = "Rejected";

    /// <summary>
    ///     The review state <c>Cancelled</c>.
    /// </summary>
    public const string Cancelled = "Cancelled";

    /// <summary>
    ///     The review state <c>Completed</c>.
    /// </summary>
    public const string Completed = "Completed";

    /// <summary>
    ///     The state of an annotation without state-change replies.
    /// </summary>
    internal static readonly PdfAnnotationReviewState Empty = new(null, null);

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfAnnotationReviewState"/> class.
    /// </summary>
    /// <param name="review">The latest reply of the <c>Review</c> state model, or <see langword="null"/>.</param>
    /// <param name="marked">The latest reply of the <c>Marked</c> state model, or <see langword="null"/>.</param>
    internal PdfAnnotationReviewState(PdfTextAnnotation? review, PdfTextAnnotation? marked)
    {
        HasState = review is not null || marked is not null;
        ReviewState = review?.State;
        ReviewAuthor = review?.Title;
        ReviewTime = review is null ? null : PdfAnnotation.GetStateDate(review);
        IsMarked = marked?.State switch
        {
            "Marked" => true,
            "Unmarked" => false,
            _ => null,
        };
        MarkedAuthor = marked?.Title;
        MarkedTime = marked is null ? null : PdfAnnotation.GetStateDate(marked);

        // The most recent change of either model: a dated change beats an undated one, the later date wins, and
        // the review wins a tie or when neither has a date
        var markedIsLater = marked is not null && (review is null || IsLaterThanReview(MarkedTime, ReviewTime));
        Author = markedIsLater ? MarkedAuthor : ReviewAuthor;
        ChangeTime = markedIsLater ? MarkedTime : ReviewTime;
    }

    /// <summary>
    ///     Gets the review state of the latest <c>Review</c> reply (for example <see cref="Accepted"/>), or
    ///     <see langword="null"/> when there is none.
    /// </summary>
    public string? ReviewState { get; }

    /// <summary>
    ///     Gets the author (<c>/T</c>) of the reply that gave <see cref="ReviewState"/>, or <see langword="null"/>.
    /// </summary>
    public string? ReviewAuthor { get; }

    /// <summary>
    ///     Gets the date (the modification date, else the creation date) of the reply that gave
    ///     <see cref="ReviewState"/>, or <see langword="null"/> when it has none.
    /// </summary>
    public DateTimeOffset? ReviewTime { get; }

    /// <summary>
    ///     Gets whether the latest <c>Marked</c> reply marks the annotation (<see langword="true"/> for
    ///     <c>Marked</c>, <see langword="false"/> for <c>Unmarked</c>), or <see langword="null"/> when there is no
    ///     such reply or its state is neither.
    /// </summary>
    public bool? IsMarked { get; }

    /// <summary>
    ///     Gets the author (<c>/T</c>) of the reply that gave <see cref="IsMarked"/>, or <see langword="null"/>.
    /// </summary>
    public string? MarkedAuthor { get; }

    /// <summary>
    ///     Gets the date (the modification date, else the creation date) of the reply that gave
    ///     <see cref="IsMarked"/>, or <see langword="null"/> when it has none.
    /// </summary>
    public DateTimeOffset? MarkedTime { get; }

    /// <summary>
    ///     Gets the author of the most recent state change of either model, or <see langword="null"/>.
    /// </summary>
    public string? Author { get; }

    /// <summary>
    ///     Gets the date of the most recent state change of either model, or <see langword="null"/>.
    /// </summary>
    public DateTimeOffset? ChangeTime { get; }

    /// <summary>
    ///     Gets a value indicating whether any state-change reply was found.
    /// </summary>
    public bool HasState { get; }

    /// <summary>
    ///     Describes the state, for diagnostics.
    /// </summary>
    /// <returns>The review state and the marked state.</returns>
    public override string ToString() =>
        $"Review: {ReviewState ?? "(none)"}, Marked: {(IsMarked is { } marked ? marked.ToString() : "(none)")}";

    /// <summary>
    ///     Decides whether the marked change beats the review change: a dated change beats an undated one, and the
    ///     later date wins.
    /// </summary>
    /// <param name="markedDate">The date of the marked change, or null.</param>
    /// <param name="reviewDate">The date of the review change, or null.</param>
    /// <returns>True when the marked change has a date and the review change has none or an earlier one.</returns>
    private static bool IsLaterThanReview(DateTimeOffset? markedDate, DateTimeOffset? reviewDate) =>
        markedDate is { } marked && (reviewDate is not { } review || marked > review);
}
