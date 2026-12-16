namespace DemaConsulting.PdfKit;

/// <summary>
///     The entries every markup annotation written by <see cref="PdfPage"/> shares: author, subject, dates, color,
///     opacity, the annotation it replies to, and its popup.
/// </summary>
/// <remarks>
///     <para>
///         The values are what the typed readers give back: <see cref="Author"/> as <see cref="PdfAnnotation.Title"/>,
///         <see cref="Subject"/> as <see cref="PdfAnnotation.Subject"/>, <see cref="CreationDate"/> and
///         <see cref="ModificationDate"/> as <see cref="PdfAnnotation.CreationDate"/> and
///         <see cref="PdfAnnotation.ModificationDate"/> (fractions of a second are dropped), <see cref="Name"/> as
///         <see cref="PdfAnnotation.Name"/>, <see cref="InReplyTo"/> and <see cref="ReplyType"/> as
///         <see cref="PdfAnnotation.InReplyTo"/> and <see cref="PdfAnnotation.ReplyType"/>, and the popup as
///         <see cref="PdfAnnotation.Popup"/>. <see cref="Color"/> is the <c>/C</c> entry and <see cref="Opacity"/> the
///         <c>/CA</c> entry, which have no typed reader and are available through <see cref="PdfAnnotation.Dictionary"/>.
///         The text of the annotation is not an option: it is the <c>contents</c> parameter of each
///         <c>Add...Annotation</c> method.
///     </para>
///     <para>
///         The options of the note (<see cref="PdfTextAnnotationOptions"/>) and the free text annotation
///         (<see cref="PdfFreeTextAnnotationOptions"/>) compose this type in their <c>Markup</c> property. An immutable
///         record, thread-safe to read; use <see langword="with"/> to change a copy.
///     </para>
/// </remarks>
public sealed record PdfMarkupAnnotationOptions
{
    /// <summary>
    ///     The opacity.
    /// </summary>
    private double _opacity = 1;

    /// <summary>
    ///     The reply type.
    /// </summary>
    private PdfAnnotationReplyType _replyType;

    /// <summary>
    ///     Gets the default options: no author, subject, or popup; the creation date is the time of the call; the
    ///     annotation's own default color; fully opaque; not a reply.
    /// </summary>
    public static PdfMarkupAnnotationOptions Default { get; } = new();

    /// <summary>
    ///     Gets the author (<c>/T</c>), usually the name of the reviewer; <see langword="null"/> for none.
    /// </summary>
    public string? Author { get; init; }

    /// <summary>
    ///     Gets the subject (<c>/Subj</c>), a short description of the annotation's purpose; <see langword="null"/> for
    ///     none.
    /// </summary>
    public string? Subject { get; init; }

    /// <summary>
    ///     Gets the creation date (<c>/CreationDate</c>); <see langword="null"/> for the time of the call.
    /// </summary>
    public DateTimeOffset? CreationDate { get; init; }

    /// <summary>
    ///     Gets the modification date (<c>/M</c>); <see langword="null"/> for the creation date.
    /// </summary>
    public DateTimeOffset? ModificationDate { get; init; }

    /// <summary>
    ///     Gets the unique name of the annotation on its page (<c>/NM</c>); <see langword="null"/> for a generated one.
    ///     The caller owns the uniqueness of a name given here.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    ///     Gets the color of the annotation (<c>/C</c>): the fill of a note icon, the title bar of a popup, the
    ///     background of a free text annotation, and the color of a text markup; <see langword="null"/> for the
    ///     default of the annotation type (yellow for a note and a highlight, green for an underline, red for a
    ///     strikeout and a squiggly underline, and no background for free text).
    /// </summary>
    public PdfColor? Color { get; init; }

    /// <summary>
    ///     Gets the opacity of the annotation's appearance (<c>/CA</c>), from 0 (transparent) to 1 (opaque), which is
    ///     the default.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is outside 0 to 1 or not a number.</exception>
    public double Opacity
    {
        get => _opacity;
        init => _opacity = value is >= 0 and <= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "An opacity must be between 0 and 1.");
    }

    /// <summary>
    ///     Gets the annotation this one replies to or is grouped with (<c>/IRT</c>), which must be an annotation of the
    ///     same page that is an indirect object, such as one returned by an <c>Add...Annotation</c> method or read from
    ///     the page; <see langword="null"/> for an annotation that is not a reply.
    /// </summary>
    public PdfAnnotation? InReplyTo { get; init; }

    /// <summary>
    ///     Gets the relationship to <see cref="InReplyTo"/> (<c>/RT</c>); <see cref="PdfAnnotationReplyType.Reply"/> by
    ///     default. <see cref="PdfAnnotationReplyType.Group"/> requires <see cref="InReplyTo"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is not defined.</exception>
    public PdfAnnotationReplyType ReplyType
    {
        get => _replyType;
        init => _replyType = Enum.IsDefined(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The reply type is not defined.");
    }

    /// <summary>
    ///     Gets a value indicating whether the annotation gets a popup annotation (<c>/Popup</c>) at the default place,
    ///     to the right of the annotation; <see langword="false"/> by default. A <see cref="PopupRectangle"/> implies a
    ///     popup.
    /// </summary>
    public bool IncludePopup { get; init; }

    /// <summary>
    ///     Gets the rectangle of the popup in default user space; <see langword="null"/> for the default place (when
    ///     <see cref="IncludePopup"/> is set).
    /// </summary>
    public PdfRectangle? PopupRectangle { get; init; }

    /// <summary>
    ///     Checks the values that depend on one another.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when a group has no annotation to be grouped with.</exception>
    internal void Validate()
    {
        if (ReplyType == PdfAnnotationReplyType.Group && InReplyTo is null)
        {
            throw new ArgumentException("A grouped annotation needs the annotation it is grouped with (InReplyTo).");
        }
    }
}
