using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Parsing;

/// <summary>
///     The merged cross-reference data of a file: where every object is, the trailer, and the revisions.
/// </summary>
/// <remarks>
///     Produced by <see cref="CrossReferenceReader.Read"/> from the file's sections, or by
///     <see cref="CrossReferenceRepair"/> by scanning the file when the sections are missing or broken. The
///     object store looks objects up here. Instances are immutable once created and safe to share between
///     threads, except that the trailer dictionary is the mutable object parsed from the file.
/// </remarks>
internal sealed class CrossReferenceTable
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="CrossReferenceTable"/> class.
    /// </summary>
    /// <param name="entries">The merged entries keyed by object number.</param>
    /// <param name="trailer">The trailer dictionary.</param>
    /// <param name="sections">The sections, oldest first; empty for a repaired table.</param>
    /// <param name="isRepaired">Whether the table was rebuilt by scanning the file.</param>
    /// <param name="objectStreamIds">The object streams found by a repair scan; empty otherwise.</param>
    /// <param name="offsetBase">
    ///     The correction the reader added to every offset recorded in the file; 0 for a normal file and for a
    ///     repaired table. Must not be negative.
    /// </param>
    /// <param name="catalogIds">
    ///     The identities of the objects a repair scan found to be direct catalog dictionaries; empty otherwise.
    /// </param>
    /// <param name="repairNotes">
    ///     Notes on tolerated damage found by a repair scan, such as an object defined more than once; empty
    ///     otherwise.
    /// </param>
    /// <param name="repairReplacements">
    ///     The structured form of the replacement notes (at most the notes' cap); empty otherwise.
    /// </param>
    /// <param name="unrecordedReplacements">
    ///     The number of replacements beyond those in <paramref name="repairReplacements"/>; 0 otherwise. Must not be
    ///     negative.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when any reference argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="offsetBase"/> or <paramref name="unrecordedReplacements"/> is negative.
    /// </exception>
    public CrossReferenceTable(
        IReadOnlyDictionary<int, CrossReferenceEntry> entries,
        PdfDictionary trailer,
        IReadOnlyList<CrossReferenceSection> sections,
        bool isRepaired,
        IReadOnlyList<PdfObjectId> objectStreamIds,
        long offsetBase = 0,
        IReadOnlyCollection<PdfObjectId>? catalogIds = null,
        IReadOnlyList<string>? repairNotes = null,
        IReadOnlyList<RepairReplacement>? repairReplacements = null,
        int unrecordedReplacements = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offsetBase);
        ArgumentOutOfRangeException.ThrowIfNegative(unrecordedReplacements);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(trailer);
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(objectStreamIds);
        Entries = entries;
        Trailer = trailer;
        Sections = sections;
        IsRepaired = isRepaired;
        ObjectStreamIds = objectStreamIds;
        OffsetBase = offsetBase;
        CatalogIds = catalogIds ?? [];
        RepairNotes = repairNotes ?? [];
        RepairReplacements = repairReplacements ?? [];
        UnrecordedReplacements = unrecordedReplacements;
    }

    /// <summary>
    ///     Gets the notes a repair scan made about tolerated damage, such as an object defined more than once
    ///     (the later definition replaces the earlier one); empty for a table read from cross-reference sections.
    /// </summary>
    /// <remarks>
    ///     The same facts are available in structured form in <see cref="RepairReplacements"/>, which the document
    ///     reports as issues.
    /// </remarks>
    public IReadOnlyList<string> RepairNotes { get; }

    /// <summary>
    ///     Gets the structured form of the replacement notes: one entry per recorded object that a later definition
    ///     replaced, in file order; empty for a table read from cross-reference sections.
    /// </summary>
    public IReadOnlyList<RepairReplacement> RepairReplacements { get; }

    /// <summary>
    ///     Gets the number of replacements beyond those in <see cref="RepairReplacements"/> (the recording is capped);
    ///     0 when none were dropped.
    /// </summary>
    public int UnrecordedReplacements { get; }

    /// <summary>
    ///     Gets the identities (number and generation) of the direct catalog dictionaries found by a repair scan;
    ///     empty for a table read from cross-reference sections.
    /// </summary>
    public IReadOnlyCollection<PdfObjectId> CatalogIds { get; }

    /// <summary>
    ///     Gets the entries keyed by object number, where the newest revision's entry wins.
    /// </summary>
    public IReadOnlyDictionary<int, CrossReferenceEntry> Entries { get; }

    /// <summary>
    ///     Gets the trailer dictionary of the newest revision (for a repaired table, the merged trailer found by
    ///     the scan).
    /// </summary>
    public PdfDictionary Trailer { get; }

    /// <summary>
    ///     Gets the cross-reference sections in file order, oldest revision first; empty for a repaired table.
    /// </summary>
    public IReadOnlyList<CrossReferenceSection> Sections { get; }

    /// <summary>
    ///     Gets a value indicating whether the table was rebuilt by scanning the file rather than read from its
    ///     cross-reference sections.
    /// </summary>
    public bool IsRepaired { get; }

    /// <summary>
    ///     Gets the object streams (<c>/Type /ObjStm</c>) found by a repair scan, in file order; empty for a
    ///     table read from cross-reference sections.
    /// </summary>
    public IReadOnlyList<PdfObjectId> ObjectStreamIds { get; }

    /// <summary>
    ///     Gets the number of bytes the file's recorded offsets are counted after: the bytes before the
    ///     <c>%PDF-</c> header when the file's offsets are counted from the header rather than from the first byte
    ///     of the data, and 0 otherwise (always 0 for a repaired table).
    /// </summary>
    /// <remarks>
    ///     Every offset in <see cref="Entries"/> and <see cref="Sections"/> is already corrected and physical. An
    ///     incremental update appended to the file must record its own offsets in the file's convention, which is
    ///     the physical offset minus this base, so that readers can apply one correction to the whole file.
    /// </remarks>
    public long OffsetBase { get; }
}
