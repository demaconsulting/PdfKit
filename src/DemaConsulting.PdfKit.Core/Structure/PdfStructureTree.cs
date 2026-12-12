using System.Collections.ObjectModel;
using System.Text;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Structure;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The logical structure of a tagged PDF document (ISO 32000-2 §14.7): its mark information, the structure tree of
///     elements below the structure tree root, the role and class maps, and the lookups from content back to elements.
/// </summary>
/// <remarks>
///     <para>
///         A tagged document describes its logical content (headings, paragraphs, lists, tables, figures, links) as a
///         tree of structure elements whose leaves refer to marked-content sequences of the pages and to annotations.
///         <see cref="Read(PdfDocument, PdfStructureReadOptions)"/> reads that tree into a snapshot (its elements never change; only <see cref="Issues"/> can
///         grow, by the one issue a node limit cut of the parent tree gives when a reverse lookup first reads it):
///         <see cref="Children"/> are the root's
///         elements, each <see cref="PdfStructureElement"/> lists its kids in logical order, and
///         <see cref="EnumerateElements"/> walks them all. To get the text and images of the elements, link the tree
///         to a page's extracted content with <see cref="PdfStructureContent.Link(PdfStructureTree, PdfPage, PdfStructureContentOptions?)"/>,
///         or read the whole logical reading order with <see cref="PdfLogicalStructure.Read(PdfDocument, PdfLogicalReadingOptions)"/>.
///     </para>
///     <para>
///         <b>Reverse lookups.</b> The <c>FindElement</c> methods go from content to its element through the parent
///         tree (<c>/ParentTree</c>, read once on first use): a page's or form's <c>/StructParents</c> key and an MCID,
///         or an annotation's <c>/StructParent</c> key. <see cref="FindById(string)"/> uses the ID tree
///         (<c>/IDTree</c>).
///     </para>
///     <para>
///         <b>Damaged and hostile trees.</b> Reading never throws for a malformed tree: problems become
///         <see cref="Issues"/>. Cycles are cut, elements with several parents are read once, nesting deeper than
///         <see cref="PdfStructureReadOptions.MaxDepth"/> and nodes beyond
///         <see cref="PdfStructureReadOptions.MaxNodes"/> are left out (<see cref="IsTruncated"/>), role-map chains
///         are cut at 32 mappings, and the walk uses no recursion, so a hostile tree costs bounded time and memory.
///     </para>
///     <para>
///         <b>Usability.</b> <see cref="IsTagged"/> tells whether the document claims to be tagged;
///         <see cref="IsUsable"/> is a simple verdict on whether the tree is worth using instead of layout analysis
///         (see its documentation). Per-page coverage comes from <see cref="PdfStructureContent.Coverage"/>.
///     </para>
///     <para>
///         <b>Thread safety.</b> Not thread-safe: lookups load objects from the document and fill caches. Use it from
///         one thread at a time, like <see cref="PdfDocument"/>. The snapshot does not follow later edits of the
///         document.
///     </para>
/// </remarks>
public sealed class PdfStructureTree
{
    /// <summary>
    ///     The catalog entry of the structure tree root.
    /// </summary>
    private static readonly PdfName StructTreeRootKey = new("StructTreeRoot");

    /// <summary>
    ///     The catalog entry of the mark information.
    /// </summary>
    private static readonly PdfName MarkInfoKey = new("MarkInfo");

    /// <summary>
    ///     The catalog entry of the document language.
    /// </summary>
    private static readonly PdfName LanguageKey = new("Lang");

    /// <summary>
    ///     The root entry of the parent tree.
    /// </summary>
    private static readonly PdfName ParentTreeKey = new("ParentTree");

    /// <summary>
    ///     The root entry of the next free parent tree key.
    /// </summary>
    private static readonly PdfName ParentTreeNextKeyKey = new("ParentTreeNextKey");

    /// <summary>
    ///     The root entry of the ID tree.
    /// </summary>
    private static readonly PdfName IdTreeKey = new("IDTree");

    /// <summary>
    ///     The root entry of the role map.
    /// </summary>
    private static readonly PdfName RoleMapKey = new("RoleMap");

    /// <summary>
    ///     The root entry of the namespaces (PDF 2.0).
    /// </summary>
    private static readonly PdfName NamespacesKey = new("Namespaces");

    /// <summary>
    ///     The read of the tree, holding the elements and the caches later lookups share; null when there is no tree.
    /// </summary>
    private readonly StructureTreeReader? _reader;

    /// <summary>
    ///     The options the tree was read with.
    /// </summary>
    private readonly PdfStructureReadOptions _options;

    /// <summary>
    ///     The parent tree's pairs, read on first use.
    /// </summary>
    private IReadOnlyDictionary<long, PdfObject>? _parentTree;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfStructureTree"/> class.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="options">The options.</param>
    /// <param name="markInfo">The mark information.</param>
    /// <param name="root">The structure tree root, or null.</param>
    /// <param name="reader">The completed read, or null when there is no root.</param>
    private PdfStructureTree(PdfDocument document, PdfStructureReadOptions options, PdfMarkInfo markInfo, PdfDictionary? root, StructureTreeReader? reader)
    {
        Document = document;
        _options = options;
        _reader = reader;
        MarkInfo = markInfo;
        Dictionary = root;
        Children = reader?.Roots ?? [];
        Issues = reader?.Issues ?? [];
        ElementCount = reader?.Elements.Count ?? 0;
        ContentReferenceCount = reader?.ContentReferenceCount ?? 0;
        IsTruncated = reader?.IsTruncated ?? false;
        RoleMap = ReadRoleMap(root, document);
        Namespaces = ReadNamespaces(root, reader, document);
        ParentTreeNextKey = NameTreeReader.TryResolve(root?.Get(ParentTreeNextKeyKey), document) is PdfInteger { Value: >= 0 and <= int.MaxValue } next
            ? (int)next.Value
            : null;
    }

    /// <summary>
    ///     Gets the document the tree was read from.
    /// </summary>
    public PdfDocument Document { get; }

    /// <summary>
    ///     Gets the document's mark information (<c>/MarkInfo</c>).
    /// </summary>
    public PdfMarkInfo MarkInfo { get; }

    /// <summary>
    ///     Gets a value indicating whether the document has a structure tree (its catalog's <c>/StructTreeRoot</c> is a
    ///     dictionary).
    /// </summary>
    public bool IsPresent => Dictionary is not null;

    /// <summary>
    ///     Gets a value indicating whether the document claims to be tagged: it has a structure tree and its mark
    ///     information says <c>/Marked true</c>.
    /// </summary>
    public bool IsTagged => IsPresent && MarkInfo.Marked;

    /// <summary>
    ///     Gets the structure tree root dictionary, or null when the document has no structure tree.
    /// </summary>
    public PdfDictionary? Dictionary { get; }

    /// <summary>
    ///     Gets the elements that are kids of the structure tree root, in logical order; empty when there is no tree.
    /// </summary>
    public IReadOnlyList<PdfStructureElement> Children { get; }

    /// <summary>
    ///     Gets the role map (<c>/RoleMap</c>) as written: each producer type and the type it maps to (entries whose
    ///     value is not a name are left out). <see cref="GetStandardType"/> follows it to a standard type.
    /// </summary>
    public IReadOnlyDictionary<PdfName, PdfName> RoleMap { get; }

    /// <summary>
    ///     Gets the namespaces the root declares (<c>/Namespaces</c>, PDF 2.0), in order; empty when none.
    /// </summary>
    public IReadOnlyList<PdfStructureNamespace> Namespaces { get; }

    /// <summary>
    ///     Gets the next parent tree key the producer would use (<c>/ParentTreeNextKey</c>), or null.
    /// </summary>
    public int? ParentTreeNextKey { get; }

    /// <summary>
    ///     Gets the number of elements read.
    /// </summary>
    public int ElementCount { get; }

    /// <summary>
    ///     Gets the number of content references read: MCID kids, marked-content references, and object references.
    /// </summary>
    public int ContentReferenceCount { get; }

    /// <summary>
    ///     Gets a value indicating whether a depth or node limit cut the read short, so the tree is incomplete.
    /// </summary>
    public bool IsTruncated { get; }

    /// <summary>
    ///     Gets the defects found while reading, at most 1,024 (later ones are dropped). A node limit cut of the parent
    ///     tree is added when a reverse lookup first reads it.
    /// </summary>
    public IReadOnlyList<PdfStructureIssue> Issues { get; }

    /// <summary>
    ///     Gets a value indicating whether the tree looks worth using for the document's logical structure.
    /// </summary>
    /// <remarks>
    ///     A deliberately simple, documented heuristic: the tree is present, the mark information does not say
    ///     <c>/Suspects true</c>, it has at least one element and one content reference, and it was read completely
    ///     (not <see cref="IsTruncated"/>). <see cref="IsTagged"/> is not required, because some producers omit
    ///     <c>/MarkInfo</c>. Whether the tree covers a page's text is a separate question, answered by
    ///     <see cref="PdfStructureContent.Coverage"/> and <see cref="PdfLogicalPage.IsUsable"/>; a caller falls back to
    ///     layout analysis for the pages where it does not.
    /// </remarks>
    public bool IsUsable => IsPresent && !MarkInfo.Suspects && ElementCount > 0 && ContentReferenceCount > 0 && !IsTruncated;

    /// <summary>
    ///     Gets the options the tree was read with.
    /// </summary>
    internal PdfStructureReadOptions Options => _options;

    /// <summary>
    ///     Reads the structure tree of a document.
    /// </summary>
    /// <param name="document">The document; must not be null.</param>
    /// <param name="options">The limits of the read, or null for <see cref="PdfStructureReadOptions.Default"/>.</param>
    /// <returns>
    ///     The tree; for a document without a structure tree, an empty tree with <see cref="IsPresent"/> false (its
    ///     mark information is still read).
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <see cref="PdfStructureReadOptions.MaxDepth"/> or <see cref="PdfStructureReadOptions.MaxNodes"/>
    ///     is less than 1.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    public static PdfStructureTree Read(PdfDocument document, PdfStructureReadOptions? options = null) =>
        Read(document, options, CancellationToken.None);

    /// <summary>
    ///     Reads the structure tree of a document with the default limits, honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     Shorthand for <see cref="Read(PdfDocument, PdfStructureReadOptions, CancellationToken)"/> with null options.
    /// </remarks>
    /// <param name="document">The document; must not be null.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>The tree; for a document without a structure tree, an empty tree with <see cref="IsPresent"/> false.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfStructureTree Read(PdfDocument document, CancellationToken cancellationToken) =>
        Read(document, null, cancellationToken);

    /// <summary>
    ///     Reads the structure tree of a document, honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     A huge or hostile tree can keep the walk busy within <see cref="PdfStructureReadOptions.MaxNodes"/>; a
    ///     caller that must stay responsive passes a token. It is polled before the walk and every 256 nodes. Cancellation
    ///     throws <see cref="OperationCanceledException"/> and returns no partial tree (never an issue, never
    ///     swallowed). Everything else is as in <see cref="Read(PdfDocument, PdfStructureReadOptions)"/>.
    /// </remarks>
    /// <param name="document">The document; must not be null.</param>
    /// <param name="options">The limits of the read, or null for <see cref="PdfStructureReadOptions.Default"/>.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>
    ///     The tree; for a document without a structure tree, an empty tree with <see cref="IsPresent"/> false (its
    ///     mark information is still read).
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <see cref="PdfStructureReadOptions.MaxDepth"/> or <see cref="PdfStructureReadOptions.MaxNodes"/>
    ///     is less than 1.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfStructureTree Read(PdfDocument document, PdfStructureReadOptions? options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        options ??= PdfStructureReadOptions.Default;
        if (options.MaxDepth < 1 || options.MaxNodes < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "The structure depth and node limits must be at least 1.");
        }

        // A token that is already cancelled ends the read before the document is touched
        cancellationToken.ThrowIfCancellationRequested();

        // The catalog's mark information and language; damaged entries read as absent
        var catalog = document.Catalog;
        var markInfo = ReadMarkInfo(NameTreeReader.TryResolve(catalog.Get(MarkInfoKey), document) as PdfDictionary, document);
        var language = NameTreeReader.TryResolve(catalog.Get(LanguageKey), document) is PdfString text ? text.ToText() : null;

        // Walk the tree when there is one
        StructureTreeReader? reader = null;
        var root = NameTreeReader.TryResolve(catalog.Get(StructTreeRootKey), document) as PdfDictionary;
        if (root is not null)
        {
            reader = new StructureTreeReader(document, root, options, language);
            reader.Walk(cancellationToken);
        }

        return new PdfStructureTree(document, options, markInfo, root, reader);
    }

    /// <summary>
    ///     Enumerates every element depth first, in logical (tree) order: each element before its children.
    /// </summary>
    /// <remarks>
    ///     Uses an explicit stack, so deep trees cannot overflow the caller's stack. Lazy: elements are produced as the
    ///     caller asks.
    /// </remarks>
    /// <returns>The elements.</returns>
    public IEnumerable<PdfStructureElement> EnumerateElements()
    {
        var stack = new Stack<PdfStructureElement>();
        for (var index = Children.Count - 1; index >= 0; index--)
        {
            stack.Push(Children[index]);
        }

        while (stack.Count > 0)
        {
            var element = stack.Pop();
            yield return element;
            for (var index = element.Kids.Count - 1; index >= 0; index--)
            {
                if (element.Kids[index] is PdfStructureElement child)
                {
                    stack.Push(child);
                }
            }
        }
    }

    /// <summary>
    ///     Gets the standard structure type a type resolves to through the role maps.
    /// </summary>
    /// <remarks>
    ///     A standard type of the element's namespace resolves to itself; any other type follows <c>/RoleMap</c> (or,
    ///     for a PDF 2.0 namespace that is not standard, its <c>/RoleMapNS</c>) until a standard type is reached. A
    ///     cycle, or a chain of more than 32 mappings, gives null. Results are memoized.
    /// </remarks>
    /// <param name="type">The type, such as <c>/Heading1</c>; must not be null.</param>
    /// <param name="ns">The type's namespace, or null for the PDF 1.7 standard namespace.</param>
    /// <returns>The standard type, such as <c>/H1</c>; null when the type cannot be resolved to one.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="type"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfName? GetStandardType(PdfName type, PdfStructureNamespace? ns = null)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (_reader is not null)
        {
            return _reader.RoleMap.Resolve(type, ns, out _);
        }

        // Without a tree only the standard types resolve
        return StructureRoleMap.IsStandardType(type, ns?.IsPdf2 == true) && (ns is null || ns.IsStandard) ? type : null;
    }

    /// <summary>
    ///     Gets the attribute objects of an attribute class of the class map (<c>/ClassMap</c>).
    /// </summary>
    /// <remarks>
    ///     A class is read once and the result is kept. A class first read during the walk when the node limit
    ///     (<see cref="PdfStructureReadOptions.MaxNodes"/>) ran out stays cut short: it holds only the attribute objects
    ///     read before the limit was reached, and later calls return that cut list too. This only happens in a tree
    ///     whose <see cref="IsTruncated"/> is <see langword="true"/>; a class first used after the walk is read in full.
    /// </remarks>
    /// <param name="className">The class name; must not be null.</param>
    /// <returns>The class's attribute objects in order; empty when the class map does not define the class.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="className"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public IReadOnlyList<PdfStructureAttribute> GetClassAttributes(PdfName className)
    {
        ArgumentNullException.ThrowIfNull(className);
        return _reader?.GetClass(className)?.Attributes ?? [];
    }

    /// <summary>
    ///     Finds the element with an identifier through the ID tree (<c>/IDTree</c>).
    /// </summary>
    /// <param name="id">The identifier's bytes.</param>
    /// <returns>The element; null when the ID tree has no such identifier or its element was not read.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfStructureElement? FindById(ReadOnlySpan<byte> id)
    {
        if (Dictionary?.Get(IdTreeKey) is not { } idTree)
        {
            return null;
        }

        return ElementOf(NameTreeReader.Find(idTree, id.ToArray(), Document));
    }

    /// <summary>
    ///     Finds the element with an identifier through the ID tree (<c>/IDTree</c>).
    /// </summary>
    /// <param name="id">
    ///     The identifier; must not be null. It is converted to the bytes of a PDF text string
    ///     (<see cref="PdfString.FromText"/>), exactly as <see cref="PdfStructureBuilder"/> writes an element's
    ///     <c>/ID</c> and the ID tree's keys, so non-ASCII identifiers round-trip; for identifiers another producer
    ///     wrote as other bytes use <see cref="FindById(ReadOnlySpan{byte})"/>.
    /// </param>
    /// <returns>The element, or null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="id"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfStructureElement? FindById(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return FindById(PdfString.FromText(id).Bytes.Span);
    }

    /// <summary>
    ///     Finds the element that owns a marked-content sequence of a page's content, through the parent tree.
    /// </summary>
    /// <param name="page">The page; must not be null.</param>
    /// <param name="mcid">The marked-content identifier.</param>
    /// <returns>
    ///     The element; null when the page has no <c>/StructParents</c>, the parent tree has no array for it or no
    ///     element at <paramref name="mcid"/>, or the element was not read.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfStructureElement? FindElement(PdfPage page, int mcid)
    {
        ArgumentNullException.ThrowIfNull(page);
        return FindInParentArray(page.Dictionary, mcid);
    }

    /// <summary>
    ///     Finds the element that owns a marked-content sequence of a form XObject's content, through the parent tree.
    /// </summary>
    /// <param name="form">The form XObject stream; must not be null.</param>
    /// <param name="mcid">The marked-content identifier.</param>
    /// <returns>The element, or null (see <see cref="FindElement(PdfPage, int)"/>).</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="form"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfStructureElement? FindElement(PdfStream form, int mcid)
    {
        ArgumentNullException.ThrowIfNull(form);
        return FindInParentArray(form.Dictionary, mcid);
    }

    /// <summary>
    ///     Finds the element that owns an annotation, through its <c>/StructParent</c> key in the parent tree.
    /// </summary>
    /// <param name="annotation">The annotation; must not be null.</param>
    /// <returns>The element, or null when the annotation has no key, the parent tree has no element for it, or it was not read.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="annotation"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfStructureElement? FindElement(PdfAnnotation annotation)
    {
        ArgumentNullException.ThrowIfNull(annotation);
        return ParentTreeEntry(annotation.Dictionary, PdfName.StructParent) is PdfDictionary element ? ElementOf(element) : null;
    }

    /// <summary>
    ///     Finds the element that owns an extracted letter, through the parent tree.
    /// </summary>
    /// <remarks>
    ///     The innermost enclosing marked-content sequence that is an artifact or has an MCID decides: an artifact has
    ///     no element; an MCID is looked up in the parent tree of the page's or the form's content it belongs to. To
    ///     look up many letters of a page, use <see cref="PdfStructureContent.FindElement(PdfLetter)"/>, which also
    ///     follows the tree's own references.
    /// </remarks>
    /// <param name="letter">The letter; must not be null.</param>
    /// <returns>The element, or null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="letter"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfStructureElement? FindElement(PdfLetter letter)
    {
        ArgumentNullException.ThrowIfNull(letter);
        return FindElement(ContentOwnerKey.Classify(letter.MarkedContent));
    }

    /// <summary>
    ///     Finds the element that owns an extracted image, through the parent tree.
    /// </summary>
    /// <remarks>
    ///     As <see cref="FindElement(PdfLetter)"/>, by the image's marked content.
    /// </remarks>
    /// <param name="image">The image; must not be null.</param>
    /// <returns>The element, or null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfStructureElement? FindElement(PdfPageImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        return FindElement(ContentOwnerKey.Classify(image.MarkedContent));
    }

    /// <summary>
    ///     Gets the content references of a page, in tree order.
    /// </summary>
    /// <param name="pageIndex">The page index.</param>
    /// <returns>The marked-content and object references whose page it is.</returns>
    internal IReadOnlyList<PdfStructureNode> GetReferences(int pageIndex) =>
        _reader is not null && _reader.ReferencesByPage.TryGetValue(pageIndex, out var references) ? references : [];

    /// <summary>
    ///     Gets the element read for an element dictionary.
    /// </summary>
    /// <param name="value">The resolved element dictionary, or anything else.</param>
    /// <returns>The element, or null when the value is not an element dictionary that was read.</returns>
    internal PdfStructureElement? ElementOf(PdfObject? value) =>
        value is PdfDictionary dictionary && _reader is not null && _reader.Elements.TryGetValue(dictionary, out var element) ? element : null;

    /// <summary>
    ///     Finds the element that owns classified content, through the parent tree.
    /// </summary>
    /// <param name="owner">The classification.</param>
    /// <returns>The element, or null for artifacts, unmarked content, and keys the parent tree does not give.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfStructureElement? FindElement(ContentOwner owner)
    {
        if (owner.Key is not { } key || owner.Sequence?.Location.Scope is not { } scope)
        {
            return null;
        }

        return scope.Kind switch
        {
            PdfContentScopeKind.Page when scope.Page is { } page => FindElement(page, key.Mcid),
            PdfContentScopeKind.Form when scope.Stream is { } stream => FindElement(stream, key.Mcid),
            _ => null,
        };
    }

    /// <summary>
    ///     Finds the element at an MCID of the parent tree array of a page or form.
    /// </summary>
    /// <param name="dictionary">The page dictionary or form stream dictionary, holding <c>/StructParents</c>.</param>
    /// <param name="mcid">The MCID.</param>
    /// <returns>The element, or null.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfStructureElement? FindInParentArray(PdfDictionary dictionary, int mcid)
    {
        if (mcid < 0 || ParentTreeEntry(dictionary, PdfName.StructParents) is not PdfArray elements || mcid >= elements.Count)
        {
            return null;
        }

        return ElementOf(NameTreeReader.TryResolve(elements[mcid], Document));
    }

    /// <summary>
    ///     Gets the parent tree's value for the key a dictionary names.
    /// </summary>
    /// <param name="dictionary">The page, form, or annotation dictionary.</param>
    /// <param name="keyName">The entry holding the key: <c>/StructParents</c> or <c>/StructParent</c>.</param>
    /// <returns>The resolved value, or null.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfObject? ParentTreeEntry(PdfDictionary dictionary, PdfName keyName)
    {
        if (Dictionary is null || NameTreeReader.TryResolve(dictionary.Get(keyName), Document) is not PdfInteger key)
        {
            return null;
        }

        // The parent tree is read once, bounded like the tree, the first time a lookup needs it; a cut is reported
        if (_parentTree is null)
        {
            _parentTree = NumberTreeReader.ReadAll(Dictionary.Get(ParentTreeKey), Document, _options.MaxNodes, out var truncated);
            if (truncated)
            {
                _reader?.Report(
                    PdfStructureIssueKind.NodeLimitReached,
                    null,
                    $"The parent tree has more than {_options.MaxNodes} entries (kid entries and pairs); the rest is not read, so reverse lookups beyond it find nothing.");
            }
        }

        return _parentTree.TryGetValue(key.Value, out var value) ? NameTreeReader.TryResolve(value, Document) : null;
    }

    /// <summary>
    ///     Reads the mark information dictionary.
    /// </summary>
    /// <param name="markInfo">The resolved dictionary, or null.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The flags; all false when the dictionary is absent.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static PdfMarkInfo ReadMarkInfo(PdfDictionary? markInfo, IPdfObjectResolver resolver)
    {
        if (markInfo is null)
        {
            return default;
        }

        bool Flag(string key) => NameTreeReader.TryResolve(markInfo.Get(key), resolver) is PdfBoolean { Value: true };
        return new PdfMarkInfo(true, Flag("Marked"), Flag("Suspects"), Flag("UserProperties"));
    }

    /// <summary>
    ///     Reads the role map's name entries.
    /// </summary>
    /// <param name="root">The structure tree root, or null.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The mappings.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static ReadOnlyDictionary<PdfName, PdfName> ReadRoleMap(PdfDictionary? root, IPdfObjectResolver resolver)
    {
        var map = new Dictionary<PdfName, PdfName>();
        if (NameTreeReader.TryResolve(root?.Get(RoleMapKey), resolver) is PdfDictionary roleMap)
        {
            foreach (var (type, value) in roleMap)
            {
                if (NameTreeReader.TryResolve(value, resolver) is PdfName mapped)
                {
                    map[type] = mapped;
                }
            }
        }

        return map.AsReadOnly();
    }

    /// <summary>
    ///     Reads the namespaces the root declares.
    /// </summary>
    /// <param name="root">The structure tree root, or null.</param>
    /// <param name="reader">The read, which gives one namespace per dictionary, or null.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The namespaces, each once, in order.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static IReadOnlyList<PdfStructureNamespace> ReadNamespaces(PdfDictionary? root, StructureTreeReader? reader, IPdfObjectResolver resolver)
    {
        if (reader is null || NameTreeReader.TryResolve(root?.Get(NamespacesKey), resolver) is not PdfArray array)
        {
            return [];
        }

        var namespaces = new List<PdfStructureNamespace>();
        var seen = new HashSet<PdfStructureNamespace>(ReferenceEqualityComparer.Instance);
        foreach (var entry in array)
        {
            if (reader.NamespaceOf(entry) is { } ns && seen.Add(ns))
            {
                namespaces.Add(ns);
            }
        }

        return namespaces.AsReadOnly();
    }
}
