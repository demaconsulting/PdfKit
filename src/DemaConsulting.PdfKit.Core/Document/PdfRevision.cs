using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One revision of a document: the original file or one incremental update appended to it.
/// </summary>
/// <remarks>
///     <para>
///         A PDF file is changed by appending an incremental update: the new and changed objects, a new
///         cross-reference section whose trailer links back with <c>/Prev</c>, and a new <c>startxref</c> and
///         <c>%%EOF</c> (ISO 32000-2 §7.5.6). Each cross-reference section therefore marks one revision.
///         <see cref="PdfDocument.Revisions"/> lists them oldest first, so the last one describes the file as
///         a whole.
///     </para>
///     <para>
///         The offsets are byte positions in the file data, including any bytes that precede the <c>%PDF-</c>
///         header. They tell later steps where a revision ends (<see cref="EndOffset"/>, what a signature covers
///         and where the next update is appended) and where its cross-reference section starts
///         (<see cref="CrossReferenceOffset"/>, the value a following update writes as <c>/Prev</c>). Instances are
///         immutable and thread-safe, except that <see cref="Trailer"/> is the document's mutable dictionary.
///     </para>
/// </remarks>
public sealed class PdfRevision
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfRevision"/> class.
    /// </summary>
    /// <param name="index">The zero-based position of the revision, oldest first.</param>
    /// <param name="crossReferenceOffset">The byte offset of the revision's cross-reference section.</param>
    /// <param name="isCrossReferenceStream">Whether the section is a cross-reference stream.</param>
    /// <param name="hybridStreamOffset">The byte offset of the hybrid file's <c>/XRefStm</c> stream, or <see langword="null"/>.</param>
    /// <param name="endOffset">The byte offset just past the revision's <c>%%EOF</c> line, or -1.</param>
    /// <param name="trailer">The revision's trailer dictionary; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="trailer"/> is null.</exception>
    internal PdfRevision(
        int index,
        long crossReferenceOffset,
        bool isCrossReferenceStream,
        long? hybridStreamOffset,
        long endOffset,
        PdfDictionary trailer)
    {
        ArgumentNullException.ThrowIfNull(trailer);
        Index = index;
        CrossReferenceOffset = crossReferenceOffset;
        IsCrossReferenceStream = isCrossReferenceStream;
        HybridStreamOffset = hybridStreamOffset;
        EndOffset = endOffset;
        Trailer = trailer;
    }

    /// <summary>
    ///     Gets the zero-based position of the revision: 0 for the original file, 1 for the first update.
    /// </summary>
    public int Index { get; }

    /// <summary>
    ///     Gets the byte offset of the revision's cross-reference section: the <c>xref</c> keyword of a classic
    ///     table or the object header of a cross-reference stream.
    /// </summary>
    public long CrossReferenceOffset { get; }

    /// <summary>
    ///     Gets a value indicating whether the revision's cross-reference section is a cross-reference stream
    ///     rather than a classic table.
    /// </summary>
    public bool IsCrossReferenceStream { get; }

    /// <summary>
    ///     Gets the byte offset of the cross-reference stream named by the trailer's <c>/XRefStm</c> entry in a
    ///     hybrid-reference file, or <see langword="null"/> when the revision has none.
    /// </summary>
    public long? HybridStreamOffset { get; }

    /// <summary>
    ///     Gets the byte offset just past the revision's <c>%%EOF</c> marker and the end-of-line that follows it,
    ///     or -1 when no <c>startxref</c> pointing at this revision's section is followed by <c>%%EOF</c>.
    /// </summary>
    public long EndOffset { get; }

    /// <summary>
    ///     Gets the revision's trailer dictionary (the stream dictionary for a cross-reference stream).
    /// </summary>
    public PdfDictionary Trailer { get; }

    /// <summary>
    ///     Returns a short description of the revision, for diagnostics.
    /// </summary>
    /// <returns>The index and offsets, for example <c>revision 0 (xref at 1234, ends at 1500)</c>.</returns>
    public override string ToString() =>
        $"revision {Index} ({(IsCrossReferenceStream ? "xref stream" : "xref")} at {CrossReferenceOffset}, ends at {EndOffset})";
}
