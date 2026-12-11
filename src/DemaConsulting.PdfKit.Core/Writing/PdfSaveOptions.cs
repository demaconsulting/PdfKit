using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     How a document is saved: as a complete new file, or as an incremental update appended to the original file.
/// </summary>
public enum PdfSaveMode
{
    /// <summary>
    ///     Write a complete new file holding only the objects reachable from the catalog and the document
    ///     information, renumbered densely.
    /// </summary>
    Full,

    /// <summary>
    ///     Write the original file bytes unchanged, followed by the new and changed objects and a new
    ///     cross-reference section (ISO 32000-2 §7.5.6). Required to keep existing digital signatures valid. Refused
    ///     for an encrypted document (writing encryption is not supported), a repaired document, and a created
    ///     document, which has no original file; save those in full.
    /// </summary>
    Incremental,
}

/// <summary>
///     The kind of cross-reference section a full save writes.
/// </summary>
public enum PdfCrossReferenceFormat
{
    /// <summary>
    ///     A classic cross-reference table and trailer, readable by every PDF reader.
    /// </summary>
    Table,

    /// <summary>
    ///     A cross-reference stream (PDF 1.5), which is smaller and allows object streams; the header version is
    ///     raised to at least 1.5.
    /// </summary>
    Stream,
}

/// <summary>
///     The choices that control how a document is saved.
/// </summary>
/// <remarks>
///     <para>
///         The defaults write a complete file with a classic cross-reference table and compressed streams,
///         which every PDF reader understands. <see cref="CrossReferenceFormat"/>, <see cref="UseObjectStreams"/>,
///         and <see cref="RemoveEncryption"/> apply to full saves only: an incremental update always writes a
///         section of the same kind as the newest section of the original, never uses object streams, and is
///         refused for encrypted documents.
///     </para>
///     <para>
///         <see cref="TrackedObjects"/> lets a caller find where specific values were written, for example the
///         placeholders of a digital signature, through <see cref="PdfSaveResult.GetPositions"/>. Instances are
///         immutable once initialized and safe to share between threads, provided the tracked collection is not
///         modified.
///     </para>
/// </remarks>
public sealed class PdfSaveOptions
{
    /// <summary>
    ///     Gets the save mode; <see cref="PdfSaveMode.Full"/> by default.
    /// </summary>
    public PdfSaveMode Mode { get; init; } = PdfSaveMode.Full;

    /// <summary>
    ///     Gets the kind of cross-reference section of a full save; <see cref="PdfCrossReferenceFormat.Table"/>
    ///     by default.
    /// </summary>
    public PdfCrossReferenceFormat CrossReferenceFormat { get; init; } = PdfCrossReferenceFormat.Table;

    /// <summary>
    ///     Gets a value indicating whether a full save packs objects other than streams into compressed object
    ///     streams; <see langword="false"/> by default. Requires <see cref="PdfCrossReferenceFormat.Stream"/>.
    /// </summary>
    /// <remarks>
    ///     Objects that contain a tracked value are always written directly, so their positions can be reported.
    /// </remarks>
    public bool UseObjectStreams { get; init; }

    /// <summary>
    ///     Gets a value indicating whether streams that have no filter (other than XMP metadata) are written
    ///     Flate-compressed, together with object streams and cross-reference streams; <see langword="true"/> by
    ///     default. Streams that already have a filter are never re-encoded, and the document in memory is not
    ///     changed.
    /// </summary>
    public bool CompressStreams { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether a full save of an encrypted document writes a decrypted copy without
    ///     encryption; <see langword="false"/> by default, in which case saving an encrypted document is refused
    ///     so that protection is never removed by accident.
    /// </summary>
    public bool RemoveEncryption { get; init; }

    /// <summary>
    ///     Gets the values whose written positions are reported by <see cref="PdfSaveResult.GetPositions"/>,
    ///     compared by reference identity; empty by default. Must not be null.
    /// </summary>
    /// <remarks>
    ///     Shared singleton values (such as <see cref="PdfNull.Instance"/> or the predefined names) match every
    ///     place they occur, so track distinct instances, for example a new <see cref="PdfString"/> placeholder.
    /// </remarks>
    public IReadOnlyCollection<PdfObject> TrackedObjects { get; init; } = [];

    /// <summary>
    ///     Checks that the options form a valid combination.
    /// </summary>
    /// <remarks>
    ///     Called by the save operations before any byte is written, so invalid options never produce a partial
    ///     file.
    /// </remarks>
    /// <exception cref="ArgumentException">
    ///     Thrown when an enumeration value is undefined, <see cref="TrackedObjects"/> is null or holds null,
    ///     object streams are requested with a classic table, or an option that applies to full saves only is
    ///     changed from its default for an incremental save.
    /// </exception>
    internal void Validate()
    {
        // Enumeration values must be defined, and the tracked collection usable
        if (!Enum.IsDefined(Mode) || !Enum.IsDefined(CrossReferenceFormat))
        {
            throw new ArgumentException("The save options contain an undefined mode or cross-reference format.");
        }

        if (TrackedObjects is null || TrackedObjects.Any(item => item is null))
        {
            throw new ArgumentException("The tracked objects must be a collection without null values.");
        }

        // Object streams can only be located through a cross-reference stream
        if (UseObjectStreams && CrossReferenceFormat != PdfCrossReferenceFormat.Stream)
        {
            throw new ArgumentException("Object streams require the cross-reference stream format.");
        }

        // An incremental update follows the original file; full-save choices would be silently ignored
        if (Mode == PdfSaveMode.Incremental &&
            (CrossReferenceFormat != PdfCrossReferenceFormat.Table || UseObjectStreams || RemoveEncryption))
        {
            throw new ArgumentException(
                "The cross-reference format, object streams, and encryption removal apply to full saves only.");
        }
    }
}
