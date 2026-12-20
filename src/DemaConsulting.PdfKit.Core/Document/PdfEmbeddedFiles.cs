using System.Collections;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The files embedded in a document: the attachments of the catalog's name tree, the files attached to pages by file
///     attachment annotations, the associated files (<c>/AF</c>) of the catalog and the pages, and the portfolio
///     description when the document is a PDF portfolio.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="PdfDocument.EmbeddedFiles"/> returns the snapshot of a document, which is never null and is empty
///         when the document embeds nothing. The collection is a read-only list, so
///         <c>foreach (var file in document.EmbeddedFiles)</c> lists every file. The order is: the name tree's files in
///         tree order, then the file attachment annotations in page order and then in the order of each page's
///         <c>/Annots</c> array, then the catalog's associated files, then the pages' associated files in page order.
///         A file reachable in more than one place is listed once (it is identified by its embedded file stream) and
///         its <see cref="PdfEmbeddedFile.Source"/> flags say where it was found.
///     </para>
///     <para>
///         <b>Portfolios.</b> <see cref="Portfolio"/> is not null when the catalog has a <c>/Collection</c>
///         dictionary, that is, when the document asks to be shown as a portfolio; it gives the schema, the view, the
///         initial document, and the sort. <see cref="PdfEmbeddedFile.CollectionItem"/> has the values of each file's
///         columns.
///     </para>
///     <para>
///         <b>Hostile files.</b> The reading never throws for malformed data, cannot be made to loop, and does not
///         decode any file: only the descriptive entries are read, so listing the files of a document costs nothing
///         proportional to their sizes. The name tree is walked with the bounds of <see cref="NameTreeReader"/>
///         (32 levels, 1,048,576 entries, cycles and shared nodes end); at most 10,000 files are listed; at most
///         1,000,000 page annotation entries are scanned; at most 1,000 entries of each associated files array are
///         read; names are cut at 4,096 characters and descriptions at 65,536 characters. A file specification
///         without an embedded stream (an external file name, or a broken <c>/EF</c>) is skipped and reported. A
///         damaged part is reported in <see cref="Issues"/> and a limit is reported there too with
///         <see cref="IsTruncated"/> set.
///     </para>
///     <para>
///         The snapshot is read once, when first requested, and does not follow later edits of the document. It is
///         thread-safe. Instances are created only by the library.
///     </para>
/// </remarks>
public sealed partial class PdfEmbeddedFiles : IReadOnlyList<PdfEmbeddedFile>
{
    /// <summary>
    ///     The largest number of files listed.
    /// </summary>
    internal const int MaxFiles = 10_000;

    /// <summary>
    ///     The largest number of page annotation entries looked at in all.
    /// </summary>
    internal const int MaxAnnotationScanEntries = 1_000_000;

    /// <summary>
    ///     The largest number of entries read from one associated files (<c>/AF</c>) array.
    /// </summary>
    internal const int MaxAssociatedEntries = 1_000;

    /// <summary>
    ///     The longest name or key kept, in characters.
    /// </summary>
    internal const int MaxNameLength = 4_096;

    /// <summary>
    ///     The longest description or collection value kept, in characters.
    /// </summary>
    internal const int MaxDescriptionLength = 65_536;

    /// <summary>
    ///     The largest number of collection item entries read for one file.
    /// </summary>
    internal const int MaxCollectionItemEntries = 100;

    /// <summary>
    ///     The longest checksum read, in bytes.
    /// </summary>
    internal const int MaxCheckSumLength = 1_024;

    /// <summary>
    ///     The files, in the documented order.
    /// </summary>
    private readonly List<PdfEmbeddedFile> _files = [];

    /// <summary>
    ///     The issues found while reading.
    /// </summary>
    private readonly IssueLog _log = new(IssueFactory.CreateEmbeddedFileDefect, "embedded file");

    /// <summary>
    ///     Gets the number of embedded files.
    /// </summary>
    public int Count => _files.Count;

    /// <summary>
    ///     Gets the portfolio description, or null when the catalog has no <c>/Collection</c> dictionary.
    /// </summary>
    public PdfPortfolio? Portfolio { get; private set; }

    /// <summary>
    ///     Gets whether a limit cut the reading short, so that the list is incomplete. Whenever it is set,
    ///     <see cref="Issues"/> has an issue of kind <see cref="PdfIssueKind.LimitReached"/> that says which
    ///     limit.
    /// </summary>
    public bool IsTruncated => _log.IsTruncated;

    /// <summary>
    ///     Gets the number of file specifications and places that were skipped because they could not be listed: a file
    ///     specification that names an external file, is of another type than a dictionary (a missing value is not
    ///     counted, because it hides no file), or has no embedded stream, and pages that could not be read. Used by
    ///     <see cref="PdfAChecker"/>, which must not pass a document whose attachments it did not see.
    /// </summary>
    internal int SkippedCount { get; private set; }

    /// <summary>
    ///     Gets the description of the first skipped file specification or place, or null when none was skipped.
    /// </summary>
    internal string? FirstSkipped { get; private set; }

    /// <summary>
    ///     Gets the description of the first limit that cut the reading short, or null when no limit was reached.
    /// </summary>
    internal string? FirstLimit => _log.Snapshot().FirstOrDefault(issue => issue.Kind == PdfIssueKind.LimitReached)?.Message;

    /// <summary>
    ///     Records a file specification or a place that could not be listed, as a defect, and counts it.
    /// </summary>
    /// <param name="message">The description of what was skipped.</param>
    private void Skip(string message) => Skip(message, null);

    /// <summary>
    ///     Records a file specification or a place that could not be listed, as a defect with a finer code, and counts
    ///     it.
    /// </summary>
    /// <param name="message">The description of what was skipped.</param>
    /// <param name="code">The finer code of the defect, or <see langword="null"/> for the general code of the kind.</param>
    private void Skip(string message, string? code)
    {
        SkippedCount++;
        FirstSkipped ??= message;
        if (code is null)
        {
            _log.AddDefect(message);
        }
        else
        {
            _log.AddDefect(message, code);
        }
    }

    /// <summary>
    ///     Gets the defects found while reading, in the order found: those of kind
    ///     <see cref="PdfIssueKind.EmbeddedFileDefect"/>, and <see cref="PdfIssueKind.LimitReached"/>
    ///     for a limit with <see cref="PdfIssue.LimitName"/> <c>EmbeddedFileEntries</c>,
    ///     <c>EmbeddedFileTreeDepth</c>, <c>EmbeddedFiles</c>, <c>EmbeddedFileAnnotationScan</c>,
    ///     <c>EmbeddedFileAssociated</c>, or <c>PortfolioSchemaFields</c>; empty when there are none.
    /// </summary>
    /// <remarks>
    ///     A snapshot is returned on each call. Each distinct message is reported once. At most 100 defects are kept,
    ///     followed by one issue that says so; issues that report a limit are always kept.
    /// </remarks>
    public IReadOnlyList<PdfIssue> Issues => _log.Snapshot();

    /// <summary>
    ///     Gets the embedded file at an index.
    /// </summary>
    /// <param name="index">The zero-based index.</param>
    /// <returns>The file.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is out of range.</exception>
    public PdfEmbeddedFile this[int index] => _files[index];

    /// <summary>
    ///     Finds the first file with a given name.
    /// </summary>
    /// <remarks>
    ///     The comparison is ordinal and matches <see cref="PdfEmbeddedFile.Name"/> or
    ///     <see cref="PdfEmbeddedFile.TreeName"/>.
    /// </remarks>
    /// <param name="name">The name; must not be null.</param>
    /// <returns>The file, or null when none has that name.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is null.</exception>
    public PdfEmbeddedFile? Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _files.Find(file => string.Equals(file.Name, name, StringComparison.Ordinal) || string.Equals(file.TreeName, name, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Gets an enumerator over the files.
    /// </summary>
    /// <returns>The enumerator.</returns>
    public IEnumerator<PdfEmbeddedFile> GetEnumerator() => _files.GetEnumerator();

    /// <summary>
    ///     Gets an enumerator over the files.
    /// </summary>
    /// <returns>The enumerator.</returns>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>
    ///     Creates the snapshot of a document whose catalog could not be read: no files and one issue that says so.
    /// </summary>
    /// <param name="message">The description of why the catalog could not be read.</param>
    /// <returns>The empty snapshot.</returns>
    internal static PdfEmbeddedFiles CreateUnreadable(string message)
    {
        var files = new PdfEmbeddedFiles();
        files.Skip($"The embedded files could not be read: {message}");
        return files;
    }

    /// <summary>
    ///     Cuts a text at a length and reports the cut once.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="maxLength">The largest length kept, in characters.</param>
    /// <param name="what">What the text is, for the message.</param>
    /// <param name="log">The log that receives the defect.</param>
    /// <returns>The text, or its first <paramref name="maxLength"/> characters.</returns>
    internal static string Truncate(string text, int maxLength, string what, IssueLog log)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        log.AddDefect($"{what} is longer than {maxLength.ToString(System.Globalization.CultureInfo.InvariantCulture)} characters and was cut");

        // Do not cut a surrogate pair in two
        var length = char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength;
        return text[..length];
    }

    /// <summary>
    ///     Makes untrusted text safe to quote in a message: control characters become question marks and a long text is
    ///     shortened.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text for a message.</returns>
    internal static string Shorten(string text)
    {
        const int Limit = 80;
        var shortened = text.Length > Limit ? text[..Limit] + "..." : text;
        return string.Create(shortened.Length, shortened, static (span, source) =>
        {
            for (var index = 0; index < span.Length; index++)
            {
                span[index] = char.IsControl(source[index]) ? '?' : source[index];
            }
        });
    }
}
