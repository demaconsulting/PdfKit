using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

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
///         (<see cref="CrossReferenceOffset"/>, the value a following update writes as <c>/Prev</c>).
///         <see cref="DefinedObjects"/> and <see cref="FreedObjectNumbers"/> list what the revision's section
///         changed, which lets signature verification report what an update made after a signature did. Instances
///         are immutable and thread-safe, except that <see cref="Trailer"/> is the document's mutable dictionary.
///     </para>
///     <para>
///         A document has revisions only when it was opened from a file whose cross-reference sections could be read:
///         a repaired document and a created document have none (<see cref="PdfDocument.IsRepaired"/>), and saving does
///         not add revisions to the document in memory. Use <see cref="EndOffset"/> to cut "the document as it was at
///         the end of that revision" out of the file data (<c>data[..(int)revision.EndOffset]</c>): for a signature,
///         the revision at <c>CoveredRevisionIndex</c> (when it is not null) of the signing library's
///         <c>PdfSignatureInfo</c> is the document
///         as the signer saw it, which is the record a regulated workflow (for example 21 CFR 11.70, signature and
///         record linking) keeps. A revision whose <see cref="EndOffset"/> is -1 cannot be cut that way.
///     </para>
/// </remarks>
public sealed class PdfRevision
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfRevision"/> class.
    /// </summary>
    /// <param name="index">The zero-based position of the revision, oldest first.</param>
    /// <param name="section">
    ///     The revision's cross-reference section, which gives its offset, kind, hybrid stream offset, end offset, and
    ///     trailer dictionary; must not be null.
    /// </param>
    /// <param name="definedObjects">The identities the section marks in use, in any order; must not be null.</param>
    /// <param name="freedObjectNumbers">The object numbers the section marks free, in any order; must not be null.</param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="section"/>, <paramref name="definedObjects"/>, or
    ///     <paramref name="freedObjectNumbers"/> is null.
    /// </exception>
    internal PdfRevision(
        int index,
        CrossReferenceSection section,
        IEnumerable<PdfObjectId> definedObjects,
        IEnumerable<int> freedObjectNumbers)
    {
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(definedObjects);
        ArgumentNullException.ThrowIfNull(freedObjectNumbers);
        Index = index;
        CrossReferenceOffset = section.Offset;
        IsCrossReferenceStream = section.IsStream;
        HybridStreamOffset = section.HybridStreamOffset;
        EndOffset = section.EndOffset;
        Trailer = section.Trailer;

        // Sorted copies give a stable, comparable order whatever order the section listed its entries in
        DefinedObjects = definedObjects.OrderBy(id => id.Number).ToList().AsReadOnly();
        FreedObjectNumbers = freedObjectNumbers.Order().ToList().AsReadOnly();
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
    ///     Gets the objects the revision's cross-reference section marks in use, sorted by object number: the
    ///     objects the revision wrote or rewrote.
    /// </summary>
    /// <remarks>
    ///     The entries of a hybrid file's <c>/XRefStm</c> stream count as part of the revision. An object stored
    ///     in an object stream is listed with generation 0. The section of the original file lists every object
    ///     of the file; the section of an incremental update lists only what the update added or changed (plus
    ///     any structural objects it needs, such as a cross-reference stream or an object stream). Object 0, the
    ///     head of the free list, is never listed.
    /// </remarks>
    public IReadOnlyList<PdfObjectId> DefinedObjects { get; }

    /// <summary>
    ///     Gets the object numbers, other than 0, that the revision's cross-reference section marks free, sorted
    ///     ascending: objects the revision deleted, or numbers it reserved without an object.
    /// </summary>
    public IReadOnlyList<int> FreedObjectNumbers { get; }

    /// <summary>
    ///     Returns a short description of the revision, for diagnostics.
    /// </summary>
    /// <returns>The index and offsets, for example <c>revision 0 (xref at 1234, ends at 1500)</c>.</returns>
    public override string ToString() =>
        $"revision {Index} ({(IsCrossReferenceStream ? "xref stream" : "xref")} at {CrossReferenceOffset}, ends at {EndOffset})";
}
