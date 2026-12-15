using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An object kid of a structure element: a whole PDF object, such as an annotation or an XObject, that belongs to
///     the element.
/// </summary>
/// <remarks>
///     <para>
///         An object reference dictionary (<c>/Type /OBJR</c>, ISO 32000-2 §14.7.5.3) names the object (<c>/Obj</c>)
///         and its page (<c>/Pg</c>). Links are the usual case: a <c>/Link</c> element holds the link annotation as an
///         object reference and the link text as marked content. <see cref="PdfStructureContent"/> matches the object
///         to the page's annotations, images, and form XObjects.
///     </para>
///     <para>
///         Created by <see cref="PdfStructureTree.Read(PdfDocument, PdfStructureReadOptions, CancellationToken)"/>; immutable afterwards.
///     </para>
/// </remarks>
public sealed class PdfObjectReference : PdfStructureNode
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfObjectReference"/> class.
    /// </summary>
    /// <param name="parent">The parent element.</param>
    /// <param name="indexInParent">The position among the parent's kids.</param>
    /// <param name="page">The page, own or inherited, or null.</param>
    /// <param name="dictionary">The object reference dictionary.</param>
    /// <param name="objectId">The identifier of <c>/Obj</c> when it is a reference, or null.</param>
    /// <param name="value">The resolved <c>/Obj</c>, or null.</param>
    internal PdfObjectReference(
        PdfStructureElement? parent,
        int indexInParent,
        PdfPage? page,
        PdfDictionary dictionary,
        PdfObjectId? objectId,
        PdfObject? value)
        : base(parent, indexInParent, page)
    {
        Dictionary = dictionary;
        ObjectId = objectId;
        Object = value;
    }

    /// <summary>
    ///     Gets the object reference dictionary.
    /// </summary>
    /// <remarks>
    ///     The document's live dictionary: a direct edit is saved, and this snapshot, read once, does not change with
    ///     it. Once a structure builder has been used, the structure entries belong to it.
    /// </remarks>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets the identifier of the referenced object (<c>/Obj</c>), or null when the entry is not a reference.
    /// </summary>
    public PdfObjectId? ObjectId { get; }

    /// <summary>
    ///     Gets the referenced object, resolved: an annotation dictionary, an XObject stream, or another object; null
    ///     when it is absent or cannot be loaded.
    /// </summary>
    public PdfObject? Object { get; }

    /// <summary>
    ///     Describes the reference, for diagnostics.
    /// </summary>
    /// <returns>The referenced object, for example <c>OBJR 14 0 R</c>.</returns>
    public override string ToString() => ObjectId is { } id ? $"OBJR {id} R" : "OBJR (direct)";
}
