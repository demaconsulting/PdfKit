namespace DemaConsulting.PdfKit;

/// <summary>
///     A kid in a structure tree: a structure element, a marked-content reference, or an object reference.
/// </summary>
/// <remarks>
///     <para>
///         The kids of an element (<c>/K</c>, ISO 32000-2 §14.7.2) are, in logical order, child elements
///         (<see cref="PdfStructureElement"/>), marked-content sequences of page or form content
///         (<see cref="PdfMarkedContentReference"/>, written as an integer MCID or an <c>/MCR</c> dictionary), and
///         whole objects such as annotations or XObjects (<see cref="PdfObjectReference"/>, an <c>/OBJR</c>
///         dictionary). This base class holds what they share: their place in the tree and their page.
///     </para>
///     <para>
///         Nodes are created by <see cref="PdfStructureTree.Read(PdfDocument, PdfStructureReadOptions, CancellationToken)"/> and immutable afterwards. The page is the
///         <see cref="PdfPage"/> instance of the document's page list when the tree was read.
///     </para>
/// </remarks>
public abstract class PdfStructureNode
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfStructureNode"/> class.
    /// </summary>
    /// <param name="parent">The parent element, or null for a kid of the structure tree root.</param>
    /// <param name="indexInParent">The zero-based position among the parent's kids.</param>
    /// <param name="page">The node's page: its own <c>/Pg</c>, else inherited; or null.</param>
    private protected PdfStructureNode(PdfStructureElement? parent, int indexInParent, PdfPage? page)
    {
        Parent = parent;
        IndexInParent = indexInParent;
        Page = page;
    }

    /// <summary>
    ///     Gets the parent element, or null for a kid of the structure tree root.
    /// </summary>
    public PdfStructureElement? Parent { get; }

    /// <summary>
    ///     Gets the zero-based position of the node among its parent's kids (or among the root's kids).
    /// </summary>
    public int IndexInParent { get; }

    /// <summary>
    ///     Gets the page the node's content is on: its own <c>/Pg</c> entry when it has one, else the page of the
    ///     nearest ancestor element that has one; null when none says or the entry is not one of the document's pages.
    /// </summary>
    public PdfPage? Page { get; }

    /// <summary>
    ///     Gets the zero-based index of <see cref="Page"/>, or -1 when the node has no page.
    /// </summary>
    internal int PageIndex => Page?.Index ?? -1;
}
