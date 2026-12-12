using DemaConsulting.PdfKit.Structure;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The logical reading order of a tagged document, or of one page: its structure elements in tree order, each with
///     its content (child elements, text, images, and annotations) resolved from the pages, with a usability verdict
///     per page and for the whole.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Read(PdfDocument, PdfLogicalReadingOptions)"/> reads the structure tree, extracts every page exactly once in page order and links it to
///         the tree (<see cref="PdfStructureContent"/>), and then mirrors the tree as <see cref="PdfLogicalElement"/>s
///         whose content follows each element's kids in logical order, across pages. Elements keep their types, so a
///         converter can map headings, paragraphs, lists (<c>L</c>, <c>LI</c>, <c>Lbl</c>, <c>LBody</c>), tables
///         (<c>Table</c>, <c>TR</c>, <c>TH</c>, <c>TD</c>), figures (with <see cref="PdfLogicalElement.AlternateDescription"/>),
///         links, notes, code, and quotations. <see cref="ReadPage(PdfPage, PdfLogicalReadingOptions)"/> does the same for one page, keeping only the
///         elements with content on it and their ancestors.
///     </para>
///     <para>
///         <b>When to fall back.</b> <see cref="IsTagged"/> tells whether the document claims to be tagged;
///         <see cref="IsUsable"/> and <see cref="PdfLogicalPage.IsUsable"/> tell whether the structure is worth using:
///         the tree must be usable (<see cref="PdfStructureTree.IsUsable"/>), no page's text may be cut short by a
///         limit, it must reference at least
///         <see cref="PdfLogicalReadingOptions.MinimumCoverage"/> of the non-artifact text, and, when it has references
///         to the pages, find content for at least one of them. A consumer falls back to layout analysis for the pages,
///         or the document, where it is not.
///     </para>
///     <para>
///         <b>Bounded work.</b> Each page is extracted once, whatever order the tree visits pages in; content is held
///         in lists shared with the linked pages, so memory grows with the references and the content, not with their
///         product; the tree's limits apply; <see cref="PdfLogicalElement.GetText()"/> is cut at
///         <see cref="PdfLogicalReadingOptions.MaxTextLength"/>.
///     </para>
///     <para>
///         An immutable snapshot of the document when read. Reading is not thread-safe (it loads the document's
///         objects); the result may be read from several threads.
///     </para>
/// </remarks>
public sealed class PdfLogicalStructure
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLogicalStructure"/> class.
    /// </summary>
    /// <param name="tree">The structure tree.</param>
    /// <param name="elements">The root logical elements.</param>
    /// <param name="pages">The pages read.</param>
    /// <param name="options">The reading options.</param>
    private PdfLogicalStructure(
        PdfStructureTree tree,
        IReadOnlyList<PdfLogicalElement> elements,
        IReadOnlyList<PdfLogicalPage> pages,
        PdfLogicalReadingOptions options)
    {
        Tree = tree;
        Elements = elements;
        Pages = pages;
        Coverage = pages.Aggregate(default(PdfStructureCoverage), (sum, page) => sum + page.Coverage);
        IsTruncated = tree.IsTruncated || pages.Any(page => page.IsTruncated);
        IsUsable = tree.IsUsable && !IsTruncated && PdfLogicalPage.IsCovered(Coverage, options.MinimumCoverage);
    }

    /// <summary>
    ///     Gets the structure tree.
    /// </summary>
    public PdfStructureTree Tree { get; }

    /// <summary>
    ///     Gets the root elements (the kids of the structure tree root) in logical order; for a single page, only
    ///     those with content on the page.
    /// </summary>
    public IReadOnlyList<PdfLogicalElement> Elements { get; }

    /// <summary>
    ///     Gets the pages read, in page order.
    /// </summary>
    public IReadOnlyList<PdfLogicalPage> Pages { get; }

    /// <summary>
    ///     Gets the coverage of all pages read together.
    /// </summary>
    public PdfStructureCoverage Coverage { get; }

    /// <summary>
    ///     Gets a value indicating whether the document claims to be tagged (<see cref="PdfStructureTree.IsTagged"/>).
    /// </summary>
    public bool IsTagged => Tree.IsTagged;

    /// <summary>
    ///     Gets a value indicating whether the structure is usable for the pages read together: the tree is usable, no
    ///     page's text extraction was cut short by a limit (<see cref="IsTruncated"/>), the tree
    ///     references at least <see cref="PdfLogicalReadingOptions.MinimumCoverage"/> of their non-artifact text, and,
    ///     when it has references to them, at least one of them found content.
    /// </summary>
    public bool IsUsable { get; }

    /// <summary>
    ///     Gets a value indicating whether a limit cut the tree or a page's text extraction short.
    /// </summary>
    public bool IsTruncated { get; }

    /// <summary>
    ///     Reads the logical structure of a whole document.
    /// </summary>
    /// <param name="document">The document; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfLogicalReadingOptions.Default"/>.</param>
    /// <returns>The logical structure; for an untagged document, no elements and an unusable verdict.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <see cref="PdfLogicalReadingOptions.MaxTextLength"/> is negative,
    ///     <see cref="PdfLogicalReadingOptions.MinimumCoverage"/> is not from 0 to 1, or the structure or text options
    ///     are out of range.
    /// </exception>
    /// <exception cref="ArgumentException">Thrown when the text extraction options are invalid.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    public static PdfLogicalStructure Read(PdfDocument document, PdfLogicalReadingOptions? options = null) =>
        Read(document, options, CancellationToken.None);

    /// <summary>
    ///     Reads the logical structure of a whole document with the default options, honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     Shorthand for <see cref="Read(PdfDocument, PdfLogicalReadingOptions, CancellationToken)"/> with null options.
    /// </remarks>
    /// <param name="document">The document; must not be null.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>The logical structure; for an untagged document, no elements and an unusable verdict.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfLogicalStructure Read(PdfDocument document, CancellationToken cancellationToken) =>
        Read(document, null, cancellationToken);

    /// <summary>
    ///     Reads the logical structure of a whole document, honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     The token is passed to the structure tree read (see
    ///     <see cref="PdfStructureTree.Read(PdfDocument, PdfStructureReadOptions, CancellationToken)"/>) and to the
    ///     extraction of every page, and is polled between pages. Cancellation throws
    ///     <see cref="OperationCanceledException"/> and returns no partial result. Everything else is as in
    ///     <see cref="Read(PdfDocument, PdfLogicalReadingOptions)"/>.
    /// </remarks>
    /// <param name="document">The document; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfLogicalReadingOptions.Default"/>.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>The logical structure; for an untagged document, no elements and an unusable verdict.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <see cref="PdfLogicalReadingOptions.MaxTextLength"/> is negative,
    ///     <see cref="PdfLogicalReadingOptions.MinimumCoverage"/> is not from 0 to 1, or the structure or text options
    ///     are out of range.
    /// </exception>
    /// <exception cref="ArgumentException">Thrown when the text extraction options are invalid.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfLogicalStructure Read(PdfDocument document, PdfLogicalReadingOptions? options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        options = Validate(options);
        var tree = PdfStructureTree.Read(document, options.Structure, cancellationToken);
        return Build(tree, document.Pages, options, prune: false, cancellationToken);
    }

    /// <summary>
    ///     Reads the logical structure of one page: the elements with content on it, with their ancestors.
    /// </summary>
    /// <remarks>
    ///     The document's whole structure tree is read; only the page is extracted. To read every page, use
    ///     <see cref="Read(PdfDocument, PdfLogicalReadingOptions)"/>, which reads the tree once.
    /// </remarks>
    /// <param name="page">A page of an open document; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfLogicalReadingOptions.Default"/>.</param>
    /// <returns>The logical structure of the page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the page belongs to no document, or the text extraction options are invalid.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when an option is out of range (see <see cref="Read(PdfDocument, PdfLogicalReadingOptions)"/>).
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    public static PdfLogicalStructure ReadPage(PdfPage page, PdfLogicalReadingOptions? options = null) =>
        ReadPage(page, options, CancellationToken.None);

    /// <summary>
    ///     Reads the logical structure of one page with the default options, honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     Shorthand for <see cref="ReadPage(PdfPage, PdfLogicalReadingOptions, CancellationToken)"/> with null options.
    /// </remarks>
    /// <param name="page">A page of an open document; must not be null.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>The logical structure of the page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the page belongs to no document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfLogicalStructure ReadPage(PdfPage page, CancellationToken cancellationToken) =>
        ReadPage(page, null, cancellationToken);

    /// <summary>
    ///     Reads the logical structure of one page, honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     The cancellation behavior is that of <see cref="Read(PdfDocument, PdfLogicalReadingOptions, CancellationToken)"/>;
    ///     everything else is as in <see cref="ReadPage(PdfPage, PdfLogicalReadingOptions)"/>.
    /// </remarks>
    /// <param name="page">A page of an open document; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfLogicalReadingOptions.Default"/>.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>The logical structure of the page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the page belongs to no document, or the text extraction options are invalid.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when an option is out of range (see <see cref="Read(PdfDocument, PdfLogicalReadingOptions)"/>).
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfLogicalStructure ReadPage(PdfPage page, PdfLogicalReadingOptions? options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (page.Document is not { } document)
        {
            throw new ArgumentException("The page belongs to no document.", nameof(page));
        }

        options = Validate(options);
        var tree = PdfStructureTree.Read(document, options.Structure, cancellationToken);
        return Build(tree, [page], options, prune: true, cancellationToken);
    }

    /// <summary>
    ///     Enumerates every element depth first, in logical order: each element before its children.
    /// </summary>
    /// <remarks>
    ///     Uses an explicit stack, so deep structures cannot overflow the caller's stack. Lazy.
    /// </remarks>
    /// <returns>The elements.</returns>
    public IEnumerable<PdfLogicalElement> EnumerateElements()
    {
        var stack = new Stack<PdfLogicalElement>();
        for (var index = Elements.Count - 1; index >= 0; index--)
        {
            stack.Push(Elements[index]);
        }

        while (stack.Count > 0)
        {
            var element = stack.Pop();
            yield return element;
            for (var index = element.Children.Count - 1; index >= 0; index--)
            {
                stack.Push(element.Children[index]);
            }
        }
    }

    /// <summary>
    ///     Checks the options.
    /// </summary>
    /// <param name="options">The options, or null.</param>
    /// <returns>The options to use.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is out of range.</exception>
    private static PdfLogicalReadingOptions Validate(PdfLogicalReadingOptions? options)
    {
        options ??= PdfLogicalReadingOptions.Default;
        if (options.MaxTextLength < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "The text length limit must not be negative.");
        }

        if (!(options.MinimumCoverage is >= 0 and <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(options), "The minimum coverage must be from 0 to 1.");
        }

        return options;
    }

    /// <summary>
    ///     Links the pages and builds the logical elements.
    /// </summary>
    /// <param name="tree">The structure tree.</param>
    /// <param name="pages">The pages to read, in page order.</param>
    /// <param name="options">The options.</param>
    /// <param name="prune">Whether only elements with content on the pages read are kept.</param>
    /// <param name="cancellationToken">The token polled before each page and passed to its extraction.</param>
    /// <returns>The logical structure.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    private static PdfLogicalStructure Build(
        PdfStructureTree tree,
        IReadOnlyList<PdfPage> pages,
        PdfLogicalReadingOptions options,
        bool prune,
        CancellationToken cancellationToken)
    {
        // Each page is extracted and linked once, in page order
        var contents = new Dictionary<int, PdfStructureContent>();
        var logicalPages = new List<PdfLogicalPage>();
        foreach (var page in pages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var content = PdfStructureContent.Link(tree, page, options.Content, cancellationToken);
            contents[content.PageIndex] = content;
            logicalPages.Add(new PdfLogicalPage(content, tree.IsUsable, options));
        }

        // The elements mirror the tree, built without recursion: each element is created when its parent's kids are
        // read, and its own kids are read when it comes off the stack
        var rules = StructureTextRules.From(options.Content?.Text) with { MaxTextLength = options.MaxTextLength };
        var roots = tree.Children.Where(root => Keep(root, contents, prune)).Select(root => new PdfLogicalElement(root, null, rules)).ToList();
        var stack = new Stack<PdfLogicalElement>();
        for (var index = roots.Count - 1; index >= 0; index--)
        {
            stack.Push(roots[index]);
        }

        while (stack.Count > 0)
        {
            var element = stack.Pop();
            var created = new List<PdfLogicalElement>();
            foreach (var kid in element.Element.Kids)
            {
                if (kid is PdfStructureElement child)
                {
                    if (Keep(child, contents, prune))
                    {
                        var logical = new PdfLogicalElement(child, element, rules);
                        element.Add(PdfLogicalContent.ForElement(logical));
                        created.Add(logical);
                    }
                }
                else if (contents.TryGetValue(kid.PageIndex, out var content))
                {
                    AddReferenceContent(element, kid, content);
                }
            }

            element.Complete();
            for (var index = created.Count - 1; index >= 0; index--)
            {
                stack.Push(created[index]);
            }
        }

        return new PdfLogicalStructure(tree, roots.AsReadOnly(), logicalPages.AsReadOnly(), options);
    }

    /// <summary>
    ///     Determines whether an element is kept.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="contents">The linked pages.</param>
    /// <param name="prune">Whether only elements with content on the pages read are kept.</param>
    /// <returns><see langword="true"/> when kept.</returns>
    private static bool Keep(PdfStructureElement element, Dictionary<int, PdfStructureContent> contents, bool prune) =>
        !prune || contents.Values.Any(content => content.HasContent(element));

    /// <summary>
    ///     Adds the content a reference owns on its page to an element, in content order.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="reference">The marked-content or object reference.</param>
    /// <param name="content">The reference's page, linked.</param>
    private static void AddReferenceContent(PdfLogicalElement element, PdfStructureNode reference, PdfStructureContent content)
    {
        // An annotation
        if (reference is PdfObjectReference objectReference && content.GetAnnotation(objectReference) is { } annotation)
        {
            element.Add(PdfLogicalContent.ForAnnotation(annotation, content.PageIndex, reference));
            return;
        }

        // The letters, then the images, of the content the reference owns; nothing when another reference owns it
        if (content.GetOwnedGroup(reference) is not { } group)
        {
            return;
        }

        if (group.Letters.Count > 0)
        {
            element.Add(PdfLogicalContent.ForText(group, reference));
        }

        foreach (var image in group.Images)
        {
            element.Add(PdfLogicalContent.ForImage(image, content.PageIndex, reference));
        }
    }
}
