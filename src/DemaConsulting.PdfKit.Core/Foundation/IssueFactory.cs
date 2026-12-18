using System.Collections.ObjectModel;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Builds the <see cref="PdfIssue"/> values that every layer of the library creates in the same way: limits, the
///     defects of document-level features (forms, embedded files, metadata, annotations), and the context of an issue.
/// </summary>
/// <remarks>
///     This is the part of the issue construction that has no dependency on the readers, so the document and the
///     extractors build identical issues for the same defect. The issues that need a font, an image, or an extraction
///     setting are built by the mapper of the layer that owns those types. All members are stateless and thread-safe.
/// </remarks>
internal static class IssueFactory
{
    /// <summary>
    ///     The context key that names the original kind of a content or structure issue.
    /// </summary>
    internal const string SourceKey = "source";

    /// <summary>
    ///     Creates the issue that names a limit that was reached.
    /// </summary>
    /// <param name="message">The description.</param>
    /// <param name="limitName">The name of the option that configures the limit.</param>
    /// <param name="limitValue">The configured value.</param>
    /// <param name="pageIndex">The zero-based index of the page, or null for a document-level issue.</param>
    /// <param name="location">Where the limit was reached, or null.</param>
    /// <returns>A <see cref="PdfIssueKind.LimitReached"/> error.</returns>
    internal static PdfIssue CreateLimitReached(string message, string limitName, long limitValue, int? pageIndex, PdfContentLocation? location) =>
        new(PdfIssueKind.LimitReached, PdfIssueSeverity.Error, message)
        {
            PageIndex = pageIndex,
            Location = location,
            LimitName = limitName,
            LimitValue = limitValue,
        };

    /// <summary>
    ///     Creates the issue for a defect of the interactive form.
    /// </summary>
    /// <param name="message">The description.</param>
    /// <returns>A <see cref="PdfIssueKind.FormDefect"/> warning.</returns>
    internal static PdfIssue CreateFormDefect(string message) =>
        new(PdfIssueKind.FormDefect, PdfIssueSeverity.Warning, message);

    /// <summary>
    ///     Creates the issue for a defect found while reading the font inventory of a document.
    /// </summary>
    /// <param name="message">The description.</param>
    /// <returns>A <see cref="PdfIssueKind.FontDefect"/> warning.</returns>
    internal static PdfIssue CreateFontDefect(string message) =>
        new(PdfIssueKind.FontDefect, PdfIssueSeverity.Warning, message);

    /// <summary>
    ///     Creates the issue for a defect found while reading the JavaScript inventory of a document.
    /// </summary>
    /// <param name="message">The description.</param>
    /// <returns>A <see cref="PdfIssueKind.JavaScriptDefect"/> warning.</returns>
    internal static PdfIssue CreateJavaScriptDefect(string message) =>
        new(PdfIssueKind.JavaScriptDefect, PdfIssueSeverity.Warning, message);

    /// <summary>
    ///     Creates the issue for a defect of the embedded files.
    /// </summary>
    /// <param name="message">The description.</param>
    /// <returns>A <see cref="PdfIssueKind.EmbeddedFileDefect"/> warning.</returns>
    internal static PdfIssue CreateEmbeddedFileDefect(string message) =>
        new(PdfIssueKind.EmbeddedFileDefect, PdfIssueSeverity.Warning, message);

    /// <summary>
    ///     Creates the issue for a defect of document-level metadata (page labels, the language, or XMP).
    /// </summary>
    /// <param name="message">The description.</param>
    /// <returns>A <see cref="PdfIssueKind.MetadataDefect"/> warning.</returns>
    internal static PdfIssue CreateMetadataDefect(string message) =>
        new(PdfIssueKind.MetadataDefect, PdfIssueSeverity.Warning, message);

    /// <summary>
    ///     Creates the issue for an entry of a page's <c>/Annots</c> array that is not an annotation, or for the array
    ///     itself.
    /// </summary>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <param name="annotationIndex">The position of the entry in the array, or null for the array itself.</param>
    /// <param name="objectId">The entry or array when it is an indirect object, or null.</param>
    /// <param name="message">What is wrong.</param>
    /// <param name="annotationSubtype">The <c>/Subtype</c> of the entry without the slash, or null when it has none.</param>
    /// <returns>An <see cref="PdfIssueKind.AnnotationDefect"/> warning.</returns>
    internal static PdfIssue CreateAnnotationEntryDefect(
        int pageIndex,
        int? annotationIndex,
        PdfObjectId? objectId,
        string message,
        string? annotationSubtype = null) =>
        new(PdfIssueKind.AnnotationDefect, PdfIssueSeverity.Warning, message)
        {
            PageIndex = pageIndex,
            ObjectId = objectId,
            Context = CreateAnnotationContext(annotationIndex, annotationSubtype),
        };

    /// <summary>
    ///     Creates the context of an annotation defect: the position in the array and the subtype, each when known.
    /// </summary>
    /// <param name="annotationIndex">The position of the entry in the array, or null for the array itself.</param>
    /// <param name="annotationSubtype">The subtype name without the slash, or null.</param>
    /// <returns>A read-only dictionary with the known entries.</returns>
    private static IReadOnlyDictionary<string, string> CreateAnnotationContext(int? annotationIndex, string? annotationSubtype)
    {
        var entries = new Dictionary<string, string>();
        if (annotationIndex is { } index)
        {
            entries["annotationIndex"] = index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        if (annotationSubtype is not null)
        {
            entries["annotationSubtype"] = annotationSubtype;
        }

        return new ReadOnlyDictionary<string, string>(entries);
    }

    /// <summary>
    ///     Prepares the message of an exception to be embedded in a sentence of an issue.
    /// </summary>
    /// <param name="message">The exception message.</param>
    /// <returns>The message trimmed, without a final period, so that it can continue or end a sentence.</returns>
    internal static string Cause(string message) => message.Trim().TrimEnd('.');

    /// <summary>
    ///     Creates a context with one entry.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <returns>A read-only dictionary holding the entry.</returns>
    internal static IReadOnlyDictionary<string, string> CreateContext(string key, string value) =>
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string> { [key] = value });

    /// <summary>
    ///     Creates the context of an issue from several name and value pairs.
    /// </summary>
    /// <param name="entries">The pairs; names must be distinct.</param>
    /// <returns>A read-only dictionary holding the pairs.</returns>
    internal static IReadOnlyDictionary<string, string> CreateContext(params (string Key, string Value)[] entries) =>
        new ReadOnlyDictionary<string, string>(entries.ToDictionary(entry => entry.Key, entry => entry.Value));
}
