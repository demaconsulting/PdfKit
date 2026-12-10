using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The form field part of <see cref="PageFeatureEditor"/>: the fields whose widgets are on imported pages join the
///     target's interactive form.
/// </summary>
internal sealed partial class PageFeatureEditor
{
    /// <summary>
    ///     The <c>/AcroForm</c> entry of the catalog.
    /// </summary>
    private static readonly PdfName AcroFormKey = new("AcroForm");

    /// <summary>
    ///     The <c>/Fields</c> entry of the form.
    /// </summary>
    private static readonly PdfName FieldsKey = new("Fields");

    /// <summary>
    ///     The <c>/T</c> (partial name) entry of a field.
    /// </summary>
    private static readonly PdfName PartialNameKey = new("T");

    /// <summary>
    ///     The <c>/DR</c> (default resources) entry of the form.
    /// </summary>
    private static readonly PdfName DefaultResourcesKey = new("DR");

    /// <summary>
    ///     The <c>/NeedAppearances</c> entry of the form.
    /// </summary>
    private static readonly PdfName NeedAppearancesKey = new("NeedAppearances");

    /// <summary>
    ///     The <c>/Widget</c> annotation subtype.
    /// </summary>
    private static readonly PdfName WidgetSubtype = new("Widget");

    /// <summary>
    ///     The form entries a field without its own value takes from the form: the default appearance and quadding.
    /// </summary>
    private static readonly PdfName[] FormDefaultKeys = [new("DA"), new("Q")];

    /// <summary>
    ///     A field of the target: a widget annotation copy, or a field node created for the import.
    /// </summary>
    /// <param name="Reference">The reference to the field object.</param>
    /// <param name="Dictionary">The field dictionary.</param>
    private sealed record FieldNode(PdfReference Reference, PdfDictionary Dictionary)
    {
        /// <summary>
        ///     Gets the kids of the field that were imported.
        /// </summary>
        public List<PdfReference> Kids { get; } = [];
    }

    /// <summary>
    ///     Adds the fields of the imported pages' widgets to the target's form.
    /// </summary>
    private void ImportForms()
    {
        if (_source.Resolve(_source.Catalog.Get(AcroFormKey)) is not PdfDictionary sourceForm ||
            _source.Resolve(sourceForm.Get(FieldsKey)) is not PdfArray sourceFields)
        {
            return;
        }

        var sourceRoots = sourceFields.OfType<PdfReference>().Select(reference => reference.Id).ToHashSet();
        var allNodes = new List<FieldNode>();
        var roots = new List<FieldNode>();
        var sourcePages = _source.Pages;

        // Every copy of a page has widgets of its own, so a page imported twice brings its fields twice (the second
        // set of top-level fields is renamed below); parent fields are shared by the widgets of one copy only
        foreach (var occurrence in _importer.ImportedOccurrences)
        {
            var page = sourcePages.FirstOrDefault(candidate => candidate.ObjectId == occurrence.Source);
            if (page is null || _source.Resolve(page.Dictionary.Get(PdfName.Annots)) is not PdfArray annotations)
            {
                continue;
            }

            var nodes = new Dictionary<PdfObjectId, FieldNode>();

            foreach (var entry in annotations)
            {
                if (entry is PdfReference annotation &&
                    occurrence.Annotations.TryGetValue(annotation.Id, out var copy) &&
                    _source.Resolve(annotation) is PdfDictionary dictionary &&
                    _source.Resolve(dictionary.Get(PdfName.Subtype)) is PdfName subtype && subtype == WidgetSubtype &&
                    _target.Resolve(copy) is PdfDictionary copyDictionary)
                {
                    AttachWidget(annotation.Id, dictionary, new FieldNode(copy, copyDictionary), sourceRoots, nodes, roots);
                }
            }

            allNodes.AddRange(nodes.Values);
        }

        if (roots.Count == 0)
        {
            return;
        }

        // Finish the generated parents: they list the kids that were imported
        foreach (var node in allNodes.Where(node => node.Kids.Count > 0))
        {
            node.Dictionary[PdfName.Kids] = new PdfArray(node.Kids);
        }

        // Join the target's form
        var catalog = _target.Catalog;
        var targetForm = _target.Resolve(catalog.Get(AcroFormKey)) as PdfDictionary;
        if (targetForm is null)
        {
            targetForm = [];
            catalog[AcroFormKey] = targetForm;
        }

        if (_target.Resolve(targetForm.Get(FieldsKey)) is not PdfArray targetFields)
        {
            targetFields = [];
            targetForm[FieldsKey] = targetFields;
        }

        // A form without fields takes the source form's defaults itself
        if (targetFields.Count == 0)
        {
            foreach (var key in FormDefaultKeys.Where(key => !targetForm.ContainsKey(key) && sourceForm.ContainsKey(key)))
            {
                targetForm[key] = _importer.CopyValue(sourceForm.Get(key)!);
            }
        }

        var used = targetFields
            .Select(field => _target.Resolve(field) is PdfDictionary dictionary ? _target.Resolve(dictionary.Get(PartialNameKey)) as PdfString : null)
            .Where(name => name is not null)
            .Select(name => name!.ToText())
            .ToHashSet(StringComparer.Ordinal);
        foreach (var root in roots)
        {
            ApplyFormDefaults(root.Dictionary, sourceForm, targetForm);
            RenameOnCollision(root.Dictionary, used);
            targetFields.Add(root.Reference);
        }

        MergeDefaultResources(sourceForm, targetForm);
        if (_source.Resolve(sourceForm.Get(NeedAppearancesKey)) is PdfBoolean { Value: true })
        {
            targetForm[NeedAppearancesKey] = PdfBoolean.True;
        }
    }

    /// <summary>
    ///     Links a widget of an imported page to its field hierarchy, creating the target nodes that do not exist yet.
    /// </summary>
    /// <param name="widgetId">The identity of the source widget.</param>
    /// <param name="widget">The source widget annotation.</param>
    /// <param name="widgetNode">The node of the widget's copy.</param>
    /// <param name="sourceRoots">The identities of the fields in the source form's <c>/Fields</c>.</param>
    /// <param name="nodes">The target nodes made so far, by source identity.</param>
    /// <param name="roots">The top-level target fields made so far.</param>
    private void AttachWidget(
        PdfObjectId widgetId,
        PdfDictionary widget,
        FieldNode widgetNode,
        HashSet<PdfObjectId> sourceRoots,
        Dictionary<PdfObjectId, FieldNode> nodes,
        List<FieldNode> roots)
    {
        // The widget's chain of parent fields, bounded and cycle-safe
        var chain = new List<(PdfObjectId Id, PdfDictionary Dictionary)> { (widgetId, widget) };
        var seen = new HashSet<PdfObjectId> { widgetId };
        while (chain.Count < MaxDepth &&
               chain[^1].Dictionary.Get(PdfName.Parent) is PdfReference parentReference &&
               seen.Add(parentReference.Id) &&
               _source.Resolve(parentReference) is PdfDictionary parentDictionary)
        {
            chain.Add((parentReference.Id, parentDictionary));
        }

        // A widget that is not part of the source form's field tree belongs to no field
        if (!sourceRoots.Contains(chain[^1].Id))
        {
            return;
        }

        FieldNode? parent = null;
        for (var index = chain.Count - 1; index >= 0; index--)
        {
            var (id, dictionary) = chain[index];
            if (!nodes.TryGetValue(id, out var node))
            {
                node = index == 0 ? widgetNode : CreateFieldNode(dictionary);
                nodes[id] = node;
                if (parent is null)
                {
                    roots.Add(node);
                }
                else
                {
                    parent.Kids.Add(node.Reference);
                    node.Dictionary[PdfName.Parent] = parent.Reference;
                }
            }

            parent = node;
        }
    }

    /// <summary>
    ///     Creates the target node for a source field that is not a widget copy.
    /// </summary>
    /// <param name="source">The source field.</param>
    /// <returns>The node.</returns>
    private FieldNode CreateFieldNode(PdfDictionary source)
    {
        var dictionary = _importer.CopyFieldNode(source);
        return new FieldNode(_target.AddObject(dictionary), dictionary);
    }

    /// <summary>
    ///     Gives a top-level field the default appearance and quadding of the source form when it has none of its own and
    ///     the target form's differ.
    /// </summary>
    /// <param name="field">The target top-level field.</param>
    /// <param name="sourceForm">The source form.</param>
    /// <param name="targetForm">The target form.</param>
    private void ApplyFormDefaults(PdfDictionary field, PdfDictionary sourceForm, PdfDictionary targetForm)
    {
        foreach (var key in FormDefaultKeys)
        {
            if (field.ContainsKey(key) || sourceForm.Get(key) is not { } sourceValue)
            {
                continue;
            }

            var inherited = _target.Resolve(targetForm.Get(key));
            if (inherited is PdfNull || inherited.ToString() != _source.Resolve(sourceValue).ToString())
            {
                field[key] = _importer.CopyValue(sourceValue);
            }
        }
    }

    /// <summary>
    ///     Renames a top-level field whose partial name the target's form already uses, by appending <c>_2</c>,
    ///     <c>_3</c>, and so on, and records the name as used.
    /// </summary>
    /// <param name="field">The target top-level field.</param>
    /// <param name="used">The partial names of the top-level fields of the target's form; updated.</param>
    private void RenameOnCollision(PdfDictionary field, HashSet<string> used)
    {
        if (_target.Resolve(field.Get(PartialNameKey)) is not PdfString name)
        {
            return;
        }

        var text = name.ToText();
        if (used.Contains(text))
        {
            var suffix = 2;
            while (used.Contains($"{text}_{suffix}"))
            {
                suffix++;
            }

            text = $"{text}_{suffix}";
            field[PartialNameKey] = PdfString.FromText(text);
        }

        used.Add(text);
    }

    /// <summary>
    ///     Merges the default resources of the source form into the target form's: an entry the target has wins.
    /// </summary>
    /// <param name="sourceForm">The source form.</param>
    /// <param name="targetForm">The target form.</param>
    private void MergeDefaultResources(PdfDictionary sourceForm, PdfDictionary targetForm)
    {
        if (_source.Resolve(sourceForm.Get(DefaultResourcesKey)) is not PdfDictionary sourceResources)
        {
            return;
        }

        if (_target.Resolve(targetForm.Get(DefaultResourcesKey)) is not PdfDictionary targetResources)
        {
            targetResources = [];
            targetForm[DefaultResourcesKey] = targetResources;
        }

        foreach (var (category, categoryValue) in sourceResources)
        {
            if (_source.Resolve(categoryValue) is PdfDictionary sourceCategory &&
                _target.Resolve(targetResources.Get(category)) is PdfDictionary targetCategory)
            {
                foreach (var (name, value) in sourceCategory.Where(pair => !targetCategory.ContainsKey(pair.Key)))
                {
                    targetCategory[name] = _importer.CopyValue(value);
                }
            }
            else if (!targetResources.ContainsKey(category))
            {
                targetResources[category] = _importer.CopyValue(categoryValue);
            }
        }
    }
}
