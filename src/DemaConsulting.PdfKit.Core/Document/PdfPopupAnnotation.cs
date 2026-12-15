using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A popup annotation (<c>/Subtype /Popup</c>): the window in which a viewer shows the text of its parent markup
///     annotation.
/// </summary>
/// <remarks>
///     <para>
///         A popup has no text of its own; its parent (<c>/Parent</c>) is the markup annotation whose
///         <see cref="PdfAnnotation.PopupId"/> names it. <see cref="Parent"/> is resolved among the annotations of the
///         same page.
///     </para>
///     <para>
///         Thread-safe snapshot; see <see cref="PdfAnnotation"/>.
///     </para>
/// </remarks>
public sealed class PdfPopupAnnotation : PdfAnnotation
{
    /// <summary>
    ///     The name of the open flag entry.
    /// </summary>
    private static readonly PdfName OpenKey = new("Open");

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfPopupAnnotation"/> class.
    /// </summary>
    /// <param name="source">The annotation dictionary with its position, rectangles, and reading context.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfPopupAnnotation(AnnotationSource source)
        : base(source)
    {
        ParentId = (source.Dictionary.Get(PdfNames.Parent) as PdfReference)?.Id;
        IsOpen = (source.Resolve(OpenKey) as PdfBoolean)?.Value ?? false;
    }

    /// <summary>
    ///     Gets the identifier of the parent annotation (<c>/Parent</c>), or <see langword="null"/>.
    /// </summary>
    public PdfObjectId? ParentId { get; }

    /// <summary>
    ///     Gets the parent annotation <see cref="ParentId"/> refers to, when it is on the same page.
    /// </summary>
    public PdfAnnotation? Parent { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the popup is initially shown open (<c>/Open</c>).
    /// </summary>
    public bool IsOpen { get; }

    /// <summary>
    ///     Sets the parent once the annotations of the page are known.
    /// </summary>
    /// <param name="parent">The parent annotation, or <see langword="null"/> when it is not on the page.</param>
    internal void SetParent(PdfAnnotation? parent) => Parent = ReferenceEquals(parent, this) ? null : parent;
}
