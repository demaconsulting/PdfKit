using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Builds the annotation dictionaries of the review annotations that <see cref="PdfPage"/> adds, and adds them
///     with their popups to the page.
/// </summary>
/// <remarks>
///     The entries every markup annotation shares (position, text, author, dates, name, color, opacity, reply, page) are
///     written by <see cref="CreateMarkup"/>; the caller adds the entries of its type, and <see cref="Append"/> adds the
///     appearance, the annotation, and the popup. Single use for one annotation; not thread-safe, like the page.
/// </remarks>
/// <param name="page">The page that receives the annotation.</param>
/// <param name="markup">The shared options of the annotation.</param>
internal sealed class ReviewAnnotationWriter(PdfPage page, PdfMarkupAnnotationOptions markup)
{
    /// <summary>
    ///     The width of a default popup in points.
    /// </summary>
    private const double PopupWidth = 200;

    /// <summary>
    ///     The height of a default popup in points.
    /// </summary>
    private const double PopupHeight = 100;

    /// <summary>
    ///     The gap between an annotation and its default popup in points.
    /// </summary>
    private const double PopupGap = 4;

    /// <summary>
    ///     The name of the popup entry.
    /// </summary>
    private static readonly PdfName PopupKey = new("Popup");

    /// <summary>
    ///     The name of the appearance entry.
    /// </summary>
    private static readonly PdfName AppearanceKey = new("AP");

    /// <summary>
    ///     The instant used for the creation date when the options give none.
    /// </summary>
    private readonly DateTimeOffset _now = DateTimeOffset.UtcNow;

    /// <summary>
    ///     Gets the color of the annotation: the one of the options, else the default of the type.
    /// </summary>
    /// <param name="defaultColor">The default color of the annotation type.</param>
    /// <returns>The color.</returns>
    public PdfColor GetColor(PdfColor defaultColor) => markup.Color ?? defaultColor;

    /// <summary>
    ///     Creates the annotation dictionary with the entries every markup annotation has.
    /// </summary>
    /// <param name="subtype">The annotation subtype.</param>
    /// <param name="rectangle">The rectangle of the annotation.</param>
    /// <param name="contents">The text of the annotation, or <see langword="null"/>.</param>
    /// <param name="flags">The annotation flags.</param>
    /// <param name="defaultColor">The color written when the options give none, or <see langword="null"/> for none.</param>
    /// <returns>The dictionary.</returns>
    /// <exception cref="ArgumentException">Thrown when the annotation to reply to is not an indirect annotation of the page.</exception>
    public PdfDictionary CreateMarkup(string subtype, PdfRectangle rectangle, string? contents, PdfAnnotationFlags flags, PdfColor? defaultColor)
    {
        var creation = markup.CreationDate ?? _now;
        var annotation = new PdfDictionary
        {
            [PdfNames.Type] = new PdfName("Annot"),
            [PdfNames.Subtype] = new PdfName(subtype),
            ["Rect"] = rectangle.ToPdfArray(),
            ["F"] = new PdfInteger((int)flags),
            ["NM"] = PdfString.FromText(markup.Name ?? Guid.NewGuid().ToString("D")),
            ["M"] = PdfString.FromText(PdfDate.Format(markup.ModificationDate ?? creation)),
            [PdfNames.CreationDate] = PdfString.FromText(PdfDate.Format(creation)),
        };
        if (page.ObjectId is { } pageId)
        {
            annotation[PdfNames.P] = new PdfReference(pageId);
        }

        AddText(annotation, PdfNames.Contents, contents);
        AddText(annotation, "T", markup.Author);
        AddText(annotation, "Subj", markup.Subject);
        if ((markup.Color ?? defaultColor) is { } color)
        {
            annotation["C"] = new PdfArray(color.Components.Select(component => (PdfObject)new PdfReal(component)));
        }

        if (markup.Opacity < 1)
        {
            annotation["CA"] = new PdfReal(markup.Opacity);
        }

        AddReply(annotation);
        return annotation;
    }

    /// <summary>
    ///     Adds the appearance to the annotation, adds the annotation and, when asked for, its popup to the page.
    /// </summary>
    /// <param name="annotation">The annotation dictionary from <see cref="CreateMarkup"/> with the entries of its type.</param>
    /// <param name="appearance">The reference to the normal appearance stream.</param>
    /// <param name="rectangle">The rectangle of the annotation.</param>
    /// <param name="isOpen">Whether the annotation, and so its popup, is shown open.</param>
    /// <returns>The positions of the annotation and its popup on the page.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    public AddedAnnotation Append(PdfDictionary annotation, PdfReference appearance, PdfRectangle rectangle, bool isOpen)
    {
        annotation[AppearanceKey] = new PdfDictionary { [PdfNames.N] = appearance };
        var reference = page.AppendAnnotation(annotation, out var index);
        if (!markup.IncludePopup && markup.PopupRectangle is null)
        {
            return new AddedAnnotation(reference, index, null, -1);
        }

        var popup = new PdfDictionary
        {
            [PdfNames.Type] = new PdfName("Annot"),
            [PdfNames.Subtype] = new PdfName("Popup"),
            ["Rect"] = (markup.PopupRectangle ?? GetDefaultPopup(rectangle)).ToPdfArray(),
            [PdfNames.Parent] = reference,
            ["Open"] = PdfBoolean.FromValue(isOpen),
        };
        var popupReference = page.AppendAnnotation(popup, out var popupIndex);
        annotation[PopupKey] = popupReference;
        return new AddedAnnotation(reference, index, popupReference, popupIndex);
    }

    /// <summary>
    ///     Gets the rectangle of a popup that is placed at the default position: to the right of the annotation, with
    ///     its top edge at the top of the annotation.
    /// </summary>
    /// <param name="rectangle">The rectangle of the annotation.</param>
    /// <returns>The rectangle of the popup.</returns>
    private static PdfRectangle GetDefaultPopup(PdfRectangle rectangle) =>
        PdfRectangle.FromSize(rectangle.Right + PopupGap, rectangle.Top - PopupHeight, PopupWidth, PopupHeight);

    /// <summary>
    ///     Writes a text string entry when the text is not <see langword="null"/>.
    /// </summary>
    /// <param name="annotation">The annotation dictionary.</param>
    /// <param name="key">The entry name.</param>
    /// <param name="text">The text, or <see langword="null"/>.</param>
    private static void AddText(PdfDictionary annotation, PdfName key, string? text)
    {
        if (text is not null)
        {
            annotation[key] = PdfString.FromText(text);
        }
    }

    /// <summary>
    ///     Writes a text string entry when the text is not <see langword="null"/>.
    /// </summary>
    /// <param name="annotation">The annotation dictionary.</param>
    /// <param name="key">The entry name.</param>
    /// <param name="text">The text, or <see langword="null"/>.</param>
    private static void AddText(PdfDictionary annotation, string key, string? text) => AddText(annotation, new PdfName(key), text);

    /// <summary>
    ///     Writes the entries of a reply: the annotation replied to and the relationship.
    /// </summary>
    /// <param name="annotation">The annotation dictionary.</param>
    /// <exception cref="ArgumentException">Thrown when the annotation to reply to is not an indirect annotation of the page.</exception>
    private void AddReply(PdfDictionary annotation)
    {
        if (markup.InReplyTo is not { } target)
        {
            return;
        }

        // Object numbers are scoped to a document, so the target must be read from this page's document
        if (!target.IsOwnedBy(page.Resolver, page.Document))
        {
            throw new ArgumentException("The annotation to reply to belongs to a different document.");
        }

        var id = target.ObjectId ?? throw new ArgumentException("The annotation to reply to is not an indirect object.");
        if (page.Resolver.Resolve(page.Dictionary.Get(PdfNames.Annots)) is not PdfArray annotations ||
            !annotations.Any(item => item is PdfReference listed && listed.Id == id))
        {
            throw new ArgumentException("The annotation to reply to is not an annotation of this page.");
        }

        annotation["IRT"] = new PdfReference(id);
        annotation["RT"] = new PdfName(markup.ReplyType == PdfAnnotationReplyType.Group ? "Group" : "R");
    }
}

/// <summary>
///     The position of an annotation that was added to a page, and of its popup.
/// </summary>
/// <param name="Reference">The reference to the annotation.</param>
/// <param name="Index">The position of the annotation in <c>/Annots</c>.</param>
/// <param name="PopupReference">The reference to the popup, or <see langword="null"/> when there is none.</param>
/// <param name="PopupIndex">The position of the popup in <c>/Annots</c>; -1 when there is none.</param>
internal readonly record struct AddedAnnotation(PdfReference Reference, int Index, PdfReference? PopupReference, int PopupIndex);
