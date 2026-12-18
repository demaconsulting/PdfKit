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
    ///     for an encrypted document (an update would have to encrypt its new objects; save in full with <see cref="PdfSaveOptions.Encryption"/>), a repaired document, and a created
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
///         <see cref="RemoveEncryption"/>, and <see cref="Encryption"/> apply to full saves only: an incremental update
///         always writes a
///         section of the same kind as the newest section of the original, never uses object streams, and is
///         refused for encrypted documents. Neither kind of save produces a linearized file: see
///         <see cref="PdfDocument.Linearization"/>.
///     </para>
///     <para>
///         <see cref="TrackedObjects"/> lets a caller find where specific values were written, for example the
///         placeholders of a digital signature, through <see cref="PdfSaveResult.GetPositions"/>. An immutable record,
///         safe to share between threads, provided the tracked collection is not modified; use <see langword="with"/>
///         to change a copy. Each property is validated when it is set (an undefined enumeration value, or a null or
///         null-holding <see cref="TrackedObjects"/>, throws from the <c>init</c> accessor); the combinations of
///         properties are checked when the options are used.
///     </para>
/// </remarks>
public sealed record PdfSaveOptions
{
    /// <summary>
    ///     The value of <see cref="Mode"/>.
    /// </summary>
    private PdfSaveMode _mode = PdfSaveMode.Full;

    /// <summary>
    ///     The value of <see cref="CrossReferenceFormat"/>.
    /// </summary>
    private PdfCrossReferenceFormat _crossReferenceFormat = PdfCrossReferenceFormat.Table;

    /// <summary>
    ///     The value of <see cref="TrackedObjects"/>.
    /// </summary>
    private IReadOnlyCollection<PdfObject> _trackedObjects = [];

    /// <summary>
    ///     Gets the default options: a full save with a classic cross-reference table and compressed streams.
    /// </summary>
    public static PdfSaveOptions Default { get; } = new();

    /// <summary>
    ///     Gets the save mode; <see cref="PdfSaveMode.Full"/> by default.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a value that is not defined.</exception>
    public PdfSaveMode Mode
    {
        get => _mode;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The save mode is not a defined value.");
            }

            _mode = value;
        }
    }

    /// <summary>
    ///     Gets the kind of cross-reference section of a full save; <see cref="PdfCrossReferenceFormat.Table"/>
    ///     by default.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a value that is not defined.</exception>
    public PdfCrossReferenceFormat CrossReferenceFormat
    {
        get => _crossReferenceFormat;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The cross-reference format is not a defined value.");
            }

            _crossReferenceFormat = value;
        }
    }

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
    ///     Gets the encryption a full save applies to the written file; <see langword="null"/> (the default) writes the
    ///     file unencrypted.
    /// </summary>
    /// <remarks>
    ///     Applies to full saves only, and not together with <see cref="RemoveEncryption"/>. Encrypting an
    ///     already encrypted document replaces its protection with the new one. See
    ///     <see cref="PdfEncryptionOptions"/> for the schemes, the passwords, and what is encrypted.
    /// </remarks>
    public PdfEncryptionOptions? Encryption { get; init; }

    /// <summary>
    ///     Gets the values whose written positions are reported by <see cref="PdfSaveResult.GetPositions"/>,
    ///     compared by reference identity; empty by default.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Use it to find the bytes of a value that is written with a fixed length, so that a caller can patch it
    ///         after the save (the placeholders of a digital signature, or a stamped fingerprint). Shared singleton
    ///         values (such as <see cref="PdfNull.Instance"/> or the predefined names) match every place they
    ///         occur, so track distinct, direct instances, for example a new <see cref="PdfString"/> placeholder. A
    ///         value that is not written, or that is only inside an object stream, has no position, and a save with
    ///         tracked values writes the objects that contain them directly.
    ///     </para>
    ///     <para>
    ///         The signing library does this for signatures; use the option directly only for a value it does not
    ///         cover. The reported offsets are positions in the output (see <see cref="PdfSaveResult"/>).
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when set to null.</exception>
    /// <exception cref="ArgumentException">Thrown when the collection holds null.</exception>
    public IReadOnlyCollection<PdfObject> TrackedObjects
    {
        get => _trackedObjects;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.Any(item => item is null))
            {
                throw new ArgumentException("The tracked objects must be a collection without null values.", nameof(value));
            }

            _trackedObjects = value;
        }
    }

    /// <summary>
    ///     Checks that the options form a valid combination.
    /// </summary>
    /// <remarks>
    ///     Called by the save operations before any byte is written, so invalid options never produce a partial
    ///     file.
    /// </remarks>
    /// <exception cref="ArgumentException">
    ///     Thrown when object streams are requested with a classic table, or an option that applies to full saves
    ///     only is changed from its default for an incremental save.
    /// </exception>
    internal void Validate()
    {
        // Object streams can only be located through a cross-reference stream
        if (UseObjectStreams && CrossReferenceFormat != PdfCrossReferenceFormat.Stream)
        {
            throw new ArgumentException("Object streams require the cross-reference stream format.");
        }

        // An incremental update follows the original file; full-save choices would be silently ignored
        if (Mode == PdfSaveMode.Incremental &&
            (CrossReferenceFormat != PdfCrossReferenceFormat.Table || UseObjectStreams || RemoveEncryption || Encryption is not null))
        {
            throw new ArgumentException(
                "The cross-reference format, object streams, encryption, and encryption removal apply to full saves only.");
        }

        // A file is either decrypted or encrypted anew
        if (RemoveEncryption && Encryption is not null)
        {
            throw new ArgumentException("RemoveEncryption and Encryption cannot be combined.");
        }

        Encryption?.Validate();
    }
}
