using System.Collections.ObjectModel;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     What a save wrote: the size and layout of the output and the positions of tracked values.
/// </summary>
/// <remarks>
///     <para>
///         All offsets count from the first byte the save wrote to its output, which is the start of the file
///         when saving to an empty stream or a file. For an incremental update the original bytes are part of
///         the output, so <see cref="StartOffset"/> is the original length and every reported offset is a
///         position in the complete updated file.
///     </para>
///     <para>
///         The result lets a caller patch values of fixed length after saving, which is how digital signatures
///         are applied: reserve a zero-filled hexadecimal <c>/Contents</c> string and a <c>/ByteRange</c> array of
///         fixed-width integers, track both with <see cref="PdfSaveOptions.TrackedObjects"/>, save, then overwrite the
///         bytes at their reported ranges (the signing library does this for signatures; use it directly for values it
///         does not cover). To learn what object a written value has in the file, open the output. Instances are
///         immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class PdfSaveResult
{
    /// <summary>
    ///     The written ranges of each tracked value, by reference identity.
    /// </summary>
    private readonly Dictionary<PdfObject, IReadOnlyList<PdfByteRange>> _positions;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfSaveResult"/> class.
    /// </summary>
    /// <param name="length">The total number of bytes written.</param>
    /// <param name="startOffset">The offset of the first byte that is new in this save.</param>
    /// <param name="crossReferenceOffset">The offset of the new cross-reference section, or 0 when none was written.</param>
    /// <param name="hasNewRevision">Whether a new revision was written.</param>
    /// <param name="objectOffsets">The offset of each written object's header, by written identity; copied.</param>
    /// <param name="objectIds">The written identity of each in-memory object; copied.</param>
    /// <param name="positions">The positions recorded by the serializer, by reference identity; converted and copied.</param>
    /// <exception cref="ArgumentNullException">Thrown when a collection is null.</exception>
    internal PdfSaveResult(
        long length,
        long startOffset,
        long crossReferenceOffset,
        bool hasNewRevision,
        IReadOnlyDictionary<PdfObjectId, long> objectOffsets,
        IReadOnlyDictionary<PdfObjectId, PdfObjectId> objectIds,
        IReadOnlyDictionary<PdfObject, List<(long Offset, long Length)>> positions)
    {
        ArgumentNullException.ThrowIfNull(objectOffsets);
        ArgumentNullException.ThrowIfNull(objectIds);
        ArgumentNullException.ThrowIfNull(positions);

        Length = length;
        StartOffset = startOffset;
        CrossReferenceOffset = crossReferenceOffset;
        HasNewRevision = hasNewRevision;
        ObjectOffsets = new ReadOnlyDictionary<PdfObjectId, long>(objectOffsets.ToDictionary());
        ObjectIds = new ReadOnlyDictionary<PdfObjectId, PdfObjectId>(objectIds.ToDictionary());

        // Copy the positions into immutable public ranges, keeping reference-identity lookup
        var copy = new Dictionary<PdfObject, IReadOnlyList<PdfByteRange>>(ReferenceEqualityComparer.Instance);
        foreach (var (value, ranges) in positions)
        {
            copy.Add(value, ranges.Select(range => new PdfByteRange(range.Offset, range.Length)).ToList().AsReadOnly());
        }

        _positions = copy;
    }

    /// <summary>
    ///     Gets the total number of bytes written to the output, including the original bytes of an
    ///     incremental update.
    /// </summary>
    public long Length { get; }

    /// <summary>
    ///     Gets the offset of the first byte that is new in this save: 0 for a full save, and the length of the
    ///     original file for an incremental update.
    /// </summary>
    public long StartOffset { get; }

    /// <summary>
    ///     Gets the offset of the cross-reference section written by this save (the <c>xref</c> keyword or the
    ///     cross-reference stream's object header), or 0 when <see cref="HasNewRevision"/> is false.
    /// </summary>
    public long CrossReferenceOffset { get; }

    /// <summary>
    ///     Gets a value indicating whether the save wrote a new revision; <see langword="false"/> for an
    ///     incremental save of a document without changes, whose output is the original file unchanged.
    /// </summary>
    public bool HasNewRevision { get; }

    /// <summary>
    ///     Gets the offset of the <c>n g obj</c> header of every object written directly to the file, keyed by
    ///     the identity it was written with; objects stored inside object streams have no entry.
    /// </summary>
    internal IReadOnlyDictionary<PdfObjectId, long> ObjectOffsets { get; }

    /// <summary>
    ///     Gets the identity each in-memory object was written with, keyed by its in-memory identity: the new,
    ///     dense numbering of a full save, or the unchanged identity in an incremental update. Objects that were
    ///     not written (unreachable, or unchanged in an update) have no entry.
    /// </summary>
    internal IReadOnlyDictionary<PdfObjectId, PdfObjectId> ObjectIds { get; }

    /// <summary>
    ///     Returns every place a tracked value was written, delimiters included.
    /// </summary>
    /// <remarks>
    ///     A value written several times has several ranges, in file order. Values inside object streams are
    ///     never reported, because their bytes are compressed; a save writes objects with tracked values
    ///     directly.
    /// </remarks>
    /// <param name="trackedObject">A value from <see cref="PdfSaveOptions.TrackedObjects"/>; compared by reference identity.</param>
    /// <returns>The ranges, or an empty list when the value was not tracked or not written.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="trackedObject"/> is null.</exception>
    public IReadOnlyList<PdfByteRange> GetPositions(PdfObject trackedObject)
    {
        ArgumentNullException.ThrowIfNull(trackedObject);
        return _positions.TryGetValue(trackedObject, out var ranges) ? ranges : [];
    }
}
