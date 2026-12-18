using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <content>
///     The walk that finds the fonts of a document.
/// </content>
public sealed partial class PdfFontInventory
{
    /// <summary>
    ///     The keys of an annotation's appearance dictionary that hold streams (<c>/N</c>, <c>/R</c>, and <c>/D</c>).
    /// </summary>
    private static readonly string[] AppearanceKeys = ["N", "R", "D"];

    /// <summary>
    ///     One distinct font while the walk runs: what is known about it and the pages found for it so far.
    /// </summary>
    private sealed class FontRecord
    {
        /// <summary>Gets or sets the item's name.</summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>Gets or sets the item's kind.</summary>
        public PdfDocumentFontKind Kind { get; init; }

        /// <summary>Gets or sets whether the font is embedded.</summary>
        public bool IsEmbedded { get; init; }

        /// <summary>Gets or sets whether the font is a subset.</summary>
        public bool IsSubset { get; init; }

        /// <summary>Gets or sets whether the font is a standard 14 font.</summary>
        public bool IsStandard14 { get; init; }

        /// <summary>Gets or sets the font's object identifier, or null when the font is direct.</summary>
        public PdfObjectId? ObjectId { get; init; }

        /// <summary>Gets or sets the font dictionary.</summary>
        public required PdfDictionary Dictionary { get; init; }

        /// <summary>Gets or sets the resources of a Type 3 font, which are reached wherever the font is.</summary>
        public PdfDictionary? Type3Resources { get; init; }

        /// <summary>Gets the pages found, ascending.</summary>
        public List<int> Pages { get; } = [];

        /// <summary>Gets or sets the last page index added, so that a page is added once.</summary>
        public int LastPage { get; set; } = -1;
    }

    /// <summary>
    ///     What one resource dictionary contributes: the fonts it lists directly and the resource dictionaries it
    ///     leads to (forms, patterns, soft mask groups, and Type 3 fonts).
    /// </summary>
    /// <param name="Fonts">The indexes of the fonts, in the order of the dictionary.</param>
    /// <param name="Children">The resource dictionaries it leads to, in order.</param>
    private sealed record ResourceNode(int[] Fonts, PdfDictionary[] Children);

    /// <summary>
    ///     Walks the pages of one document and collects the fonts, once for each call of
    ///     <see cref="Read(PdfDocument, PdfFontInventoryOptions, CancellationToken)"/>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Each distinct resource dictionary is read once into a <see cref="ResourceNode"/>, and the fonts reachable
    ///         from each distinct root (a page's resource dictionary or an appearance stream's) are collected once, so
    ///         that thousands of pages sharing their resources cost one walk; each page then adds its index to the
    ///         fonts of its roots. Every step spends the node budget, so the walk is bounded however the document is
    ///         shaped. The traversal uses explicit stacks, so deep nesting cannot overflow the caller's stack.
    ///     </para>
    ///     <para>
    ///         Not thread-safe; one instance serves one call.
    ///     </para>
    /// </remarks>
    /// <param name="document">The document; resolves every reference.</param>
    /// <param name="options">The limits.</param>
    /// <param name="cancellationToken">The token that cancels the walk.</param>
    private sealed class Walker(PdfDocument document, PdfFontInventoryOptions options, CancellationToken cancellationToken)
    {
        /// <summary>
        ///     The mask of the node count at which the cancellation token is polled: every 256 nodes.
        /// </summary>
        private const long PollMask = 255;

        /// <summary>
        ///     The issues found, bounded and de-duplicated.
        /// </summary>
        private readonly IssueLog _log = new(IssueFactory.CreateFontDefect, "font");

        /// <summary>
        ///     The distinct fonts, in the order found.
        /// </summary>
        private readonly List<FontRecord> _fonts = [];

        /// <summary>
        ///     The index of each font dictionary found, compared by identity (the document caches its objects).
        /// </summary>
        private readonly Dictionary<PdfDictionary, int> _fontIndexes = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        ///     The resource dictionaries read, compared by identity.
        /// </summary>
        private readonly Dictionary<PdfDictionary, ResourceNode> _nodes = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        ///     The fonts reachable from each root that was walked completely, compared by identity.
        /// </summary>
        private readonly Dictionary<PdfDictionary, int[]> _closures = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        ///     The nodes spent so far.
        /// </summary>
        private long _spent;

        /// <summary>
        ///     Whether the node budget is spent and the limit was reported.
        /// </summary>
        private bool _exhausted;

        /// <summary>
        ///     Walks every page and builds the snapshot.
        /// </summary>
        /// <param name="pages">The pages of the document.</param>
        /// <returns>The inventory.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
        public PdfFontInventory Run(IReadOnlyList<PdfPage> pages)
        {
            for (var index = 0; index < pages.Count && !_exhausted; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CollectPage(index, pages[index]);
            }

            // Freeze the records into the immutable items
            var items = _fonts.Select(record => new PdfFontInventoryItem
            {
                Name = record.Name,
                Kind = record.Kind,
                IsEmbedded = record.IsEmbedded,
                IsSubset = record.IsSubset,
                IsStandard14 = record.IsStandard14,
                ObjectId = record.ObjectId,
                Dictionary = record.Dictionary,
                PageIndexes = record.Pages.ToArray(),
            }).ToArray();
            return new PdfFontInventory(items, _log.IsTruncated, _log.Snapshot());
        }

        /// <summary>
        ///     Spends one node of the budget.
        /// </summary>
        /// <returns><see langword="false"/> when the budget is spent and the walk must stop.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
        private bool Spend()
        {
            if (_exhausted)
            {
                return false;
            }

            if (++_spent > options.MaxNodes)
            {
                _exhausted = true;
                _log.AddLimit(
                    $"The walk of the resources spent its budget of {options.MaxNodes} nodes; the fonts and page indexes found after it are not listed.",
                    nameof(PdfFontInventoryOptions.MaxNodes),
                    options.MaxNodes);
                return false;
            }

            // Poll the token every 256 nodes
            if ((_spent & PollMask) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            return true;
        }

        /// <summary>
        ///     Adds a page to every font it uses.
        /// </summary>
        /// <param name="pageIndex">The zero-based page index.</param>
        /// <param name="page">The page.</param>
        private void CollectPage(int pageIndex, PdfPage page)
        {
            // The roots of the page: its resources, then the resources of its annotations' appearance streams
            var roots = new List<PdfDictionary> { page.Resources };
            CollectAppearanceRoots(page, roots);
            var seenRoots = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);

            // Each root's fonts are collected once; the page is added once to each font
            foreach (var root in roots)
            {
                if (!seenRoots.Add(root))
                {
                    continue;
                }

                foreach (var fontIndex in GetClosure(root))
                {
                    var record = _fonts[fontIndex];
                    if (record.LastPage == pageIndex)
                    {
                        continue;
                    }

                    if (!Spend())
                    {
                        return;
                    }

                    record.LastPage = pageIndex;
                    record.Pages.Add(pageIndex);
                }
            }
        }

        /// <summary>
        ///     Adds the resource dictionaries of the appearance streams of the page's annotations to a list.
        /// </summary>
        /// <param name="page">The page.</param>
        /// <param name="roots">Receives the resource dictionaries.</param>
        private void CollectAppearanceRoots(PdfPage page, List<PdfDictionary> roots)
        {
            if (Try(page.Dictionary.Get("Annots")) is not PdfArray annotations)
            {
                return;
            }

            foreach (var entry in annotations)
            {
                if (!Spend())
                {
                    return;
                }

                // An entry that is not an annotation with appearances contributes nothing; annotation defects are the
                // business of the annotation reader
                if (Try(entry) is not PdfDictionary annotation || Try(annotation.Get("AP")) is not PdfDictionary appearances)
                {
                    continue;
                }

                foreach (var key in AppearanceKeys)
                {
                    var value = Try(appearances.Get(key));
                    if (value is PdfStream stream)
                    {
                        AddStreamResources(stream, roots);
                    }
                    else if (value is PdfDictionary states)
                    {
                        // A check box or radio button has a dictionary of state streams
                        foreach (var (_, state) in states)
                        {
                            if (Try(state) is PdfStream stateStream)
                            {
                                AddStreamResources(stateStream, roots);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        ///     Adds the resource dictionary of a form-like stream to a list; a stream without one adds nothing.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <param name="resources">Receives the resource dictionary.</param>
        private void AddStreamResources(PdfStream stream, List<PdfDictionary> resources)
        {
            // Spending first keeps a page full of appearance streams bounded
            if (Spend() && Try(stream.Dictionary.Get("Resources")) is PdfDictionary dictionary)
            {
                resources.Add(dictionary);
            }
        }

        /// <summary>
        ///     Gets the indexes of the fonts reachable from a resource dictionary through forms, patterns, soft masks,
        ///     and Type 3 fonts.
        /// </summary>
        /// <remarks>
        ///     Depth first in the order of the dictionaries, so that fonts are found in a stable order. A result is kept
        ///     for the next page with the same root only when the walk was not cut short by the budget.
        /// </remarks>
        /// <param name="root">The resource dictionary.</param>
        /// <returns>The font indexes, each once, in the order found.</returns>
        private int[] GetClosure(PdfDictionary root)
        {
            if (_closures.TryGetValue(root, out var known))
            {
                return known;
            }

            var found = new List<int>();
            var foundSet = new HashSet<int>();
            var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance) { root };
            var stack = new Stack<PdfDictionary>();
            stack.Push(root);
            while (stack.Count > 0 && Spend())
            {
                var node = GetNode(stack.Pop());
                // A font is kept the first time it is found, in the order of the dictionaries
                found.AddRange(node.Fonts.Where(foundSet.Add));
                // The first child is pushed last so that it is walked first
                for (var index = node.Children.Length - 1; index >= 0; index--)
                {
                    if (visited.Add(node.Children[index]))
                    {
                        stack.Push(node.Children[index]);
                    }
                }
            }

            var result = found.ToArray();
            if (!_exhausted)
            {
                _closures[root] = result;
            }

            return result;
        }

        /// <summary>
        ///     Reads a resource dictionary once: its fonts, and the resource dictionaries it leads to.
        /// </summary>
        /// <param name="resources">The resource dictionary.</param>
        /// <returns>The node; partial when the budget ran out while reading it.</returns>
        private ResourceNode GetNode(PdfDictionary resources)
        {
            if (_nodes.TryGetValue(resources, out var known))
            {
                return known;
            }

            var fonts = new List<int>();
            var children = new List<PdfDictionary>();
            ReadFonts(resources, fonts, children);
            ReadForms(resources, children);
            ReadPatterns(resources, children);
            ReadGraphicsStates(resources, fonts, children);

            // A node cut short by the budget is not kept, so it is never taken for the whole
            var node = new ResourceNode(fonts.ToArray(), children.ToArray());
            if (!_exhausted)
            {
                _nodes[resources] = node;
            }

            return node;
        }

        /// <summary>
        ///     Reads the <c>/Font</c> entries of a resource dictionary.
        /// </summary>
        /// <param name="resources">The resource dictionary.</param>
        /// <param name="fonts">Receives the font indexes.</param>
        /// <param name="children">Receives the resources of Type 3 fonts.</param>
        private void ReadFonts(PdfDictionary resources, List<int> fonts, List<PdfDictionary> children)
        {
            var entry = Try(resources.Get("Font"));
            if (entry is null or PdfNull)
            {
                return;
            }

            if (entry is not PdfDictionary category)
            {
                _log.AddDefect("The /Font entry of a resource dictionary is not a dictionary; it is ignored.");
                return;
            }

            foreach (var (name, value) in category)
            {
                if (!Spend())
                {
                    return;
                }

                AddFont(value, $"The font resource /{name.Value}", fonts, children);
            }
        }

        /// <summary>
        ///     Reads the form XObjects of a resource dictionary and adds their resources.
        /// </summary>
        /// <param name="resources">The resource dictionary.</param>
        /// <param name="children">Receives the resource dictionaries of the forms.</param>
        private void ReadForms(PdfDictionary resources, List<PdfDictionary> children)
        {
            if (Try(resources.Get("XObject")) is not PdfDictionary category)
            {
                return;
            }

            foreach (var (_, value) in category)
            {
                if (!Spend())
                {
                    return;
                }

                // Images and PostScript XObjects have no resources to follow
                if (Try(value) is PdfStream stream && Try(stream.Dictionary.Get(PdfNames.Subtype)) is PdfName { Value: "Form" } &&
                    Try(stream.Dictionary.Get("Resources")) is PdfDictionary formResources)
                {
                    children.Add(formResources);
                }
            }
        }

        /// <summary>
        ///     Reads the tiling patterns of a resource dictionary and adds their resources.
        /// </summary>
        /// <param name="resources">The resource dictionary.</param>
        /// <param name="children">Receives the resource dictionaries of the patterns.</param>
        private void ReadPatterns(PdfDictionary resources, List<PdfDictionary> children)
        {
            if (Try(resources.Get("Pattern")) is not PdfDictionary category)
            {
                return;
            }

            foreach (var (_, value) in category)
            {
                if (!Spend())
                {
                    return;
                }

                // Only a tiling pattern is a stream; a shading pattern is a dictionary and has no resources
                if (Try(value) is PdfStream stream && Try(stream.Dictionary.Get("Resources")) is PdfDictionary patternResources)
                {
                    children.Add(patternResources);
                }
            }
        }

        /// <summary>
        ///     Reads the graphics states of a resource dictionary: the font each sets and the group form of its soft mask.
        /// </summary>
        /// <param name="resources">The resource dictionary.</param>
        /// <param name="fonts">Receives the font indexes.</param>
        /// <param name="children">Receives the resources of Type 3 fonts and of soft mask groups.</param>
        private void ReadGraphicsStates(PdfDictionary resources, List<int> fonts, List<PdfDictionary> children)
        {
            if (Try(resources.Get("ExtGState")) is not PdfDictionary category)
            {
                return;
            }

            foreach (var (name, value) in category)
            {
                if (!Spend())
                {
                    return;
                }

                if (Try(value) is not PdfDictionary state)
                {
                    continue;
                }

                // The font entry is [font size]
                if (Try(state.Get("Font")) is PdfArray { Count: > 0 } fontEntry)
                {
                    AddFont(fontEntry[0], $"The font of the graphics state /{name.Value}", fonts, children);
                }

                // A soft mask's group is a form XObject whose resources may use fonts
                if (Try(state.Get("SMask")) is PdfDictionary mask &&
                    Try(mask.Get("G")) is PdfStream group &&
                    Try(group.Dictionary.Get("Resources")) is PdfDictionary groupResources)
                {
                    children.Add(groupResources);
                }
            }
        }

        /// <summary>
        ///     Registers a font a resource lists, unless it is already known or the limit of fonts is reached, and adds the
        ///     resources of a Type 3 font to the children.
        /// </summary>
        /// <param name="value">The entry: a font dictionary or a reference to it.</param>
        /// <param name="description">Names the entry in a defect message.</param>
        /// <param name="fonts">Receives the font index.</param>
        /// <param name="children">Receives the resources of a Type 3 font.</param>
        private void AddFont(PdfObject value, string description, List<int> fonts, List<PdfDictionary> children)
        {
            if (Try(value) is not PdfDictionary dictionary)
            {
                _log.AddDefect($"{description} is not a font dictionary; it is ignored.");
                return;
            }

            if (!_fontIndexes.TryGetValue(dictionary, out var index))
            {
                // A font beyond the limit is not listed, and the inventory says so
                if (_fonts.Count >= options.MaxFonts)
                {
                    _log.AddLimit(
                        $"The document uses more than {options.MaxFonts} fonts; the rest are not listed.",
                        nameof(PdfFontInventoryOptions.MaxFonts),
                        options.MaxFonts);
                    return;
                }

                index = _fonts.Count;
                _fonts.Add(Classify(dictionary, (value as PdfReference)?.Id));
                _fontIndexes[dictionary] = index;
            }

            fonts.Add(index);

            // The glyphs of a Type 3 font may draw with fonts of their own
            if (_fonts[index].Type3Resources is { } type3Resources)
            {
                children.Add(type3Resources);
            }
        }

        /// <summary>
        ///     Classifies a font dictionary without loading its program, widths, or encoding.
        /// </summary>
        /// <param name="font">The font dictionary.</param>
        /// <param name="objectId">The identifier of the font object, or null when it is direct.</param>
        /// <returns>The record.</returns>
        private FontRecord Classify(PdfDictionary font, PdfObjectId? objectId)
        {
            // The kind: a composite font takes it from its descendant CIDFont
            var subtype = NameOf(font, PdfNames.Subtype);
            var isComposite = subtype == "Type0" || (subtype is null && font.ContainsKey("DescendantFonts"));
            var descendant = isComposite ? FindDescendant(font) : null;
            var kind = isComposite ? KindOfComposite(descendant) : KindOfSimple(subtype);

            // The name: as stored, with the descendant's when the composite font has none
            var name = NameOf(font, "BaseFont") ?? string.Empty;
            if (name.Length == 0 && descendant is not null)
            {
                name = NameOf(descendant, "BaseFont") ?? string.Empty;
            }

            var bareName = PdfDocumentFont.StripSubsetTag(name);
            return new FontRecord
            {
                Name = name,
                Kind = kind,
                IsEmbedded = kind == PdfDocumentFontKind.Type3 || HasFontFile(isComposite ? descendant : font, name),
                IsSubset = bareName.Length != name.Length,
                IsStandard14 = kind is PdfDocumentFontKind.Type1 or PdfDocumentFontKind.MMType1 or PdfDocumentFontKind.TrueType &&
                    PdfStandardFont.TryGetByName(bareName, out _),
                ObjectId = objectId,
                Dictionary = font,
                Type3Resources = kind == PdfDocumentFontKind.Type3 ? Try(font.Get("Resources")) as PdfDictionary : null,
            };
        }

        /// <summary>
        ///     Finds the descendant CIDFont of a composite font (a one-element array, or a bare dictionary).
        /// </summary>
        /// <param name="font">The composite font dictionary.</param>
        /// <returns>The CIDFont dictionary, or null when there is none.</returns>
        private PdfDictionary? FindDescendant(PdfDictionary font) =>
            Try(font.Get("DescendantFonts")) switch
            {
                PdfArray { Count: > 0 } array => Try(array[0]) as PdfDictionary,
                PdfDictionary dictionary => dictionary,
                _ => null,
            };

        /// <summary>
        ///     Gets the kind of a composite font from its descendant.
        /// </summary>
        /// <param name="descendant">The descendant CIDFont, or null.</param>
        /// <returns>The kind; <see cref="PdfDocumentFontKind.Unknown"/> with a defect when it is not usable.</returns>
        private PdfDocumentFontKind KindOfComposite(PdfDictionary? descendant)
        {
            if (descendant is null)
            {
                _log.AddDefect("A composite font has no descendant CIDFont; its kind is unknown.");
                return PdfDocumentFontKind.Unknown;
            }

            switch (NameOf(descendant, PdfNames.Subtype))
            {
                case "CIDFontType0":
                    return PdfDocumentFontKind.Type0CidFontType0;
                case "CIDFontType2":
                    return PdfDocumentFontKind.Type0CidFontType2;
                case var other:
                    _log.AddDefect($"The CIDFont subtype /{other ?? "(missing)"} is not known.");
                    return PdfDocumentFontKind.Unknown;
            }
        }

        /// <summary>
        ///     Gets the kind of a simple font from its subtype.
        /// </summary>
        /// <param name="subtype">The subtype without the slash, or null when missing.</param>
        /// <returns>The kind; <see cref="PdfDocumentFontKind.Unknown"/> with a defect when it is not known.</returns>
        private PdfDocumentFontKind KindOfSimple(string? subtype)
        {
            switch (subtype)
            {
                case "Type1":
                    return PdfDocumentFontKind.Type1;
                case "MMType1":
                    return PdfDocumentFontKind.MMType1;
                case "TrueType":
                    return PdfDocumentFontKind.TrueType;
                case "Type3":
                    return PdfDocumentFontKind.Type3;
                default:
                    _log.AddDefect($"The font subtype /{subtype ?? "(missing)"} is not known.");
                    return PdfDocumentFontKind.Unknown;
            }
        }

        /// <summary>
        ///     Determines whether the font descriptor of a font (or CIDFont) has a font file stream.
        /// </summary>
        /// <param name="owner">The dictionary holding <c>/FontDescriptor</c>, or null.</param>
        /// <param name="fontName">The font's name, for a defect message.</param>
        /// <returns><see langword="true"/> when a font file stream is present.</returns>
        private bool HasFontFile(PdfDictionary? owner, string fontName)
        {
            if (owner is null)
            {
                return false;
            }

            var entry = Try(owner.Get("FontDescriptor"));
            if (entry is not PdfDictionary descriptor)
            {
                if (entry is not (null or PdfNull))
                {
                    _log.AddDefect($"The /FontDescriptor entry of the font {fontName} is not a dictionary; the font is taken as not embedded.");
                }

                return false;
            }

            try
            {
                return PdfFontProgram.Find(descriptor, document) is not null;
            }
            catch (PdfException)
            {
                // A font file entry that cannot be loaded is no font file
                _log.AddDefect($"A font file entry of the font {fontName} cannot be read; the font is taken as not embedded.");
                return false;
            }
        }

        /// <summary>
        ///     Reads the name value of a dictionary entry, tolerating damage.
        /// </summary>
        /// <param name="dictionary">The dictionary.</param>
        /// <param name="key">The key.</param>
        /// <returns>The name's value; null when the entry is absent, damaged, or not a name.</returns>
        private string? NameOf(PdfDictionary dictionary, PdfName key) => (Try(dictionary.Get(key)) as PdfName)?.Value;

        /// <summary>
        ///     Reads the name value of a dictionary entry, tolerating damage.
        /// </summary>
        /// <param name="dictionary">The dictionary.</param>
        /// <param name="key">The key.</param>
        /// <returns>The name's value; null when the entry is absent, damaged, or not a name.</returns>
        private string? NameOf(PdfDictionary dictionary, string key) => (Try(dictionary.Get(key)) as PdfName)?.Value;

        /// <summary>
        ///     Resolves a value, treating a value that cannot be loaded as absent.
        /// </summary>
        /// <param name="value">The value; may be null.</param>
        /// <returns>The resolved value, or null when it cannot be loaded.</returns>
        private PdfObject? Try(PdfObject? value) => NameTreeReader.TryResolve(value, document);
    }
}
