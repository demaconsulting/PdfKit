using System.Globalization;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The document-level issues of <see cref="PdfDocument"/>: damage that is tolerated and so would otherwise go
///     unnoticed (a damaged page tree, page content entries that do not lead to streams, objects a repaired file defines
///     more than once).
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     The most issues <see cref="ValidatePages"/> records for page content; one more issue then reports that
    ///     later ones were dropped.
    /// </summary>
    private const int MaxContentIssues = 1000;

    /// <summary>
    ///     The issues found walking the page tree, or <see langword="null"/> when the tree has not been walked since
    ///     the last change that discards them.
    /// </summary>
    private List<PdfIssue>? _treeIssues;

    /// <summary>
    ///     The issues <see cref="ValidatePages"/> found in the pages' <c>/Contents</c>, or <see langword="null"/> when
    ///     the pages have not been validated.
    /// </summary>
    private List<PdfIssue>? _contentIssues;

    /// <summary>
    ///     The list <see cref="Issues"/> returned last, with the lists it was built from; it is reused for as long as
    ///     neither list has been replaced, which is how an edit that discards them is noticed.
    /// </summary>
    private (List<PdfIssue> Tree, List<PdfIssue>? Content, IReadOnlyList<PdfIssue> Snapshot)? _issuesSnapshot;

    /// <summary>
    ///     Gets the problems of the document that were tolerated while reading it: a damaged page tree, and objects
    ///     that a repaired file defines more than once.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Opening and reading a damaged document does not fail where its intent is clear, so without this list a
    ///         caller cannot tell a clean document from one that lost pages. The list holds, in this order:
    ///     </para>
    ///     <list type="bullet">
    ///         <item>
    ///             <description>
    ///                 problems of the page tree, found when the page list is built (this property builds it first):
    ///                 <see cref="PdfIssueKind.PageTreeCycle"/>,
    ///                 <see cref="PdfIssueKind.SkippedPageTreeNode"/>,
    ///                 <see cref="PdfIssueKind.LimitReached"/> (limit name <c>PageTreeDepth</c>), and
    ///                 <see cref="PdfIssueKind.PageAccessFailure"/>;
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 <see cref="PdfIssueKind.InvalidPageContents"/> issues, once <see cref="ValidatePages"/>
    ///                 has run (or <see cref="PdfOpenOptions.ValidatePages"/> was set);
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 one <see cref="PdfIssueKind.ConflictingTrailers"/> issue when the trailers of a
    ///                 repaired file that name the same root disagree on <c>/Encrypt</c> (the context key
    ///                 <c>encrypt</c> is <c>applied</c> or <c>ignored</c>);
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 one <see cref="PdfIssueKind.ReplacedObject"/> issue for each object of a repaired
    ///                 file whose earlier definition a later one replaced, with the object in
    ///                 <see cref="PdfIssue.ObjectId"/> and the offsets in the context keys
    ///                 <c>earlierOffset</c> and <c>laterOffset</c>; replacements beyond the first 100 are summarized in
    ///                 one more issue whose <see cref="PdfIssue.Count"/> is their number.
    ///             </description>
    ///         </item>
    ///     </list>
    ///     <para>
    ///         The list is empty for a clean document. It is a snapshot that is built on the first call and kept: the
    ///         same list is returned for as long as the document is unchanged. Edits that replace objects
    ///         (<see cref="SetObject"/>) or change the page tree are reflected: the tree is walked again, and the
    ///         content check has to be repeated with <see cref="ValidatePages"/>. A walk records
    ///         at most 100 tree issues, followed by an <see cref="PdfIssueKind.IssueLimitReached"/> issue.
    ///         Not every document that has issues is damaged beyond use; <see cref="PdfIssue.Severity"/>
    ///         tells how much each matters. Consumers must handle kinds they do not know (see
    ///         <see cref="PdfIssueKind"/>).
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public IReadOnlyList<PdfIssue> Issues
    {
        get
        {
            ThrowIfDisposed();

            // The tree issues come from the walk that built the page list; a structural edit replaces the list
            // without a tolerant walk, so the issues are found again
            _ = Pages;
            var tree = _treeIssues ??= WalkPageTree(out _);
            var content = _contentIssues;
            if (_issuesSnapshot is { } cached && ReferenceEquals(cached.Tree, tree) && ReferenceEquals(cached.Content, content))
            {
                return cached.Snapshot;
            }

            var issues = new List<PdfIssue>(tree);
            if (content is not null)
            {
                issues.AddRange(content);
            }

            AddRepairIssues(issues);
            var snapshot = issues.AsReadOnly();
            _issuesSnapshot = (tree, content, snapshot);
            return snapshot;
        }
    }

    /// <summary>
    ///     Checks the <c>/Contents</c> of every page and returns all the document's issues, including what the check
    ///     found.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Builds the page list when needed, then reads the <c>/Contents</c> entries of every page the way
    ///         <see cref="PdfPage.ReadContentStreams"/> does, and records a
    ///         <see cref="PdfIssueKind.InvalidPageContents"/> issue (with the page's index) for each entry
    ///         that is a dangling reference, is not a stream, or cannot be loaded. Content data is not decoded, so the
    ///         check costs time proportional to the number of pages and entries. At most 1000 content issues are
    ///         recorded, followed by one <see cref="PdfIssueKind.IssueLimitReached"/> issue.
    ///     </para>
    ///     <para>
    ///         The result is kept: calling the method again does not repeat the check and returns the same issues, and
    ///         <see cref="Issues"/> includes them afterwards. Replacing an object with <see cref="SetObject"/> or
    ///         editing the page structure discards the result, so call the method again after such an edit. The method
    ///         never throws for damage.
    ///     </para>
    /// </remarks>
    /// <returns>All the document's issues, as <see cref="Issues"/> returns them after the check.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public IReadOnlyList<PdfIssue> ValidatePages()
    {
        ThrowIfDisposed();
        if (_contentIssues is null)
        {
            var found = new List<PdfIssue>();
            foreach (var page in Pages)
            {
                foreach (var issue in page.ReadContentStreams().Issues)
                {
                    if (found.Count >= MaxContentIssues)
                    {
                        found.Add(new PdfIssue(
                            PdfIssueKind.IssueLimitReached,
                            PdfIssueSeverity.Warning,
                            $"More than {MaxContentIssues} page content issues were found; later ones are not reported.")
                        {
                            LimitName = "PageContentIssues",
                            LimitValue = MaxContentIssues,
                        });
                        _contentIssues = found;
                        return Issues;
                    }

                    found.Add(issue);
                }
            }

            _contentIssues = found;
        }

        return Issues;
    }

    /// <summary>
    ///     Opens a document from a file and optionally checks its pages.
    /// </summary>
    /// <remarks>
    ///     Opens the file as <see cref="Open(string, string?)"/> does; with <see cref="PdfOpenOptions.ValidatePages"/>
    ///     the document is then checked with <see cref="ValidatePages"/>, so that <see cref="Issues"/> is complete.
    ///     There is no overload that takes the options without a password; pass <see langword="null"/> for none.
    /// </remarks>
    /// <param name="path">The path of the PDF file.</param>
    /// <param name="password">The user or owner password of an encrypted document; null for none.</param>
    /// <param name="options">The options; must not be null.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> or <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is empty.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be read, for example because it does not exist.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when access to the file is denied.</exception>
    /// <exception cref="PdfFormatException">Thrown when the file cannot be read as a PDF document.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static PdfDocument Open(string path, string? password, PdfOpenOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Validate(OpenWithLimits(new ReadOnlyMemory<byte>(File.ReadAllBytes(path)), password, options.GetLimits()), options);
    }

    /// <summary>
    ///     Opens a document from a byte array and optionally checks its pages.
    /// </summary>
    /// <remarks>
    ///     Opens the data as <see cref="Open(byte[], string?)"/> does (without copying it); with
    ///     <see cref="PdfOpenOptions.ValidatePages"/> the document is then checked with <see cref="ValidatePages"/>.
    /// </remarks>
    /// <param name="data">The PDF file data.</param>
    /// <param name="password">The user or owner password of an encrypted document; null for none.</param>
    /// <param name="options">The options; must not be null.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> or <paramref name="options"/> is null.</exception>
    /// <exception cref="PdfFormatException">Thrown when the data cannot be read as a PDF document.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static PdfDocument Open(byte[] data, string? password, PdfOpenOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(data);
        return Validate(OpenWithLimits(new ReadOnlyMemory<byte>(data), password, options.GetLimits()), options);
    }

    /// <summary>
    ///     Opens a document from memory and optionally checks its pages.
    /// </summary>
    /// <remarks>
    ///     Opens the memory as <see cref="Open(ReadOnlyMemory{byte}, string?)"/> does (without copying it); with
    ///     <see cref="PdfOpenOptions.ValidatePages"/> the document is then checked with <see cref="ValidatePages"/>.
    /// </remarks>
    /// <param name="data">The PDF file data.</param>
    /// <param name="password">The user or owner password of an encrypted document; null for none.</param>
    /// <param name="options">The options; must not be null.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="options"/> is null.</exception>
    /// <exception cref="PdfFormatException">Thrown when the data cannot be read as a PDF document.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static PdfDocument Open(ReadOnlyMemory<byte> data, string? password, PdfOpenOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return Validate(OpenWithLimits(data, password, options.GetLimits()), options);
    }

    /// <summary>
    ///     Opens a document from a stream and optionally checks its pages.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Opens the stream as <see cref="Open(Stream, string?)"/> does (the rest of the stream is copied and the
    ///         stream may be closed afterwards); with <see cref="PdfOpenOptions.ValidatePages"/> the document is then
    ///         checked with <see cref="ValidatePages"/>.
    ///     </para>
    ///     <para>
    ///         With <see cref="PdfOpenOptions.ShareMemoryStreamBuffer"/> and a <see cref="MemoryStream"/> whose buffer
    ///         is publicly visible (<see cref="MemoryStream.TryGetBuffer"/> succeeds, which is the case for a stream
    ///         created without a byte array or with <c>publiclyVisible: true</c>), the document reads the bytes from
    ///         the stream's current position to its end <b>in place, without copying</b>, which saves a copy of the
    ///         whole file for large documents. Ownership then works like
    ///         <see cref="Open(ReadOnlyMemory{byte}, string?)"/>: the caller must not write to the stream, change its
    ///         length, or otherwise modify its buffer for as long as the document (or anything read from it) is in
    ///         use. The caller may close the stream, and its position is left unchanged. Any other stream, or a
    ///         <see cref="MemoryStream"/> whose buffer is not visible, is copied as usual.
    ///     </para>
    /// </remarks>
    /// <param name="stream">The stream holding the PDF file; must be readable.</param>
    /// <param name="password">The user or owner password of an encrypted document; null for none.</param>
    /// <param name="options">The options; must not be null.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> or <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="stream"/> is not readable.</exception>
    /// <exception cref="IOException">Thrown when reading the stream fails.</exception>
    /// <exception cref="PdfFormatException">Thrown when the data cannot be read as a PDF document.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the document is encrypted and the password is wrong or missing.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document uses unsupported encryption.</exception>
    public static PdfDocument Open(Stream stream, string? password, PdfOpenOptions options)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(options);
        if (options.ShareMemoryStreamBuffer &&
            stream is MemoryStream { CanRead: true } memory &&
            memory.TryGetBuffer(out var segment))
        {
            // Read from the current position to the end of the stream, in place
            var start = (int)Math.Min(memory.Position, memory.Length);
            return Validate(
                OpenWithLimits(new ReadOnlyMemory<byte>(segment.Array!, segment.Offset + start, (int)memory.Length - start), password, options.GetLimits()),
                options);
        }

        return Validate(OpenWithLimits(CopyToMemory(stream), password, options.GetLimits()), options);
    }

    /// <summary>
    ///     Applies the options that act on an opened document.
    /// </summary>
    /// <param name="document">The opened document.</param>
    /// <param name="options">The options.</param>
    /// <returns>The same document.</returns>
    private static PdfDocument Validate(PdfDocument document, PdfOpenOptions options)
    {
        if (options.ValidatePages)
        {
            _ = document.ValidatePages();
        }

        return document;
    }

    /// <summary>
    ///     Builds the page list for the <see cref="Pages"/> property, recording the page tree's issues.
    /// </summary>
    /// <returns>The pages that could be read, attached to the document.</returns>
    private IReadOnlyList<PdfPage> BuildPages()
    {
        _treeIssues = WalkPageTree(out var pages);
        return AttachPages(pages);
    }

    /// <summary>
    ///     Walks the page tree without throwing for damage.
    /// </summary>
    /// <param name="pages">Receives the pages that could be read; empty when the tree cannot be read at all.</param>
    /// <returns>The issues found.</returns>
    private List<PdfIssue> WalkPageTree(out IReadOnlyList<PdfPage> pages)
    {
        var issues = new List<PdfIssue>();
        try
        {
            pages = PageTree.Build(Catalog, this, issues);
        }
        catch (PdfException exception)
        {
            // Not even the catalog can be read
            issues.Add(new PdfIssue(
                PdfIssueKind.PageAccessFailure,
                PdfIssueSeverity.Error,
                $"The page tree cannot be read: {exception.Message}"));
            pages = [];
        }

        return issues;
    }

    /// <summary>
    ///     Discards the page tree and page content issues, so that they are found again; called when the page list
    ///     is discarded or replaced.
    /// </summary>
    private void DiscardPageIssues()
    {
        _treeIssues = null;
        _contentIssues = null;
        _issuesSnapshot = null;
    }

    /// <summary>
    ///     Adds one issue for each object a repaired file defines more than once, and one for the replacements beyond
    ///     those recorded.
    /// </summary>
    /// <param name="issues">The list to add the issues to.</param>
    private void AddRepairIssues(List<PdfIssue> issues)
    {
        if (_store is not { } store)
        {
            return;
        }

        if (store.HasConflictingEncrypt)
        {
            issues.Add(new PdfIssue(
                PdfIssueKind.ConflictingTrailers,
                PdfIssueSeverity.Warning,
                "The trailers of the file disagree on /Encrypt; the newest trailer naming the root decides, so the document is read as " +
                (store.IsEncrypted ? "encrypted." : "unencrypted."))
            {
                Context = ExtractionIssueMapper.CreateContext(("encrypt", store.IsEncrypted ? "applied" : "ignored")),
            });
        }

        foreach (var replacement in store.RepairReplacements)
        {
            issues.Add(CreateReplacementIssue(replacement));
        }

        if (store.UnrecordedReplacements > 0)
        {
            issues.Add(new PdfIssue(
                PdfIssueKind.ReplacedObject,
                PdfIssueSeverity.Warning,
                $"{store.UnrecordedReplacements} more objects were defined again; the later definitions replace the earlier ones.")
            {
                Count = store.UnrecordedReplacements,
            });
        }
    }

    /// <summary>
    ///     Creates the issue for an object that a repaired file defines more than once.
    /// </summary>
    /// <param name="replacement">The replacement the repair scan recorded.</param>
    /// <returns>A <see cref="PdfIssueKind.ReplacedObject"/> warning.</returns>
    private static PdfIssue CreateReplacementIssue(RepairReplacement replacement) =>
        new(
            PdfIssueKind.ReplacedObject,
            PdfIssueSeverity.Warning,
            $"Object {replacement.Id} at offset {replacement.EarlierOffset} was defined again at offset {replacement.LaterOffset}; the later definition replaces it.")
        {
            ObjectId = replacement.Id,
            Context = ExtractionIssueMapper.CreateContext(
                ("earlierOffset", replacement.EarlierOffset.ToString(CultureInfo.InvariantCulture)),
                ("laterOffset", replacement.LaterOffset.ToString(CultureInfo.InvariantCulture))),
        };
}
