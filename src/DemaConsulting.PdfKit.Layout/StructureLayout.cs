using System.Collections.Frozen;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Lays out a page from the tagged structure of its document: the logical elements with content on the page
///     become blocks and figures in logical order, carrying their structure types.
/// </summary>
/// <remarks>
///     <para>
///         Producers that tag their documents state the reading order and the role of each piece of content, which is
///         more reliable than any geometric inference, so a page whose structure PdfKitCore reports usable
///         (<see cref="PdfLogicalPage.IsUsable"/>) is laid out from it. The elements are walked depth first in logical
///         order with an explicit stack, and each element is mapped by its standard structure type:
///     </para>
///     <list type="bullet">
///         <item><description>
///             <b>Paragraph-like</b> elements (<c>P</c>, <c>H</c>, <c>H1</c>–<c>Hn</c>, <c>Title</c>, <c>Caption</c>,
///             <c>Lbl</c>, <c>LBody</c>, <c>TH</c>, <c>TD</c>, <c>TOCI</c>, <c>BlockQuote</c>, <c>Note</c>,
///             <c>FENote</c>) become one block of all the text on the page under them, inline descendants (such as
///             <c>Span</c>, <c>Link</c>, <c>Em</c>, <c>Code</c>, or unknown types) included, grouped into words and
///             lines by geometry and ordered line by line in logical order. Images under them become figures after the
///             block. A paragraph-like element with a block-level child (a paragraph, heading, list, table, or
///             section, such as a <c>P</c> inside a <c>TD</c>) is a container instead.
///         </description></item>
///         <item><description>
///             <b>Figure-like</b> elements (<c>Figure</c>, <c>Formula</c>, <c>Form</c>) become one figure with their
///             first drawn image, their alternate description, and the text and letters tagged inside them, except the
///             text of their <c>/Caption</c> children, which becomes a block of its own beside the figure and the
///             figure's <see cref="PdfLayoutFigure.CaptionBlocks"/> (see <see cref="FigureCaptions"/>).
///         </description></item>
///         <item><description>
///             <b>Containers</b> (every other element) are walked through: each contiguous run of text directly under
///             one becomes a block with the container's type, and each image directly under one a figure.
///         </description></item>
///     </list>
///     <para>
///         Every item carries the element's standard type (or its own type when it has no standard role), heading
///         level, and element. The content the structure misses (unreferenced letters and images) is grouped and
///         ordered by geometry and appended after the structured items. The letters inside <c>/Artifact</c> marked
///         content become decorations when artifacts are honored and are grouped with the missed content otherwise.
///     </para>
///     <para>
///         <b>Content order.</b> The logical reading gives the page's letters grouped by element, not in content order,
///         so the letters are put back into content order by their content location
///         (<see cref="PdfContentLocation.GetPath"/>, then <see cref="PdfLetter.IndexInOperation"/>) before they are
///         projected; the content indexes of the blocks are then comparable with the content keys of images. Only the
///         first <see cref="LayoutSettings.MaxLetters"/> letters in that order are analyzed.
///     </para>
///     <para>
///         <b>Bounded work.</b> The range of pages each element's subtree has content on is computed once per
///         structure, so laying out a page visits only the elements whose subtree reaches it; every walk uses an
///         explicit stack; grouping and ordering are the bounded geometric units. An instance holds the structure and
///         the settings only; a page layout is a pure function of them and the page. Safe for concurrent use once
///         constructed; the document must not be used concurrently by other threads while the page is extracted.
///         The construction and the page layout take an optional cancellation token, polled every 256 elements or
///         pending items and passed to the grouping, segmentation, figure, and reading order units.
///     </para>
/// </remarks>
internal sealed class StructureLayout
{
    /// <summary>
    ///     The standard types of paragraph-like elements, which become one block each.
    /// </summary>
    private static readonly FrozenSet<string> ParagraphTypes = FrozenSet.ToFrozenSet(
        ["P", "H", "Title", "Caption", "Lbl", "LBody", "TH", "TD", "TOCI", "BlockQuote", "Note", "FENote"],
        StringComparer.Ordinal);

    /// <summary>
    ///     The standard types of figure-like elements, which become one figure each.
    /// </summary>
    private static readonly FrozenSet<string> FigureTypes = FrozenSet.ToFrozenSet(["Figure", "Formula", "Form"], StringComparer.Ordinal);

    /// <summary>
    ///     The standard types of block-level elements, a child of which makes a paragraph-like element a container.
    /// </summary>
    private static readonly FrozenSet<string> BlockLevelTypes = FrozenSet.ToFrozenSet(
        [
            "Document", "DocumentFragment", "Part", "Sect", "Div", "Art", "Aside", "BlockQuote", "L", "LI", "LBody",
            "Table", "TR", "THead", "TBody", "TFoot", "TOC", "TOCI", "Index", "P", "H", "Title", "Caption", "TH", "TD",
        ],
        StringComparer.Ordinal);

    /// <summary>
    ///     The root elements of the logical structure, in logical order.
    /// </summary>
    private readonly IReadOnlyList<PdfLogicalElement> _roots;

    /// <summary>
    ///     The settings of the analysis.
    /// </summary>
    private readonly LayoutSettings _settings;

    /// <summary>
    ///     The first and last page index each element's subtree has content on; absent for elements without content.
    /// </summary>
    private readonly Dictionary<PdfLogicalElement, (int First, int Last)> _pageRanges = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The pages each indirect element object has content of its own on, so that a structure tree issue that names
    ///     the object can be attributed to those pages.
    /// </summary>
    private readonly Dictionary<PdfObjectId, SortedSet<int>> _objectPages = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="StructureLayout"/> class for a logical structure.
    /// </summary>
    /// <remarks>
    ///     Computes the page range of every element's subtree once, in O(e + c) for e elements and c content items,
    ///     and the pages of every indirect element object.
    /// </remarks>
    /// <param name="roots">The root elements of the logical structure (<see cref="PdfLogicalStructure.Elements"/>); must not be null or hold null.</param>
    /// <param name="settings">The settings of the analysis; must not be null.</param>
    /// <param name="cancellationToken">The token that cancels the construction; polled every 256 elements.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument or a root is null.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public StructureLayout(IReadOnlyList<PdfLogicalElement> roots, LayoutSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(settings);
        if (roots.Any(root => root is null))
        {
            throw new ArgumentNullException(nameof(roots), "A root element is null.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        _roots = roots;
        _settings = settings;

        // Children come after their parents, so walking backwards gives every child's range before its parent's
        var parentsFirst = ListParentsFirst(roots, cancellationToken);
        for (var index = parentsFirst.Count - 1; index >= 0; index--)
        {
            if ((index & 0xFF) == 0xFF)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var element = parentsFirst[index];
            var (first, last) = ContentPageRange(element);
            if (first <= last)
            {
                _pageRanges[element] = (first, last);
            }

            if (element.Element.ObjectId is { } id && element.PageIndexes.Count > 0)
            {
                if (!_objectPages.TryGetValue(id, out var pages))
                {
                    pages = [];
                    _objectPages[id] = pages;
                }

                pages.UnionWith(element.PageIndexes);
            }
        }
    }

    /// <summary>
    ///     Returns the pages an indirect structure element object has content of its own on.
    /// </summary>
    /// <param name="objectId">The identifier of the element object.</param>
    /// <returns>The zero-based page indexes in ascending order; empty when the object is not an element with content.</returns>
    public IReadOnlyCollection<int> PagesOf(PdfObjectId objectId) =>
        _objectPages.TryGetValue(objectId, out var pages) ? pages : [];

    /// <summary>
    ///     Lists the elements of a structure depth first, parents before children, without recursion.
    /// </summary>
    /// <param name="roots">The root elements, in logical order.</param>
    /// <param name="cancellationToken">The token that cancels the walk; polled every 256 elements.</param>
    /// <returns>Every element of the structure, each after its parent.</returns>
    private static List<PdfLogicalElement> ListParentsFirst(IReadOnlyList<PdfLogicalElement> roots, CancellationToken cancellationToken)
    {
        var parentsFirst = new List<PdfLogicalElement>();
        var stack = new Stack<PdfLogicalElement>();
        for (var index = roots.Count - 1; index >= 0; index--)
        {
            stack.Push(roots[index]);
        }

        while (stack.TryPop(out var element))
        {
            if ((parentsFirst.Count & 0xFF) == 0xFF)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            parentsFirst.Add(element);
            for (var index = element.Children.Count - 1; index >= 0; index--)
            {
                stack.Push(element.Children[index]);
            }
        }

        return parentsFirst;
    }

    /// <summary>
    ///     Computes the range of pages an element's content reaches, from its own content and the ranges already
    ///     recorded for its child elements.
    /// </summary>
    /// <remarks>
    ///     The ranges of the children must already be in the page range table, so the elements must be visited
    ///     children first.
    /// </remarks>
    /// <param name="element">The element.</param>
    /// <returns>The first and last page index; the first exceeds the last when the element has no content.</returns>
    private (int First, int Last) ContentPageRange(PdfLogicalElement element)
    {
        var (first, last) = (int.MaxValue, int.MinValue);
        foreach (var content in element.Content)
        {
            if (content.Kind == PdfLogicalContentKind.Element)
            {
                if (content.Element is { } child && _pageRanges.TryGetValue(child, out var range))
                {
                    (first, last) = (Math.Min(first, range.First), Math.Max(last, range.Last));
                }
            }
            else if (content.PageIndex >= 0)
            {
                (first, last) = (Math.Min(first, content.PageIndex), Math.Max(last, content.PageIndex));
            }
        }

        return (first, last);
    }

    /// <summary>
    ///     Lays out one page from the structure.
    /// </summary>
    /// <remarks>
    ///     The logical page must have been read with <see cref="PdfLogicalReadingOptions.IncludeArtifacts"/>, so that
    ///     its artifacts and the content the structure misses are known; otherwise they are absent from the result.
    ///     Extracts nothing: every letter and image comes from the logical reading.
    /// </remarks>
    /// <param name="page">The page; must not be null.</param>
    /// <param name="logicalPage">The logical reading of the same page; must not be null.</param>
    /// <param name="cancellationToken">The token that cancels the layout; polled while the tree is walked and while items are built.</param>
    /// <returns>The items of the page in reading order, numbered, with its decorations and limit flags.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the logical page is not the page.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public StructurePage Layout(PdfPage page, PdfLogicalPage logicalPage, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(logicalPage);
        if (logicalPage.PageIndex != page.Index)
        {
            throw new ArgumentException("The logical page does not belong to the page.", nameof(logicalPage));
        }

        cancellationToken.ThrowIfCancellationRequested();

        // Walk the structure into pending items, collecting the letters each one takes
        var pending = new List<Pending>();
        foreach (var root in _roots)
        {
            WalkTree(root, page.Index, pending, cancellationToken);
        }

        // Put every letter of the page back into content order, keep the first ones up to the limit, and project them
        var artifactLetters = logicalPage.Artifacts.SelectMany(artifact => artifact.Letters).ToList();
        var letters = InContentOrder(pending.SelectMany(item => item.Letters).Concat(artifactLetters).Concat(logicalPage.UnreferencedLetters), cancellationToken);
        var isLetterLimitReached = letters.Count > _settings.MaxLetters;
        var isTruncated = logicalPage.IsTruncated || isLetterLimitReached;
        var kept = isLetterLimitReached ? letters.GetRange(0, _settings.MaxLetters) : letters;
        var glyphs = LayoutGlyph.Project(page, kept, _settings.Words.DirectionTolerance, cancellationToken);

        // What the structure misses, with the artifacts when they are not honored
        var missedLetters = _settings.HonorArtifacts ? logicalPage.UnreferencedLetters : [.. logicalPage.UnreferencedLetters, .. artifactLetters];
        var missedImages = _settings.HonorArtifacts
            ? logicalPage.UnreferencedImages
            : [.. logicalPage.UnreferencedImages, .. logicalPage.Artifacts.SelectMany(artifact => artifact.Images)];

        // Key every drawn image of the page once, so images in the same slot get distinct page-wide ranks
        var drawnImages = new List<PdfPageImage>();
        var seenImages = new HashSet<PdfPageImage>(ReferenceEqualityComparer.Instance);
        var imageSteps = 0;
        foreach (var image in pending.SelectMany(item => item.Images).Concat(missedImages))
        {
            LayoutGeometry.Poll(imageSteps++, cancellationToken);
            if (image.IsDrawn && image.DisplayBounds is not null && seenImages.Add(image))
            {
                drawnImages.Add(image);
            }
        }

        var imageKeys = new Dictionary<PdfPageImage, LayoutContentKey>(ReferenceEqualityComparer.Instance);
        var keyValues = FigureDetector.ContentKeys([.. drawnImages.Select(image => image.Location)], glyphs, cancellationToken);
        for (var index = 0; index < drawnImages.Count; index++)
        {
            LayoutGeometry.Poll(index, cancellationToken);
            imageKeys[drawnImages[index]] = keyValues[index];
        }

        var builder = new PageBuilder(this, page, glyphs, imageKeys, cancellationToken);

        // Build the structured items in logical order
        foreach (var item in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();
            builder.Add(item);
        }

        // Group and order what the structure misses after them
        var isApproximate = builder.AddMissed(missedLetters, missedImages);

        // Artifacts become decorations; the items are numbered in their final order
        var decorations = _settings.HonorArtifacts
            ? HeaderFooterDetector.Artifacts(glyphs, _settings.Words, _settings.Lines, _settings.MarkHidden, cancellationToken)
            : [];
        PdfLayoutItem.Number(builder.Items);
        // Captions must not take a table or list block, so the regions are also built, but not reported, for a page
        // with figures when the regions are switched off
        var built = _settings.StructuredRegions || builder.Items.OfType<PdfLayoutFigure>().Any()
            ? new StructureRegions(_pageRanges, page.Index, builder.Items, cancellationToken).Build(_roots)
            : [];
        FigureCaptions.Assign(builder.Items, built);
        var regions = _settings.StructuredRegions ? built : [];
        return new StructurePage(builder.Items, decorations, isTruncated, isApproximate, isLetterLimitReached, regions, isLetterLimitReached ? kept : null);
    }

    /// <summary>
    ///     Decides whether a page has an area images can be clipped to.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>True when the display width and height are finite and positive.</returns>
    internal static bool HasArea(PdfPage page) =>
        double.IsFinite(page.DisplayWidth) && page.DisplayWidth > 0.0 && double.IsFinite(page.DisplayHeight) && page.DisplayHeight > 0.0;

    /// <summary>
    ///     Returns the standard type an item of an element carries: its standard role, or its own type when it has
    ///     none.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The structure type.</returns>
    internal static PdfName TypeOf(PdfLogicalElement element) => element.StandardType ?? element.Type;

    /// <summary>
    ///     Decides how an element is laid out from its standard type and its children.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The role of the element.</returns>
    internal static StructureRole RoleOf(PdfLogicalElement element)
    {
        var type = element.StandardType?.Value;
        if (type is not null && FigureTypes.Contains(type))
        {
            return StructureRole.Figure;
        }

        var isParagraph = element.HeadingLevel is not null || (type is not null && ParagraphTypes.Contains(type));
        return isParagraph && !element.Children.Any(IsBlockLevel) ? StructureRole.Block : StructureRole.Container;
    }

    /// <summary>
    ///     Puts letters into content order by their content location and their index in the operation.
    /// </summary>
    /// <remarks>
    ///     Locations are compared by their paths (<see cref="PdfContentLocation.GetPath"/>) element by element, a
    ///     prefix first; equal keys keep their input order. The same letter given twice is kept once.
    /// </remarks>
    /// <param name="letters">The letters.</param>
    /// <param name="cancellationToken">The token that cancels the ordering; polled while the letters are keyed and sorted.</param>
    /// <returns>The distinct letters in content order.</returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    internal static List<PdfLetter> InContentOrder(IEnumerable<PdfLetter> letters, CancellationToken cancellationToken = default)
    {
        var keyed = new List<(PdfLetter Letter, int[] Path, int Index)>();
        var seen = new HashSet<PdfLetter>(ReferenceEqualityComparer.Instance);
        var steps = 0;
        foreach (var letter in letters)
        {
            LayoutGeometry.Poll(steps++, cancellationToken);
            if (seen.Add(letter))
            {
                keyed.Add((letter, letter.Location.GetPath(), keyed.Count));
            }
        }

        LayoutGeometry.SortPolling(
            keyed,
            (first, second) =>
            {
                var result = ComparePaths(first.Path, second.Path);
                if (result == 0)
                {
                    result = first.Letter.IndexInOperation.CompareTo(second.Letter.IndexInOperation);
                }

                return result != 0 ? result : first.Index.CompareTo(second.Index);
            },
            cancellationToken);
        var ordered = new List<PdfLetter>(keyed.Count);
        foreach (var entry in keyed)
        {
            ordered.Add(entry.Letter);
        }

        return ordered;
    }

    /// <summary>
    ///     Compares two content location paths element by element, a prefix before its extensions.
    /// </summary>
    /// <param name="first">The first path.</param>
    /// <param name="second">The second path.</param>
    /// <returns>A negative value when <paramref name="first"/> comes first, 0 when equal, a positive value otherwise.</returns>
    internal static int ComparePaths(int[] first, int[] second)
    {
        for (var index = 0; index < Math.Min(first.Length, second.Length); index++)
        {
            var result = first[index].CompareTo(second[index]);
            if (result != 0)
            {
                return result;
            }
        }

        return first.Length.CompareTo(second.Length);
    }

    /// <summary>
    ///     Decides whether a child element is block-level, which makes its paragraph-like parent a container.
    /// </summary>
    /// <param name="child">The child element.</param>
    /// <returns>True for a heading or an element of a block-level standard type.</returns>
    private static bool IsBlockLevel(PdfLogicalElement child) =>
        child.HeadingLevel is not null || (child.StandardType?.Value is { } type && BlockLevelTypes.Contains(type));

    /// <summary>
    ///     Decides whether an element's subtree has content on a page.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="pageIndex">The page index.</param>
    /// <returns>True when the subtree's page range covers the page.</returns>
    private bool Covers(PdfLogicalElement element, int pageIndex) =>
        _pageRanges.TryGetValue(element, out var range) && range.First <= pageIndex && pageIndex <= range.Last;

    /// <summary>
    ///     Walks one root element's subtree in logical order and records the pending items it gives on a page.
    /// </summary>
    /// <param name="root">The root element.</param>
    /// <param name="pageIndex">The page index.</param>
    /// <param name="pending">The pending items, appended to.</param>
    /// <param name="cancellationToken">The token that cancels the walk; polled every 256 steps.</param>
    private void WalkTree(PdfLogicalElement root, int pageIndex, List<Pending> pending, CancellationToken cancellationToken)
    {
        // Containers are walked content by content; blocks and figures are taken whole when visited
        var stack = new Stack<ContainerFrame>();
        Visit(root, pageIndex, stack, pending, cancellationToken);
        var steps = 0;
        while (stack.TryPeek(out var frame))
        {
            if ((++steps & 0xFF) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            // A finished container closes its last run of text
            if (frame.Position >= frame.Element.Content.Count)
            {
                frame.Flush(pending);
                stack.Pop();
                continue;
            }

            // Text joins the container's current run; an image or a child element ends the run
            var content = frame.Element.Content[frame.Position++];
            switch (content.Kind)
            {
                case PdfLogicalContentKind.Text when content.PageIndex == pageIndex:
                    frame.Run ??= new Pending(PendingKind.Block, frame.Element);
                    frame.Run.Letters.AddRange(content.Letters);
                    break;

                case PdfLogicalContentKind.Image when content.PageIndex == pageIndex && content.Image is { } image:
                    frame.Flush(pending);
                    pending.Add(Pending.ForImage(frame.Element, image));
                    break;

                case PdfLogicalContentKind.Element when content.Element is { } child:
                    frame.Flush(pending);
                    Visit(child, pageIndex, stack, pending, cancellationToken);
                    break;

                default:
                    // Annotations and content of other pages have no place in the page's items
                    break;
            }
        }
    }

    /// <summary>
    ///     Visits an element: takes a block or a figure whole, or opens a container for walking.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="pageIndex">The page index.</param>
    /// <param name="stack">The stack of open containers.</param>
    /// <param name="pending">The pending items, appended to.</param>
    /// <param name="cancellationToken">The token that cancels the subtree collection.</param>
    private void Visit(PdfLogicalElement element, int pageIndex, Stack<ContainerFrame> stack, List<Pending> pending, CancellationToken cancellationToken)
    {
        // An element without content on the page gives nothing
        if (!Covers(element, pageIndex))
        {
            return;
        }

        switch (RoleOf(element))
        {
            case StructureRole.Block:
                // The block, then the images under it, in logical order
                var block = new Pending(PendingKind.Block, element);
                var images = new List<PdfPageImage>();
                CollectSubtree(element, pageIndex, block.Letters, images, cancellationToken);
                pending.Add(block);
                foreach (var image in images)
                {
                    pending.Add(Pending.ForImage(element, image));
                }

                break;

            case StructureRole.Figure:
                // The /Caption children of the figure are blocks of their own, read before the figure when the
                // caption is the figure's first content and after it otherwise
                var figure = new Pending(PendingKind.Figure, element);
                var captions = new List<(PdfLogicalElement Element, bool IsFirst)>();
                CollectSubtree(element, pageIndex, figure.Letters, figure.Images, cancellationToken, captions);
                foreach (var caption in captions.Where(caption => caption.IsFirst))
                {
                    Visit(caption.Element, pageIndex, stack, pending, cancellationToken);
                }

                pending.Add(figure);
                foreach (var caption in captions.Where(caption => !caption.IsFirst))
                {
                    Visit(caption.Element, pageIndex, stack, pending, cancellationToken);
                }

                break;

            default:
                stack.Push(new ContainerFrame(element));
                break;
        }
    }

    /// <summary>
    ///     Collects the letters and images on a page under an element, in logical order, without recursion.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="pageIndex">The page index.</param>
    /// <param name="letters">The letters, appended to.</param>
    /// <param name="images">The images, appended to.</param>
    /// <param name="cancellationToken">The token that cancels the collection; polled every 256 steps.</param>
    /// <param name="captions">
    ///     When not null, the <c>/Caption</c> children of <paramref name="element"/> are left out of the collection and
    ///     appended here, in logical order, each with whether nothing was collected before it.
    /// </param>
    private void CollectSubtree(
        PdfLogicalElement element,
        int pageIndex,
        List<PdfLetter> letters,
        List<PdfPageImage> images,
        CancellationToken cancellationToken,
        List<(PdfLogicalElement Element, bool IsFirst)>? captions = null)
    {
        var stack = new Stack<(PdfLogicalElement Element, int Position)>();
        stack.Push((element, 0));
        var steps = 0;
        while (stack.TryPop(out var top))
        {
            LayoutGeometry.Poll(steps++, cancellationToken);
            // Resume the element at its next content item
            if (top.Position >= top.Element.Content.Count)
            {
                continue;
            }

            stack.Push((top.Element, top.Position + 1));
            var content = top.Element.Content[top.Position];
            if (content.Kind == PdfLogicalContentKind.Text && content.PageIndex == pageIndex)
            {
                letters.AddRange(content.Letters);
            }
            else if (content.Kind == PdfLogicalContentKind.Image && content.PageIndex == pageIndex && content.Image is { } image)
            {
                images.Add(image);
            }
            else if (content.Kind == PdfLogicalContentKind.Element && content.Element is { } child && Covers(child, pageIndex))
            {
                if (captions is not null && ReferenceEquals(top.Element, element) && child.StandardType?.Value == "Caption")
                {
                    captions.Add((child, letters.Count == 0 && images.Count == 0 && captions.Count == 0));
                    continue;
                }

                stack.Push((child, 0));
            }
        }
    }

    /// <summary>
    ///     Builds the items of one page from pending items and the page's glyphs.
    /// </summary>
    private sealed class PageBuilder
    {
        /// <summary>
        ///     The layout whose settings apply.
        /// </summary>
        private readonly StructureLayout _layout;

        /// <summary>
        ///     The page.
        /// </summary>
        private readonly PdfPage _page;

        /// <summary>
        ///     All glyphs of the page, in content order.
        /// </summary>
        private readonly IReadOnlyList<LayoutGlyph> _glyphs;

        /// <summary>
        ///     The glyph of each analyzed letter.
        /// </summary>
        private readonly Dictionary<PdfLetter, LayoutGlyph> _glyphOf = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        ///     The glyphs already taken by an item, so no letter lands in two items.
        /// </summary>
        private readonly HashSet<LayoutGlyph> _used = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        ///     The page-wide content key of each drawn image of the page.
        /// </summary>
        private readonly Dictionary<PdfPageImage, LayoutContentKey> _imageKeys;

        /// <summary>
        ///     The token that cancels the building.
        /// </summary>
        private readonly CancellationToken _cancellationToken;

        /// <summary>
        ///     Initializes a new instance of the <see cref="PageBuilder"/> class.
        /// </summary>
        /// <param name="layout">The layout whose settings apply.</param>
        /// <param name="page">The page.</param>
        /// <param name="glyphs">All glyphs of the page, in content order.</param>
        /// <param name="imageKeys">The page-wide content key of each drawn image of the page.</param>
        /// <param name="cancellationToken">The token that cancels the building.</param>
        public PageBuilder(
            StructureLayout layout,
            PdfPage page,
            IReadOnlyList<LayoutGlyph> glyphs,
            Dictionary<PdfPageImage, LayoutContentKey> imageKeys,
            CancellationToken cancellationToken)
        {
            _layout = layout;
            _imageKeys = imageKeys;
            _cancellationToken = cancellationToken;
            _page = page;
            _glyphs = glyphs;
            foreach (var glyph in glyphs)
            {
                _glyphOf[glyph.Letter!] = glyph;
            }
        }

        /// <summary>
        ///     Gets the items built so far, in reading order.
        /// </summary>
        public List<PdfLayoutItem> Items { get; } = [];

        /// <summary>
        ///     Gets the settings of the analysis.
        /// </summary>
        private LayoutSettings Settings => _layout._settings;

        /// <summary>
        ///     Builds the item of a pending item, if it has content left, and appends it.
        /// </summary>
        /// <param name="pending">The pending item.</param>
        public void Add(Pending pending)
        {
            var glyphs = Take(pending.Letters);
            var images = Settings.IncludeImages ? pending.Images : [];
            PdfLayoutItem? item = pending.Kind switch
            {
                PendingKind.Block when glyphs.Count > 0 => Block(glyphs, pending.Element),
                PendingKind.Block => null,
                _ => Figure(glyphs, images, pending.Element),
            };

            if (item is not null)
            {
                Items.Add(item);
            }
        }

        /// <summary>
        ///     Groups and orders the content the structure misses by geometry and appends it.
        /// </summary>
        /// <param name="letters">The letters the structure misses.</param>
        /// <param name="images">The images the structure misses.</param>
        /// <returns>True when that content was ordered approximately because of the item limit.</returns>
        public bool AddMissed(IReadOnlyList<PdfLetter> letters, IReadOnlyList<PdfPageImage> images)
        {
            // Segment the missed letters into blocks as the geometry path does
            var glyphs = Take(letters);
            var blocks = BlockSegmenter.Segment(
                LineGrouper.Group(WordGrouper.Group(glyphs, Settings.Words, Settings.MarkHidden, _cancellationToken), Settings.Lines, _cancellationToken),
                Settings.Blocks,
                _cancellationToken);

            // Keep the missed images that are figures, judged against all the text of the page
            var figures = Settings.IncludeImages && images.Count > 0 && HasArea(_page)
                ? FigureDetector.Detect(
                    images,
                    _glyphs,
                    [.. Items.OfType<PdfLayoutBlock>(), .. blocks],
                    _page.DisplayWidth,
                    _page.DisplayHeight,
                    Settings.HonorArtifacts,
                    Settings.Figures,
                    _cancellationToken)
                : [];

            // Order them among themselves and append them after the structured items
            if (blocks.Count + figures.Count == 0)
            {
                return false;
            }

            var (ordered, isApproximate) = ReadingOrderDetector.Order([.. blocks, .. figures], Settings.ReadingOrder, _cancellationToken);
            Items.AddRange(ordered);
            return isApproximate;
        }

        /// <summary>
        ///     Returns the glyphs of letters that are analyzed and not yet taken, in the given order, and marks them
        ///     taken.
        /// </summary>
        /// <param name="letters">The letters.</param>
        /// <returns>The glyphs.</returns>
        private List<LayoutGlyph> Take(IEnumerable<PdfLetter> letters) =>
            [.. letters.Select(letter => _glyphOf.GetValueOrDefault(letter)).OfType<LayoutGlyph>().Where(_used.Add)];

        /// <summary>
        ///     Groups glyphs into lines ordered by the logical order of their glyphs.
        /// </summary>
        /// <param name="glyphs">The glyphs, in logical order; not empty.</param>
        /// <returns>The lines, in logical order.</returns>
        private List<PdfLayoutLine> Lines(List<LayoutGlyph> glyphs)
        {
            // Lines are found by geometry, then read in the order their first glyph has in the structure
            var rank = new Dictionary<LayoutGlyph, int>(ReferenceEqualityComparer.Instance);
            for (var index = 0; index < glyphs.Count; index++)
            {
                rank[glyphs[index]] = index;
            }

            var inContentOrder = glyphs.OrderBy(glyph => glyph.ContentIndex).ToList();
            return [.. LineGrouper.Group(WordGrouper.Group(inContentOrder, Settings.Words, Settings.MarkHidden, _cancellationToken), Settings.Lines, _cancellationToken)
                .OrderBy(line => line.Glyphs.Min(glyph => rank[glyph]))
                .ThenBy(line => line.ContentIndex)];
        }

        /// <summary>
        ///     Builds the block of a paragraph-like element or of a container's run of text.
        /// </summary>
        /// <param name="glyphs">The glyphs of the block, in logical order; not empty.</param>
        /// <param name="element">The element.</param>
        /// <returns>The block.</returns>
        private PdfLayoutBlock Block(List<LayoutGlyph> glyphs, PdfLogicalElement element) =>
            new(Lines(glyphs))
            {
                StructureType = TypeOf(element),
                HeadingLevel = element.HeadingLevel,
                StructureElement = element,
            };

        /// <summary>
        ///     Builds the figure of a figure-like element or of an image under another element.
        /// </summary>
        /// <param name="glyphs">The glyphs tagged inside the figure, in logical order.</param>
        /// <param name="images">The images of the figure, in logical order.</param>
        /// <param name="element">The element.</param>
        /// <returns>The figure, or null when it has no letter and no drawn image on the page.</returns>
        private PdfLayoutFigure? Figure(List<LayoutGlyph> glyphs, IReadOnlyList<PdfPageImage> images, PdfLogicalElement element)
        {
            // The figure covers its drawn images and its letters, clipped to the page
            var drawn = images.Where(image => image.IsDrawn && image.DisplayBounds is not null).ToList();
            var regions = drawn.Select(image => image.DisplayBounds!.Value).Concat(glyphs.Select(glyph => glyph.DisplayBounds)).ToList();
            if (regions.Count == 0 || Clip(LayoutGeometry.Union(regions)) is not { } bounds)
            {
                return null;
            }

            // Its content key is the earliest of its letters and images in content order
            var keys = drawn.Select(image => _imageKeys[image]).ToList();
            if (glyphs.Count > 0)
            {
                keys.Add(LayoutContentKey.ForText(glyphs.Min(glyph => glyph.ContentIndex)));
            }

            var lines = glyphs.Count > 0 ? Lines(glyphs) : [];
            return new PdfLayoutFigure(bounds, drawn.FirstOrDefault(), keys.Min())
            {
                StructureType = TypeOf(element),
                HeadingLevel = element.HeadingLevel,
                StructureElement = element,
                AlternateDescription = element.AlternateDescription,
                Text = lines.Count > 0 ? string.Join('\n', lines.Select(line => line.Text)) : null,
                Letters = [.. lines.SelectMany(line => line.Letters)],
            };
        }

        /// <summary>
        ///     Clips a region to the page.
        /// </summary>
        /// <param name="region">The region in display space.</param>
        /// <returns>The clipped region, or null when it lies outside the page.</returns>
        private PdfDisplayRectangle? Clip(PdfDisplayRectangle region)
        {
            var left = Math.Max(0.0, region.X);
            var top = Math.Max(0.0, region.Y);
            var right = Math.Min(_page.DisplayWidth, region.Right);
            var bottom = Math.Min(_page.DisplayHeight, region.Bottom);
            return right < left || bottom < top ? null : new PdfDisplayRectangle(left, top, right - left, bottom - top);
        }
    }

    /// <summary>
    ///     An open container of the walk: the element, the position of its next content item, and its current run of
    ///     text.
    /// </summary>
    /// <param name="element">The container element.</param>
    private sealed class ContainerFrame(PdfLogicalElement element)
    {
        /// <summary>
        ///     Gets the container element.
        /// </summary>
        public PdfLogicalElement Element { get; } = element;

        /// <summary>
        ///     Gets or sets the position of the next content item.
        /// </summary>
        public int Position { get; set; }

        /// <summary>
        ///     Gets or sets the current run of text, or null.
        /// </summary>
        public Pending? Run { get; set; }

        /// <summary>
        ///     Ends the current run of text, recording it when it has letters.
        /// </summary>
        /// <param name="pending">The pending items, appended to.</param>
        public void Flush(List<Pending> pending)
        {
            if (Run is { Letters.Count: > 0 })
            {
                pending.Add(Run);
            }

            Run = null;
        }
    }

    /// <summary>
    ///     How a logical element is laid out.
    /// </summary>
    internal enum StructureRole
    {
        /// <summary>Walked through: its runs of text and images become items with its type.</summary>
        Container,

        /// <summary>Taken whole as one block.</summary>
        Block,

        /// <summary>Taken whole as one figure.</summary>
        Figure,
    }

    /// <summary>
    ///     The kind of a pending item of the structure walk.
    /// </summary>
    private enum PendingKind
    {
        /// <summary>A block of text.</summary>
        Block,

        /// <summary>A figure of a figure-like element.</summary>
        Figure,

        /// <summary>A figure of one image under another element.</summary>
        Image,
    }

    /// <summary>
    ///     An item found by the structure walk, before the page's letters are projected: its kind, its element, and the
    ///     letters and images it takes.
    /// </summary>
    /// <param name="kind">The kind of item.</param>
    /// <param name="element">The element the item comes from.</param>
    private sealed class Pending(PendingKind kind, PdfLogicalElement element)
    {
        /// <summary>
        ///     Gets the kind of item.
        /// </summary>
        public PendingKind Kind { get; } = kind;

        /// <summary>
        ///     Gets the element the item comes from.
        /// </summary>
        public PdfLogicalElement Element { get; } = element;

        /// <summary>
        ///     Gets the letters of the item, in logical order.
        /// </summary>
        public List<PdfLetter> Letters { get; } = [];

        /// <summary>
        ///     Gets the images of the item, in logical order.
        /// </summary>
        public List<PdfPageImage> Images { get; } = [];

        /// <summary>
        ///     Creates the pending figure of one image under an element.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="image">The image.</param>
        /// <returns>The pending item.</returns>
        public static Pending ForImage(PdfLogicalElement element, PdfPageImage image)
        {
            var pending = new Pending(PendingKind.Image, element);
            pending.Images.Add(image);
            return pending;
        }
    }
}
