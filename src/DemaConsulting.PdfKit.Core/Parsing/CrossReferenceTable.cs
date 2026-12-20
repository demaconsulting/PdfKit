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
    /// <param name="objectStreamIds">The object streams found by a repair scan; empty otherwise.</param>
    /// <param name="offsetBase">
    ///     The correction the reader added to every offset recorded in the file; 0 for a normal file and for a
    ///     repaired table. Must not be negative.
    /// </param>
    /// <param name="catalogIds">
    ///     The identities of the objects a repair scan found to be direct catalog dictionaries; empty otherwise.
    /// </param>
    /// <param name="repair">
    ///     What a repair scan found, which also marks the table as rebuilt by scanning the file; null for a table
    ///     read from cross-reference sections.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when any reference argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="offsetBase"/> or the unrecorded replacements of <paramref name="repair"/> is negative.
    /// </exception>
    public CrossReferenceTable(
        IReadOnlyDictionary<int, CrossReferenceEntry> entries,
        PdfDictionary trailer,
        IReadOnlyList<CrossReferenceSection> sections,
        IReadOnlyList<PdfObjectId> objectStreamIds,
        long offsetBase = 0,
        IReadOnlyCollection<PdfObjectId>? catalogIds = null,
        RepairDetails? repair = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offsetBase);
        ArgumentOutOfRangeException.ThrowIfNegative(repair?.UnrecordedReplacements ?? 0);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(trailer);
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(objectStreamIds);
        Entries = entries;
        Trailer = trailer;
        Sections = sections;
        IsRepaired = repair is not null;
        ObjectStreamIds = objectStreamIds;
        OffsetBase = offsetBase;
        CatalogIds = catalogIds ?? [];
        RepairNotes = repair?.Notes ?? [];
        RepairReplacements = repair?.Replacements ?? [];
        UnrecordedReplacements = repair?.UnrecordedReplacements ?? 0;
        HasConflictingEncrypt = repair?.EncryptConflict ?? false;
        ClampedGenerations = repair?.ClampedGenerations ?? [];
        UnrecordedClampedGenerations = repair?.UnrecordedClampedGenerations ?? 0;
        PageRootIds = repair?.PageRootIds ?? [];
        DeclaredRoot = repair?.DeclaredRoot;
    }

    /// <summary>
    ///     What a repair scan found about tolerated damage.
    /// </summary>
    /// <param name="Notes">The notes, such as an object defined more than once.</param>
    /// <param name="Replacements">The structured form of the replacement notes (at most the notes' cap).</param>
    /// <param name="UnrecordedReplacements">The number of replacements beyond those in <paramref name="Replacements"/>.</param>
    /// <param name="EncryptConflict">
    ///     <see langword="true"/> when trailers naming the same root disagree on <c>/Encrypt</c>.
    /// </param>
    /// <param name="ClampedGenerations">
    ///     The objects whose out-of-range generation number was read as 0 (at most the notes' cap), or
    ///     <see langword="null"/> for none.
    /// </param>
    /// <param name="UnrecordedClampedGenerations">The number of clamps beyond those in <paramref name="ClampedGenerations"/>.</param>
    /// <param name="PageRootIds">
    ///     The identities of the direct page tree nodes (<c>/Type /Pages</c>) without a <c>/Parent</c> that the scan
    ///     found, in file order, or <see langword="null"/> for none.
    /// </param>
    /// <param name="DeclaredRoot">
    ///     The <c>/Root</c> value of the newest trailer that has one, as written (a reference or a direct dictionary),
    ///     or <see langword="null"/> when no trailer names a root.
    /// </param>
    public readonly record struct RepairDetails(
        IReadOnlyList<string> Notes,
        IReadOnlyList<RepairReplacement> Replacements,
        int UnrecordedReplacements,
        bool EncryptConflict = false,
        IReadOnlyList<ClampedGeneration>? ClampedGenerations = null,
        int UnrecordedClampedGenerations = 0,
        IReadOnlyCollection<PdfObjectId>? PageRootIds = null,
        PdfObject? DeclaredRoot = null);

    /// <summary>
    ///     An object whose generation number was out of range and was read as 0.
    /// </summary>
    /// <param name="Id">The identity of the object, with generation 0.</param>
    /// <param name="Offset">The file offset of the object header.</param>
    /// <param name="WrittenGeneration">The generation number as written in the file.</param>
    public readonly record struct ClampedGeneration(PdfObjectId Id, long Offset, string WrittenGeneration);

    /// <summary>
    ///     Gets the objects whose out-of-range generation number a repair scan read as 0, in file order, without those
    ///     beyond the recording cap; empty for a table read from cross-reference sections.
    /// </summary>
    public IReadOnlyList<ClampedGeneration> ClampedGenerations { get; }

    /// <summary>
    ///     Gets the number of clamped generation numbers beyond those in <see cref="ClampedGenerations"/>; 0 when none
    ///     were dropped.
    /// </summary>
    public int UnrecordedClampedGenerations { get; }

    /// <summary>
    ///     Gets the identities of the direct page tree nodes without a <c>/Parent</c> that a repair scan found (the
    ///     top of a page tree), in file order; empty for a table read from cross-reference sections.
    /// </summary>
    public IReadOnlyCollection<PdfObjectId> PageRootIds { get; }

    /// <summary>
    ///     Gets the <c>/Root</c> value that the newest trailer naming one declared, as written, which the root of the
    ///     table may differ from when the declared one was not a usable catalog; <see langword="null"/> when no
    ///     trailer names a root and for a table read from cross-reference sections.
    /// </summary>
    public PdfObject? DeclaredRoot { get; }

    /// <summary>
    ///     Gets a value indicating whether a repair scan found trailers that name the same root but disagree on
    ///     <c>/Encrypt</c>; <see langword="false"/> for a table read from cross-reference sections.
    /// </summary>
    public bool HasConflictingEncrypt { get; }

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
