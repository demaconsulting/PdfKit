using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Parsing;

/// <summary>
///     One cross-reference section as read from the file: the entries and trailer of one revision.
/// </summary>
/// <remarks>
///     Each incremental update appends a section, so the sections of a file are its revisions. The section
///     keeps what later steps need to reason about revisions: where the section starts (the <c>startxref</c>
///     value of its revision), whether it is a cross-reference stream, the hybrid stream of a hybrid-reference
///     file, the end of the revision after its <c>%%EOF</c> marker, and its trailer. All offsets are physical
///     offsets in the file data. Instances are immutable once created and safe to share between threads,
///     except that the trailer dictionary is the mutable object parsed from the file.
/// </remarks>
internal sealed class CrossReferenceSection
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="CrossReferenceSection"/> class.
    /// </summary>
    /// <param name="offset">The byte offset where the section starts.</param>
    /// <param name="isStream">Whether the section is a cross-reference stream.</param>
    /// <param name="hybridStreamOffset">The byte offset of the <c>/XRefStm</c> stream, or <see langword="null"/>.</param>
    /// <param name="previousOffset">The byte offset of the previous section from <c>/Prev</c>, or <see langword="null"/>.</param>
    /// <param name="endOffset">The byte offset just past the revision's <c>%%EOF</c> line, or -1.</param>
    /// <param name="trailer">The trailer dictionary (the stream dictionary for a cross-reference stream).</param>
    /// <param name="entries">The section's own entries, including those of its hybrid stream.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="trailer"/> or <paramref name="entries"/> is null.</exception>
    public CrossReferenceSection(
        long offset,
        bool isStream,
        long? hybridStreamOffset,
        long? previousOffset,
        long endOffset,
        PdfDictionary trailer,
        IReadOnlyDictionary<int, CrossReferenceEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(trailer);
        ArgumentNullException.ThrowIfNull(entries);
        Offset = offset;
        IsStream = isStream;
        HybridStreamOffset = hybridStreamOffset;
        PreviousOffset = previousOffset;
        EndOffset = endOffset;
        Trailer = trailer;
        Entries = entries;
    }

    /// <summary>
    ///     Gets the byte offset where the section starts: the <c>xref</c> keyword of a classic table or the
    ///     object header of a cross-reference stream.
    /// </summary>
    public long Offset { get; }

    /// <summary>
    ///     Gets a value indicating whether the section is a cross-reference stream rather than a classic table.
    /// </summary>
    public bool IsStream { get; }

    /// <summary>
    ///     Gets the byte offset of the cross-reference stream named by <c>/XRefStm</c> in a hybrid-reference
    ///     file, or <see langword="null"/> when there is none.
    /// </summary>
    public long? HybridStreamOffset { get; }

    /// <summary>
    ///     Gets the byte offset of the previous section from the <c>/Prev</c> entry, or <see langword="null"/>
    ///     for the oldest section.
    /// </summary>
    public long? PreviousOffset { get; }

    /// <summary>
    ///     Gets the byte offset just past the end-of-file marker of this revision, or -1 when it cannot be
    ///     determined.
    /// </summary>
    /// <remarks>
    ///     The end is the <c>%%EOF</c> that follows a <c>startxref</c> pointing at this section, plus one
    ///     end-of-line marker (CR LF, LF, or CR) if present. A revision's bytes are the file up to this offset,
    ///     which is what incremental updates append to and what signatures cover.
    /// </remarks>
    public long EndOffset { get; }

    /// <summary>
    ///     Gets the trailer dictionary: the <c>trailer</c> of a classic table or the dictionary of a
    ///     cross-reference stream.
    /// </summary>
    public PdfDictionary Trailer { get; }

    /// <summary>
    ///     Gets the entries defined by this section, keyed by object number.
    /// </summary>
    public IReadOnlyDictionary<int, CrossReferenceEntry> Entries { get; }
}
