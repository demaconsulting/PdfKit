using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A marked-content kid of a structure element: a marked-content sequence of a page's content or of another
///     content stream, identified by its marked-content identifier (MCID).
/// </summary>
/// <remarks>
///     <para>
///         An element names a sequence of its page's content with an integer kid (the MCID), or with a marked-content
///         reference dictionary (<c>/Type /MCR</c>, ISO 32000-2 §14.7.5.2) that adds the page (<c>/Pg</c>) and, for
///         content of a form XObject or an annotation appearance, the stream (<c>/Stm</c>) and its owner
///         (<c>/StmOwn</c>). The content itself is found by <see cref="PdfStructureContent"/>, which matches the MCID
///         and the stream against the letters and images extracted from the page.
///     </para>
///     <para>
///         Created by <see cref="PdfStructureTree.Read(PdfDocument, PdfStructureReadOptions, CancellationToken)"/>; immutable afterwards.
///     </para>
/// </remarks>
public sealed class PdfMarkedContentReference : PdfStructureNode
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfMarkedContentReference"/> class.
    /// </summary>
    /// <param name="parent">The parent element.</param>
    /// <param name="indexInParent">The position among the parent's kids.</param>
    /// <param name="page">The page, own or inherited, or null.</param>
    /// <param name="mcid">The marked-content identifier.</param>
    /// <param name="dictionary">The reference dictionary, or null for an integer kid.</param>
    /// <param name="stream">The resolved <c>/Stm</c> stream, or null.</param>
    /// <param name="streamId">The identifier of the <c>/Stm</c> stream when it is a reference, or null.</param>
    /// <param name="streamOwner">The resolved <c>/StmOwn</c>, or null.</param>
    internal PdfMarkedContentReference(
        PdfStructureElement? parent,
        int indexInParent,
        PdfPage? page,
        int mcid,
        PdfDictionary? dictionary,
        PdfStream? stream,
        PdfObjectId? streamId,
        PdfObject? streamOwner)
        : base(parent, indexInParent, page)
    {
        Mcid = mcid;
        Dictionary = dictionary;
        Stream = stream;
        StreamId = streamId;
        StreamOwner = streamOwner;
    }

    /// <summary>
    ///     Gets the marked-content identifier of the sequence; never negative.
    /// </summary>
    public int Mcid { get; }

    /// <summary>
    ///     Gets the marked-content reference dictionary, or null when the kid is an integer MCID.
    /// </summary>
    /// <remarks>
    ///     The document's live dictionary: a direct edit is saved, and this snapshot, read once, does not change with
    ///     it. Once a structure builder has been used, the structure entries belong to it.
    /// </remarks>
    public PdfDictionary? Dictionary { get; }

    /// <summary>
    ///     Gets the content stream the sequence is in (<c>/Stm</c>): a form XObject or an annotation appearance stream;
    ///     null when the sequence is in the page's own content.
    /// </summary>
    public PdfStream? Stream { get; }

    /// <summary>
    ///     Gets the identifier of <see cref="Stream"/>, by which it is matched to the form XObjects the page draws;
    ///     null when the sequence is in the page's content or <c>/Stm</c> is not a reference.
    /// </summary>
    public PdfObjectId? StreamId { get; }

    /// <summary>
    ///     Gets the object owning <see cref="Stream"/> (<c>/StmOwn</c>, for example the annotation whose appearance
    ///     the stream is), resolved; null when absent.
    /// </summary>
    public PdfObject? StreamOwner { get; }

    /// <summary>
    ///     Gets a value indicating whether the sequence is in the page's own content (no <c>/Stm</c>).
    /// </summary>
    public bool IsInPageContent => Stream is null;

    /// <summary>
    ///     Describes the reference, for diagnostics.
    /// </summary>
    /// <returns>The MCID and the stream, for example <c>MCID 3 in 12 0 R</c>.</returns>
    public override string ToString() =>
        (Stream, StreamId) switch
        {
            (null, _) => $"MCID {Mcid}",
            (_, { } id) => $"MCID {Mcid} in {id} R",
            _ => $"MCID {Mcid} in stream",
        };
}
