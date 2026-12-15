namespace DemaConsulting.PdfKit;

/// <summary>
///     The mark information dictionary of a document (<c>/MarkInfo</c> in the catalog, ISO 32000-2 §14.7.1): whether
///     the document claims to be a tagged PDF and whether its tags may be unreliable.
/// </summary>
/// <remarks>
///     Read by <see cref="PdfStructureTree.Read(PdfDocument, PdfStructureReadOptions, CancellationToken)"/>. Entries that are missing or not booleans read as
///     <see langword="false"/>. An immutable value, thread-safe.
/// </remarks>
/// <param name="IsPresent">Whether the catalog has a <c>/MarkInfo</c> dictionary.</param>
/// <param name="IsMarked">
///     The <c>/Marked</c> flag: the document conforms to the tagged PDF conventions (it claims to be tagged).
/// </param>
/// <param name="HasSuspects">
///     The <c>/Suspects</c> flag: the producer could not guarantee the tags (for example after converting a document
///     whose content it could not fully interpret); the structure tree should not be trusted.
/// </param>
/// <param name="HasUserProperties">
///     The <c>/UserProperties</c> flag: the structure tree holds user properties (attributes owned by
///     <c>/UserProperties</c>).
/// </param>
public readonly record struct PdfMarkInfo(bool IsPresent, bool IsMarked, bool HasSuspects, bool HasUserProperties);
