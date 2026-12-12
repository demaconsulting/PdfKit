using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Structure;

/// <summary>
///     Walks a structure tree once, building its elements, marked-content references, and object references within
///     the limits of the read, and holds the caches its lookups share.
/// </summary>
/// <remarks>
///     <para>
///         The walk is depth first in kid order with an explicit stack of frames (no recursion), each frame holding an
///         element and the position of its next kid. A kid is classified as an integer marked-content identifier, a
///         marked-content reference (<c>/Type /MCR</c>, or <c>/MCID</c> without <c>/S</c>), an object reference
///         (<c>/Type /OBJR</c>, or <c>/Obj</c>), or an element (<c>/S</c>, or <c>/Type /StructElem</c>); anything else
///         is reported as <see cref="PdfStructureIssueKind.InvalidKid"/>.
///     </para>
///     <para>
///         Element dictionaries are tracked by identity: one on the current chain of ancestors is a cycle
///         (<see cref="PdfStructureIssueKind.CyclicElement"/>), and one already read elsewhere is shared
///         (<see cref="PdfStructureIssueKind.SharedElement"/>); both are skipped so the result is a tree. Every kid,
///         every own attribute object, class name, and class attribute object, and every <c>/Headers</c> identifier
///         entry (once per array object) costs one node of <see cref="PdfStructureReadOptions.MaxNodes"/>, each
///         charged before it is resolved, and elements deeper than
///         <see cref="PdfStructureReadOptions.MaxDepth"/> are skipped with their subtrees. A class first used after the
///         walk (looked up by the caller) is read on request without a charge. At most <see cref="MaxIssues"/> issues
///         are kept.
///     </para>
///     <para>
///         Inherited values (page and language) are computed when each node is built, from its parent, so every node
///         costs constant work. Text entries are decoded once per string object, so a string shared by many elements
///         is held once. Part of the <see cref="PdfStructureTree"/> unit; not thread-safe.
///     </para>
/// </remarks>
internal sealed class StructureTreeReader
{
    /// <summary>
    ///     The largest number of issues kept; later issues are dropped.
    /// </summary>
    internal const int MaxIssues = 1024;

    /// <summary>
    ///     The kids entry of the root and of elements.
    /// </summary>
    private static readonly PdfName KidsKey = new("K");

    /// <summary>
    ///     The structure type entry of an element.
    /// </summary>
    private static readonly PdfName TypeKey = new("S");

    /// <summary>
    ///     The page entry of an element or a reference.
    /// </summary>
    private static readonly PdfName PageKey = new("Pg");

    /// <summary>
    ///     The namespace entry of an element.
    /// </summary>
    private static readonly PdfName NamespaceKey = new("NS");

    /// <summary>
    ///     The marked-content identifier entry of a marked-content reference.
    /// </summary>
    private static readonly PdfName McidKey = new("MCID");

    /// <summary>
    ///     The stream entry of a marked-content reference.
    /// </summary>
    private static readonly PdfName StreamKey = new("Stm");

    /// <summary>
    ///     The stream owner entry of a marked-content reference.
    /// </summary>
    private static readonly PdfName StreamOwnerKey = new("StmOwn");

    /// <summary>
    ///     The object entry of an object reference.
    /// </summary>
    private static readonly PdfName ObjectKey = new("Obj");

    /// <summary>
    ///     The type of a marked-content reference.
    /// </summary>
    private static readonly PdfName McrType = new("MCR");

    /// <summary>
    ///     The type of an object reference.
    /// </summary>
    private static readonly PdfName ObjrType = new("OBJR");

    /// <summary>
    ///     The type of a structure element.
    /// </summary>
    private static readonly PdfName ElementType = new("StructElem");

    /// <summary>
    ///     The type given to an element without a valid structure type.
    /// </summary>
    private static readonly PdfName NonStructType = new("NonStruct");

    /// <summary>
    ///     The language entry.
    /// </summary>
    private static readonly PdfName LanguageKey = new("Lang");

    /// <summary>
    ///     The alternate description entry.
    /// </summary>
    private static readonly PdfName AltKey = new("Alt");

    /// <summary>
    ///     The replacement text entry.
    /// </summary>
    private static readonly PdfName ActualTextKey = new("ActualText");

    /// <summary>
    ///     The expansion entry.
    /// </summary>
    private static readonly PdfName ExpansionKey = new("E");

    /// <summary>
    ///     The title entry.
    /// </summary>
    private static readonly PdfName TitleKey = new("T");

    /// <summary>
    ///     The class map entry of the root.
    /// </summary>
    private static readonly PdfName ClassMapKey = new("ClassMap");

    /// <summary>
    ///     The role map entry of the root.
    /// </summary>
    private static readonly PdfName RoleMapKey = new("RoleMap");

    /// <summary>
    ///     The role map entry of a namespace.
    /// </summary>
    private static readonly PdfName NamespaceRoleMapKey = new("RoleMapNS");

    /// <summary>
    ///     The document being read.
    /// </summary>
    private readonly PdfDocument _document;

    /// <summary>
    ///     The structure tree root.
    /// </summary>
    private readonly PdfDictionary _root;

    /// <summary>
    ///     The options of the read.
    /// </summary>
    private readonly PdfStructureReadOptions _options;

    /// <summary>
    ///     The catalog's language, the last fallback of the effective language.
    /// </summary>
    private readonly string? _catalogLanguage;

    /// <summary>
    ///     The document's pages when the read started.
    /// </summary>
    private readonly IReadOnlyList<PdfPage> _pages;

    /// <summary>
    ///     The resolved class map, or null.
    /// </summary>
    private readonly PdfDictionary? _classMap;

    /// <summary>
    ///     The issues found, at most <see cref="MaxIssues"/>.
    /// </summary>
    private readonly List<PdfStructureIssue> _issues = [];

    /// <summary>
    ///     The kids of the root that are elements, in order.
    /// </summary>
    private readonly List<PdfStructureElement> _roots = [];

    /// <summary>
    ///     The element of each element dictionary read, by identity.
    /// </summary>
    private readonly Dictionary<PdfDictionary, PdfStructureElement> _elements = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The marked-content and object references of each page, by page index, in tree order.
    /// </summary>
    private readonly Dictionary<int, List<PdfStructureNode>> _referencesByPage = [];

    /// <summary>
    ///     The classes read so far, by name; null for names the class map does not define.
    /// </summary>
    private readonly Dictionary<PdfName, StructureClass?> _classes = [];

    /// <summary>
    ///     The namespaces read so far, by dictionary identity.
    /// </summary>
    private readonly Dictionary<PdfDictionary, PdfStructureNamespace> _namespaces = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The decoded text of each string object, by identity.
    /// </summary>
    private readonly Dictionary<PdfString, string> _texts = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The header identifiers read from each <c>/Headers</c> array, by identity, and whether the node budget cut
    ///     the array short.
    /// </summary>
    private readonly Dictionary<PdfArray, (IReadOnlyList<PdfString> Ids, bool Malformed, bool Cut)> _headers = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The role-map cycles already reported.
    /// </summary>
    private readonly HashSet<(PdfName, PdfStructureNamespace?)> _reportedCycles = [];

    /// <summary>
    ///     The nodes left in the budget.
    /// </summary>
    private int _budget;

    /// <summary>
    ///     Whether the walk is running, so nodes are charged to the budget.
    /// </summary>
    private bool _walking;

    /// <summary>
    ///     The number of nodes between polls of the cancellation token while a walk runs.
    /// </summary>
    internal const int CancellationCheckInterval = 256;

    /// <summary>
    ///     The cancellation token of the running walk; <see cref="CancellationToken.None"/> otherwise.
    /// </summary>
    private CancellationToken _cancellationToken;

    /// <summary>
    ///     The nodes charged since the token was last polled.
    /// </summary>
    private int _chargedSinceCancellationCheck;

    /// <summary>
    ///     Initializes a new instance of the <see cref="StructureTreeReader"/> class.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="root">The structure tree root.</param>
    /// <param name="options">The options of the read.</param>
    /// <param name="catalogLanguage">The catalog's <c>/Lang</c>, or null.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read.</exception>
    internal StructureTreeReader(PdfDocument document, PdfDictionary root, PdfStructureReadOptions options, string? catalogLanguage)
    {
        _document = document;
        _root = root;
        _options = options;
        _catalogLanguage = catalogLanguage;
        _budget = options.MaxNodes;
        _pages = document.Pages;
        _classMap = NameTreeReader.TryResolve(root.Get(ClassMapKey), document) as PdfDictionary;
        RoleMap = new StructureRoleMap(NameTreeReader.TryResolve(root.Get(RoleMapKey), document) as PdfDictionary, NamespaceOf, document);
    }

    /// <summary>
    ///     Gets the resolver of the document.
    /// </summary>
    internal IPdfObjectResolver Resolver => _document;

    /// <summary>
    ///     Gets the role map resolver shared by the read and the tree's later lookups.
    /// </summary>
    internal StructureRoleMap RoleMap { get; }

    /// <summary>
    ///     Gets the issues found.
    /// </summary>
    internal IReadOnlyList<PdfStructureIssue> Issues => _issues;

    /// <summary>
    ///     Gets the kids of the root that are elements.
    /// </summary>
    internal IReadOnlyList<PdfStructureElement> Roots => _roots;

    /// <summary>
    ///     Gets the element of each element dictionary read.
    /// </summary>
    internal IReadOnlyDictionary<PdfDictionary, PdfStructureElement> Elements => _elements;

    /// <summary>
    ///     Gets the references of each page.
    /// </summary>
    internal IReadOnlyDictionary<int, List<PdfStructureNode>> ReferencesByPage => _referencesByPage;

    /// <summary>
    ///     Gets the number of marked-content and object references read.
    /// </summary>
    internal int ContentReferenceCount { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether a limit cut the walk short.
    /// </summary>
    internal bool IsTruncated { get; private set; }

    /// <summary>
    ///     Walks the tree from the root's kids.
    /// </summary>
    /// <param name="cancellationToken">The token polled every <see cref="CancellationCheckInterval"/> nodes.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    internal void Walk(CancellationToken cancellationToken = default)
    {
        // A token that is already cancelled ends the read before any node is read
        cancellationToken.ThrowIfCancellationRequested();
        _cancellationToken = cancellationToken;
        _walking = true;
        try
        {
            WalkKids();
        }
        finally
        {
            _walking = false;
            _cancellationToken = default;
        }
    }

    /// <summary>
    ///     Walks the kids, depth first, until the tree or the budget is exhausted.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private void WalkKids()
    {
        var path = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<Frame>();
        stack.Push(new Frame(null, KidsOf(_root, null)));
        while (stack.Count > 0)
        {
            // A frame whose kids are done ends its element
            var frame = stack.Peek();
            if (frame.Next >= frame.Kids.Count)
            {
                stack.Pop();
                if (frame.Element is { } done)
                {
                    path.Remove(done.Dictionary);
                }

                continue;
            }

            // Every kid costs one node; when the budget is spent the walk ends
            var raw = frame.Kids[frame.Next++];
            if (!TryCharge())
            {
                return;
            }

            if (ReadKid(frame.Element, raw, path) is { } child)
            {
                // An element's own attributes and classes cost nodes too
                if (!StructureAttributeReader.Read(child, this))
                {
                    return;
                }

                path.Add(child.Dictionary);
                stack.Push(new Frame(child, KidsOf(child.Dictionary, child.ObjectId)));
            }
        }
    }

    /// <summary>
    ///     Charges one node to the budget while the walk runs.
    /// </summary>
    /// <returns>
    ///     <see langword="true"/> when the budget had a node left or the walk is over (a class read on request);
    ///     otherwise <see langword="false"/>, after reporting the limit (once) and marking the read truncated.
    /// </returns>
    internal bool TryCharge()
    {
        if (!_walking)
        {
            return true;
        }

        // Poll the token every CancellationCheckInterval nodes, so a huge tree can be abandoned
        if (++_chargedSinceCancellationCheck >= CancellationCheckInterval)
        {
            _chargedSinceCancellationCheck = 0;
            _cancellationToken.ThrowIfCancellationRequested();
        }

        if (_budget > 0)
        {
            _budget--;
            return true;
        }

        if (!IsTruncated)
        {
            IsTruncated = true;
            Report(PdfStructureIssueKind.NodeLimitReached, null, $"The structure tree has more than {_options.MaxNodes} nodes; the rest is not read.");
        }

        return false;
    }

    /// <summary>
    ///     Records an issue, unless <see cref="MaxIssues"/> have been recorded.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="objectId">The object concerned, or null.</param>
    /// <param name="message">The description.</param>
    internal void Report(PdfStructureIssueKind kind, PdfObjectId? objectId, string message)
    {
        if (_issues.Count < MaxIssues)
        {
            _issues.Add(new PdfStructureIssue(kind, objectId, message));
        }
    }

    /// <summary>
    ///     Resolves a value of the tree, reporting one that cannot be loaded.
    /// </summary>
    /// <param name="value">The value, or null.</param>
    /// <param name="context">The object it belongs to, for the issue when the value is not a reference.</param>
    /// <returns>The resolved value; null when absent, the null object, or not loadable.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfObject? Resolve(PdfObject? value, PdfObjectId? context)
    {
        if (value is null)
        {
            return null;
        }

        try
        {
            var resolved = _document.Resolve(value);
            return resolved is PdfNull ? null : resolved;
        }
        catch (PdfException)
        {
            // A damaged object is skipped like a missing one, and reported
            Report(PdfStructureIssueKind.UnresolvedObject, value is PdfReference reference ? reference.Id : context, "An object of the structure tree cannot be loaded; it is ignored.");
            return null;
        }
    }

    /// <summary>
    ///     Gets the decoded text of a string object, decoding each string object once.
    /// </summary>
    /// <param name="value">The string.</param>
    /// <returns>The text.</returns>
    internal string Text(PdfString value)
    {
        if (!_texts.TryGetValue(value, out var text))
        {
            text = value.ToText();
            _texts[value] = text;
        }

        return text;
    }

    /// <summary>
    ///     Gets the namespace a value refers to.
    /// </summary>
    /// <param name="value">A namespace dictionary or a reference to one; may be null.</param>
    /// <returns>The namespace (one instance per dictionary), or null when the value is not a dictionary.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfStructureNamespace? NamespaceOf(PdfObject? value)
    {
        if (NameTreeReader.TryResolve(value, _document) is not PdfDictionary dictionary)
        {
            return null;
        }

        if (!_namespaces.TryGetValue(dictionary, out var ns))
        {
            var uri = NameTreeReader.TryResolve(dictionary.Get(NamespaceKey), _document) is PdfString text ? Text(text) : null;
            ns = new PdfStructureNamespace(dictionary, uri, NameTreeReader.TryResolve(dictionary.Get(NamespaceRoleMapKey), _document) as PdfDictionary);
            _namespaces[dictionary] = ns;
        }

        return ns;
    }

    /// <summary>
    ///     Gets a class of the class map, reading it once.
    /// </summary>
    /// <param name="name">The class name.</param>
    /// <returns>The class, or null when the class map does not define it with any attribute object.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal StructureClass? GetClass(PdfName name)
    {
        if (!_classes.TryGetValue(name, out var @class))
        {
            var value = _classMap?.Get(name) is { } entry ? Resolve(entry, null) : null;
            @class = value is null ? null : StructureAttributeReader.ReadClass(name, value, this);
            _classes[name] = @class;
        }

        return @class;
    }

    /// <summary>
    ///     Reads the header cell identifiers of a <c>/Headers</c> array, once per array object.
    /// </summary>
    /// <remarks>
    ///     Every entry costs one node of the walk's budget before it is resolved (through <see cref="TryCharge"/>),
    ///     so a long array, or many distinct long arrays, cannot cost work outside
    ///     <see cref="PdfStructureReadOptions.MaxNodes"/>; an array shared by many cells is charged once, when first
    ///     read. When the budget runs out part way the identifiers read so far are kept (and cached, so a later use of
    ///     the same array gets the same cut list) and the result says so; <see cref="TryCharge"/> has then reported
    ///     <see cref="PdfStructureIssueKind.NodeLimitReached"/> and marked the read truncated.
    /// </remarks>
    /// <param name="headers">The array.</param>
    /// <returns>
    ///     The identifiers, whether some entry read was not a string, and whether the node budget ran out before the
    ///     whole array was read.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal (IReadOnlyList<PdfString> Ids, bool Malformed, bool Cut) ReadHeaders(PdfArray headers)
    {
        if (!_headers.TryGetValue(headers, out var result))
        {
            var ids = new List<PdfString>();
            var malformed = false;
            var cut = false;
            foreach (var header in headers)
            {
                // Every entry costs a node before it is resolved; when the budget is spent the rest is not read
                if (!TryCharge())
                {
                    cut = true;
                    break;
                }

                if (NameTreeReader.TryResolve(header, _document) is PdfString id)
                {
                    ids.Add(id);
                }
                else
                {
                    malformed = true;
                }
            }

            result = (ids.AsReadOnly(), malformed, cut);
            _headers[headers] = result;
        }

        return result;
    }

    /// <summary>
    ///     Reads one kid and adds it to its parent.
    /// </summary>
    /// <param name="parent">The parent element, or null for a kid of the root.</param>
    /// <param name="raw">The kid as written.</param>
    /// <param name="path">The element dictionaries on the chain from the root to the parent.</param>
    /// <returns>The kid when it is a new element whose own kids are still to be read; otherwise null.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfStructureElement? ReadKid(PdfStructureElement? parent, PdfObject raw, HashSet<PdfDictionary> path)
    {
        var id = raw is PdfReference reference ? reference.Id : (PdfObjectId?)null;
        switch (Resolve(raw, parent?.ObjectId))
        {
            case PdfInteger { Value: >= 0 and <= int.MaxValue } mcid when parent is not null:
                AddReference(parent, new PdfMarkedContentReference(parent, parent.KidList.Count, parent.Page, (int)mcid.Value, null, null, null, null));
                return null;

            case PdfDictionary dictionary when parent is not null && IsMarkedContentReference(dictionary):
                ReadMarkedContentReference(parent, dictionary, id);
                return null;

            case PdfDictionary dictionary when parent is not null && IsObjectReference(dictionary):
                ReadObjectReference(parent, dictionary, id);
                return null;

            case PdfDictionary dictionary when IsElement(dictionary):
                return ReadElement(parent, dictionary, id, path);

            default:
                Report(PdfStructureIssueKind.InvalidKid, id ?? parent?.ObjectId, $"A kid of {Describe(parent)} is not an element or a content reference; it is ignored.");
                return null;
        }
    }

    /// <summary>
    ///     Reads an element kid.
    /// </summary>
    /// <param name="parent">The parent element, or null.</param>
    /// <param name="dictionary">The element dictionary.</param>
    /// <param name="id">The identifier, when reached through a reference.</param>
    /// <param name="path">The element dictionaries on the chain from the root to the parent.</param>
    /// <returns>The new element, or null when it is skipped.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfStructureElement? ReadElement(PdfStructureElement? parent, PdfDictionary dictionary, PdfObjectId? id, HashSet<PdfDictionary> path)
    {
        // A cycle or a second parent is skipped so the result stays a tree
        if (path.Contains(dictionary))
        {
            Report(PdfStructureIssueKind.CyclicElement, id, $"An element is a kid of its own descendant {Describe(parent)}; the cycle is cut.");
            return null;
        }

        if (_elements.ContainsKey(dictionary))
        {
            Report(PdfStructureIssueKind.SharedElement, id, $"An element is also a kid of {Describe(parent)}; only its first occurrence is read.");
            return null;
        }

        // Too deep: skipped with its subtree, and the tree is truncated
        var depth = parent is null ? 1 : parent.Depth + 1;
        if (depth > _options.MaxDepth)
        {
            IsTruncated = true;
            Report(PdfStructureIssueKind.DepthExceeded, id, $"An element is nested deeper than {_options.MaxDepth} levels; it is not read.");
            return null;
        }

        // The type, or /NonStruct so the content is kept
        if (Resolve(dictionary.Get(TypeKey), id) is not PdfName type)
        {
            Report(PdfStructureIssueKind.MissingType, id, "An element has no structure type; it is read as /NonStruct.");
            type = NonStructType;
        }

        // The namespace and the standard type, a role-map cycle reported once per type
        var ns = dictionary.Get(NamespaceKey) is { } nsValue ? NamespaceOf(nsValue) : null;
        var standard = RoleMap.Resolve(type, ns, out var cycle);
        if (cycle && _reportedCycles.Add((type, ns)))
        {
            Report(PdfStructureIssueKind.RoleMapCycle, id, $"The role map of {type} is a cycle or longer than {StructureRoleMap.MaxChain} mappings; it has no standard type.");
        }

        // Own properties, with the page and language inherited from the parent
        var language = ReadText(dictionary, LanguageKey, id);
        var element = new PdfStructureElement(parent, parent?.KidList.Count ?? _roots.Count, ReadPage(dictionary, parent?.Page, id), dictionary, id, type)
        {
            StandardType = standard,
            Namespace = ns,
            Id = Resolve(dictionary.Get(PdfName.ID), id) as PdfString,
            Title = ReadText(dictionary, TitleKey, id),
            Language = language,
            EffectiveLanguage = language ?? parent?.EffectiveLanguage ?? _catalogLanguage,
            AlternateDescription = ReadText(dictionary, AltKey, id),
            ActualText = ReadText(dictionary, ActualTextKey, id),
            Expansion = ReadText(dictionary, ExpansionKey, id),
        };

        // Joined to its parent, or to the roots
        if (parent is null)
        {
            _roots.Add(element);
        }
        else
        {
            parent.KidList.Add(element);
        }

        _elements[dictionary] = element;
        return element;
    }

    /// <summary>
    ///     Reads a marked-content reference dictionary.
    /// </summary>
    /// <param name="parent">The parent element.</param>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="id">The identifier, when reached through a reference.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private void ReadMarkedContentReference(PdfStructureElement parent, PdfDictionary dictionary, PdfObjectId? id)
    {
        if (Resolve(dictionary.Get(McidKey), id) is not PdfInteger { Value: >= 0 and <= int.MaxValue } mcid)
        {
            Report(PdfStructureIssueKind.InvalidKid, id ?? parent.ObjectId, $"A marked-content reference of {Describe(parent)} has no valid MCID; it is ignored.");
            return;
        }

        // The stream, when the content is not the page's own; one that is not a stream cannot be matched
        PdfStream? stream = null;
        PdfObjectId? streamId = null;
        if (dictionary.Get(StreamKey) is { } streamValue)
        {
            streamId = streamValue is PdfReference streamReference ? streamReference.Id : null;
            if (Resolve(streamValue, id) is not PdfStream resolved)
            {
                Report(PdfStructureIssueKind.InvalidKid, id ?? parent.ObjectId, $"The /Stm of a marked-content reference of {Describe(parent)} is not a stream; it is ignored.");
                return;
            }

            stream = resolved;
        }

        var owner = dictionary.Get(StreamOwnerKey) is { } ownerValue ? Resolve(ownerValue, id) : null;
        var page = ReadPage(dictionary, parent.Page, id);
        AddReference(parent, new PdfMarkedContentReference(parent, parent.KidList.Count, page, (int)mcid.Value, dictionary, stream, streamId, owner));
    }

    /// <summary>
    ///     Reads an object reference dictionary.
    /// </summary>
    /// <param name="parent">The parent element.</param>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="id">The identifier, when reached through a reference.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private void ReadObjectReference(PdfStructureElement parent, PdfDictionary dictionary, PdfObjectId? id)
    {
        var raw = dictionary.Get(ObjectKey);
        var value = Resolve(raw, id);
        if (value is null)
        {
            Report(PdfStructureIssueKind.InvalidKid, id ?? parent.ObjectId, $"An object reference of {Describe(parent)} has no object; it is ignored.");
            return;
        }

        var objectId = raw is PdfReference reference ? reference.Id : (PdfObjectId?)null;
        AddReference(parent, new PdfObjectReference(parent, parent.KidList.Count, ReadPage(dictionary, parent.Page, id), dictionary, objectId, value));
    }

    /// <summary>
    ///     Adds a content reference to its parent and to its page's references.
    /// </summary>
    /// <param name="parent">The parent element.</param>
    /// <param name="node">The reference.</param>
    private void AddReference(PdfStructureElement parent, PdfStructureNode node)
    {
        parent.KidList.Add(node);
        ContentReferenceCount++;
        if (node.PageIndex < 0)
        {
            Report(PdfStructureIssueKind.MissingPage, parent.ObjectId, $"A content reference of {Describe(parent)} has no page; it cannot be linked to content.");
            return;
        }

        if (!_referencesByPage.TryGetValue(node.PageIndex, out var references))
        {
            references = [];
            _referencesByPage[node.PageIndex] = references;
        }

        references.Add(node);
    }

    /// <summary>
    ///     Reads the page of an element or reference: its own <c>/Pg</c>, else the inherited page.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="inherited">The parent's page.</param>
    /// <param name="id">The dictionary's identifier, for issues.</param>
    /// <returns>The page, or null when <c>/Pg</c> is not a page of the document or nothing gives one.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read.</exception>
    private PdfPage? ReadPage(PdfDictionary dictionary, PdfPage? inherited, PdfObjectId? id)
    {
        if (dictionary.Get(PageKey) is not { } value)
        {
            return inherited;
        }

        if (Resolve(value, id) is PdfDictionary page && _document.FindPageIndex(page) is { } index && index < _pages.Count)
        {
            return _pages[index];
        }

        Report(PdfStructureIssueKind.MissingPage, id, "A /Pg entry is not a page of the document; its content cannot be linked.");
        return null;
    }

    /// <summary>
    ///     Reads a text string entry.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The entry.</param>
    /// <param name="id">The dictionary's identifier, for issues.</param>
    /// <returns>The text, or null when absent or not a string.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private string? ReadText(PdfDictionary dictionary, PdfName key, PdfObjectId? id) =>
        dictionary.Get(key) is { } value && Resolve(value, id) is PdfString text ? Text(text) : null;

    /// <summary>
    ///     Gets the kids of the root or an element (<c>/K</c>): the entries of an array, or a single kid.
    /// </summary>
    /// <param name="dictionary">The root or element dictionary.</param>
    /// <param name="id">Its identifier, for issues.</param>
    /// <returns>The kids as written (references unresolved, so their identifiers are kept).</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfArray KidsOf(PdfDictionary dictionary, PdfObjectId? id)
    {
        var raw = dictionary.Get(KidsKey);
        return Resolve(raw, id) switch
        {
            null => [],
            PdfArray array => array,
            _ => [raw!],
        };
    }

    /// <summary>
    ///     Determines whether a kid dictionary is a marked-content reference.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <returns><see langword="true"/> for <c>/Type /MCR</c>, or an <c>/MCID</c> without <c>/S</c>.</returns>
    private bool IsMarkedContentReference(PdfDictionary dictionary) =>
        NameTreeReader.TryResolve(dictionary.Get(PdfName.Type), _document) is PdfName type
            ? type == McrType
            : dictionary.ContainsKey(McidKey) && !dictionary.ContainsKey(TypeKey);

    /// <summary>
    ///     Determines whether a kid dictionary is an object reference.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <returns><see langword="true"/> for <c>/Type /OBJR</c>, or an <c>/Obj</c> without <c>/S</c>.</returns>
    private bool IsObjectReference(PdfDictionary dictionary) =>
        NameTreeReader.TryResolve(dictionary.Get(PdfName.Type), _document) is PdfName type
            ? type == ObjrType
            : dictionary.ContainsKey(ObjectKey) && !dictionary.ContainsKey(TypeKey);

    /// <summary>
    ///     Determines whether a kid dictionary is an element.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <returns><see langword="true"/> for a dictionary with <c>/S</c> or <c>/Type /StructElem</c>.</returns>
    private bool IsElement(PdfDictionary dictionary) =>
        dictionary.ContainsKey(TypeKey) || NameTreeReader.TryResolve(dictionary.Get(PdfName.Type), _document) is PdfName type && type == ElementType;

    /// <summary>
    ///     Describes a parent for issue messages.
    /// </summary>
    /// <param name="parent">The parent element, or null for the root.</param>
    /// <returns>The description.</returns>
    private static string Describe(PdfStructureElement? parent) => parent?.ToString() ?? "the structure tree root";

    /// <summary>
    ///     One level of the walk: an element (null for the root), its kids, and the position of the next kid.
    /// </summary>
    /// <param name="element">The element, or null for the root.</param>
    /// <param name="kids">The kids as written.</param>
    private sealed class Frame(PdfStructureElement? element, IReadOnlyList<PdfObject> kids)
    {
        /// <summary>
        ///     Gets the element, or null for the root.
        /// </summary>
        public PdfStructureElement? Element { get; } = element;

        /// <summary>
        ///     Gets the kids as written.
        /// </summary>
        public IReadOnlyList<PdfObject> Kids { get; } = kids;

        /// <summary>
        ///     Gets or sets the position of the next kid.
        /// </summary>
        public int Next { get; set; }
    }
}
