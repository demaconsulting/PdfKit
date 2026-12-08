using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Writing;

/// <summary>
///     The document state a full save needs, independent of the document class that holds it.
/// </summary>
/// <remarks>
///     Keeping the input explicit lets the full-save writer be tested without a document and keeps the Writing
///     subsystem free of any dependency on the Document subsystem. Immutable; the objects it refers to must not
///     be modified while the save runs.
/// </remarks>
/// <param name="Resolver">
///     Resolves every in-memory object identity to its current value (new and replaced objects first, then the
///     loaded file); returns <see cref="PdfNull.Instance"/> for an identity that holds no object.
/// </param>
/// <param name="Trailer">
///     The in-memory trailer: <c>/Root</c> (required, a reference to the catalog), <c>/Info</c> (optional, a
///     reference or a direct dictionary), and <c>/ID</c> (optional, whose permanent part is kept).
/// </param>
/// <param name="Version">The PDF version to write in the header, for example 1.7.</param>
/// <param name="IsEncrypted">Whether the source document is encrypted (its objects are held decrypted).</param>
internal sealed record FullSaveInput(
    IPdfObjectResolver Resolver,
    PdfDictionary Trailer,
    Version Version,
    bool IsEncrypted);
