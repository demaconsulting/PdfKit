using System.Text;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Structure;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The content of one page linked to its structure tree: the letters, images, and annotations each structure
///     element and content reference refers to, the element each piece of content belongs to, the artifacts, and what
///     the structure misses.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Link(PdfStructureTree, PdfPage, PdfStructureContentOptions?)"/> extracts the page's letters and
///         images (or takes the caller's results) and reads its annotations, then matches them with the tree's
///         references to the page:
///     </para>
///     <list type="bullet">
///         <item>
///             A marked-content reference names the sequence with its MCID in the page's content, or in a form XObject
///             (<c>/Stm</c>). Extracted content belongs to the innermost enclosing marked-content sequence that is an
///             <c>/Artifact</c> or has an MCID; a form drawn inside a page sequence with an MCID, whose own content has
///             no MCIDs, belongs to that page sequence. A form drawn twice gives both draws' content.
///         </item>
///         <item>
///             An object reference names an annotation of the page, an image XObject drawn on the page, or a form
///             XObject (whose content without MCIDs it then owns).
///         </item>
///     </list>
///     <para>
///         The first reference in tree order owns its content: aggregates by element (<see cref="GetLetters(PdfStructureElement)"/>,
///         <see cref="GetText(PdfStructureElement)"/>) and the reverse lookups use only owning references, so content
///         referenced twice is counted once. Content lists are shared, never copied per reference.
///     </para>
///     <para>
///         <b>Limitations.</b> Marked content inside annotation appearance streams is not extracted from the page, so
///         references to it find no content (<see cref="EmptyReferences"/>). References whose page is not known
///         cannot be linked forward; the reverse lookups still try the parent tree.
///     </para>
///     <para>
///         An immutable snapshot (texts are computed on demand and cached). Not thread-safe, like the document.
///     </para>
/// </remarks>
public sealed class PdfStructureContent
{
    /// <summary>
    ///     The group of each marked-content key, letters and images in content order.
    /// </summary>
    private readonly Dictionary<ContentOwnerKey, ContentGroup> _markedGroups = [];

    /// <summary>
    ///     The group of the content without an MCID of each form XObject, by the form's identifier.
    /// </summary>
    private readonly Dictionary<PdfObjectId, ContentGroup> _formGroups = [];

    /// <summary>
    ///     The group owned by each owning reference.
    /// </summary>
    private readonly Dictionary<PdfStructureNode, ContentGroup> _owned = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The owning reference of each marked-content key.
    /// </summary>
    private readonly Dictionary<ContentOwnerKey, PdfStructureNode> _keyOwners = [];

    /// <summary>
    ///     The owning object reference of each form or image XObject, by identifier.
    /// </summary>
    private readonly Dictionary<PdfObjectId, PdfObjectReference> _objectOwners = [];

    /// <summary>
    ///     The owning object reference of each annotation.
    /// </summary>
    private readonly Dictionary<PdfAnnotation, PdfObjectReference> _annotationOwners = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The annotation each owning object reference refers to.
    /// </summary>
    private readonly Dictionary<PdfObjectReference, PdfAnnotation> _annotationOf = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The elements with content on this page: those holding an owning or duplicate reference with content, and
    ///     their ancestors.
    /// </summary>
    private readonly HashSet<PdfStructureElement> _elementsOnPage = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The classification of each marked-content sequence of the page.
    /// </summary>
    private readonly Dictionary<PdfMarkedContent, ContentOwner> _classified = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The identifier of the innermost form XObject of each content scope, or null.
    /// </summary>
    private readonly Dictionary<PdfContentScope, PdfObjectId?> _formOfScope = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The operation path of each artifact sequence seen.
    /// </summary>
    private readonly Dictionary<PdfMarkedContent, int[]> _artifactPaths = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The token that cancels the linking; polled by the grouping and matching loops while the constructor runs,
    ///     and reset afterwards so that the snapshot does not keep it.
    /// </summary>
    private readonly CancellationToken _cancellationToken;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfStructureContent"/> class and links the content.
    /// </summary>
    /// <param name="tree">The structure tree.</param>
    /// <param name="page">The page.</param>
    /// <param name="pageIndex">The page's index in the tree's document.</param>
    /// <param name="extracted">The page's text, images, and annotations, with the issues of the image pass.</param>
    /// <param name="rules">The text rules.</param>
    /// <param name="cancellationToken">The token that cancels the linking.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    private PdfStructureContent(
        PdfStructureTree tree,
        PdfPage page,
        int pageIndex,
        PageContent extracted,
        StructureTextRules rules,
        CancellationToken cancellationToken = default)
    {
        Tree = tree;
        Page = page;
        PageIndex = pageIndex;
        Text = extracted.Text;
        Images = extracted.Images;
        Annotations = extracted.Annotations;
        Rules = rules;
        References = tree.GetReferences(pageIndex);
        Issues = CombineIssues(extracted.Text.Issues, extracted.ImageIssues);
        _cancellationToken = cancellationToken;

        // Group the content by what its marked content makes of it, then match the tree's references
        var artifacts = new Dictionary<int[], (PdfMarkedContent Sequence, List<PdfLetter> Letters, List<PdfPageImage> Images)>(PathComparer.Instance);
        GroupContent(artifacts);
        var empty = MatchReferences();

        // Report what the structure misses, the artifacts in content order, and the coverage
        var (unreferencedLetters, unreferencedImages) = FindUnreferenced();
        UnreferencedLetters = unreferencedLetters;
        UnreferencedImages = unreferencedImages;
        UnreferencedAnnotations = Annotations.Where(annotation => !_annotationOwners.ContainsKey(annotation)).ToList().AsReadOnly();
        EmptyReferences = empty.AsReadOnly();
        var attachedCache = new Dictionary<PdfArray, IReadOnlyList<PdfName>>(ReferenceEqualityComparer.Instance);
        Artifacts = artifacts
            .OrderBy(pair => pair.Key, PathComparer.Instance)
            .Select(pair => new PdfArtifact(pair.Value.Sequence, pair.Value.Letters.AsReadOnly(), pair.Value.Images.AsReadOnly(), tree.Document, rules, attachedCache))
            .ToList()
            .AsReadOnly();
        var artifactLetters = Artifacts.Sum(artifact => artifact.Letters.Count);
        var artifactImages = Artifacts.Sum(artifact => artifact.Images.Count);
        var drawn = Images.Count(image => image.IsDrawn);
        Coverage = new PdfStructureCoverage(
            Text.Letters.Count,
            Text.Letters.Count - artifactLetters - UnreferencedLetters.Count,
            artifactLetters,
            UnreferencedLetters.Count,
            drawn,
            drawn - artifactImages - UnreferencedImages.Count,
            artifactImages,
            UnreferencedImages.Count,
            References.Count,
            EmptyReferences.Count);
        _cancellationToken = default;
    }

    /// <summary>
    ///     Gets the structure tree.
    /// </summary>
    public PdfStructureTree Tree { get; }

    /// <summary>
    ///     Gets the page.
    /// </summary>
    public PdfPage Page { get; }

    /// <summary>
    ///     Gets the page's extracted text.
    /// </summary>
    public PdfPageText Text { get; }

    /// <summary>
    ///     Gets the problems found while extracting the page's content: the issues of <see cref="Text"/>, plus the
    ///     limits (kind <see cref="PdfExtractionIssueKind.LimitReached"/>) that only the image pass reached, such as
    ///     the interpreter's image limit.
    /// </summary>
    /// <remarks>
    ///     The two passes run the same content, so a content defect would be found twice; only limit issues the text
    ///     pass did not already report (compared by <see cref="PdfExtractionIssue.LimitName"/>) are added. When the
    ///     content was linked from results the caller extracted (the overload taking <c>text</c> and
    ///     <c>images</c>), this is the issues of that text. Never null.
    /// </remarks>
    public IReadOnlyList<PdfExtractionIssue> Issues { get; }

    /// <summary>
    ///     Gets the page's extracted images (only drawn images are linked).
    /// </summary>
    public IReadOnlyList<PdfPageImage> Images { get; }

    /// <summary>
    ///     Gets the page's annotations.
    /// </summary>
    public IReadOnlyList<PdfAnnotation> Annotations { get; }

    /// <summary>
    ///     Gets the artifacts of the page, one per <c>/Artifact</c> sequence with content, in content order.
    /// </summary>
    public IReadOnlyList<PdfArtifact> Artifacts { get; }

    /// <summary>
    ///     Gets the letters that are neither linked to an element nor inside an artifact, in content order.
    /// </summary>
    public IReadOnlyList<PdfLetter> UnreferencedLetters { get; }

    /// <summary>
    ///     Gets the drawn images that are neither linked to an element nor inside an artifact, in content order.
    /// </summary>
    public IReadOnlyList<PdfPageImage> UnreferencedImages { get; }

    /// <summary>
    ///     Gets the annotations that no object reference of the tree names.
    /// </summary>
    public IReadOnlyList<PdfAnnotation> UnreferencedAnnotations { get; }

    /// <summary>
    ///     Gets the tree's references to this page that found no content, in tree order: marked-content references
    ///     whose sequence the page does not show (including sequences in annotation appearances) and object references
    ///     to objects the page neither has nor draws.
    /// </summary>
    public IReadOnlyList<PdfStructureNode> EmptyReferences { get; }

    /// <summary>
    ///     Gets how much of the page's content the tree accounts for.
    /// </summary>
    public PdfStructureCoverage Coverage { get; }

    /// <summary>
    ///     Gets the page's index in the tree's document.
    /// </summary>
    internal int PageIndex { get; }

    /// <summary>
    ///     Gets the text rules.
    /// </summary>
    internal StructureTextRules Rules { get; }

    /// <summary>
    ///     Gets the tree's references to this page, in tree order.
    /// </summary>
    internal IReadOnlyList<PdfStructureNode> References { get; }

    /// <summary>
    ///     Links a structure tree to a page's content, extracting the page's text and images.
    /// </summary>
    /// <remarks>
    ///     Runs the page through <see cref="PdfTextExtractor"/> and <see cref="PdfImageExtractor"/> (two interpreter
    ///     passes, each within the interpreter's limits) and reads its annotations. To reuse extraction results the
    ///     caller already has, use the other overload.
    /// </remarks>
    /// <param name="tree">The document's structure tree; must not be null.</param>
    /// <param name="page">A page of the tree's document; must not be null.</param>
    /// <param name="options">The extraction options, or null for <see cref="PdfStructureContentOptions.Default"/>.</param>
    /// <returns>The linked content.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="tree"/> or <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="page"/> is not a page of the tree's document, or the text options are invalid
    ///     (see <see cref="PdfTextExtractor"/>).
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the text options' length limit is negative.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public static PdfStructureContent Link(PdfStructureTree tree, PdfPage page, PdfStructureContentOptions? options = null) =>
        Link(tree, page, options, CancellationToken.None);

    /// <summary>
    ///     Links a structure tree to a page's content, extracting the page's text and images, honoring a
    ///     cancellation token.
    /// </summary>
    /// <remarks>
    ///     The token is passed to both extraction passes (see
    ///     <see cref="PdfTextExtractor.Extract(PdfPage, PdfTextExtractionOptions, CancellationToken)"/>), polled
    ///     before the page is touched and after each pass, and polled by every loop that groups the content and matches
    ///     the references. Cancellation throws <see cref="OperationCanceledException"/> and returns no
    ///     partial result. Everything else is as in
    ///     <see cref="Link(PdfStructureTree, PdfPage, PdfStructureContentOptions)"/>; the extraction issues of the
    ///     page are in <see cref="Issues"/>.
    /// </remarks>
    /// <param name="tree">The document's structure tree; must not be null.</param>
    /// <param name="page">A page of the tree's document; must not be null.</param>
    /// <param name="options">The extraction options, or null for <see cref="PdfStructureContentOptions.Default"/>.</param>
    /// <param name="cancellationToken">The token that cancels the linking.</param>
    /// <returns>The linked content.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="tree"/> or <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="page"/> is not a page of the tree's document, or the text options are invalid
    ///     (see <see cref="PdfTextExtractor"/>).
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the text options' length limit is negative.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfStructureContent Link(PdfStructureTree tree, PdfPage page, PdfStructureContentOptions? options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(page);
        cancellationToken.ThrowIfCancellationRequested();
        options ??= PdfStructureContentOptions.Default;
        var pageIndex = PageIndexOf(tree, page);
        cancellationToken.ThrowIfCancellationRequested();

        // The text pass, then the image pass with its own extractor, so that its issues (such as the image limit)
        // can be read
        var text = PdfTextExtractor.Extract(page, options.Text, cancellationToken);
        var imageExtractor = new PdfImageExtractor(page, options.Images);
        var imageInterpreterOptions = options.Images?.OptionalContent is { } context ? new PdfInterpreterOptions { OptionalContent = context } : null;
        new PdfContentInterpreter(imageExtractor, imageInterpreterOptions).Run(page, PdfMatrix.Identity, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return new PdfStructureContent(
            tree,
            page,
            pageIndex,
            new PageContent(text, imageExtractor.GetResult(), page.GetAnnotations(), imageExtractor.Issues),
            StructureTextRules.From(options.Text),
            cancellationToken);
    }

    /// <summary>
    ///     Links a structure tree to a page's content the caller has already extracted.
    /// </summary>
    /// <remarks>
    ///     The text rules are those of <see cref="PdfTextExtractionOptions.Default"/>. The results must come from
    ///     <paramref name="page"/>; content from another page simply finds no references.
    /// </remarks>
    /// <param name="tree">The document's structure tree; must not be null.</param>
    /// <param name="page">A page of the tree's document; must not be null.</param>
    /// <param name="text">The page's text from <see cref="PdfTextExtractor"/>; must not be null.</param>
    /// <param name="images">The page's images from <see cref="PdfImageExtractor"/>; must not be null.</param>
    /// <param name="annotations">The page's annotations from <see cref="PdfPage.GetAnnotations()"/>; must not be null.</param>
    /// <returns>The linked content.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="page"/> is not a page of the tree's document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public static PdfStructureContent Link(
        PdfStructureTree tree,
        PdfPage page,
        PdfPageText text,
        IReadOnlyList<PdfPageImage> images,
        IReadOnlyList<PdfAnnotation> annotations) =>
        LinkExtracted(tree, page, text, images, annotations, CancellationToken.None);

    /// <summary>
    ///     Links a structure tree to a page's content the caller has already extracted, honoring a cancellation token
    ///     in the grouping and matching.
    /// </summary>
    /// <remarks>
    ///     Internal so that the cancellation of the linking phases after extraction can be tested without an
    ///     extraction pass to cancel.
    /// </remarks>
    /// <param name="tree">The document's structure tree; must not be null.</param>
    /// <param name="page">A page of the tree's document; must not be null.</param>
    /// <param name="text">The page's text; must not be null.</param>
    /// <param name="images">The page's images; must not be null.</param>
    /// <param name="annotations">The page's annotations; must not be null.</param>
    /// <param name="cancellationToken">The token that cancels the linking.</param>
    /// <returns>The linked content.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="page"/> is not a page of the tree's document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    internal static PdfStructureContent LinkExtracted(
        PdfStructureTree tree,
        PdfPage page,
        PdfPageText text,
        IReadOnlyList<PdfPageImage> images,
        IReadOnlyList<PdfAnnotation> annotations,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(images);
        ArgumentNullException.ThrowIfNull(annotations);
        var pageIndex = PageIndexOf(tree, page);
        return new PdfStructureContent(tree, page, pageIndex, new PageContent(text, images, annotations, []), StructureTextRules.From(null), cancellationToken);
    }

    /// <summary>
    ///     The extracted content of a page that a link starts from.
    /// </summary>
    /// <param name="Text">The page's text.</param>
    /// <param name="Images">The page's images.</param>
    /// <param name="Annotations">The page's annotations.</param>
    /// <param name="ImageIssues">The issues of the image pass, or empty when the caller extracted the images.</param>
    private readonly record struct PageContent(
        PdfPageText Text,
        IReadOnlyList<PdfPageImage> Images,
        IReadOnlyList<PdfAnnotation> Annotations,
        IReadOnlyList<PdfExtractionIssue> ImageIssues);

    /// <summary>
    ///     Combines the issues of the text pass with the issues only the image pass reported, such as those after the text
    ///     pass stopped at a text limit.
    /// </summary>
    /// <remarks>
    ///     Internal so that the composition rule can be tested without images beyond the interpreter's limits.
    /// </remarks>
    /// <param name="textIssues">The issues of the text pass.</param>
    /// <param name="imageIssues">The issues of the image pass.</param>
    /// <returns>The text issues followed by the image-pass issues the text pass did not report.</returns>
    internal static IReadOnlyList<PdfExtractionIssue> CombineIssues(IReadOnlyList<PdfExtractionIssue> textIssues, IReadOnlyList<PdfExtractionIssue> imageIssues)
    {
        if (imageIssues.Count == 0)
        {
            return textIssues;
        }

        // The passes run the same content, so what both report appears once; but the text pass can stop early (at its
        // text limit) while the image pass runs on, so an issue only the image pass found is kept
        var combined = new List<PdfExtractionIssue>(textIssues);
        var reported = new HashSet<(PdfExtractionIssueKind, string?, object?, object?, object?, string?)>(textIssues.Select(IdentityOf));
        combined.AddRange(imageIssues.Where(issue => reported.Add(IdentityOf(issue))));

        return combined.AsReadOnly();
    }

    /// <summary>
    ///     Gets what makes two issues the same defect: a limit is identified by its name, any other issue by its kind,
    ///     message, location, font, and object.
    /// </summary>
    /// <param name="issue">The issue.</param>
    /// <returns>The identity.</returns>
    private static (PdfExtractionIssueKind, string?, object?, object?, object?, string?) IdentityOf(PdfExtractionIssue issue)
    {
        if (issue.Kind == PdfExtractionIssueKind.LimitReached)
        {
            return (issue.Kind, null, null, null, null, issue.LimitName);
        }

        // The location is a structure of a scope and an index: its path and text give the same place the same key
        var place = issue.Location is { } location ? $"{location}/{string.Join(',', location.GetPath())}" : null;
        return (issue.Kind, issue.Message, place, issue.FontResourceName, issue.ObjectId, null);
    }

    /// <summary>
    ///     Gets the letters of a marked-content reference's sequence on this page, in content order.
    /// </summary>
    /// <param name="reference">The reference; must not be null.</param>
    /// <returns>The letters (a shared list); empty when the reference is on another page or found no content.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reference"/> is null.</exception>
    public IReadOnlyList<PdfLetter> GetLetters(PdfMarkedContentReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return GroupOf(reference)?.Letters ?? [];
    }

    /// <summary>
    ///     Gets the letters of a form XObject that an object reference names (its content without MCIDs).
    /// </summary>
    /// <param name="reference">The reference; must not be null.</param>
    /// <returns>The letters; empty unless the reference owns a form drawn on this page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reference"/> is null.</exception>
    public IReadOnlyList<PdfLetter> GetLetters(PdfObjectReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return _owned.TryGetValue(reference, out var group) ? group.Letters : [];
    }

    /// <summary>
    ///     Gets the letters of an element and its descendants on this page, in logical order.
    /// </summary>
    /// <remarks>
    ///     The letters of each owning reference of the subtree, in tree order; within a reference, in content order.
    ///     Costs the size of the subtree and the letters returned.
    /// </remarks>
    /// <param name="element">The element; must not be null.</param>
    /// <returns>A new list of the letters; empty when the element has no content on this page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="element"/> is null.</exception>
    public IReadOnlyList<PdfLetter> GetLetters(PdfStructureElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        var letters = new List<PdfLetter>();
        foreach (var group in OwnedGroups(element))
        {
            letters.AddRange(group.Letters);
        }

        return letters;
    }

    /// <summary>
    ///     Gets the drawn images of a marked-content reference's sequence on this page, in content order.
    /// </summary>
    /// <param name="reference">The reference; must not be null.</param>
    /// <returns>The images (a shared list); empty when the reference is on another page or found no content.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reference"/> is null.</exception>
    public IReadOnlyList<PdfPageImage> GetImages(PdfMarkedContentReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return GroupOf(reference)?.Images ?? [];
    }

    /// <summary>
    ///     Gets the drawn images an object reference names: the draws of an image XObject, or the images of a form
    ///     XObject's content without MCIDs.
    /// </summary>
    /// <param name="reference">The reference; must not be null.</param>
    /// <returns>The images; empty unless the reference owns an image or form drawn on this page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reference"/> is null.</exception>
    public IReadOnlyList<PdfPageImage> GetImages(PdfObjectReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return _owned.TryGetValue(reference, out var group) ? group.Images : [];
    }

    /// <summary>
    ///     Gets the drawn images of an element and its descendants on this page, in logical order.
    /// </summary>
    /// <param name="element">The element; must not be null.</param>
    /// <returns>A new list of the images; empty when the element has none on this page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="element"/> is null.</exception>
    public IReadOnlyList<PdfPageImage> GetImages(PdfStructureElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        var images = new List<PdfPageImage>();
        foreach (var group in OwnedGroups(element))
        {
            images.AddRange(group.Images);
        }

        return images;
    }

    /// <summary>
    ///     Gets the annotation an object reference names.
    /// </summary>
    /// <param name="reference">The reference; must not be null.</param>
    /// <returns>The annotation of this page, or null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reference"/> is null.</exception>
    public PdfAnnotation? GetAnnotation(PdfObjectReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return _annotationOf.GetValueOrDefault(reference);
    }

    /// <summary>
    ///     Gets the annotations an element and its descendants name on this page, in logical order.
    /// </summary>
    /// <param name="element">The element; must not be null.</param>
    /// <returns>A new list of the annotations.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="element"/> is null.</exception>
    public IReadOnlyList<PdfAnnotation> GetAnnotations(PdfStructureElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return WalkOnPage(element, stopAtActualText: false)
            .OfType<PdfObjectReference>()
            .Select(reference => _annotationOf.GetValueOrDefault(reference))
            .OfType<PdfAnnotation>()
            .ToList();
    }

    /// <summary>
    ///     Gets the text of an element on this page.
    /// </summary>
    /// <remarks>
    ///     <para>The text follows these rules:</para>
    ///     <list type="number">
    ///         <item>An element with <c>/ActualText</c> gives that text in place of its whole subtree.</item>
    ///         <item>
    ///             Otherwise the text is the text of its kids in logical order: child elements' text and each owning
    ///             reference's letters, with the unmapped-character text for letters without text and each
    ///             marked-content replacement-text span written once, at its first letter (as the text options say).
    ///         </item>
    ///         <item><c>/Alt</c> and <c>/E</c> are never substituted.</item>
    ///         <item>No spaces or line breaks are inserted between elements, and nothing is reordered.</item>
    ///         <item>Artifacts never contribute.</item>
    ///     </list>
    ///     <para>
    ///         The text is cut at the text options' <see cref="PdfTextExtractionOptions.MaxTextLength"/>; use
    ///         <see cref="GetText(PdfStructureElement, out bool)"/> to know whether it was.
    ///     </para>
    /// </remarks>
    /// <param name="element">The element; must not be null.</param>
    /// <returns>The text; empty when the element has no content on this page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="element"/> is null.</exception>
    public string GetText(PdfStructureElement element) => GetText(element, out _);

    /// <summary>
    ///     Gets the text of an element on this page, telling whether the length limit cut it.
    /// </summary>
    /// <param name="element">The element; must not be null.</param>
    /// <param name="isTruncated">Set when the text was cut at the length limit.</param>
    /// <returns>The text (see <see cref="GetText(PdfStructureElement)"/>).</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="element"/> is null.</exception>
    public string GetText(PdfStructureElement element, out bool isTruncated)
    {
        ArgumentNullException.ThrowIfNull(element);
        var text = new StructureTextBuilder(Rules.MaxTextLength);
        foreach (var node in WalkOnPage(element, stopAtActualText: true))
        {
            if (text.IsFull)
            {
                break;
            }

            if (node is PdfStructureElement { ActualText: { } actualText })
            {
                text.Append(actualText);
            }
            else if (_owned.TryGetValue(node, out var group))
            {
                text.AppendLetters(group.Letters, PageIndex, Rules);
            }
        }

        isTruncated = text.IsTruncated;
        return text.ToString();
    }

    /// <summary>
    ///     Finds the element a letter of this page belongs to.
    /// </summary>
    /// <remarks>
    ///     Through the owning reference of its marked content first (or of the form it is in), then through the
    ///     parent tree; an artifact belongs to no element.
    /// </remarks>
    /// <param name="letter">The letter; must not be null.</param>
    /// <returns>The element, or null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="letter"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfStructureElement? FindElement(PdfLetter letter)
    {
        ArgumentNullException.ThrowIfNull(letter);
        return FindElement(Classify(letter.MarkedContent), null, letter.Location.Scope);
    }

    /// <summary>
    ///     Finds the element a drawn image of this page belongs to.
    /// </summary>
    /// <remarks>
    ///     Through the owning reference of its marked content first, then an object reference to the image XObject or
    ///     the form it is in, then the parent tree; an artifact belongs to no element.
    /// </remarks>
    /// <param name="image">The image; must not be null.</param>
    /// <returns>The element, or null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfStructureElement? FindElement(PdfPageImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        return FindElement(Classify(image.MarkedContent), image.ObjectId, image.Location?.Scope);
    }

    /// <summary>
    ///     Finds the element an annotation of this page belongs to.
    /// </summary>
    /// <remarks>
    ///     Through the object reference that names it first, then through its <c>/StructParent</c> in the parent tree.
    /// </remarks>
    /// <param name="annotation">The annotation; must not be null.</param>
    /// <returns>The element, or null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="annotation"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfStructureElement? FindElement(PdfAnnotation annotation)
    {
        ArgumentNullException.ThrowIfNull(annotation);
        return _annotationOwners.TryGetValue(annotation, out var owner) ? owner.Parent : Tree.FindElement(annotation);
    }

    /// <summary>
    ///     Gets the content a reference owns.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <returns>The group, or null when the reference does not own content on this page.</returns>
    internal ContentGroup? GetOwnedGroup(PdfStructureNode reference) => _owned.GetValueOrDefault(reference);

    /// <summary>
    ///     Determines whether an element has content on this page, itself or below.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns><see langword="true"/> when it has.</returns>
    internal bool HasContent(PdfStructureElement element) => _elementsOnPage.Contains(element);

    /// <summary>
    ///     Gets the index of a page in the tree's document.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <param name="page">The page.</param>
    /// <returns>The index.</returns>
    /// <exception cref="ArgumentException">Thrown when the page is not a page of the tree's document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static int PageIndexOf(PdfStructureTree tree, PdfPage page)
    {
        if (!ReferenceEquals(page.Document, tree.Document) || tree.Document.FindPageIndex(page.Dictionary) is not { } index)
        {
            throw new ArgumentException("The page is not a page of the structure tree's document.", nameof(page));
        }

        return index;
    }

    /// <summary>
    ///     Groups the page's letters and drawn images by what their marked content makes of them: a marked-content key,
    ///     an artifact, or, for content without an MCID, the form XObject it is in.
    /// </summary>
    /// <param name="artifacts">The artifacts being collected.</param>
    private void GroupContent(Dictionary<int[], (PdfMarkedContent Sequence, List<PdfLetter> Letters, List<PdfPageImage> Images)> artifacts)
    {
        foreach (var letter in Text.Letters)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var owner = Classify(letter.MarkedContent);
            if (owner.Artifact is { } artifact)
            {
                ArtifactOf(artifacts, artifact).Letters.Add(letter);
            }
            else if (owner.Key is { } key)
            {
                GetOrAddGroup(_markedGroups, key).Letters.Add(letter);
            }
            else if (FormOf(letter.Location.Scope) is { } form)
            {
                GetOrAddGroup(_formGroups, form).Letters.Add(letter);
            }
        }

        foreach (var image in Images.Where(image => image.IsDrawn))
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var owner = Classify(image.MarkedContent);
            if (owner.Artifact is { } artifact)
            {
                ArtifactOf(artifacts, artifact).Images.Add(image);
            }
            else if (owner.Key is { } key)
            {
                GetOrAddGroup(_markedGroups, key).Images.Add(image);
            }
            else if (FormOf(image.Location?.Scope) is { } form)
            {
                GetOrAddGroup(_formGroups, form).Images.Add(image);
            }
        }
    }

    /// <summary>
    ///     Matches the tree's references to this page with the grouped content and the annotations: marked-content
    ///     references first, then object references, each in tree order, the first reference to content owning it.
    /// </summary>
    /// <returns>The references that found no content, in tree order.</returns>
    private List<PdfStructureNode> MatchReferences()
    {
        var found = new HashSet<PdfStructureNode>(ReferenceEqualityComparer.Instance);

        // Marked-content references own the groups of their keys
        MatchMarkedContentReferences(found);

        // Object references own annotations, then image XObjects not already owned through marked content, then forms
        MatchObjectReferences(found);

        // The elements with content here, each marked once with its ancestors
        foreach (var parent in found.Select(reference => reference.Parent))
        {
            for (var element = parent; element is not null && _elementsOnPage.Add(element); element = element.Parent)
            {
                // Marked by the loop condition
            }
        }

        return References.Where(reference => !found.Contains(reference)).ToList();
    }

    /// <summary>
    ///     Matches the marked-content references with the content groups of their keys; the first reference to a key
    ///     owns its group.
    /// </summary>
    /// <param name="found">Receives the references that found content.</param>
    private void MatchMarkedContentReferences(HashSet<PdfStructureNode> found)
    {
        foreach (var reference in References.OfType<PdfMarkedContentReference>())
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var key = KeyOf(reference);
            if (!_markedGroups.TryGetValue(key, out var group))
            {
                continue;
            }

            found.Add(reference);
            if (_keyOwners.TryAdd(key, reference))
            {
                _owned[reference] = group;
            }
        }
    }

    /// <summary>
    ///     Matches the object references with annotations first, then with image XObjects not already owned through
    ///     marked content, then with forms; the first reference to an object owns it.
    /// </summary>
    /// <param name="found">Receives the references that found content.</param>
    private void MatchObjectReferences(HashSet<PdfStructureNode> found)
    {
        var annotationsById = new Dictionary<PdfObjectId, PdfAnnotation>();
        var annotationsByDictionary = new Dictionary<PdfDictionary, PdfAnnotation>(ReferenceEqualityComparer.Instance);
        foreach (var annotation in Annotations)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (annotation.ObjectId is { } id)
            {
                annotationsById.TryAdd(id, annotation);
            }

            annotationsByDictionary.TryAdd(annotation.Dictionary, annotation);
        }

        Dictionary<PdfObjectId, ContentGroup>? imageGroups = null;
        foreach (var reference in References.OfType<PdfObjectReference>())
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (TryMatchAnnotation(reference, annotationsById, annotationsByDictionary, found))
            {
                continue;
            }

            if (reference.ObjectId is not { } objectId)
            {
                continue;
            }

            imageGroups ??= GroupImagesById();
            var group = imageGroups.GetValueOrDefault(objectId) ?? _formGroups.GetValueOrDefault(objectId);
            if (group is null)
            {
                continue;
            }

            found.Add(reference);
            if (_objectOwners.TryAdd(objectId, reference))
            {
                _owned[reference] = group;
            }
        }
    }

    /// <summary>
    ///     Matches an object reference with an annotation of the page, by identifier or by dictionary.
    /// </summary>
    /// <param name="reference">The object reference.</param>
    /// <param name="annotationsById">The annotations by object identifier.</param>
    /// <param name="annotationsByDictionary">The annotations by dictionary.</param>
    /// <param name="found">Receives the reference when it names an annotation.</param>
    /// <returns><see langword="true"/> when the reference names an annotation of the page.</returns>
    private bool TryMatchAnnotation(
        PdfObjectReference reference,
        Dictionary<PdfObjectId, PdfAnnotation> annotationsById,
        Dictionary<PdfDictionary, PdfAnnotation> annotationsByDictionary,
        HashSet<PdfStructureNode> found)
    {
        if ((reference.ObjectId is { } id && annotationsById.TryGetValue(id, out var annotation)) ||
            (reference.Object is PdfDictionary dictionary && annotationsByDictionary.TryGetValue(dictionary, out annotation)))
        {
            found.Add(reference);
            if (_annotationOwners.TryAdd(annotation, reference))
            {
                _annotationOf[reference] = annotation;
            }

            return true;
        }

        return false;
    }

    /// <summary>
    ///     Groups the drawn image XObjects that are not artifacts and not owned through marked content by identifier.
    /// </summary>
    /// <returns>The groups.</returns>
    private Dictionary<PdfObjectId, ContentGroup> GroupImagesById()
    {
        var groups = new Dictionary<PdfObjectId, ContentGroup>();
        foreach (var image in Images)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (image is { IsDrawn: true, ObjectId: { } id })
            {
                var owner = Classify(image.MarkedContent);
                if (owner.Artifact is null && (owner.Key is not { } key || !_keyOwners.ContainsKey(key)))
                {
                    GetOrAddGroup(groups, id).Images.Add(image);
                }
            }
        }

        return groups;
    }

    /// <summary>
    ///     Finds the letters and drawn images that are neither linked nor artifacts.
    /// </summary>
    /// <returns>The unreferenced letters and images, in content order.</returns>
    private (IReadOnlyList<PdfLetter> Letters, IReadOnlyList<PdfPageImage> Images) FindUnreferenced()
    {
        var letters = new List<PdfLetter>();
        foreach (var letter in Text.Letters)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (!IsLinked(Classify(letter.MarkedContent), null, letter.Location.Scope))
            {
                letters.Add(letter);
            }
        }

        var images = new List<PdfPageImage>();
        foreach (var image in Images)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (image.IsDrawn && !IsLinked(Classify(image.MarkedContent), image.ObjectId, image.Location?.Scope))
            {
                images.Add(image);
            }
        }

        return (letters.AsReadOnly(), images.AsReadOnly());
    }

    /// <summary>
    ///     Determines whether classified content is an artifact or linked to a reference.
    /// </summary>
    /// <param name="owner">The classification.</param>
    /// <param name="imageId">The image XObject's identifier, for images.</param>
    /// <param name="scope">The content scope it is in.</param>
    /// <returns><see langword="true"/> for artifacts and linked content.</returns>
    private bool IsLinked(ContentOwner owner, PdfObjectId? imageId, PdfContentScope? scope) =>
        owner.Artifact is not null || OwnerOf(owner, imageId, scope) is not null;

    /// <summary>
    ///     Finds the owning reference of classified content.
    /// </summary>
    /// <param name="owner">The classification.</param>
    /// <param name="imageId">The image XObject's identifier, for images.</param>
    /// <param name="scope">The content scope it is in.</param>
    /// <returns>The owning reference, or null.</returns>
    private PdfStructureNode? OwnerOf(ContentOwner owner, PdfObjectId? imageId, PdfContentScope? scope)
    {
        if (owner.Artifact is not null)
        {
            return null;
        }

        if (owner.Key is { } key)
        {
            if (_keyOwners.TryGetValue(key, out var keyOwner))
            {
                return keyOwner;
            }

            return imageId is { } keyedImage ? _objectOwners.GetValueOrDefault(keyedImage) : null;
        }

        if (imageId is { } id && _objectOwners.TryGetValue(id, out var imageOwner))
        {
            return imageOwner;
        }

        return FormOf(scope) is { } form ? _objectOwners.GetValueOrDefault(form) : null;
    }

    /// <summary>
    ///     Finds the element of classified content: through its owning reference, else the parent tree.
    /// </summary>
    /// <param name="owner">The classification.</param>
    /// <param name="imageId">The image XObject's identifier, for images.</param>
    /// <param name="scope">The content scope it is in.</param>
    /// <returns>The element, or null.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfStructureElement? FindElement(ContentOwner owner, PdfObjectId? imageId, PdfContentScope? scope) =>
        owner.Artifact is not null ? null : OwnerOf(owner, imageId, scope)?.Parent ?? Tree.FindElement(owner);

    /// <summary>
    ///     Walks an element's subtree in logical order, visiting only the elements with content on this page and their
    ///     references to this page.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="stopAtActualText">Whether an element with replacement text is visited without its subtree.</param>
    /// <returns>The nodes, each element before its kids.</returns>
    private IEnumerable<PdfStructureNode> WalkOnPage(PdfStructureElement element, bool stopAtActualText)
    {
        if (!_elementsOnPage.Contains(element))
        {
            yield break;
        }

        var stack = new Stack<PdfStructureNode>();
        stack.Push(element);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            yield return node;
            if (node is not PdfStructureElement current || (stopAtActualText && current.ActualText is not null))
            {
                continue;
            }

            for (var index = current.Kids.Count - 1; index >= 0; index--)
            {
                var kid = current.Kids[index];
                if (kid is PdfStructureElement child ? _elementsOnPage.Contains(child) : kid.PageIndex == PageIndex)
                {
                    stack.Push(kid);
                }
            }
        }
    }

    /// <summary>
    ///     Enumerates the groups the owning references of an element's subtree own, in logical order.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The groups.</returns>
    private IEnumerable<ContentGroup> OwnedGroups(PdfStructureElement element) =>
        WalkOnPage(element, stopAtActualText: false)
            .Select(node => _owned.GetValueOrDefault(node))
            .OfType<ContentGroup>();

    /// <summary>
    ///     Gets the group of a marked-content reference's key on this page.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <returns>The group, or null when the reference is on another page or its sequence is not on this page.</returns>
    private ContentGroup? GroupOf(PdfMarkedContentReference reference) =>
        reference.PageIndex == PageIndex ? _markedGroups.GetValueOrDefault(KeyOf(reference)) : null;

    /// <summary>
    ///     Classifies marked content, memoizing every sequence on the way so each is classified once.
    /// </summary>
    /// <param name="node">The innermost open sequence, or null.</param>
    /// <returns>The classification.</returns>
    private ContentOwner Classify(PdfMarkedContent? node)
    {
        // Content of one sequence is classified once; most calls end here
        if (node is null)
        {
            return default;
        }

        if (_classified.TryGetValue(node, out var known))
        {
            return known;
        }

        var path = new List<PdfMarkedContent>();
        var result = default(ContentOwner);
        for (var current = node; current is not null; current = current.Parent)
        {
            if (_classified.TryGetValue(current, out result))
            {
                break;
            }

            path.Add(current);
            if (ContentOwnerKey.Decide(current) is { } decided)
            {
                result = decided;
                break;
            }
        }

        foreach (var visited in path)
        {
            _classified[visited] = result;
        }

        return result;
    }

    /// <summary>
    ///     Gets the identifier of the innermost form XObject of a content scope, memoizing every scope on the way.
    /// </summary>
    /// <param name="scope">The scope, or null.</param>
    /// <returns>The form's identifier, or null when the scope is not inside a form with one.</returns>
    private PdfObjectId? FormOf(PdfContentScope? scope)
    {
        // Content of one scope is looked up once; most calls end here
        if (scope is null)
        {
            return null;
        }

        if (_formOfScope.TryGetValue(scope, out var known))
        {
            return known;
        }

        var path = new List<PdfContentScope>();
        PdfObjectId? result = null;
        for (var current = scope; current is not null; current = current.Parent)
        {
            if (_formOfScope.TryGetValue(current, out result))
            {
                break;
            }

            path.Add(current);
            if (current.Kind == PdfContentScopeKind.Form && current.ObjectId is { } id)
            {
                result = id;
                break;
            }
        }

        foreach (var visited in path)
        {
            _formOfScope[visited] = result;
        }

        return result;
    }

    /// <summary>
    ///     Gets the key of a marked-content reference.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <returns>The MCID with the form stream's identifier (or the stream when it has none), or alone for page content.</returns>
    private static ContentOwnerKey KeyOf(PdfMarkedContentReference reference)
    {
        // Page content: the MCID alone
        if (reference.Stream is not { } stream)
        {
            return new ContentOwnerKey(null, null, reference.Mcid);
        }

        // Form content: the form's identifier, or the stream itself when it has none
        return reference.StreamId is { } id
            ? new ContentOwnerKey(id, null, reference.Mcid)
            : new ContentOwnerKey(null, stream, reference.Mcid);
    }

    /// <summary>
    ///     Gets or adds the group of a key.
    /// </summary>
    /// <typeparam name="TKey">The key type.</typeparam>
    /// <param name="groups">The groups.</param>
    /// <param name="key">The key.</param>
    /// <returns>The group.</returns>
    private ContentGroup GetOrAddGroup<TKey>(Dictionary<TKey, ContentGroup> groups, TKey key)
        where TKey : notnull
    {
        if (!groups.TryGetValue(key, out var group))
        {
            group = new ContentGroup(PageIndex, Rules);
            groups[key] = group;
        }

        return group;
    }

    /// <summary>
    ///     Gets or adds the lists of an artifact sequence.
    /// </summary>
    /// <remarks>
    ///     Sequences are identified by where they begin (the path of their operation through the forms drawn), because
    ///     the text and image extractions run the page separately and so report different sequence objects for the
    ///     same sequence; the first object seen represents it.
    /// </remarks>
    /// <param name="artifacts">The artifacts, by the path of their sequence.</param>
    /// <param name="sequence">The sequence.</param>
    /// <returns>The lists.</returns>
    private (PdfMarkedContent Sequence, List<PdfLetter> Letters, List<PdfPageImage> Images) ArtifactOf(
        Dictionary<int[], (PdfMarkedContent Sequence, List<PdfLetter> Letters, List<PdfPageImage> Images)> artifacts,
        PdfMarkedContent sequence)
    {
        if (!_artifactPaths.TryGetValue(sequence, out var path))
        {
            path = sequence.Location.GetPath();
            _artifactPaths[sequence] = path;
        }

        if (!artifacts.TryGetValue(path, out var lists))
        {
            lists = (sequence, [], []);
            artifacts[path] = lists;
        }

        return lists;
    }

    /// <summary>
    ///     Orders operation paths lexicographically, a path before its extensions, which is content order; and
    ///     compares them by value.
    /// </summary>
    private sealed class PathComparer : IComparer<int[]>, IEqualityComparer<int[]>
    {
        /// <summary>
        ///     Gets the shared instance.
        /// </summary>
        public static PathComparer Instance { get; } = new();

        /// <inheritdoc />
        public int Compare(int[]? x, int[]? y)
        {
            if (x is null || y is null)
            {
                // A missing path sorts first
                var left = x is null ? 0 : 1;
                var right = y is null ? 0 : 1;
                return left - right;
            }

            for (var index = 0; index < x.Length && index < y.Length; index++)
            {
                if (x[index] != y[index])
                {
                    return x[index].CompareTo(y[index]);
                }
            }

            return x.Length.CompareTo(y.Length);
        }

        /// <inheritdoc />
        public bool Equals(int[]? x, int[]? y) => Compare(x, y) == 0;

        /// <inheritdoc />
        public int GetHashCode(int[] obj)
        {
            var hash = new HashCode();
            foreach (var value in obj)
            {
                hash.Add(value);
            }

            return hash.ToHashCode();
        }
    }
}

/// <summary>
///     The content one reference can own: the letters and drawn images of a marked-content key, of a form XObject's
///     content without MCIDs, or of an image XObject's draws, in content order, with its text computed once.
/// </summary>
/// <remarks>
///     Part of the <see cref="PdfStructureContent"/> unit. The lists are shared by every reference to the same
///     content, so a fan-out of references costs no copies. Filled while linking, read-only afterwards.
/// </remarks>
/// <param name="pageIndex">The page index.</param>
/// <param name="rules">The text rules.</param>
internal sealed class ContentGroup(int pageIndex, StructureTextRules rules)
{
    /// <summary>
    ///     The text, computed on first use.
    /// </summary>
    private string? _text;

    /// <summary>
    ///     Gets the page index.
    /// </summary>
    public int PageIndex { get; } = pageIndex;

    /// <summary>
    ///     Gets the letters.
    /// </summary>
    public List<PdfLetter> Letters { get; } = [];

    /// <summary>
    ///     Gets the drawn images.
    /// </summary>
    public List<PdfPageImage> Images { get; } = [];

    /// <summary>
    ///     Gets the letters' text, with each replacement-text span written once, cut at the length limit.
    /// </summary>
    /// <returns>The text.</returns>
    public string GetText()
    {
        if (_text is null)
        {
            var text = new StructureTextBuilder(rules.MaxTextLength);
            text.AppendLetters(Letters, PageIndex, rules);
            _text = text.ToString();
        }

        return _text;
    }
}

/// <summary>
///     The rules for the text of linked content, taken from the text extraction options.
/// </summary>
/// <remarks>
///     Part of the <see cref="PdfStructureContent"/> unit. An immutable value.
/// </remarks>
/// <param name="UnmappedCharacter">The text of a letter whose text is unknown.</param>
/// <param name="ApplyActualText">Whether marked-content replacement text replaces the letters of its span.</param>
/// <param name="MaxTextLength">The largest number of UTF-16 code units of one text.</param>
internal readonly record struct StructureTextRules(string UnmappedCharacter, bool ApplyActualText, int MaxTextLength)
{
    /// <summary>
    ///     Gets the rules of text extraction options.
    /// </summary>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The rules.</returns>
    public static StructureTextRules From(PdfTextExtractionOptions? options)
    {
        options ??= PdfTextExtractionOptions.Default;
        return new StructureTextRules(options.UnmappedCharacter ?? string.Empty, options.ApplyActualText, Math.Max(0, options.MaxTextLength));
    }
}

/// <summary>
///     Builds the text of linked content within a length limit, writing each marked-content replacement-text span
///     once, at its first letter.
/// </summary>
/// <remarks>
///     Part of the <see cref="PdfStructureContent"/> unit. Spans are told apart by page and span number, so content of
///     several pages can be joined. Not thread-safe; one per text.
/// </remarks>
/// <param name="maxLength">The largest number of UTF-16 code units kept.</param>
internal sealed class StructureTextBuilder(int maxLength)
{
    /// <summary>
    ///     The text so far.
    /// </summary>
    private readonly StringBuilder _text = new();

    /// <summary>
    ///     The replacement-text spans written so far, by page and span number.
    /// </summary>
    private readonly HashSet<(int Page, int Span)> _spans = [];

    /// <summary>
    ///     Gets a value indicating whether text was cut at the limit.
    /// </summary>
    public bool IsTruncated { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether no more text can be added (the limit cut some text).
    /// </summary>
    public bool IsFull => IsTruncated;

    /// <summary>
    ///     Appends text, cutting it at the limit.
    /// </summary>
    /// <param name="value">The text.</param>
    public void Append(string value)
    {
        var room = maxLength - _text.Length;
        if (value.Length <= room)
        {
            _text.Append(value);
            return;
        }

        _text.Append(value, 0, Math.Max(0, room));
        IsTruncated = true;
    }

    /// <summary>
    ///     Appends the text of letters: each letter's text (or the unmapped-character text), or its span's replacement
    ///     text once.
    /// </summary>
    /// <param name="letters">The letters.</param>
    /// <param name="pageIndex">The page they are on.</param>
    /// <param name="rules">The rules.</param>
    public void AppendLetters(IReadOnlyList<PdfLetter> letters, int pageIndex, StructureTextRules rules)
    {
        foreach (var letter in letters)
        {
            if (IsFull)
            {
                return;
            }

            if (rules.ApplyActualText && letter is { ActualText: { } replacement, ActualTextSpan: { } span })
            {
                if (_spans.Add((pageIndex, span)))
                {
                    Append(replacement);
                }
            }
            else
            {
                Append(letter.Text ?? rules.UnmappedCharacter);
            }
        }
    }

    /// <summary>
    ///     Gets the text.
    /// </summary>
    /// <returns>The text.</returns>
    public override string ToString() => _text.ToString();
}
