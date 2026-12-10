using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Structure;
using DemaConsulting.PdfKit.StructureWriting;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The structure part of <see cref="PageFeatureEditor"/>: the structure elements of the source's tagged content on
///     imported pages join the target's structure tree.
/// </summary>
/// <remarks>
///     The source tree is first reduced to an in-memory model of what stays (elements with content on imported pages,
///     and the elements that lead to them), so no target object is created for a pruned subtree. The model is then
///     written as new elements of the target, and the pages and annotations get their keys in the target's parent tree
///     from the bookkeeping that <see cref="PdfStructureBuilder"/> keeps for the tree.
/// </remarks>
internal sealed partial class PageFeatureEditor
{
    /// <summary>
    ///     The <c>/StructTreeRoot</c> entry of the catalog.
    /// </summary>
    private static readonly PdfName StructTreeRootKey = new("StructTreeRoot");

    /// <summary>
    ///     The <c>/K</c> (kids) entry of the root and of elements.
    /// </summary>
    private static readonly PdfName KidsKey = new("K");

    /// <summary>
    ///     The <c>/Pg</c> (page) entry of elements and references.
    /// </summary>
    private static readonly PdfName PageKey = new("Pg");

    /// <summary>
    ///     The <c>/S</c> (structure type) entry of elements.
    /// </summary>
    private static readonly PdfName TypeKey = new("S");

    /// <summary>
    ///     The <c>/C</c> (class) entry of elements.
    /// </summary>
    private static readonly PdfName ClassKey = new("C");

    /// <summary>
    ///     The <c>/RoleMap</c> entry of the root.
    /// </summary>
    private static readonly PdfName RoleMapKey = new("RoleMap");

    /// <summary>
    ///     The <c>/ClassMap</c> entry of the root.
    /// </summary>
    private static readonly PdfName ClassMapKey = new("ClassMap");

    /// <summary>
    ///     The keys of an element that are not copied: the ones this class writes, and the identifiers and references
    ///     to other elements.
    /// </summary>
    private static readonly HashSet<PdfName> ElementSkippedKeys =
        [PdfName.Type, TypeKey, KidsKey, PdfName.P, PageKey, PdfName.ID, new("Ref"), ClassKey];

    /// <summary>
    ///     A source element that stays, with its kids in order.
    /// </summary>
    /// <param name="Source">The source element.</param>
    private sealed record StructureNode(PdfDictionary Source)
    {
        /// <summary>
        ///     Gets the kids: <see cref="StructureNode"/>, <see cref="ContentKid"/>, or <see cref="ObjectKid"/> values.
        /// </summary>
        public List<object> Kids { get; } = [];
    }

    /// <summary>
    ///     A marked-content reference to an imported page.
    /// </summary>
    /// <param name="Mcid">The marked-content identifier.</param>
    /// <param name="Page">The identity of the source page.</param>
    private sealed record ContentKid(int Mcid, PdfObjectId Page);

    /// <summary>
    ///     An object reference to an annotation of an imported page.
    /// </summary>
    /// <param name="Annotation">The identity of the source annotation.</param>
    /// <param name="Page">The identity of the source page.</param>
    private sealed record ObjectKid(PdfObjectId Annotation, PdfObjectId Page);

    /// <summary>
    ///     The elements of the source that were already visited, so that an element reached twice is read once.
    /// </summary>
    private readonly HashSet<PdfDictionary> _visited = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The number of elements still allowed to be read from the source tree.
    /// </summary>
    private int _structureBudget = MaxItems;

    /// <summary>
    ///     The structure builder of the target, once the tree is opened for editing.
    /// </summary>
    private PdfStructureBuilder? _builder;

    /// <summary>
    ///     The root of the target's structure tree, once opened.
    /// </summary>
    private PdfDictionary? _targetRoot;

    /// <summary>
    ///     The element of each marked-content identifier written, by the identity of the target page.
    /// </summary>
    private readonly Dictionary<PdfObjectId, SortedDictionary<int, PdfReference>> _mcids = [];

    /// <summary>
    ///     The elements of the annotations written: the annotation copy and its element.
    /// </summary>
    private readonly List<(PdfReference Annotation, PdfReference Element)> _annotationElements = [];

    /// <summary>
    ///     The result of retyping, by source structure type.
    /// </summary>
    private readonly Dictionary<PdfName, PdfName> _retyped = [];

    /// <summary>
    ///     The names of the imported classes, by source class name.
    /// </summary>
    private readonly Dictionary<PdfName, PdfName> _classNames = [];

    /// <summary>
    ///     Adds the structure of the imported pages to the target's structure tree.
    /// </summary>
    private void ImportStructure()
    {
        if (_source.Resolve(_source.Catalog.Get(StructTreeRootKey)) is not PdfDictionary sourceRoot)
        {
            return;
        }

        // Reduce the source tree to what leads to imported content; nothing is created when nothing stays
        var tops = new List<StructureNode>();
        foreach (var kid in KidsOf(_source, sourceRoot))
        {
            if (_source.Resolve(kid) is PdfDictionary element && BuildNode(element, null, 1) is { } node)
            {
                tops.Add(node);
            }
        }

        if (tops.Count == 0)
        {
            return;
        }

        // Open the target's tree (creating it, or appending to its own) and write the model
        var builder = _target.StructureBuilder;
        var (rootReference, rootKids, bookkeeper) = builder.OpenForEditing();
        _builder = builder;
        _targetRoot = _target.Resolve(rootReference) as PdfDictionary
            ?? throw new InvalidOperationException("The target's structure tree root cannot be read.");

        var parent = rootReference;
        if (_options.StructureWrapper is { } wrapperType)
        {
            var wrapper = new PdfDictionary
            {
                [PdfName.Type] = new PdfName("StructElem"),
                [TypeKey] = new PdfName(wrapperType.ToString()),
                [PdfName.P] = rootReference,
            };
            parent = builder.AddElementObject(wrapper);
            rootKids.Add(parent);
            var wrapperKids = new PdfArray();
            wrapper[KidsKey] = wrapperKids;
            foreach (var top in tops)
            {
                wrapperKids.Add(WriteNode(top, parent));
            }
        }
        else
        {
            foreach (var top in tops)
            {
                rootKids.Add(WriteNode(top, parent));
            }
        }

        AssignParentTreeKeys(bookkeeper, builder);

        // The language of the first source is kept when the target has none
        if (!_target.Catalog.ContainsKey("Lang") && _source.Resolve(_source.Catalog.Get("Lang")) is PdfString language)
        {
            _target.Catalog["Lang"] = language;
        }
    }

    /// <summary>
    ///     Gets the kids of a structure root or element as a list of values.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="element">The root or element.</param>
    /// <returns>The kids.</returns>
    private static IReadOnlyList<PdfObject> KidsOf(PdfDocument document, PdfDictionary element)
    {
        var value = element.Get(KidsKey);
        return document.Resolve(value) switch
        {
            PdfArray array => [.. array],
            PdfNull => [],
            _ when value is null => [],
            _ => [value],
        };
    }

    /// <summary>
    ///     Reads the identity a reference value names.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The identity, or <see langword="null"/> when the value is not a reference.</returns>
    private static PdfObjectId? IdOf(PdfObject? value) => (value as PdfReference)?.Id;

    /// <summary>
    ///     Builds the model of a source element: what of it and its descendants refers to imported content.
    /// </summary>
    /// <param name="element">The source element.</param>
    /// <param name="inheritedPage">The page of the parent element, which an element without its own page uses.</param>
    /// <param name="depth">The depth of the element.</param>
    /// <returns>The node, or <see langword="null"/> when nothing of the element stays.</returns>
    private StructureNode? BuildNode(PdfDictionary element, PdfObjectId? inheritedPage, int depth)
    {
        if (depth > MaxStructureDepth || --_structureBudget < 0 || !_visited.Add(element))
        {
            return null;
        }

        var page = IdOf(element.Get(PageKey)) ?? inheritedPage;
        var node = new StructureNode(element);
        foreach (var kid in KidsOf(_source, element))
        {
            switch (_source.Resolve(kid))
            {
                case PdfInteger mcid when page is { } id && _importer.ImportedPages.ContainsKey(id):
                    node.Kids.Add(new ContentKid((int)mcid.Value, id));
                    break;

                case PdfDictionary dictionary:
                    AddDictionaryKid(node, dictionary, page, depth);
                    break;
            }
        }

        return node.Kids.Count == 0 ? null : node;
    }

    /// <summary>
    ///     Adds a kid that is a dictionary (a marked-content reference, an object reference, or an element) to a node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="dictionary">The kid.</param>
    /// <param name="page">The page of the node's element.</param>
    /// <param name="depth">The depth of the node's element.</param>
    private void AddDictionaryKid(StructureNode node, PdfDictionary dictionary, PdfObjectId? page, int depth)
    {
        var type = (_source.Resolve(dictionary.Get(PdfName.Type)) as PdfName)?.Value;
        var kidPage = IdOf(dictionary.Get(PageKey)) ?? page;
        switch (type)
        {
            case "MCR":
                // Content of a form XObject (/Stm) is not carried
                if (!dictionary.ContainsKey("Stm") &&
                    kidPage is { } mcrPage &&
                    _importer.ImportedPages.ContainsKey(mcrPage) &&
                    _source.Resolve(dictionary.Get("MCID")) is PdfInteger mcid)
                {
                    node.Kids.Add(new ContentKid((int)mcid.Value, mcrPage));
                }

                break;

            case "OBJR":
                if (kidPage is { } objrPage &&
                    _importer.ImportedPages.ContainsKey(objrPage) &&
                    IdOf(dictionary.Get("Obj")) is { } annotation &&
                    _importer.ImportedAnnotations.ContainsKey(annotation))
                {
                    node.Kids.Add(new ObjectKid(annotation, objrPage));
                }

                break;

            default:
                if (BuildNode(dictionary, page, depth + 1) is { } child)
                {
                    node.Kids.Add(child);
                }

                break;
        }
    }

    /// <summary>
    ///     Writes a node of the model as a new element of the target.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="parent">The reference to the parent element or root.</param>
    /// <returns>The reference to the new element.</returns>
    private PdfReference WriteNode(StructureNode node, PdfReference parent)
    {
        var source = node.Source;
        var type = _source.Resolve(source.Get(TypeKey)) as PdfName ?? new PdfName("NonStruct");
        var element = new PdfDictionary
        {
            [PdfName.Type] = new PdfName("StructElem"),
            [TypeKey] = Retype(type),
            [PdfName.P] = parent,
        };
        foreach (var (key, value) in source.Where(pair => !ElementSkippedKeys.Contains(pair.Key)))
        {
            element[key] = _importer.CopyValue(value);
        }

        if (source.Get(ClassKey) is { } classes)
        {
            element[ClassKey] = MapClasses(classes);
        }

        var reference = _builder!.AddElementObject(element);

        // Integer kids belong to the element's own page: the first page its content is on
        var pageId = node.Kids
            .Select(kid => kid switch { ContentKid content => content.Page, ObjectKid objectReference => objectReference.Page, _ => (PdfObjectId?)null })
            .FirstOrDefault(id => id is not null);
        PdfObjectId? ownPage = pageId is { } sourcePage ? _importer.ImportedPages[sourcePage].Id : null;
        if (ownPage is { } own)
        {
            element[PageKey] = new PdfReference(own);
        }

        var kids = new PdfArray();
        foreach (var kid in node.Kids)
        {
            switch (kid)
            {
                case StructureNode child:
                    kids.Add(WriteNode(child, reference));
                    break;

                case ContentKid content:
                    var targetPage = _importer.ImportedPages[content.Page];
                    RecordMarkedContent(targetPage.Id, content.Mcid, reference);
                    kids.Add(targetPage.Id == ownPage
                        ? new PdfInteger(content.Mcid)
                        : new PdfDictionary
                        {
                            [PdfName.Type] = new PdfName("MCR"),
                            [PageKey] = targetPage,
                            ["MCID"] = new PdfInteger(content.Mcid),
                        });
                    break;

                case ObjectKid objectKid:
                    var annotation = _importer.ImportedAnnotations[objectKid.Annotation];
                    _annotationElements.Add((annotation, reference));
                    kids.Add(new PdfDictionary
                    {
                        [PdfName.Type] = new PdfName("OBJR"),
                        [PageKey] = _importer.ImportedPages[objectKid.Page],
                        ["Obj"] = annotation,
                    });
                    break;
            }
        }

        element[KidsKey] = kids;
        return reference;
    }

    /// <summary>
    ///     Records the element that holds a marked-content identifier of a target page.
    /// </summary>
    /// <param name="page">The identity of the target page.</param>
    /// <param name="mcid">The identifier.</param>
    /// <param name="element">The element.</param>
    private void RecordMarkedContent(PdfObjectId page, int mcid, PdfReference element)
    {
        if (!_mcids.TryGetValue(page, out var map))
        {
            map = [];
            _mcids[page] = map;
        }

        map[mcid] = element;
    }

    /// <summary>
    ///     Gives the pages and annotations that have structure their parent tree keys.
    /// </summary>
    /// <param name="bookkeeper">The parent tree bookkeeping of the target.</param>
    /// <param name="builder">The structure builder of the target.</param>
    private void AssignParentTreeKeys(StructureBookkeeper bookkeeper, PdfStructureBuilder builder)
    {
        foreach (var (pageId, map) in _mcids)
        {
            if (_target.GetObject(pageId) is not PdfDictionary pageDictionary || map.Count == 0)
            {
                continue;
            }

            // The array is indexed by marked-content identifier; an identifier no element uses holds null
            var length = map.Keys.Max() + 1;
            var elements = Enumerable.Range(0, length)
                .Select(mcid => map.TryGetValue(mcid, out var element) ? (PdfObject)element : PdfNull.Instance);
            pageDictionary[PdfName.StructParents] = new PdfInteger(bookkeeper.AddPageEntry(elements));
            if (_targetPages.FirstOrDefault(page => page.ObjectId == pageId) is { } targetPage)
            {
                builder.NotePage(targetPage);
            }
        }

        foreach (var (annotation, element) in _annotationElements)
        {
            if (_target.Resolve(annotation) is PdfDictionary annotationDictionary)
            {
                annotationDictionary[PdfName.StructParent] = new PdfInteger(bookkeeper.AddAnnotation(element));
            }
        }
    }

    /// <summary>
    ///     Chooses the structure type an imported element is written with, merging the source's role map entries for it
    ///     into the target's.
    /// </summary>
    /// <remarks>
    ///     A type the source maps (through a chain of entries) is added to the target's role map when the target maps
    ///     none of the chain's names differently. When the target maps one of them differently, the element gets the
    ///     standard type the source resolves its type to, so it keeps its meaning (the target's map wins); a chain that
    ///     does not end in a standard type keeps the type and the target's map.
    /// </remarks>
    /// <param name="type">The source type.</param>
    /// <returns>The type to write.</returns>
    private PdfName Retype(PdfName type)
    {
        if (_retyped.TryGetValue(type, out var known))
        {
            return known;
        }

        var result = type;
        if (_source.Resolve(_source.Catalog.Get(StructTreeRootKey)) is PdfDictionary sourceRoot &&
            _source.Resolve(sourceRoot.Get(RoleMapKey)) is PdfDictionary sourceMap)
        {
            // The chain of source entries from the type
            var chain = new List<(PdfName From, PdfName To)>();
            var current = type;
            while (chain.Count < StructureRoleMap.MaxChain &&
                   _source.Resolve(sourceMap.Get(current)) is PdfName next &&
                   chain.All(pair => pair.From != current))
            {
                chain.Add((current, next));
                current = next;
            }

            var targetMap = _target.Resolve(_targetRoot!.Get(RoleMapKey)) as PdfDictionary;
            var conflict = chain.Any(pair =>
                _target.Resolve(targetMap?.Get(pair.From)) is PdfName existing && existing != pair.To);
            if (conflict)
            {
                result = StructureRoleMap.IsStandardType(current, false) ? current : type;
            }
            else if (chain.Count > 0)
            {
                var map = _builder!.GetMap(RoleMapKey);
                foreach (var (from, to) in chain.Where(pair => !map.ContainsKey(pair.From)))
                {
                    map[from] = to;
                }
            }
        }

        _retyped[type] = result;
        return result;
    }

    /// <summary>
    ///     Maps the class names of an element to the names the classes have in the target, importing the classes.
    /// </summary>
    /// <param name="value">The source <c>/C</c> value: a class name, or an array of names and revision numbers.</param>
    /// <returns>The value to write.</returns>
    private PdfObject MapClasses(PdfObject value) => _source.Resolve(value) switch
    {
        PdfName name => MapClass(name),
        PdfArray array => new PdfArray(array.Select(item => _source.Resolve(item) is PdfName name ? MapClass(name) : _importer.CopyValue(item))),
        var other => other,
    };

    /// <summary>
    ///     Imports one class of the source's class map, renaming it when the target defines a class of the same name.
    /// </summary>
    /// <param name="name">The source class name.</param>
    /// <returns>The name of the class in the target.</returns>
    private PdfName MapClass(PdfName name)
    {
        if (_classNames.TryGetValue(name, out var known))
        {
            return known;
        }

        var result = name;
        if (_source.Resolve(_source.Catalog.Get(StructTreeRootKey)) is PdfDictionary sourceRoot &&
            _source.Resolve(sourceRoot.Get(ClassMapKey)) is PdfDictionary sourceMap &&
            sourceMap.Get(name) is { } definition)
        {
            var map = _builder!.GetMap(ClassMapKey);
            var suffix = 1;
            while (map.ContainsKey(result))
            {
                result = new PdfName($"{name.Value}_{++suffix}");
            }

            map[result] = _importer.CopyValue(definition);
        }

        _classNames[name] = result;
        return result;
    }
}
