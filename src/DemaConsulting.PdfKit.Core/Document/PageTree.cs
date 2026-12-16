using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Walks a document's page tree and produces its pages in order, with their inherited attributes.
/// </summary>
/// <remarks>
///     <para>
///         The page tree (ISO 32000-2 §7.7.3) is a tree of <c>/Pages</c> nodes whose leaves are <c>/Page</c>
///         objects. The walk visits the kids of each node in order, so the pages come out in document order.
///         <c>/Resources</c>, <c>/MediaBox</c>, <c>/CropBox</c>, and <c>/Rotate</c> are inheritable: a node that
///         does not define one uses its parent's effective value.
///     </para>
///     <para>
///         Damaged trees are read as far as they make sense. A node without <c>/Type</c> is a <c>/Pages</c> node
///         when it has a <c>/Kids</c> array and a page otherwise; kids that are not dictionaries are skipped; a
///         node reached a second time (a cycle, or a node listed twice) is skipped, so the walk ends and no page
///         appears twice; <c>/Count</c> is not trusted. Invalid inheritable values are ignored in favor of the
///         inherited ones, and so is one that cannot be loaded when the walk is tolerant (with an issue). Only a tree
///         deeper than <see cref="MaxDepth"/>, or deeper than the stack space left on the
///         calling thread allows, is reported, because it cannot be walked safely. The overload that takes an issue
///         list does not even throw for that: it prunes the branch and records what it skipped (see
///         <see cref="Build(PdfDictionary, IPdfObjectResolver, ICollection{PdfIssue})"/>).
///     </para>
///     <para>
///         Each page records its ancestry, the nodes from the root to its parent (<see cref="PageTreeNode"/>), so
///         that pages can be inserted next to it, removed from its parent, and moved with their inherited
///         attributes, and the node's raw crop box, so that the effective crop box can be recomputed when the media
///         box changes.
///     </para>
///     <para>
///         The class is stateless; each call keeps its state in locals and is as thread-safe as the resolver it is
///         given.
///     </para>
/// </remarks>
internal static class PageTree
{
    /// <summary>
    ///     The deepest nesting of page tree nodes that is walked.
    /// </summary>
    /// <remarks>
    ///     Balanced trees of millions of pages are a few levels deep; 64 levels leaves ample room while keeping the
    ///     work of a hostile chain of distinct nodes small; the stack check at each level keeps the recursion
    ///     safe on threads with small stacks.
    /// </remarks>
    public const int MaxDepth = 64;

    /// <summary>
    ///     The most issues a tolerant walk records individually; one more issue then reports that later ones were
    ///     dropped.
    /// </summary>
    public const int MaxIssues = 100;

    /// <summary>
    ///     The media box used when no node defines one: US Letter, 612 by 792 points.
    /// </summary>
    public static readonly PdfRectangle DefaultMediaBox = new(0, 0, 612, 792);

    /// <summary>
    ///     Builds the page list of a document.
    /// </summary>
    /// <param name="catalog">The document catalog; must not be null.</param>
    /// <param name="resolver">The resolver that loads objects, normally the document; must not be null.</param>
    /// <returns>The pages in document order; empty when the tree has no pages.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the catalog has no <c>/Pages</c> dictionary, the tree is deeper than <see cref="MaxDepth"/>
    ///     or than the stack space left on the calling thread allows, or loading a node fails.
    /// </exception>
    public static IReadOnlyList<PdfPage> Build(PdfDictionary catalog, IPdfObjectResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(resolver);

        // The root must exist; everything below it is read tolerantly
        var rootEntry = catalog.Get(PdfNames.Pages);
        if (resolver.Resolve(rootEntry) is not PdfDictionary root)
        {
            throw new PdfFormatException("The document catalog has no /Pages dictionary.") { Code = PdfErrorCodes.FormatPageTreeInvalid };
        }

        var walk = new Walk(resolver, null);
        var inherited = new Inherited(null, null, null, 0);
        walk.Visit(root, (rootEntry as PdfReference)?.Id, inherited, depth: 0);
        return walk.Pages.AsReadOnly();
    }

    /// <summary>
    ///     Builds the page list of a document without throwing for a damaged tree, recording what was skipped.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Reads the same pages as <see cref="Build(PdfDictionary, IPdfObjectResolver)"/> for an intact tree, and
    ///         as much of a damaged one as can be read: a node reached a second time is skipped
    ///         (<see cref="PdfIssueKind.PageTreeCycle"/>), kids that are not dictionaries or cannot be loaded
    ///         are skipped, one issue per parent
    ///         (<see cref="PdfIssueKind.SkippedPageTreeNode"/>), a branch nested deeper than
    ///         <see cref="MaxDepth"/> or than the stack space left allows is pruned
    ///         (<see cref="PdfIssueKind.LimitReached"/>, limit name <c>PageTreeDepth</c>), and a missing root,
    ///         or one that cannot be loaded, gives no pages (<see cref="PdfIssueKind.PageAccessFailure"/>). At most
    ///         <see cref="MaxIssues"/> issues are recorded, followed by one
    ///         <see cref="PdfIssueKind.IssueLimitReached"/>, so a hostile tree cannot flood the list; the one terminal
    ///         <see cref="PdfIssueKind.PagesNotRecoverable"/> error, which reports that no page could be read (the tree
    ///         declared or listed pages, or the page access failed; a readable tree that is empty on purpose has none),
    ///         is always recorded in addition, so it is never lost to the limit.
    ///     </para>
    ///     <para>
    ///         The page editor needs the strict walk, so this one is separate; the strict one is unchanged.
    ///     </para>
    /// </remarks>
    /// <param name="catalog">The document catalog; must not be null.</param>
    /// <param name="resolver">The resolver that loads objects, normally the document; must not be null.</param>
    /// <param name="issues">Receives the issues found, in the order found; must not be null.</param>
    /// <returns>The pages that could be read, in document order; empty when there are none.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static IReadOnlyList<PdfPage> Build(PdfDictionary catalog, IPdfObjectResolver resolver, ICollection<PdfIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(issues);

        var walk = new Walk(resolver, issues);
        var rootEntry = catalog.Get(PdfNames.Pages);
        var rootId = (rootEntry as PdfReference)?.Id;
        PdfDictionary? root = null;
        var accessFailed = false;
        try
        {
            root = resolver.Resolve(rootEntry) as PdfDictionary;
            if (root is not null)
            {
                walk.Visit(root, rootId, new Inherited(null, null, null, 0), depth: 0);
            }
            else
            {
                accessFailed = true;
                walk.Report(
                    PdfIssueKind.PageAccessFailure,
                    PdfIssueSeverity.Error,
                    "The /Pages entry of the document catalog is missing or does not lead to a dictionary, so no page can be found.",
                    rootId);
            }
        }
        catch (PdfException exception)
        {
            // A damaged root or root-level node ends the walk; the pages found before it are kept
            accessFailed = true;
            walk.Report(
                PdfIssueKind.PageAccessFailure,
                PdfIssueSeverity.Error,
                $"The page tree cannot be read: {IssueFactory.Cause(exception.Message)}.",
                rootId);
        }

        // A tree that yielded no page is a lost document unless it is empty on purpose (a readable root that
        // declares no pages and lists none); this diagnostic is recorded even when the issue limit was reached
        if (walk.Pages.Count == 0)
        {
            var declared = root is null ? null : ReadDeclaredCount(root, resolver);
            var countDamaged = root is not null && declared is null && root.Get(PdfNames.Count) is not null and not PdfNull;
            if (accessFailed || walk.WasPruned || declared > 0 || countDamaged || walk.KidCount > 0)
            {
                walk.ReportTerminal(CreateNotRecoverableIssue(rootId, declared, walk.KidCount));
            }
        }

        return walk.Pages.AsReadOnly();
    }

    /// <summary>
    ///     Creates the error that reports that no page of a document could be recovered.
    /// </summary>
    /// <param name="rootId">The identifier of the root of the page tree, or <see langword="null"/> when it is direct or unknown.</param>
    /// <param name="declared">The page count the root declares, or <see langword="null"/> when it cannot be read.</param>
    /// <param name="kidCount">The number of kid entries of the nodes visited.</param>
    /// <returns>A <see cref="PdfIssueKind.PagesNotRecoverable"/> error.</returns>
    internal static PdfIssue CreateNotRecoverableIssue(PdfObjectId? rootId, int? declared, int kidCount)
    {
        var declaredText = declared is { } count ? count.ToString(System.Globalization.CultureInfo.InvariantCulture) : "absent";
        var kidText = kidCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var where = rootId is { } id ? $" (object {id})" : string.Empty;
        return new PdfIssue(
            PdfIssueKind.PagesNotRecoverable,
            PdfIssueSeverity.Error,
            $"No page could be recovered from the page tree{where}; the declared page count is {declaredText} and the number of kids listed is {kidText}.")
        {
            ObjectId = rootId,
            Count = declared,
            Context = IssueFactory.CreateContext(("declaredCount", declaredText), ("kidCount", kidText)),
        };
    }

    /// <summary>
    ///     Reads the page count that the root of the page tree declares.
    /// </summary>
    /// <param name="root">The root node of the page tree.</param>
    /// <param name="resolver">The resolver that loads objects; must not be null.</param>
    /// <returns>
    ///     The value of <c>/Count</c>, or <see langword="null"/> when it is absent, not an integer in the range of
    ///     <see cref="int"/>, negative, or cannot be loaded.
    /// </returns>
    public static int? ReadDeclaredCount(PdfDictionary root, IPdfObjectResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(resolver);
        try
        {
            return resolver.Resolve(root.Get(PdfNames.Count)) is PdfInteger { Value: >= 0 and <= int.MaxValue } count ? (int)count.Value : null;
        }
        catch (PdfException)
        {
            // A /Count that cannot be loaded is as good as absent
            return null;
        }
    }

    /// <summary>
    ///     Finds the root node of a document's page tree.
    /// </summary>
    /// <param name="catalog">The document catalog; must not be null.</param>
    /// <param name="resolver">The resolver that loads objects; must not be null.</param>
    /// <returns>The root node, with its identifier when it is an indirect object.</returns>
    /// <exception cref="PdfFormatException">Thrown when the catalog has no <c>/Pages</c> dictionary.</exception>
    public static PageTreeNode FindRoot(PdfDictionary catalog, IPdfObjectResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(resolver);
        var rootEntry = catalog.Get(PdfNames.Pages);
        return resolver.Resolve(rootEntry) is PdfDictionary root
            ? new PageTreeNode(root, (rootEntry as PdfReference)?.Id)
            : throw new PdfFormatException("The document catalog has no /Pages dictionary.") { Code = PdfErrorCodes.FormatPageTreeInvalid };
    }

    /// <summary>
    ///     The inheritable attributes in effect at a node.
    /// </summary>
    /// <param name="Resources">The effective resources, or <see langword="null"/> when none is defined.</param>
    /// <param name="MediaBox">The effective media box, or <see langword="null"/> when none is defined.</param>
    /// <param name="CropBox">The effective crop box, or <see langword="null"/> when none is defined.</param>
    /// <param name="Rotation">The effective rotation, normalized to 0, 90, 180, or 270.</param>
    private sealed record Inherited(PdfDictionary? Resources, PdfRectangle? MediaBox, PdfRectangle? CropBox, int Rotation);

    /// <summary>
    ///     The state of one walk: the resolver, the issue list of a tolerant walk, the nodes visited, the path to the
    ///     current node, and the pages found.
    /// </summary>
    /// <param name="resolver">The resolver that loads objects.</param>
    /// <param name="issues">
    ///     The list a tolerant walk records issues in, or <see langword="null"/> for the strict walk, which throws
    ///     for what it cannot walk and skips the rest silently.
    /// </param>
    private sealed class Walk(IPdfObjectResolver resolver, ICollection<PdfIssue>? issues)
    {
        /// <summary>
        ///     The node dictionaries visited so far, by identity; the document returns the same instance for the
        ///     same object, so this also catches cycles through references.
        /// </summary>
        private readonly HashSet<PdfDictionary> _visited = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        ///     The <c>/Pages</c> nodes from the root to the node being visited.
        /// </summary>
        private readonly List<PageTreeNode> _path = [];

        /// <summary>
        ///     The number of issues recorded, including the one that reports the limit.
        /// </summary>
        private int _issueCount;

        /// <summary>
        ///     Gets the pages found so far, in document order.
        /// </summary>
        public List<PdfPage> Pages { get; } = [];

        /// <summary>
        ///     Gets the number of kid entries of all the nodes visited, whether or not they led to a page.
        /// </summary>
        public int KidCount { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether a branch was pruned because of the depth or stack limit.
        /// </summary>
        public bool WasPruned { get; private set; }

        /// <summary>
        ///     Records an issue of a tolerant walk; past <see cref="MaxIssues"/>, records the limit once and drops
        ///     the rest.
        /// </summary>
        /// <param name="kind">The kind of issue.</param>
        /// <param name="severity">The severity.</param>
        /// <param name="message">The message.</param>
        /// <param name="objectId">The object the issue is about, or <see langword="null"/>.</param>
        public void Report(
            PdfIssueKind kind,
            PdfIssueSeverity severity,
            string message,
            PdfObjectId? objectId) =>
            Report(new PdfIssue(kind, severity, message) { ObjectId = objectId });

        /// <summary>
        ///     Records an issue of a tolerant walk; past <see cref="MaxIssues"/>, records the limit once and drops
        ///     the rest.
        /// </summary>
        /// <param name="issue">The issue, with its object, count, context, and limit when it has them.</param>
        public void Report(PdfIssue issue)
        {
            if (issues is null || _issueCount > MaxIssues)
            {
                return;
            }

            if (_issueCount == MaxIssues)
            {
                _issueCount++;
                issues.Add(new PdfIssue(
                    PdfIssueKind.IssueLimitReached,
                    PdfIssueSeverity.Warning,
                    $"More than {MaxIssues} page tree issues were found; later ones are not reported.")
                {
                    LimitName = "PageTreeIssues",
                    LimitValue = MaxIssues,
                });
                return;
            }

            _issueCount++;
            issues.Add(issue);
        }

        /// <summary>
        ///     Records the terminal issue of a tolerant walk, which reports the loss of every page: it is always
        ///     recorded, even after <see cref="MaxIssues"/> issues, because the issues past the limit are dropped
        ///     and this one is what tells the caller the document has no readable page.
        /// </summary>
        /// <param name="issue">The issue.</param>
        public void ReportTerminal(PdfIssue issue) => issues?.Add(issue);

        /// <summary>
        ///     Visits a node: records a page, or visits the kids of a <c>/Pages</c> node.
        /// </summary>
        /// <param name="node">The node dictionary.</param>
        /// <param name="id">The node's object identifier, or <see langword="null"/> when it is direct.</param>
        /// <param name="parent">The attributes inherited from the parent.</param>
        /// <param name="depth">The depth of the node; the root is 0.</param>
        /// <exception cref="PdfFormatException">
        ///     Thrown by the strict walk when the depth exceeds <see cref="MaxDepth"/>, or (as a refusal) when the
        ///     stack space left on the calling thread is running out; thrown by either walk when loading a node
        ///     fails (the tolerant walk catches it per kid).
        /// </exception>
        public void Visit(PdfDictionary node, PdfObjectId? id, Inherited parent, int depth)
        {
            // A node seen before ends this branch (a tolerant walk reports it); a chain deeper than the limit, or
            // than the stack allows, is reported
            if (!_visited.Add(node))
            {
                Report(new PdfIssue(
                    PdfIssueKind.PageTreeCycle,
                    PdfIssueSeverity.Warning,
                    $"A page tree node ({Describe(id)}) is reached a second time (a cycle, or a node listed more than once) and is skipped.")
                {
                    ObjectId = id,
                    Context = IssueFactory.CreateContext("parent", Describe(_path.Count > 0 ? _path[^1].Id : null)),
                });
                return;
            }

            if (depth > MaxDepth)
            {
                if (issues is null)
                {
                    throw new PdfFormatException($"The page tree is nested deeper than {MaxDepth} levels.") { Code = PdfErrorCodes.LimitNestingDepth };
                }

                ReportDepth(id, $"The page tree is nested deeper than {MaxDepth} levels; the branch below {Describe(id)} is skipped.");
                return;
            }

            if (issues is null)
            {
                PdfFormatException.EnsureSufficientStack();
            }
            else if (!System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
            {
                ReportDepth(id, $"The page tree is nested deeper than the stack space left on the calling thread allows; the branch below {Describe(id)} is skipped.");
                return;
            }

            // Apply the node's own inheritable attributes over the inherited ones
            var current = ApplyAttributes(node, id, parent);

            // A /Pages node (or an untyped node with /Kids) has kids; anything else is a page
            var type = resolver.Resolve(node.Get(PdfNames.Type)) as PdfName;
            var kids = resolver.Resolve(node.Get(PdfNames.Kids)) as PdfArray;
            var isNode = type == PdfNames.Pages || (type != PdfNames.Page && kids is not null);
            if (!isNode)
            {
                AddPage(node, id, current);
                return;
            }

            // A /Pages node without a /Kids array has no pages
            if (kids is null)
            {
                return;
            }

            _path.Add(new PageTreeNode(node, id));
            VisitKids(kids, id, current, depth);
            _path.RemoveAt(_path.Count - 1);
        }

        /// <summary>
        ///     Visits the kids of a <c>/Pages</c> node; a tolerant walk counts the kids it skips and reports them
        ///     once for the node.
        /// </summary>
        /// <param name="kids">The <c>/Kids</c> array.</param>
        /// <param name="id">The node's object identifier, or <see langword="null"/> when it is direct.</param>
        /// <param name="current">The attributes in effect at the node.</param>
        /// <param name="depth">The depth of the node.</param>
        private void VisitKids(PdfArray kids, PdfObjectId? id, Inherited current, int depth)
        {
            KidCount += kids.Count;
            var notDictionaries = 0;
            var loadFailures = 0;
            var firstIndex = -1;
            for (var index = 0; index < kids.Count; index++)
            {
                var kid = kids[index];
                var mark = _path.Count;
                try
                {
                    if (resolver.Resolve(kid) is PdfDictionary child)
                    {
                        Visit(child, (kid as PdfReference)?.Id, current, depth + 1);
                    }
                    else if (issues is not null)
                    {
                        notDictionaries++;
                        firstIndex = firstIndex < 0 ? index : firstIndex;
                    }
                }
                catch (PdfException) when (issues is not null)
                {
                    // The kid (or a node below it) cannot be loaded: drop the path it left open and go on with the
                    // next kid
                    _path.RemoveRange(mark, _path.Count - mark);
                    loadFailures++;
                    firstIndex = firstIndex < 0 ? index : firstIndex;
                }
            }

            if (notDictionaries + loadFailures > 0)
            {
                Report(new PdfIssue(
                    PdfIssueKind.SkippedPageTreeNode,
                    PdfIssueSeverity.Warning,
                    $"The page tree node ({Describe(id)}) has {notDictionaries + loadFailures} skipped {(notDictionaries + loadFailures == 1 ? "kid" : "kids")}: {notDictionaries} with a value that is not a dictionary and {loadFailures} that could not be loaded.")
                {
                    ObjectId = id,
                    Count = notDictionaries + loadFailures,
                    Context = IssueFactory.CreateContext(
                        ("notDictionary", notDictionaries.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                        ("loadFailed", loadFailures.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                        ("firstKidIndex", firstIndex.ToString(System.Globalization.CultureInfo.InvariantCulture))),
                });
            }
        }

        /// <summary>
        ///     Records that a branch was pruned because of the depth or stack limit.
        /// </summary>
        /// <param name="id">The identifier of the node where the branch was cut, or <see langword="null"/>.</param>
        /// <param name="message">The message.</param>
        private void ReportDepth(PdfObjectId? id, string message)
        {
            WasPruned = true;
            Report(new PdfIssue(PdfIssueKind.LimitReached, PdfIssueSeverity.Error, message)
            {
                ObjectId = id,
                LimitName = "PageTreeDepth",
                LimitValue = MaxDepth,
            });
        }

        /// <summary>
        ///     Describes a node for a message.
        /// </summary>
        /// <param name="id">The node's identifier, or <see langword="null"/> when it is direct or unknown.</param>
        /// <returns>The identifier as <c>object 5 0</c>, or <c>a direct object</c>.</returns>
        internal static string Describe(PdfObjectId? id) => id is { } value ? $"object {value}" : "a direct object";

        /// <summary>
        ///     Combines a node's inheritable attributes with those of its parent.
        /// </summary>
        /// <param name="node">The node dictionary.</param>
        /// <param name="id">The node's object identifier, or <see langword="null"/> when it is direct.</param>
        /// <param name="parent">The attributes inherited from the parent.</param>
        /// <returns>The attributes in effect at the node.</returns>
        private Inherited ApplyAttributes(PdfDictionary node, PdfObjectId? id, Inherited parent)
        {
            // A tolerant walk keeps the page when one attribute cannot be loaded: the inherited value stands
            var resources = Tolerate(() => resolver.Resolve(node.Get(PdfNames.Resources)) as PdfDictionary ?? parent.Resources, parent.Resources, "/Resources", id);
            var mediaBox = Tolerate(
                () => PdfRectangle.TryRead(node.Get(PdfNames.MediaBox), resolver, out var media) ? media : parent.MediaBox,
                parent.MediaBox,
                "/MediaBox",
                id);
            var cropBox = Tolerate(
                () => PdfRectangle.TryRead(node.Get(PdfNames.CropBox), resolver, out var crop) ? crop : parent.CropBox,
                parent.CropBox,
                "/CropBox",
                id);
            var rotation = Tolerate(() => ReadRotation(node.Get(PdfNames.Rotate), parent.Rotation), parent.Rotation, "/Rotate", id);
            return new Inherited(resources, mediaBox, cropBox, rotation);
        }

        /// <summary>
        ///     Reads an inheritable attribute; the tolerant walk falls back to the inherited value, with an issue, when
        ///     loading fails, and the strict walk lets the exception propagate.
        /// </summary>
        /// <typeparam name="T">The type of the attribute.</typeparam>
        /// <param name="read">Reads the attribute.</param>
        /// <param name="inherited">The value inherited from the parent.</param>
        /// <param name="name">The name of the entry, for the issue.</param>
        /// <param name="id">The node's object identifier, or <see langword="null"/> when it is direct.</param>
        /// <returns>The attribute, or <paramref name="inherited"/> when it cannot be loaded.</returns>
        private T Tolerate<T>(Func<T> read, T inherited, string name, PdfObjectId? id)
        {
            if (issues is null)
            {
                return read();
            }

            try
            {
                return read();
            }
            catch (PdfException exception)
            {
                Report(
                    PdfIssueKind.PageAccessFailure,
                    PdfIssueSeverity.Warning,
                    $"The {name} entry of the page tree node ({Describe(id)}) cannot be loaded ({IssueFactory.Cause(exception.Message)}); the inherited or default value is used.",
                    id);
                return inherited;
            }
        }

        /// <summary>
        ///     Reads a <c>/Rotate</c> value, normalized to 0, 90, 180, or 270.
        /// </summary>
        /// <param name="value">The node's own <c>/Rotate</c> entry, or <see langword="null"/>.</param>
        /// <param name="inherited">The rotation inherited from the parent.</param>
        /// <returns>
        ///     The inherited rotation when the node defines none or a non-number; 0 when the value is not a multiple
        ///     of 90; otherwise the value modulo 360.
        /// </returns>
        private int ReadRotation(PdfObject? value, int inherited)
        {
            if (resolver.Resolve(value) is not PdfNumber number)
            {
                return inherited;
            }

            var degrees = number.ToDouble();
            if (!double.IsInteger(degrees) || Math.Abs(degrees) > int.MaxValue)
            {
                return 0;
            }

            var whole = (int)degrees;
            return whole % 90 == 0 ? ((whole % 360) + 360) % 360 : 0;
        }

        /// <summary>
        ///     Records a page with its effective attributes.
        /// </summary>
        /// <param name="node">The page dictionary.</param>
        /// <param name="id">The page's object identifier, or <see langword="null"/> when it is direct.</param>
        /// <param name="attributes">The attributes in effect at the page.</param>
        private void AddPage(PdfDictionary node, PdfObjectId? id, Inherited attributes)
        {
            // Default the media box, then limit the crop box to it (falling back to the media box)
            var mediaBox = attributes.MediaBox ?? DefaultMediaBox;
            var cropBox = attributes.CropBox?.Intersect(mediaBox) ?? mediaBox;
            var resources = attributes.Resources ?? [];
            Pages.Add(new PdfPage(
                resolver,
                Pages.Count,
                id,
                node,
                mediaBox,
                cropBox,
                attributes.Rotation,
                resources,
                _path.ToList().AsReadOnly(),
                attributes.CropBox));
        }
    }
}

/// <summary>
///     One <c>/Pages</c> node on the path from the root of a page tree to a page.
/// </summary>
/// <remarks>
///     Recorded by <see cref="PageTree"/> for every page, so that page editing can reach the page's parent and the
///     ancestors whose inheritable attributes the page uses. Immutable, except that <paramref name="Node"/> is the
///     document's mutable dictionary.
/// </remarks>
/// <param name="Node">The node dictionary.</param>
/// <param name="Id">The node's object identifier, or <see langword="null"/> when it is written directly in its parent.</param>
internal sealed record PageTreeNode(PdfDictionary Node, PdfObjectId? Id);
