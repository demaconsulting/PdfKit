using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     Determines what the incremental updates after a signature changed and classifies each change by the kind of
///     modification it is.
/// </summary>
/// <remarks>
///     <para>
///         Each later revision is compared with the revision before it: the document is opened twice, ending at the
///         two revision boundaries, and every object the revision's cross-reference section defines
///         (<see cref="PdfRevision.DefinedObjects"/>) is loaded from both. An object that did not exist before is added;
///         one that differs in a deep structural comparison (dictionaries by key, arrays by element, streams by
///         dictionary and encoded bytes, references by identity) is modified; one rewritten identically is ignored, so
///         a writer that rewrites unchanged objects causes no false alarm. Cross-reference and object streams are
///         structure, not content, and are skipped.
///     </para>
///     <para>
///         Changes are classified by the role of the changed object in the new revision: signature dictionaries and
///         signature fields with their widgets (<see cref="PdfModificationLevel.Signatures"/>, or
///         <see cref="PdfModificationLevel.DocumentSecurity"/> for document timestamps and the document security store);
///         values and appearance states of other fields (<see cref="PdfModificationLevel.FormFilling"/>);
///         annotations other than widgets (<see cref="PdfModificationLevel.Annotations"/>); and the containers those
///         changes touch, which may only append such items (the catalog's form and permission entries, the form's
///         field list and flags, and the pages' annotation lists). Added objects reached only from classified changes
///         (appearance streams, their fonts and images) take the class of what refers to them. Everything else,
///         including deleted objects, added objects nothing changed refers to, and any revision that cannot be read,
///         is <see cref="PdfModificationLevel.Other"/>. A signature counts as a signature change only when the revision
///         added its dictionary and its byte range ends with that revision: a field whose value copies or reuses an
///         earlier signature signs nothing and is <see cref="PdfModificationLevel.Other"/>. Catalog permissions
///         (<c>/Perms</c>) may only be added by the document's first certification in the revision that makes it
///         (<c>/Perms /DocMDP</c> naming a signature that revision added, that signs it, and that declares a DocMDP
///         transform, with no signature before it); permissions added otherwise, and any later change to or removal
///         of the permissions, are <see cref="PdfModificationLevel.Other"/>, so an unsigned update cannot turn an
///         earlier approval signature into a certification. The rules follow the DocMDP permission levels of
///         ISO 32000-2 §12.8.2.2.
///     </para>
///     <para>
///         Work is bounded by the number of revisions analyzed and objects compared; a revision past a bound is
///         reported as truncated and <see cref="PdfModificationLevel.Other"/>. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class RevisionChangeAnalyzer
{
    /// <summary>
    ///     The deepest nesting compared or walked.
    /// </summary>
    private const int MaxDepth = 64;

    /// <summary>
    ///     The catalog keys document security data may add or change.
    /// </summary>
    private static readonly HashSet<PdfName> SecurityCatalogKeys = [SignatureNames.Dss, SignatureNames.Version, SignatureNames.Extensions];

    /// <summary>
    ///     The field keys that filling a field changes.
    /// </summary>
    private static readonly HashSet<PdfName> FillKeys = [SignatureNames.V, SignatureNames.AS, SignatureNames.AP];

    /// <summary>
    ///     Analyzes the revisions after a covered revision.
    /// </summary>
    /// <param name="data">The whole file.</param>
    /// <param name="revisions">The revisions of the file.</param>
    /// <param name="coveredIndex">The index of the revision the signature covers.</param>
    /// <param name="password">The password of an encrypted file, or null.</param>
    /// <param name="maxRevisions">The largest number of revisions analyzed.</param>
    /// <param name="maxObjects">The largest number of objects compared per revision.</param>
    /// <param name="cache">Results of revisions already analyzed for another signature, by revision index.</param>
    /// <returns>The changes of each later revision, oldest first; a final truncated entry when the bound was reached.</returns>
    public static IReadOnlyList<PdfRevisionChanges> Analyze(
        ReadOnlyMemory<byte> data,
        IReadOnlyList<PdfRevision> revisions,
        int coveredIndex,
        string? password,
        int maxRevisions,
        int maxObjects,
        IDictionary<int, PdfRevisionChanges> cache)
    {
        var result = new List<PdfRevisionChanges>();
        for (var index = coveredIndex + 1; index < revisions.Count; index++)
        {
            // Past the bound, one truncated entry stands for the rest
            if (result.Count >= maxRevisions)
            {
                result.Add(Truncated(index));
                break;
            }

            if (!cache.TryGetValue(index, out var changes))
            {
                changes = AnalyzeRevision(data, revisions, index, password, maxObjects);
                cache[index] = changes;
            }

            result.Add(changes);
        }

        return result;
    }

    /// <summary>
    ///     Analyzes one revision against the one before it.
    /// </summary>
    /// <param name="data">The whole file.</param>
    /// <param name="revisions">The revisions.</param>
    /// <param name="index">The revision index; at least 1.</param>
    /// <param name="password">The password, or null.</param>
    /// <param name="maxObjects">The largest number of objects compared.</param>
    /// <param name="maxValues">The largest number of values visited in the revision; the default when 0.</param>
    /// <returns>The changes.</returns>
    internal static PdfRevisionChanges AnalyzeRevision(
        ReadOnlyMemory<byte> data,
        IReadOnlyList<PdfRevision> revisions,
        int index,
        string? password,
        int maxObjects,
        int maxValues = 0)
    {
        var revision = revisions[index];
        var beforeEnd = revisions[index - 1].EndOffset;
        if (beforeEnd <= 0 || revision.EndOffset <= beforeEnd || revision.EndOffset > data.Length ||
            revision.DefinedObjects.Count > maxObjects)
        {
            return Truncated(index);
        }

        try
        {
            using var before = PdfDocument.Open(data[..(int)beforeEnd], password);
            using var after = PdfDocument.Open(data[..(int)revision.EndOffset], password);
            if (before.IsRepaired || after.IsRepaired || HasPageTreeDamage(after))
            {
                return Truncated(index);
            }

            return Compare(
                before, after, revision, index, data[..(int)revision.EndOffset], revisions, maxValues > 0 ? maxValues : WorkBudget.DefaultLimit);
        }
        catch (PdfException)
        {
            return Truncated(index);
        }
    }

    /// <summary>
    ///     Determines whether the page tree of a document is damaged, so that its page list is partial.
    /// </summary>
    /// <remarks>
    ///     Reading the pages of a damaged tree no longer throws; the damage is reported in
    ///     <see cref="PdfDocument.Issues"/>. The analysis needs every page (to recognize page objects and their
    ///     annotation arrays), so a partial page list is treated as the failure it used to be.
    /// </remarks>
    /// <param name="document">The document ending at the analyzed revision.</param>
    /// <returns><see langword="true"/> when pages were skipped or could not be read.</returns>
    private static bool HasPageTreeDamage(PdfDocument document) =>
        document.Issues.Any(issue =>
            issue.Kind is PdfIssueKind.PageTreeCycle
                or PdfIssueKind.SkippedPageTreeNode
                or PdfIssueKind.PageAccessFailure
                or PdfIssueKind.PagesNotRecoverable
                or PdfIssueKind.IssueLimitReached ||
            (issue.Kind == PdfIssueKind.LimitReached && issue.LimitName == "PageTreeDepth"));

    /// <summary>
    ///     Counts the values visited while comparing and traversing one revision, so that a single hostile object
    ///     holding a huge array or dictionary cannot consume unbounded time.
    /// </summary>
    private sealed class WorkBudget
    {
        /// <summary>
        ///     The values that may be visited while analyzing one revision, unless a smaller limit is given.
        /// </summary>
        public const int DefaultLimit = 4_000_000;

        /// <summary>
        ///     The number of values that may still be visited.
        /// </summary>
        private int _remaining;

        /// <summary>
        ///     Initializes a new instance of the <see cref="WorkBudget"/> class.
        /// </summary>
        /// <param name="limit">The number of values that may be visited.</param>
        public WorkBudget(int limit) => _remaining = limit;

        /// <summary>
        ///     Gets a value indicating whether the budget is used up; comparisons then stop and report a difference.
        /// </summary>
        public bool IsExceeded => _remaining < 0;

        /// <summary>
        ///     Records the visit of one value.
        /// </summary>
        /// <returns><see langword="true"/> while the budget is not used up.</returns>
        public bool Spend() => --_remaining >= 0;
    }

    /// <summary>
    ///     Compares the objects a revision defines with their previous versions and classifies the changes.
    /// </summary>
    /// <param name="before">The document ending at the previous revision.</param>
    /// <param name="after">The document ending at the revision.</param>
    /// <param name="revision">The revision.</param>
    /// <param name="index">The revision index.</param>
    /// <param name="data">The bytes of the file up to the end of the revision.</param>
    /// <param name="revisions">The revisions of the file, used to recover the generation of a freed object.</param>
    /// <param name="maxValues">The largest number of values visited in the revision.</param>
    /// <returns>The changes.</returns>
    private static PdfRevisionChanges Compare(
        PdfDocument before,
        PdfDocument after,
        PdfRevision revision,
        int index,
        ReadOnlyMemory<byte> data,
        IReadOnlyList<PdfRevision> revisions,
        int maxValues)
    {
        // Added and modified objects, skipping structure and identical rewrites
        var budget = new WorkBudget(maxValues);
        var added = new List<PdfObjectId>();
        var modified = new List<PdfObjectId>();
        CollectAddedAndModified(before, after, revision, budget, added, modified);

        // A freed number is a deletion when the object existed before; it is probed with the generation it last had
        // (a generation of 1 or more is common after earlier reuse), not a fixed 0
        var freed = revision.FreedObjectNumbers
            .Where(number => before.GetObject(new PdfObjectId(number, PreviousGeneration(revisions, index, number))) is not PdfNull)
            .ToList();

        // Classify by role, then let added objects inherit the class of the changes that refer to them
        var context = new ClassificationContext(before, after, revision, data, budget);
        var addedSet = added.ToHashSet();
        var levels = new Dictionary<PdfObjectId, PdfModificationLevel>();
        var classified = added.Concat(modified)
            .Select(id => (Id: id, Level: context.Classify(id, addedSet.Contains(id))))
            .Where(entry => entry.Level is not null);
        foreach (var (id, level) in classified)
        {
            levels[id] = level!.Value;
        }

        Propagate(after, levels, addedSet, budget);

        // A revision too large to analyze within the budget is truncated, not classified from partial work
        if (budget.IsExceeded)
        {
            return Truncated(index);
        }

        // Unclassified changes, and deletions, are other changes
        var overall = PdfModificationLevel.None;
        foreach (var id in added.Concat(modified))
        {
            overall = Max(overall, levels.GetValueOrDefault(id, PdfModificationLevel.Other));
        }

        if (freed.Count > 0)
        {
            overall = PdfModificationLevel.Other;
        }

        return new PdfRevisionChanges
        {
            RevisionIndex = index,
            AddedObjects = added.AsReadOnly(),
            ModifiedObjects = modified.AsReadOnly(),
            FreedObjectNumbers = freed.AsReadOnly(),
            Level = overall,
            AddedSignatureFields = context.AddedSignatureFields.Distinct().ToList().AsReadOnly(),
            CreatedSignatureFields = context.CreatedSignatureFields.Distinct().ToList().AsReadOnly(),
            ChangedFields = context.ChangedFields.Distinct().ToList().AsReadOnly(),
        };
    }

    /// <summary>
    ///     Sorts the objects a revision defines into added and modified ones, skipping structure and identical rewrites.
    /// </summary>
    /// <param name="before">The document ending at the previous revision.</param>
    /// <param name="after">The document ending at the revision.</param>
    /// <param name="revision">The revision.</param>
    /// <param name="budget">The work budget of the revision.</param>
    /// <param name="added">Receives the objects that did not exist before, in definition order.</param>
    /// <param name="modified">Receives the objects whose value changed, in definition order.</param>
    private static void CollectAddedAndModified(
        PdfDocument before,
        PdfDocument after,
        PdfRevision revision,
        WorkBudget budget,
        List<PdfObjectId> added,
        List<PdfObjectId> modified)
    {
        foreach (var id in revision.DefinedObjects)
        {
            var newValue = after.GetObject(id);
            if (IsStructural(newValue))
            {
                continue;
            }

            var oldValue = before.GetObject(id);
            if (newValue is PdfNull)
            {
                // Redefining a live object as null deletes its content; it is a modification, never a no-op
                if (oldValue is not PdfNull)
                {
                    modified.Add(id);
                }
            }
            else if (oldValue is PdfNull)
            {
                added.Add(id);
            }
            else if (!DeepEquals(oldValue, newValue, 0, budget))
            {
                modified.Add(id);
            }
        }
    }

    /// <summary>
    ///     Finds the generation an object number had in the revisions before a revision.
    /// </summary>
    /// <param name="revisions">The revisions of the file.</param>
    /// <param name="index">The revision index; the revisions before it are searched, newest first.</param>
    /// <param name="number">The object number.</param>
    /// <returns>The generation of its latest earlier definition, or 0 when none is listed.</returns>
    private static int PreviousGeneration(IReadOnlyList<PdfRevision> revisions, int index, int number)
    {
        for (var earlier = index - 1; earlier >= 0; earlier--)
        {
            foreach (var defined in revisions[earlier].DefinedObjects)
            {
                if (defined.Number == number)
                {
                    return defined.Generation;
                }
            }

            if (revisions[earlier].FreedObjectNumbers.Contains(number))
            {
                break;
            }
        }

        return 0;
    }

    /// <summary>
    ///     Gives unclassified added objects the class of the classified changes that refer to them, transitively.
    /// </summary>
    /// <param name="after">The new document.</param>
    /// <param name="levels">The classes found so far; extended.</param>
    /// <param name="added">The added objects.</param>
    /// <param name="budget">The work budget of the revision.</param>
    private static void Propagate(
        PdfDocument after,
        Dictionary<PdfObjectId, PdfModificationLevel> levels,
        HashSet<PdfObjectId> added,
        WorkBudget budget)
    {
        var queue = new Queue<PdfObjectId>(levels.Keys);
        while (queue.TryDequeue(out var id))
        {
            var level = levels[id];

            // An added object referred to by several changes takes the highest class
            var raised = References(after.GetObject(id), budget)
                .Where(added.Contains)
                .Where(target => !levels.TryGetValue(target, out var known) || known < level);
            foreach (var target in raised)
            {
                levels[target] = Max(levels.GetValueOrDefault(target), level);
                queue.Enqueue(target);
            }
        }
    }

    /// <summary>
    ///     Lists the references in an object's direct value, including a stream's dictionary.
    /// </summary>
    /// <param name="value">The object.</param>
    /// <param name="budget">The work budget of the revision.</param>
    /// <returns>The referenced identities.</returns>
    private static IEnumerable<PdfObjectId> References(PdfObject value, WorkBudget budget)
    {
        var stack = new Stack<(PdfObject Value, int Depth)>();
        stack.Push((value, 0));
        while (stack.TryPop(out var item))
        {
            if (!budget.Spend())
            {
                yield break;
            }

            if (item.Depth > MaxDepth)
            {
                continue;
            }

            switch (item.Value)
            {
                case PdfReference reference:
                    yield return reference.Id;
                    break;
                case PdfStream stream:
                    stack.Push((stream.Dictionary, item.Depth + 1));
                    break;
                case PdfArray array:
                    foreach (var element in array)
                    {
                        stack.Push((element, item.Depth + 1));
                    }

                    break;
                case PdfDictionary dictionary:
                    foreach (var entry in dictionary)
                    {
                        stack.Push((entry.Value, item.Depth + 1));
                    }

                    break;
                default:
                    break;
            }
        }
    }

    /// <summary>
    ///     Determines whether an object is file structure (a cross-reference or object stream) rather than content.
    /// </summary>
    /// <param name="value">The object.</param>
    /// <returns><see langword="true"/> for structural streams.</returns>
    private static bool IsStructural(PdfObject value) =>
        value is PdfStream stream &&
        stream.Dictionary.Get(SignatureNames.Type) is PdfName type &&
        (type == SignatureNames.XRef || type == SignatureNames.ObjStm);

    /// <summary>
    ///     Compares two values structurally.
    /// </summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <param name="depth">The current nesting depth.</param>
    /// <param name="budget">The work budget shared by the comparisons of a revision, or null for none.</param>
    /// <returns><see langword="true"/> when equal; values nested past the limit are treated as different.</returns>
    private static bool DeepEquals(PdfObject? left, PdfObject? right, int depth, WorkBudget? budget)
    {
        if (depth > MaxDepth)
        {
            return false;
        }

        if (budget is not null && !budget.Spend())
        {
            return false;
        }

        return (left, right) switch
        {
            (null, null) => true,
            (PdfReference a, PdfReference b) => a.Id == b.Id,
            (PdfName a, PdfName b) => a == b,
            (PdfString a, PdfString b) => a.Bytes.Span.SequenceEqual(b.Bytes.Span),
            (PdfInteger a, PdfInteger b) => a.Value == b.Value,
            (PdfReal a, PdfReal b) => BitConverter.DoubleToInt64Bits(a.Value) == BitConverter.DoubleToInt64Bits(b.Value),
            (PdfBoolean a, PdfBoolean b) => a.Value == b.Value,
            (PdfNull, PdfNull) => true,
            (PdfStream a, PdfStream b) => a.EncodedData.Span.SequenceEqual(b.EncodedData.Span) &&
                                          DictionaryEquals(a.Dictionary, b.Dictionary, depth, SignatureNames.Length, budget),
            (PdfArray a, PdfArray b) => a.Count == b.Count &&
                                        a.Zip(b).All(pair => DeepEquals(pair.First, pair.Second, depth + 1, budget)),
            (PdfDictionary a, PdfDictionary b) => DictionaryEquals(a, b, depth, null, budget),
            _ => false,
        };
    }

    /// <summary>
    ///     Compares two values structurally, without a work budget.
    /// </summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <param name="depth">The current nesting depth.</param>
    /// <returns><see langword="true"/> when equal; values nested past the limit are treated as different.</returns>
    internal static bool DeepEquals(PdfObject? left, PdfObject? right, int depth) =>
        DeepEquals(left, right, depth, null);

    /// <summary>
    ///     Compares two dictionaries by key, optionally ignoring one key.
    /// </summary>
    /// <param name="left">The first dictionary.</param>
    /// <param name="right">The second dictionary.</param>
    /// <param name="depth">The current nesting depth.</param>
    /// <param name="ignored">A key to ignore, or null.</param>
    /// <param name="budget">The work budget, or null for none.</param>
    /// <returns><see langword="true"/> when equal.</returns>
    private static bool DictionaryEquals(PdfDictionary left, PdfDictionary right, int depth, PdfName? ignored, WorkBudget? budget)
    {
        var keys = left.Keys.Concat(right.Keys).Where(key => key != ignored).Distinct();
        return keys.All(key => DeepEquals(left.Get(key), right.Get(key), depth + 1, budget));
    }

    /// <summary>
    ///     Returns the higher of two levels.
    /// </summary>
    /// <param name="left">The first level.</param>
    /// <param name="right">The second level.</param>
    /// <returns>The higher level.</returns>
    private static PdfModificationLevel Max(PdfModificationLevel left, PdfModificationLevel right) =>
        left > right ? left : right;

    /// <summary>
    ///     Creates the result for a revision that could not be analyzed.
    /// </summary>
    /// <param name="index">The revision index.</param>
    /// <returns>A truncated result classified as other changes.</returns>
    private static PdfRevisionChanges Truncated(int index) =>
        new() { RevisionIndex = index, Level = PdfModificationLevel.Other, IsTruncated = true };

    /// <summary>
    ///     The roles of the objects of the new revision, and the classification rules.
    /// </summary>
    private sealed class ClassificationContext
    {
        /// <summary>
        ///     The document ending at the previous revision.
        /// </summary>
        private readonly PdfDocument _before;

        /// <summary>
        ///     The document ending at the analyzed revision.
        /// </summary>
        private readonly PdfDocument _after;

        /// <summary>
        ///     The fields of the new revision by the identity of their field dictionary.
        /// </summary>
        private readonly Dictionary<PdfObjectId, SignatureFieldEntry> _fields = [];

        /// <summary>
        ///     The fields of the new revision by the identity of their widget annotations.
        /// </summary>
        private readonly Dictionary<PdfObjectId, SignatureFieldEntry> _widgets = [];

        /// <summary>
        ///     The identities of the pages of the new revision.
        /// </summary>
        private readonly HashSet<PdfObjectId> _pages = [];

        /// <summary>
        ///     The identities of the indirect annotation arrays of the pages.
        /// </summary>
        private readonly HashSet<PdfObjectId> _annotationArrays = [];

        /// <summary>
        ///     The identity of the catalog, the interactive form, its field array, and the permissions, when indirect.
        /// </summary>
        private readonly PdfObjectId? _catalog;

        /// <summary>
        ///     The identity of the interactive form, when indirect.
        /// </summary>
        private readonly PdfObjectId? _form;

        /// <summary>
        ///     The identity of the interactive form's field array, when indirect.
        /// </summary>
        private readonly PdfObjectId? _fieldArray;

        /// <summary>
        ///     The identity of the catalog's permissions dictionary, when indirect.
        /// </summary>
        private readonly PdfObjectId? _permissions;

        /// <summary>
        ///     The identity of the document security store, when indirect.
        /// </summary>
        private readonly PdfObjectId? _securityStore;

        /// <summary>
        ///     The analyzed revision.
        /// </summary>
        private readonly PdfRevision _revision;

        /// <summary>
        ///     Whether the catalog permissions name this revision's own first certification; null until checked.
        /// </summary>
        private bool? _isFirstCertification;

        /// <summary>
        ///     The fields of the previous revision, read once when needed.
        /// </summary>
        private IReadOnlyList<SignatureFieldEntry>? _beforeFields;

        /// <summary>
        ///     The bytes of the file up to the end of the analyzed revision.
        /// </summary>
        private readonly ReadOnlyMemory<byte> _data;

        /// <summary>
        ///     The work budget of the analyzed revision.
        /// </summary>
        private readonly WorkBudget _budget;

        /// <summary>
        ///     Initializes a new instance of the <see cref="ClassificationContext"/> class.
        /// </summary>
        /// <param name="before">The document ending at the previous revision.</param>
        /// <param name="after">The document ending at the analyzed revision.</param>
        /// <param name="revision">The analyzed revision.</param>
        /// <param name="data">The bytes of the file up to the end of the analyzed revision.</param>
        /// <param name="budget">The work budget of the analyzed revision.</param>
        public ClassificationContext(
            PdfDocument before,
            PdfDocument after,
            PdfRevision revision,
            ReadOnlyMemory<byte> data,
            WorkBudget budget)
        {
            _budget = budget;
            _before = before;
            _after = after;
            _revision = revision;
            _data = data;

            // The fields and widgets of the new revision
            foreach (var field in SignatureFieldReader.ReadFields(after, out _))
            {
                if (field.FieldId is { } fieldId)
                {
                    _fields[fieldId] = field;
                }

                foreach (var widgetId in field.WidgetIds)
                {
                    _widgets[widgetId] = field;
                }
            }

            // The pages and their indirect annotation arrays
            foreach (var page in after.Pages)
            {
                if (page.ObjectId is { } pageId)
                {
                    _pages.Add(pageId);
                }

                if (page.Dictionary.Get(SignatureNames.Annots) is PdfReference annots)
                {
                    _annotationArrays.Add(annots.Id);
                }
            }

            // The catalog and the containers a signature appends to
            _catalog = IdOf(after.Trailer.Get(SignatureNames.Root));
            var catalog = after.Catalog;
            _form = IdOf(catalog.Get(SignatureNames.AcroForm));
            _fieldArray = IdOf(after.Resolve<PdfDictionary>(catalog.Get(SignatureNames.AcroForm))?.Get(SignatureNames.Fields));
            _permissions = IdOf(catalog.Get(SignatureNames.Perms));
            _securityStore = IdOf(catalog.Get(SignatureNames.Dss));
        }

        /// <summary>
        ///     Gets the names of the signature fields added or signed.
        /// </summary>
        public List<string> AddedSignatureFields { get; } = [];

        /// <summary>
        ///     Gets the names of the signature fields (or widgets of fields) the revision created.
        /// </summary>
        public List<string> CreatedSignatureFields { get; } = [];

        /// <summary>
        ///     Gets the names of the other fields whose values or appearances changed.
        /// </summary>
        public List<string> ChangedFields { get; } = [];

        /// <summary>
        ///     Classifies a changed object by its role.
        /// </summary>
        /// <param name="id">The object identity.</param>
        /// <param name="isAdded">Whether the object was added (rather than modified).</param>
        /// <returns>The class, or null when the role is not known (the object may inherit a class).</returns>
        public PdfModificationLevel? Classify(PdfObjectId id, bool isAdded)
        {
            var value = _after.GetObject(id);
            var old = isAdded ? null : _before.GetObject(id);

            // An object redefined as null lost its content, whatever role it had
            if (value is PdfNull)
            {
                return PdfModificationLevel.Other;
            }

            // Containers the signature workflow appends to
            if (id == _catalog)
            {
                return ClassifyCatalog(value as PdfDictionary, old as PdfDictionary);
            }

            if (id == _form)
            {
                return ClassifyForm(value as PdfDictionary, old as PdfDictionary);
            }

            if (id == _fieldArray || _annotationArrays.Contains(id))
            {
                return ClassifyAppended(value as PdfArray, old as PdfArray);
            }

            if (_pages.Contains(id))
            {
                return ClassifyPage(value as PdfDictionary, old as PdfDictionary);
            }

            if (id == _permissions)
            {
                return ClassifyPermissionsObject(value as PdfDictionary, old as PdfDictionary, isAdded);
            }

            if (id == _securityStore)
            {
                return PdfModificationLevel.DocumentSecurity;
            }

            // Fields and widgets
            if (_fields.TryGetValue(id, out var field) || _widgets.TryGetValue(id, out field))
            {
                return ClassifyField(field, value as PdfDictionary, old as PdfDictionary);
            }

            return ClassifyByDictionaryRole(value, isAdded);
        }

        /// <summary>
        ///     Classifies a change of the permissions dictionary: an added one is a signature's only when it names this
        ///     revision's own first certification, a modified one is judged entry by entry.
        /// </summary>
        /// <param name="value">The new permissions dictionary.</param>
        /// <param name="old">The previous permissions dictionary.</param>
        /// <param name="isAdded">Whether the object was added (rather than modified).</param>
        /// <returns>The class.</returns>
        private PdfModificationLevel ClassifyPermissionsObject(PdfDictionary? value, PdfDictionary? old, bool isAdded)
        {
            if (!isAdded)
            {
                return ClassifyExistingPermissions(value, old);
            }

            return IsFirstCertification() ? PdfModificationLevel.Signatures : PdfModificationLevel.Other;
        }

        /// <summary>
        ///     Classifies a changed object that is not a known container or field by its own dictionary: a signature
        ///     value, a document timestamp, or an annotation.
        /// </summary>
        /// <remarks>
        ///     A signature value added by an update must sign that update; a copy of an earlier signature is not one.
        ///     Other dictionaries and streams have no role of their own.
        /// </remarks>
        /// <param name="value">The new object value.</param>
        /// <param name="isAdded">Whether the object was added (rather than modified).</param>
        /// <returns>The class, or null when the object has no role of its own.</returns>
        private PdfModificationLevel? ClassifyByDictionaryRole(PdfObject value, bool isAdded)
        {
            // Only dictionaries have a role of their own
            if (value is not PdfDictionary dictionary)
            {
                return null;
            }

            // A signature value or document timestamp counts only when this revision's own update signs it
            if (dictionary.Get(SignatureNames.Type) is PdfName type &&
                (type == SignatureNames.Sig || type == SignatureNames.DocTimeStamp))
            {
                if (!isAdded || !SignsThisRevision(dictionary))
                {
                    return PdfModificationLevel.Other;
                }

                return type == SignatureNames.Sig ? PdfModificationLevel.Signatures : PdfModificationLevel.DocumentSecurity;
            }

            // An annotation other than a signature widget
            if (IsAnnotation(dictionary) &&
                dictionary.Get(SignatureNames.Subtype) is PdfName subtype && subtype != SignatureNames.Widget)
            {
                return PdfModificationLevel.Annotations;
            }

            return null;
        }

        /// <summary>
        ///     Classifies a change of the catalog: only signature, permission, and security entries may change.
        /// </summary>
        /// <param name="value">The new catalog.</param>
        /// <param name="old">The previous catalog.</param>
        /// <returns>The class.</returns>
        private PdfModificationLevel ClassifyCatalog(PdfDictionary? value, PdfDictionary? old)
        {
            if (value is null || old is null)
            {
                return PdfModificationLevel.Other;
            }

            var level = PdfModificationLevel.None;
            foreach (var key in ChangedKeys(value, old))
            {
                if (key == SignatureNames.AcroForm)
                {
                    // A direct form is judged like an indirect one; a replaced reference is a new form
                    level = Max(level, value.Get(key) is PdfDictionary form
                        ? ClassifyForm(form, old.Get(key) as PdfDictionary)
                        : ClassifyNewForm(value.Get(key), old.Get(key)));
                }
                else if (key == SignatureNames.Perms)
                {
                    // Permissions may be added only by the first certification, with its own signature; never changed
                    // or removed afterwards. A first certification may also add /DocMDP to existing permissions
                    level = Max(level, ClassifyCatalogPermissions(value, old, key));
                }
                else
                {
                    level = Max(level, SecurityCatalogKeys.Contains(key)
                        ? PdfModificationLevel.DocumentSecurity
                        : PdfModificationLevel.Other);
                }
            }

            return level;
        }

        /// <summary>
        ///     Classifies a change of the catalog <c>/Perms</c> entry.
        /// </summary>
        /// <param name="value">The new catalog.</param>
        /// <param name="old">The previous catalog.</param>
        /// <param name="key">The <c>/Perms</c> key.</param>
        /// <returns>The class.</returns>
        private PdfModificationLevel ClassifyCatalogPermissions(PdfDictionary value, PdfDictionary old, PdfName key)
        {
            if (old.Get(key) is PdfDictionary oldPermissions && value.Get(key) is PdfDictionary newPermissions)
            {
                return ClassifyExistingPermissions(newPermissions, oldPermissions);
            }

            return !old.ContainsKey(key) && IsFirstCertification() ? PdfModificationLevel.Signatures : PdfModificationLevel.Other;
        }

        /// <summary>
        ///     Classifies a change of an existing permissions dictionary: only the first certification may add
        ///     <c>/DocMDP</c>, and nothing else may change or be removed.
        /// </summary>
        /// <param name="value">The new permissions.</param>
        /// <param name="old">The previous permissions.</param>
        /// <returns>The class.</returns>
        private PdfModificationLevel ClassifyExistingPermissions(PdfDictionary? value, PdfDictionary? old)
        {
            if (value is null || old is null)
            {
                return PdfModificationLevel.Other;
            }

            var changed = ChangedKeys(value, old).ToList();
            return changed.Count == 1 && changed[0] == SignatureNames.DocMDP && !old.ContainsKey(SignatureNames.DocMDP) &&
                   value.ContainsKey(SignatureNames.DocMDP) && IsFirstCertification()
                ? PdfModificationLevel.Signatures
                : PdfModificationLevel.Other;
        }

        /// <summary>
        ///     Classifies a catalog <c>/AcroForm</c> entry that now refers to another (new) form object.
        /// </summary>
        /// <param name="value">The new entry.</param>
        /// <param name="old">The previous entry.</param>
        /// <returns>The class.</returns>
        private static PdfModificationLevel ClassifyNewForm(PdfObject? value, PdfObject? old)
        {
            // Only adding a form where there was none is a signature change; the new form object is classified itself
            return old is null && value is PdfReference ? PdfModificationLevel.Signatures : PdfModificationLevel.Other;
        }

        /// <summary>
        ///     Classifies a change of the interactive form dictionary.
        /// </summary>
        /// <param name="value">The new form.</param>
        /// <param name="old">The previous form, or null when added.</param>
        /// <returns>The class.</returns>
        private PdfModificationLevel ClassifyForm(PdfDictionary? value, PdfDictionary? old)
        {
            if (value is null)
            {
                return PdfModificationLevel.Other;
            }

            old ??= [];
            var level = PdfModificationLevel.None;
            foreach (var key in ChangedKeys(value, old))
            {
                if (key == SignatureNames.Fields)
                {
                    level = Max(level, value.Get(key) is PdfArray fields
                        ? ClassifyAppended(fields, PreviousList(old.Get(key)))
                        : PdfModificationLevel.Other);
                }
                else if (key == SignatureNames.SigFlags)
                {
                    level = Max(level, PdfModificationLevel.Signatures);
                }
                else if (key == SignatureNames.DR || key == SignatureNames.NeedAppearances)
                {
                    level = Max(level, PdfModificationLevel.FormFilling);
                }
                else
                {
                    level = PdfModificationLevel.Other;
                }
            }

            return level;
        }

        /// <summary>
        ///     Classifies a change of a page: only its annotation list may change.
        /// </summary>
        /// <param name="value">The new page.</param>
        /// <param name="old">The previous page.</param>
        /// <returns>The class.</returns>
        private PdfModificationLevel ClassifyPage(PdfDictionary? value, PdfDictionary? old)
        {
            if (value is null || old is null)
            {
                return PdfModificationLevel.Other;
            }

            var level = PdfModificationLevel.None;
            foreach (var key in ChangedKeys(value, old))
            {
                level = Max(level, key == SignatureNames.Annots && value.Get(key) is PdfArray annotations
                    ? ClassifyAppended(annotations, PreviousList(old.Get(key)))
                    : PdfModificationLevel.Other);
            }

            return level;
        }

        /// <summary>
        ///     Classifies a change of a field list or annotation list: items may be appended (and annotations removed).
        /// </summary>
        /// <param name="value">The new list.</param>
        /// <param name="old">The previous list; empty when there was none; null when it was not a list.</param>
        /// <returns>The class of the most significant appended or removed item.</returns>
        private PdfModificationLevel ClassifyAppended(PdfArray? value, PdfArray? old)
        {
            if (value is null || old is null)
            {
                return PdfModificationLevel.Other;
            }

            var newIds = value.Select(IdOf).ToList();
            var oldIds = old.Select(IdOf).ToList();
            if (newIds.Contains(null) || oldIds.Contains(null))
            {
                // Direct annotations or fields cannot be tracked by identity
                return DeepEquals(value, old, 0, _budget) ? PdfModificationLevel.None : PdfModificationLevel.Other;
            }

            // Existing items keep their order and new items are appended; a reorder changes field and annotation order
            var retained = oldIds.Where(newIds.Contains).ToList();
            if (!newIds.Take(retained.Count).SequenceEqual(retained))
            {
                return PdfModificationLevel.Other;
            }

            // Removed items may only be annotations other than widgets; added items are classified by kind
            var level = PdfModificationLevel.None;
            foreach (var id in oldIds.Except(newIds))
            {
                level = Max(level, _before.GetObject(id!.Value) is PdfDictionary removed && IsAnnotation(removed) &&
                                   removed.Get(SignatureNames.Subtype) is PdfName subtype && subtype != SignatureNames.Widget
                    ? PdfModificationLevel.Annotations
                    : PdfModificationLevel.Other);
            }

            foreach (var id in newIds.Except(oldIds))
            {
                level = Max(level, ClassifyListItem(id!.Value));
            }

            return level;
        }

        /// <summary>
        ///     Resolves the previous value of a list entry.
        /// </summary>
        /// <param name="entry">The previous entry, or null when absent.</param>
        /// <returns>An empty list when absent, the list, or null when the entry was not a list.</returns>
        private PdfArray? PreviousList(PdfObject? entry) =>
            entry is null ? [] : _before.Resolve(entry) as PdfArray;

        /// <summary>
        ///     Classifies an item added to a field or annotation list.
        /// </summary>
        /// <param name="id">The item identity.</param>
        /// <returns>The class.</returns>
        private PdfModificationLevel ClassifyListItem(PdfObjectId id)
        {
            if (_fields.TryGetValue(id, out var field) || _widgets.TryGetValue(id, out field))
            {
                if (!field.IsSignature)
                {
                    return PdfModificationLevel.Other;
                }

                return IsDocumentTimestamp(field) ? PdfModificationLevel.DocumentSecurity : PdfModificationLevel.Signatures;
            }

            return _after.GetObject(id) is PdfDictionary annotation && IsAnnotation(annotation)
                ? PdfModificationLevel.Annotations
                : PdfModificationLevel.Other;
        }

        /// <summary>
        ///     Classifies a change of a field or widget dictionary.
        /// </summary>
        /// <param name="field">The field it belongs to.</param>
        /// <param name="value">The new dictionary.</param>
        /// <param name="old">The previous dictionary, or null when added.</param>
        /// <returns>The class.</returns>
        private PdfModificationLevel ClassifyField(SignatureFieldEntry field, PdfDictionary? value, PdfDictionary? old)
        {
            if (value is null)
            {
                return PdfModificationLevel.Other;
            }

            var signatureLevel = IsDocumentTimestamp(field) ? PdfModificationLevel.DocumentSecurity : PdfModificationLevel.Signatures;

            // A new signature field and widget; other new fields are not form filling
            if (old is null)
            {
                return ClassifyNewField(field, signatureLevel);
            }

            // An existing field may only change its value and appearance
            var keys = ChangedKeys(value, old).ToList();
            if (keys.Any(key => !FillKeys.Contains(key)))
            {
                return PdfModificationLevel.Other;
            }

            if (field.IsSignature)
            {
                return ClassifyExistingSignatureField(field, old, keys, signatureLevel);
            }

            if (keys.Count > 0)
            {
                ChangedFields.Add(field.FullName);
            }

            return PdfModificationLevel.FormFilling;
        }

        /// <summary>
        ///     Classifies a field or widget the revision added: only a signature field carrying this revision's own
        ///     signature (or none) is accepted, because other new fields are not form filling.
        /// </summary>
        /// <param name="field">The field it belongs to.</param>
        /// <param name="signatureLevel">The class of a signature of this kind: signature or document security.</param>
        /// <returns>The class.</returns>
        private PdfModificationLevel ClassifyNewField(SignatureFieldEntry field, PdfModificationLevel signatureLevel)
        {
            if (!field.IsSignature || !HasOwnValue(field))
            {
                return PdfModificationLevel.Other;
            }

            // Creating a field (or widget) is recorded apart from signing an existing one, because a certification
            // that permits form filling and signing does not permit new signature fields
            if (!IsDocumentTimestamp(field))
            {
                CreatedSignatureFields.Add(field.FullName);
            }

            AddSignedField(field);
            return signatureLevel;
        }

        /// <summary>
        ///     Classifies a change of an existing signature field whose changed keys are all value or appearance keys.
        /// </summary>
        /// <remarks>
        ///     A signature field may be signed once, by a signature of this update; an existing value must not change.
        ///     Only that empty-to-signed transition is a signature change.
        /// </remarks>
        /// <param name="field">The field it belongs to.</param>
        /// <param name="old">The previous dictionary.</param>
        /// <param name="keys">The changed keys.</param>
        /// <param name="signatureLevel">The class of a signature of this kind: signature or document security.</param>
        /// <returns>The class.</returns>
        private PdfModificationLevel ClassifyExistingSignatureField(
            SignatureFieldEntry field,
            PdfDictionary old,
            List<PdfName> keys,
            PdfModificationLevel signatureLevel)
        {
            var wasSigned = WasSigned(field, old);
            if (keys.Contains(SignatureNames.V))
            {
                if (wasSigned || !HasOwnValue(field))
                {
                    return PdfModificationLevel.Other;
                }

                AddSignedField(field);
                return signatureLevel;
            }

            // Rewriting the appearance of a signed field could disguise what was signed; of an empty field, it is
            // form filling
            return wasSigned ? PdfModificationLevel.Other : PdfModificationLevel.FormFilling;
        }

        /// <summary>
        ///     Determines whether a signature field already held a value before this revision.
        /// </summary>
        /// <param name="field">The field as of the new revision.</param>
        /// <param name="old">The previous version of the changed dictionary.</param>
        /// <returns><see langword="true"/> when the field or its inherited value was set before.</returns>
        private bool WasSigned(SignatureFieldEntry field, PdfDictionary old)
        {
            if (old.Get(SignatureNames.V) is not (null or PdfNull))
            {
                return true;
            }

            _beforeFields ??= SignatureFieldReader.ReadFields(_before, out _);
            return _beforeFields.Any(item => item.FullName == field.FullName && item.Value is not null and not PdfNull);
        }

        /// <summary>
        ///     Records a signature field that was added or signed, once.
        /// </summary>
        /// <param name="field">The field.</param>
        private void AddSignedField(SignatureFieldEntry field) => AddedSignatureFields.Add(field.FullName);

        /// <summary>
        ///     Determines whether a signature field's value, if it has one, is a signature that this revision added and
        ///     that signs this revision.
        /// </summary>
        /// <param name="field">The signature field.</param>
        /// <returns><see langword="true"/> for an empty field or a value of this revision's own signature.</returns>
        private bool HasOwnValue(SignatureFieldEntry field)
        {
            if (field.Value is null or PdfNull)
            {
                return true;
            }

            return field.ValueId is { } id && _revision.DefinedObjects.Contains(id) &&
                   field.ValueDictionary is { } signature && SignsThisRevision(signature);
        }

        /// <summary>
        ///     Determines, once, whether the catalog permissions of the new revision name a first certification that this
        ///     revision makes.
        /// </summary>
        /// <remarks>
        ///     ISO 32000-2 §12.8.2.2 makes the certification (DocMDP) signature the first signed field of a document, and
        ///     the permissions it is named in are part of what it signs. Permissions added by an update therefore belong
        ///     to that update only when <c>/Perms /DocMDP</c> refers to a signature dictionary the update added, that
        ///     signs the update, declares a DocMDP transform with a valid level, and is the value of a signature field,
        ///     and when no field held a signature before the update. Anything else (permissions naming an earlier
        ///     approval signature, a signature that is not the first, or a dictionary without a DocMDP transform) would
        ///     let an unsigned update change what an earlier signature is reported to be.
        /// </remarks>
        /// <returns><see langword="true"/> when the permissions name this revision's own first certification.</returns>
        private bool IsFirstCertification() => _isFirstCertification ??= CheckFirstCertification();

        /// <summary>
        ///     Checks whether the catalog permissions of the new revision name a first certification that this revision
        ///     makes.
        /// </summary>
        /// <returns><see langword="true"/> when they do.</returns>
        private bool CheckFirstCertification()
        {
            // The named dictionary is new in this revision
            if (SignatureFieldReader.GetDocMdpId(_after) is not { } id ||
                !_revision.DefinedObjects.Contains(id) ||
                _before.GetObject(id) is not PdfNull)
            {
                return false;
            }

            // It is a signature (not a document timestamp) that signs this revision and declares a DocMDP level
            if (_after.GetObject(id) is not PdfDictionary signature ||
                (signature.Get(SignatureNames.Type) is PdfName type && type != SignatureNames.Sig) ||
                !SignsThisRevision(signature) ||
                SignatureFieldReader.GetDeclaredCertificationLevel(_after, signature) is null)
            {
                return false;
            }

            // A signature field holds it, and no field held a signature before
            return _fields.Values.Concat(_widgets.Values).Any(field => field.IsSignature && field.ValueId == id) &&
                   !SignatureFieldReader.ReadFields(_before, out _)
                       .Any(field => field.IsSignature && field.Value is not null and not PdfNull);
        }

        /// <summary>
        ///     Determines whether a signature or document timestamp dictionary's byte range ends with this revision.
        /// </summary>
        /// <param name="signature">The dictionary.</param>
        /// <returns><see langword="true"/> when the byte range is four non-negative integers ending at the revision's end.</returns>
        private bool SignsThisRevision(PdfDictionary signature)
        {
            if (_after.Resolve(signature.Get(SignatureNames.ByteRange)) is not PdfArray { Count: 4 } array ||
                array.Any(item => item is not PdfInteger { Value: >= 0 }))
            {
                return false;
            }

            var gapEnd = ((PdfInteger)array[2]).Value;
            var tail = ((PdfInteger)array[3]).Value;
            if (gapEnd > _data.Length || tail > _data.Length - gapEnd)
            {
                return false;
            }

            return SignatureByteRange.FindRevision(_data.Span, [_revision], gapEnd + tail) == _revision.Index;
        }

        /// <summary>
        ///     Lists the keys whose values differ between two dictionaries.
        /// </summary>
        /// <param name="value">The new dictionary.</param>
        /// <param name="old">The previous dictionary.</param>
        /// <returns>The changed keys.</returns>
        private IEnumerable<PdfName> ChangedKeys(PdfDictionary value, PdfDictionary old) =>
            value.Keys.Concat(old.Keys).Distinct().Where(key => !DeepEquals(value.Get(key), old.Get(key), 0, _budget));

        /// <summary>
        ///     Determines whether a signature field holds a document timestamp.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <returns><see langword="true"/> for a document timestamp.</returns>
        private static bool IsDocumentTimestamp(SignatureFieldEntry field) =>
            field.ValueDictionary?.Get(SignatureNames.Type) is PdfName type && type == SignatureNames.DocTimeStamp;

        /// <summary>
        ///     Determines whether a dictionary is an annotation.
        /// </summary>
        /// <param name="dictionary">The dictionary.</param>
        /// <returns><see langword="true"/> when typed as an annotation or holding a subtype and rectangle.</returns>
        private static bool IsAnnotation(PdfDictionary dictionary) =>
            (dictionary.Get(SignatureNames.Type) is PdfName type && type == SignatureNames.Annot) ||
            (dictionary.ContainsKey(SignatureNames.Subtype) && dictionary.ContainsKey(SignatureNames.Rect));

        /// <summary>
        ///     Gets the identity of a reference.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The identity, or null when the value is not a reference.</returns>
        private static PdfObjectId? IdOf(PdfObject? value) => value is PdfReference reference ? reference.Id : null;
    }
}
