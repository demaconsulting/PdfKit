using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The members of <see cref="PdfAnnotation"/> that read back an annotation that was just added to a page.
/// </summary>
public partial class PdfAnnotation
{
    /// <summary>
    ///     Reads the typed snapshot of an annotation that <see cref="PdfPage"/> has added, with its popup and the
    ///     annotation it replies to.
    /// </summary>
    /// <remarks>
    ///     Only the new entries of <c>/Annots</c> are read, so adding many annotations to a page stays linear. The
    ///     snapshot does not change the <see cref="Replies"/> of the annotation it replies to; those are built when the
    ///     page is read again.
    /// </remarks>
    /// <param name="page">The page.</param>
    /// <param name="added">The positions of the new annotation and its popup.</param>
    /// <param name="inReplyTo">The annotation the new one replies to, or <see langword="null"/>.</param>
    /// <returns>The annotation, of the class for its subtype.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the new annotation cannot be read.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static PdfAnnotation ReadAdded(PdfPage page, AddedAnnotation added, PdfAnnotation? inReplyTo)
    {
        var context = new PageContext(page.Resolver, page.Document, page.DisplayTransform);
        var annotation = ReadEntry(added.Reference, added.Index, context, out var problem)
            ?? throw new InvalidOperationException($"The added annotation cannot be read: {problem}");
        annotation.InReplyTo = inReplyTo;
        if (added.PopupReference is { } popupReference &&
            ReadEntry(popupReference, added.PopupIndex, context, out _) is PdfPopupAnnotation popup)
        {
            popup.SetParent(annotation);
            annotation.Popup = popup;
        }

        return annotation;
    }
}
