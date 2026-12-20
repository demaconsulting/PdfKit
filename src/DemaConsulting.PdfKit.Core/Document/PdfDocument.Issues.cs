using System.Globalization;
using DemaConsulting.PdfKit.Objects;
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
    ///     The root's declared page count, valid when <see cref="_hasDeclaredPageCount"/> is set.
    /// </summary>
    private int? _declaredPageCount;

    /// <summary>
    ///     Whether <see cref="_declaredPageCount"/> has been read since the last change that discards it.
    /// </summary>
    private bool _hasDeclaredPageCount;

    /// <summary>
    ///     The list <see cref="Issues"/> returned last, with the lists it was built from; it is reused for as long as
    ///     neither list has been replaced, which is how an edit that discards them is noticed.
    /// </summary>
    private (List<PdfIssue> Tree, List<PdfIssue>? Content, int Clamps, IReadOnlyList<PdfIssue> Snapshot)? _issuesSnapshot;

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
    ///                 <see cref="PdfIssueKind.LimitReached"/> (limit name <c>PageTreeDepth</c>),
    ///                 <see cref="PdfIssueKind.PageAccessFailure"/>, and
    ///                 <see cref="PdfIssueKind.PagesNotRecoverable"/> (an <see cref="PdfIssueSeverity.Error"/>, code
    ///                 <see cref="PdfErrorCodes.PagesNoneRecoverable"/>, whenever no page could be recovered although
    ///                 the document is not empty on purpose: the tree declared or listed pages, or the catalog, the
    ///                 <c>/Pages</c> root, or the walk could not be read; see also <see cref="DeclaredPageCount"/>);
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
    ///                 one <see cref="PdfIssueKind.FileStructureRepaired"/> issue when the file header is missing
    ///                 (<see cref="PdfErrorCodes.FormatHeaderMissing"/>) or has no valid <c>major.minor</c> version
    ///                 (<see cref="PdfErrorCodes.FormatHeaderVersionInvalid"/>): the version is then assumed to be 1.4,
    ///                 which the context key <c>assumedVersion</c> names (the key <c>header</c> has the header text
    ///                 that was found, when there is one);
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 one <see cref="PdfIssueKind.FileStructureRepaired"/> issue with the code
    ///                 <see cref="PdfErrorCodes.FormatGenerationClamped"/> for each object whose generation number in
    ///                 its header is out of range (above 65535, or too large for a number): the object is read as
    ///                 generation 0, so that references to it (which name generation 0) find it. The issue has the object
    ///                 in <see cref="PdfIssue.ObjectId"/> and the context keys <c>writtenGeneration</c> and
    ///                 <c>offset</c>; clamps beyond the first 100 are summarized in one more issue whose
    ///                 <see cref="PdfIssue.Count"/> is their number. A repaired file reports every such object it
    ///                 found; any other file reports the objects loaded so far, so the list can grow as objects are read;
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 one <see cref="PdfIssueKind.FileStructureRepaired"/> issue with the code
    ///                 <see cref="PdfErrorCodes.FormatRootFallback"/> when the trailer's <c>/Root</c> is not a catalog
    ///                 with a page tree and another one is used: a catalog with a page tree (the repair scan, or an
    ///                 object stream, found it; context <c>fallback</c> is <c>catalog</c>), or else the top of a page
    ///                 tree (a <c>/Type /Pages</c> node without a <c>/Parent</c>) under a catalog made for it (context
    ///                 <c>fallback</c> is <c>page-tree-root</c>; that catalog is added to the document as an object of its
    ///                 own). <see cref="PdfIssue.ObjectId"/> is the object chosen and the context key
    ///                 <c>declaredRoot</c> the root the trailer named (<c>1 0 R</c> or <c>direct dictionary</c>);
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 one <see cref="PdfIssueKind.EncryptionUnreadable"/> <see cref="PdfIssueSeverity.Error"/> issue
    ///                 when the trailer's <c>/Encrypt</c> names an encryption dictionary that cannot be read (it is not a
    ///                 dictionary, or a required entry or an object it needs is damaged): the document is read without
    ///                 decryption, so its strings may be ciphertext and a stream that needs decryption cannot be read
    ///                 (the code is <see cref="PdfErrorCodes.EncryptionUnreadable"/>; the context key <c>reason</c> says why
    ///                 the dictionary could not be read; <see cref="IsEncrypted"/> is true, <see cref="Encryption"/> is
    ///                 null, and the document cannot be saved);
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

            // An object loaded since the list was built can have added a generation clamp, which also invalidates it
            var clamps = _store?.ClampedGenerationStamp ?? 0;
            if (_issuesSnapshot is { } cached && ReferenceEquals(cached.Tree, tree) && ReferenceEquals(cached.Content, content) && cached.Clamps == clamps)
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
            _issuesSnapshot = (tree, content, clamps, snapshot);
            return snapshot;
        }
    }

    /// <summary>
    ///     Gets the number of pages the root of the page tree declares in its <c>/Count</c>, or <see langword="null"/>
    ///     when the entry is absent, is not a non-negative integer, or cannot be read.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <see cref="Pages"/> never trusts <c>/Count</c>: it holds the pages that could be read. Compare the two to
    ///         tell a document that has no pages (a declared count of zero, or none) from one that lost them
    ///         (<c>DeclaredPageCount &gt; Pages.Count</c>). When no page can be recovered, <see cref="Issues"/> also has an
    ///         <see cref="PdfIssueSeverity.Error"/> issue with the code <see cref="PdfErrorCodes.PagesNoneRecoverable"/>
    ///         (unless the tree is readable and empty on purpose), whether the tree declared or listed pages or could not
    ///         be read at all, so a caller that only needs the yes-or-no answer looks for that code.
    ///     </para>
    ///     <para>
    ///         The value is <see langword="null"/> whenever the root of the page tree cannot be read (the catalog has no
    ///         readable <c>/Pages</c> dictionary): the count is then unknown, not zero. The value is read once and kept,
    ///         like <see cref="Pages"/>, and read again after an edit that replaces
    ///         objects or changes the page tree. The property never throws for damage.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public int? DeclaredPageCount
    {
        get
        {
            ThrowIfDisposed();
            if (!_hasDeclaredPageCount)
            {
                _declaredPageCount = ReadDeclaredPageCount();
                _hasDeclaredPageCount = true;
            }

            return _declaredPageCount;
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
                $"The page tree cannot be read: {IssueFactory.Cause(exception.Message)}."));
            issues.Add(PageTree.CreateNotRecoverableIssue(null, null, 0));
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
        _hasDeclaredPageCount = false;
        _declaredPageCount = null;
    }

    /// <summary>
    ///     Reads the <c>/Count</c> of the root of the page tree.
    /// </summary>
    /// <returns>The declared count, or <see langword="null"/> when there is none or it cannot be read.</returns>
    private int? ReadDeclaredPageCount()
    {
        try
        {
            return Resolve(Catalog.Get(PdfNames.Pages)) is PdfDictionary root ? PageTree.ReadDeclaredCount(root, this) : null;
        }
        catch (PdfException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Adds the issues about what was tolerated while the file was opened: a missing or invalid header, and objects
    ///     whose out-of-range generation number was read as 0.
    /// </summary>
    /// <param name="issues">The list to add the issues to.</param>
    private void AddOpenIssues(List<PdfIssue> issues)
    {
        AddHeaderIssue(issues);
        if (_store is not { } store)
        {
            return;
        }

        if (store.RootFallback is { } fallback)
        {
            issues.Add(CreateRootFallbackIssue(fallback));
        }

        foreach (var clamp in store.ClampedGenerations)
        {
            issues.Add(new PdfIssue(
                PdfIssueKind.FileStructureRepaired,
                PdfIssueSeverity.Warning,
                $"Object {clamp.Id} has the generation number {clamp.WrittenGeneration}, which is out of range; it is read as generation 0.")
            {
                Code = PdfErrorCodes.FormatGenerationClamped,
                ObjectId = clamp.Id,
                Context = IssueFactory.CreateContext(
                    ("writtenGeneration", clamp.WrittenGeneration),
                    ("offset", clamp.Offset.ToString(CultureInfo.InvariantCulture))),
            });
        }

        if (store.UnrecordedClampedGenerations > 0)
        {
            issues.Add(new PdfIssue(
                PdfIssueKind.FileStructureRepaired,
                PdfIssueSeverity.Warning,
                $"{store.UnrecordedClampedGenerations} more objects have a generation number that is out of range; they are read as generation 0.")
            {
                Code = PdfErrorCodes.FormatGenerationClamped,
                Count = store.UnrecordedClampedGenerations,
            });
        }

        if (store.EncryptionProblem is { } problem)
        {
            issues.Add(new PdfIssue(
                PdfIssueKind.EncryptionUnreadable,
                PdfIssueSeverity.Error,
                $"The encryption dictionary cannot be read ({problem}); the document is read without decryption, so its strings may be encrypted and its streams cannot be decrypted.")
            {
                Code = PdfErrorCodes.EncryptionUnreadable,
                Context = IssueFactory.CreateContext("reason", problem),
            });
        }
    }

    /// <summary>
    ///     Adds the issue about a missing or invalid file header.
    /// </summary>
    /// <param name="issues">The list to add the issue to.</param>
    private void AddHeaderIssue(List<PdfIssue> issues)
    {
        if (_header.Problem == HeaderProblem.None)
        {
            return;
        }

        var missing = _header.Problem == HeaderProblem.Missing;
        issues.Add(new PdfIssue(
            PdfIssueKind.FileStructureRepaired,
            PdfIssueSeverity.Warning,
            missing
                ? $"The file has no %PDF- header; it is read as PDF {AssumedVersion.ToString(2)}."
                : $"The %PDF- header has no valid version number; it is read as PDF {AssumedVersion.ToString(2)}.")
        {
            Code = missing ? PdfErrorCodes.FormatHeaderMissing : PdfErrorCodes.FormatHeaderVersionInvalid,
            Context = missing
                ? IssueFactory.CreateContext("assumedVersion", AssumedVersion.ToString(2))
                : IssueFactory.CreateContext(
                    ("header", _header.Text),
                    ("assumedVersion", AssumedVersion.ToString(2))),
        });
    }

    /// <summary>
    ///     Adds one issue for each object a repaired file defines more than once, and one for the replacements beyond
    ///     those recorded.
    /// </summary>
    /// <param name="issues">The list to add the issues to.</param>
    private void AddRepairIssues(List<PdfIssue> issues)
    {
        AddOpenIssues(issues);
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
                Context = IssueFactory.CreateContext(("encrypt", store.IsEncrypted ? "applied" : "ignored")),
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
                $"The file defines {store.UnrecordedReplacements} more objects again; the later definitions replace the earlier ones.")
            {
                Count = store.UnrecordedReplacements,
            });
        }
    }

    /// <summary>
    ///     Creates the issue about a root that is used instead of the one the trailer declared.
    /// </summary>
    /// <param name="fallback">What the object store used.</param>
    /// <returns>A <see cref="PdfIssueKind.FileStructureRepaired"/> warning with the code <see cref="PdfErrorCodes.FormatRootFallback"/>.</returns>
    private static PdfIssue CreateRootFallbackIssue(ObjectStore.RootFallbackInfo fallback) =>
        new(
            PdfIssueKind.FileStructureRepaired,
            PdfIssueSeverity.Warning,
            fallback.Fallback == "catalog"
                ? $"The trailer's /Root ({fallback.DeclaredRoot}) is not a catalog with a page tree; object {fallback.Chosen}, a catalog that has one, is used instead."
                : $"The trailer's /Root ({fallback.DeclaredRoot}) is not a catalog with a page tree, and the file has no other catalog; the page tree at object {fallback.Chosen} is used with a catalog made for it.")
        {
            Code = PdfErrorCodes.FormatRootFallback,
            ObjectId = fallback.Chosen,
            Context = IssueFactory.CreateContext(
                ("fallback", fallback.Fallback),
                ("declaredRoot", fallback.DeclaredRoot)),
        };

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
            Context = IssueFactory.CreateContext(
                ("earlierOffset", replacement.EarlierOffset.ToString(CultureInfo.InvariantCulture)),
                ("laterOffset", replacement.LaterOffset.ToString(CultureInfo.InvariantCulture))),
        };
}
