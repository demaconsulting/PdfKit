using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Writing;

/// <summary>
///     The document state an incremental update needs, independent of the document class that holds it.
/// </summary>
/// <remarks>
///     Keeping the input explicit lets the incremental writer be tested without a document and keeps the
///     Writing subsystem free of any dependency on the Document subsystem. Immutable; the objects it refers to
///     must not be modified while the save runs.
/// </remarks>
/// <param name="Original">The complete original file bytes, written first and unchanged.</param>
/// <param name="PreviousSectionOffset">
///     The physical offset in <paramref name="Original"/> of the newest cross-reference section (the
///     <c>xref</c> keyword or the cross-reference stream's object header).
/// </param>
/// <param name="PreviousIsStream">
///     Whether the newest section is a cross-reference stream; the update writes a section of the same kind. A
///     hybrid file's newest section is a classic table.
/// </param>
/// <param name="OffsetBase">
///     The number of bytes the original's recorded offsets are counted after (the bytes before its
///     <c>%PDF-</c> header when its offsets are counted from the header); 0 for a normal file. Every offset the
///     update writes is a physical offset minus this base, so that it follows the original's convention.
/// </param>
/// <param name="Trailer">
///     The newest trailer as held in memory, including edits (for example a new <c>/Info</c>); its document
///     entries are carried into the update trailer.
/// </param>
/// <param name="PreviousSize">
///     One more than the highest object number in use in the original (normally its <c>/Size</c>); the update's
///     <c>/Size</c> is never smaller. A <see cref="long"/>, so that an original using object number
///     <see cref="int.MaxValue"/> can be described without wrapping; an update whose <c>/Size</c> would then
///     exceed <see cref="int.MaxValue"/> is refused.
/// </param>
/// <param name="Changes">The new and changed objects to write, by identity; each identity at most once.</param>
/// <param name="Resolver">
///     Resolves every in-memory object identity to its current value (new and replaced objects first, then the
///     loaded file), so that a changed stream's <c>/Filter</c> or <c>/DecodeParms</c> given as an indirect
///     reference can be followed and written without crypt filters; must not be null.
/// </param>
internal sealed record IncrementalSaveInput(
    ReadOnlyMemory<byte> Original,
    long PreviousSectionOffset,
    bool PreviousIsStream,
    long OffsetBase,
    PdfDictionary Trailer,
    long PreviousSize,
    IReadOnlyList<KeyValuePair<PdfObjectId, PdfObject>> Changes,
    IPdfObjectResolver Resolver);
