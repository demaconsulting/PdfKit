using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The interactive form (AcroForm) of a document: its fields, their values and widgets, and the form-level
///     settings, read from the catalog's <c>/AcroForm</c> dictionary (ISO 32000-2 §12.7).
/// </summary>
/// <remarks>
///     <para>
///         A form lets a person fill in a document: text fields, check boxes, radio buttons, lists, and signature
///         fields. A program that extracts what was filled in, or that prepares a form's text for search, reads the
///         fields' values here instead of interpreting the page: <see cref="PdfDocument.Form"/> returns the snapshot of
///         a document, which is not present (<see cref="IsPresent"/> is false) when the document has no form. The fields form a tree (<see cref="PdfFormField"/>) whose
///         terminal fields are shown on pages by widgets (<see cref="PdfFormWidget"/>); the type, flags, value, and
///         other attributes are inherited down the tree, and the properties return the effective values.
///     </para>
///     <para>
///         <b>What is read.</b> <see cref="Fields"/> lists every node of the tree depth first in tree order (a kid
///         with a name <c>/T</c> is a child field, a kid without one is a widget of its parent); <see cref="RootFields"/>
///         the fields of the form's <c>/Fields</c> array; <see cref="TerminalFields"/> the fields that hold values.
///         <see cref="FindField"/> finds a field by its full name and <see cref="FindWidget"/> a widget by its object.
///         <see cref="NeedAppearances"/>, <see cref="DefaultAppearance"/>, <see cref="Quadding"/>,
///         <see cref="DefaultResources"/>, and <see cref="SignatureFlags"/> are the form's own entries. The
///         appearances of widgets are not interpreted; XFA data is not read.
///     </para>
///     <para>
///         <b>Hostile files.</b> The reader never throws for malformed data and cannot be made to loop or to allocate
///         without bound: the tree is walked iteratively without recursion; a node reached a second time (a cycle, or a
///         kid listed under two parents) is skipped; and the depth (64), the number of fields (10,000), widgets per field
///         (1,000), entries examined (200,000), options per list (10,000), and the length of a value (1 MiB of text) are
///         bounded. A damaged or limited part is skipped and reported in <see cref="Issues"/>, with
///         <see cref="IsTruncated"/> set when a limit cut the reading short. Reading throws only
///         <see cref="ObjectDisposedException"/> when the document has been disposed.
///     </para>
///     <para>
///         <b>Thread safety: snapshot-safe, not immutable.</b> The snapshot is read once, when first requested, and does not
///         follow later edits of the catalog. Every member may be used from several threads, but <see cref="Issues"/> may
///         grow when a widget's page is looked up, so the issues of a snapshot are final only when no lookup is
///         running. <see cref="Dictionary"/> and the
///         dictionaries of fields and widgets are the document's own mutable dictionaries. Instances are created only by
///         the library. The signing library reads signature fields with its own reader, which needs the raw
///         signature dictionaries and the field lock rules; this type exposes <see cref="PdfFormField.Dictionary"/> and
///         <see cref="PdfFormField.ObjectId"/> so that the two can be joined.
///     </para>
/// </remarks>
public sealed partial class PdfForm
{
    /// <summary>
    ///     The deepest nesting of fields that is read; deeper fields are skipped and reported.
    /// </summary>
    internal const int MaxDepth = 64;

    /// <summary>
    ///     The largest number of fields read.
    /// </summary>
    internal const int MaxFields = 10_000;

    /// <summary>
    ///     The largest number of widgets read for one field.
    /// </summary>
    internal const int MaxWidgetsPerField = 1_000;

    /// <summary>
    ///     The largest number of entries of <c>/Fields</c> and <c>/Kids</c> arrays examined in all, whatever they hold.
    /// </summary>
    internal const int MaxEntries = 200_000;

    /// <summary>
    ///     The largest number of options (or selected values) read from one list.
    /// </summary>
    internal const int MaxOptions = 10_000;

    /// <summary>
    ///     The largest length of a value in characters (and of a decoded value stream in bytes).
    /// </summary>
    internal const int MaxValueLength = 1_048_576;

    /// <summary>
    ///     The longest partial name kept, in characters.
    /// </summary>
    internal const int MaxPartialNameLength = 1_024;

    /// <summary>
    ///     The longest full name returned, in characters.
    /// </summary>
    internal const int MaxFullNameLength = 4_096;

    /// <summary>
    ///     The largest number of issues kept; later ones are replaced by one issue that says so.
    /// </summary>
    internal const int MaxIssues = 100;

    /// <summary>
    ///     The largest number of page annotation entries looked at when widgets are matched to pages.
    /// </summary>
    internal const int MaxAnnotationScanEntries = 1_000_000;

    /// <summary>
    ///     The document the form belongs to, which resolves references and lists pages.
    /// </summary>
    private readonly PdfDocument _document;

    /// <summary>
    ///     The issues found, guarded by <see cref="_issueLock"/>.
    /// </summary>
    private readonly List<PdfIssue> _issues = [];

    /// <summary>
    ///     The messages of the issues found, so that a defect met again is reported once.
    /// </summary>
    private readonly HashSet<string> _issueMessages = new(StringComparer.Ordinal);

    /// <summary>
    ///     Guards the issue list, which page lookups can append to.
    /// </summary>
    private readonly Lock _issueLock = new();

    /// <summary>
    ///     Guards the lazily built lookup tables.
    /// </summary>
    private readonly Lock _lookupLock = new();

    /// <summary>
    ///     The widgets by the identifier of their object.
    /// </summary>
    private readonly Dictionary<PdfObjectId, PdfFormWidget> _widgetsById = [];

    /// <summary>
    ///     The fields by full name, built on first use.
    /// </summary>
    private Dictionary<string, PdfFormField>? _fieldsByName;

    /// <summary>
    ///     The widgets by their annotation dictionary (compared by reference), built on first use.
    /// </summary>
    private Dictionary<PdfDictionary, PdfFormWidget>? _widgetsByDictionary;

    /// <summary>
    ///     The page index of each annotation dictionary the pages list, built on first use.
    /// </summary>
    private Dictionary<PdfDictionary, int>? _annotationPages;

    /// <summary>
    ///     Whether the issue that says the issue budget is spent was added.
    /// </summary>
    private bool _issuesFull;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfForm"/> class by reading the <c>/AcroForm</c> dictionary.
    /// </summary>
    /// <param name="dictionary">The <c>/AcroForm</c> dictionary.</param>
    /// <param name="document">The document the form belongs to.</param>
    /// <param name="isPresent">Whether the dictionary is the document's own <c>/AcroForm</c> dictionary.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfForm(PdfDictionary dictionary, PdfDocument document, bool isPresent = true)
    {
        _document = document;
        Dictionary = dictionary;
        IsPresent = isPresent;

        // A document without a form has an empty one: nothing is read, so there is no defect to report
        if (!isPresent)
        {
            Fields = [];
            RootFields = [];
            TerminalFields = [];
            return;
        }

        // The form's own entries; the fields inherit the default appearance and quadding from them
        NeedAppearances = ReadEntry(dictionary, "NeedAppearances", document) is PdfBoolean { Value: true };
        DefaultAppearance = (ReadEntry(dictionary, "DA", document) as PdfString)?.ToText();
        Quadding = ReadQuadding(ReadEntry(dictionary, "Q", document)) ?? 0;
        DefaultResources = ReadEntry(dictionary, "DR", document) as PdfDictionary;
        SignatureFlags = ReadEntry(dictionary, "SigFlags", document) is PdfInteger { Value: >= int.MinValue and <= int.MaxValue } flags
            ? (int)flags.Value
            : 0;

        // Then the field tree
        var (all, roots) = ReadFieldTree(dictionary);
        Fields = all;
        RootFields = roots;
        TerminalFields = all.Where(field => field.IsTerminal).ToArray();
        FilledFieldCount = TerminalFields.Count(field =>
            field.FieldType is not (PdfFormFieldType.PushButton or PdfFormFieldType.Signature) && field.HasValue);
        SignedFieldCount = TerminalFields.Count(field => field.IsSigned);
    }

    /// <summary>
    ///     Gets whether the document has an interactive form: the catalog has an <c>/AcroForm</c> dictionary.
    /// </summary>
    /// <remarks>
    ///     A document without a form has a form that is not present: it has no fields, no widgets, and no issues,
    ///     <see cref="Dictionary"/> is an empty dictionary that is not stored in the document, and the settings have
    ///     their defaults. <see cref="PdfDocument.Form"/> is never null.
    /// </remarks>
    public bool IsPresent { get; }

    /// <summary>
    ///     Gets the <c>/AcroForm</c> dictionary as stored in the document.
    /// </summary>
    /// <remarks>
    ///     The document's live dictionary: a direct edit is saved, and this form, a snapshot read once per document
    ///     instance, does not change with it (save and open the result to read the form again).
    /// </remarks>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets every field of the form, non-terminal fields included, depth first in tree order.
    /// </summary>
    public IReadOnlyList<PdfFormField> Fields { get; }

    /// <summary>
    ///     Gets the fields of the form's <c>/Fields</c> array, in order: the roots of the field tree.
    /// </summary>
    public IReadOnlyList<PdfFormField> RootFields { get; }

    /// <summary>
    ///     Gets the terminal fields (those that have no child fields and hold values), in tree order.
    /// </summary>
    public IReadOnlyList<PdfFormField> TerminalFields { get; }

    /// <summary>
    ///     Gets whether the form asks a viewer to regenerate the appearances of its fields (<c>/NeedAppearances</c>), so
    ///     that the stored appearances may not show the current values.
    /// </summary>
    public bool NeedAppearances { get; }

    /// <summary>
    ///     Gets the form's default appearance string (<c>/DA</c>), the font and color operators fields without their own
    ///     use; null when there is none.
    /// </summary>
    public string? DefaultAppearance { get; }

    /// <summary>
    ///     Gets the form's default quadding (<c>/Q</c>): 0 for left-aligned, 1 for centered, 2 for right-aligned text;
    ///     0 when there is none or the value is out of range.
    /// </summary>
    public int Quadding { get; }

    /// <summary>
    ///     Gets the form's default resources (<c>/DR</c>), which hold the fonts that default appearances name; null when
    ///     there are none.
    /// </summary>
    public PdfDictionary? DefaultResources { get; }

    /// <summary>
    ///     Gets the signature flags (<c>/SigFlags</c>) as written: bit 1 says the document has signatures and bit 2 that
    ///     it must be saved incrementally; 0 when missing.
    /// </summary>
    public int SignatureFlags { get; }

    /// <summary>
    ///     Gets the number of terminal fields that have a value, push buttons and signature fields not counted (see
    ///     <see cref="SignedFieldCount"/>): text and choice fields with a value and buttons that are on.
    /// </summary>
    public int FilledFieldCount { get; }

    /// <summary>
    ///     Gets the number of terminal signature fields that hold a signature dictionary.
    /// </summary>
    public int SignedFieldCount { get; }

    /// <summary>
    ///     Gets whether a limit cut the reading short, so that <see cref="Fields"/> is incomplete or a value or name was
    ///     cut. Whenever it is set, <see cref="Issues"/> has an issue of kind
    ///     <see cref="PdfIssueKind.LimitReached"/> that says which limit.
    /// </summary>
    public bool IsTruncated { get; private set; }

    /// <summary>
    ///     Gets the defects found while reading the form, in the order found: those of kind
    ///     <see cref="PdfIssueKind.FormDefect"/>, and <see cref="PdfIssueKind.LimitReached"/> for a
    ///     limit with <see cref="PdfIssue.LimitName"/> <c>FormFieldDepth</c>, <c>FormFields</c>,
    ///     <c>FormEntries</c>, <c>FormWidgets</c>, <c>FormOptions</c>, <c>FormValueLength</c>, <c>FormNameLength</c>,
    ///     <c>FormFullNameLength</c>, or
    ///     <c>FormAnnotationScan</c>; empty when there are none.
    /// </summary>
    /// <remarks>
    ///     A snapshot is returned on each call. Each distinct message is reported once. At most 100 defects are kept,
    ///     followed by one issue that says so; issues that report a limit are always kept.
    /// </remarks>
    public IReadOnlyList<PdfIssue> Issues
    {
        get
        {
            lock (_issueLock)
            {
                return _issues.ToArray();
            }
        }
    }

    /// <summary>
    ///     Gets the resolver of the document's references.
    /// </summary>
    internal IPdfObjectResolver Resolver => _document;

    /// <summary>
    ///     Finds a field by its full name.
    /// </summary>
    /// <remarks>
    ///     The comparison is ordinal. When a damaged form has two fields with the same full name, the first in tree
    ///     order is returned. The lookup table is built on the first call.
    /// </remarks>
    /// <param name="fullName">The full name: the partial names joined with periods; must not be null.</param>
    /// <returns>The field, or null when no field has that name.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="fullName"/> is null.</exception>
    public PdfFormField? FindField(string fullName)
    {
        ArgumentNullException.ThrowIfNull(fullName);
        lock (_lookupLock)
        {
            if (_fieldsByName is null)
            {
                var byName = new Dictionary<string, PdfFormField>(Fields.Count, StringComparer.Ordinal);
                foreach (var field in Fields)
                {
                    byName.TryAdd(field.FullName, field);
                }

                _fieldsByName = byName;
            }

            return _fieldsByName.GetValueOrDefault(fullName);
        }
    }

    /// <summary>
    ///     Finds a widget by the identifier of its annotation object.
    /// </summary>
    /// <param name="widgetId">The identifier of the widget object.</param>
    /// <returns>The widget, or null when no widget of the form is that object.</returns>
    public PdfFormWidget? FindWidget(PdfObjectId widgetId) => _widgetsById.GetValueOrDefault(widgetId);

    /// <summary>
    ///     Finds the widget whose annotation dictionary is the given instance, so that a page annotation can be tied to
    ///     its field whether or not the widget is an indirect object.
    /// </summary>
    /// <remarks>
    ///     The comparison is by reference: the document hands out one dictionary instance per object, so the widget of
    ///     the form and the annotation read from the page share it. The lookup table is built on the first call.
    /// </remarks>
    /// <param name="dictionary">The annotation dictionary.</param>
    /// <returns>The widget, or null when no widget of the form has that dictionary.</returns>
    internal PdfFormWidget? FindWidgetByDictionary(PdfDictionary dictionary)
    {
        lock (_lookupLock)
        {
            if (_widgetsByDictionary is null)
            {
                var byDictionary = new Dictionary<PdfDictionary, PdfFormWidget>(ReferenceEqualityComparer.Instance);
                foreach (var widget in Fields.SelectMany(field => field.Widgets))
                {
                    byDictionary.TryAdd(widget.Dictionary, widget);
                }

                _widgetsByDictionary = byDictionary;
            }

            return _widgetsByDictionary.GetValueOrDefault(dictionary);
        }
    }

    /// <summary>
    ///     Reads the form of a catalog.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="document">The document the catalog belongs to.</param>
    /// <returns>The form; a form that is not present (see <see cref="IsPresent"/>) when the catalog has no <c>/AcroForm</c> dictionary.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static PdfForm Read(PdfDictionary catalog, PdfDocument document) =>
        ReadEntry(catalog, "AcroForm", document) is PdfDictionary dictionary
            ? new PdfForm(dictionary, document)
            : CreateAbsent(document);

    /// <summary>
    ///     Creates the form of a document that has none.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>A form that is not present.</returns>
    internal static PdfForm CreateAbsent(PdfDocument document) => new(new PdfDictionary(), document, isPresent: false);

    /// <summary>
    ///     Reads an entry of a dictionary, resolved.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The entry name.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>
    ///     The resolved value, or null when the entry is missing, is the null object, or cannot be loaded.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static PdfObject? ReadEntry(PdfDictionary dictionary, string key, IPdfObjectResolver resolver) =>
        NameTreeReader.TryResolve(dictionary.Get(key), resolver) is { } value and not PdfNull ? value : null;

    /// <summary>
    ///     Reads a quadding value.
    /// </summary>
    /// <param name="value">The resolved <c>/Q</c> value, or null.</param>
    /// <returns>0, 1, or 2; null when the value is missing or out of range.</returns>
    internal static int? ReadQuadding(PdfObject? value) =>
        value is PdfInteger { Value: >= 0 and <= 2 } quadding ? (int)quadding.Value : null;

    /// <summary>
    ///     Finds the page with the given index.
    /// </summary>
    /// <param name="index">The zero-based page index.</param>
    /// <returns>The page, or null when the index is out of range or the page tree cannot be read.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfPage? FindPage(int index)
    {
        try
        {
            var pages = _document.Pages;
            return index >= 0 && index < pages.Count ? pages[index] : null;
        }
        catch (PdfException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Finds the page that shows a widget.
    /// </summary>
    /// <param name="widget">The widget.</param>
    /// <returns>The zero-based page index, or null when no page shows the widget.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal int? FindWidgetPage(PdfFormWidget widget)
    {
        // The widget's own page entry is the cheap answer when it names a page of the document
        if (ReadEntry(widget.Dictionary, "P", _document) is PdfDictionary page)
        {
            try
            {
                if (_document.FindPageIndex(page) is { } index)
                {
                    return index;
                }
            }
            catch (PdfException)
            {
                // A page tree that cannot be read has no page for the widget either way
                return null;
            }
        }

        // Otherwise the page whose annotations list the widget, from one scan shared by all widgets
        lock (_lookupLock)
        {
            _annotationPages ??= ScanAnnotationPages();
            return _annotationPages.TryGetValue(widget.Dictionary, out var scanned) ? scanned : null;
        }
    }

    /// <summary>
    ///     Maps each annotation dictionary the pages list to the index of its page, within a budget of entries.
    /// </summary>
    /// <returns>The map; the first page that lists a dictionary wins.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private Dictionary<PdfDictionary, int> ScanAnnotationPages()
    {
        var map = new Dictionary<PdfDictionary, int>(ReferenceEqualityComparer.Instance);
        IReadOnlyList<PdfPage> pages;
        try
        {
            pages = _document.Pages;
        }
        catch (PdfException)
        {
            return map;
        }

        var budget = MaxAnnotationScanEntries;
        foreach (var page in pages)
        {
            if (NameTreeReader.TryResolve(page.Dictionary.Get(PdfNames.Annots), _document) is not PdfArray annotations)
            {
                continue;
            }

            for (var index = 0; index < annotations.Count; index++)
            {
                if (--budget < 0)
                {
                    AddLimitIssue("The pages list more annotations than are searched for the pages of widgets; later widgets may have no page.", "FormAnnotationScan", MaxAnnotationScanEntries);
                    return map;
                }

                if (NameTreeReader.TryResolve(annotations[index], _document) is PdfDictionary annotation)
                {
                    map.TryAdd(annotation, page.Index);
                }
            }
        }

        return map;
    }

    /// <summary>
    ///     Records a defect of the form.
    /// </summary>
    /// <param name="message">The description; a message already recorded is not recorded again.</param>
    private void AddIssue(string message) => Record(IssueFactory.CreateFormDefect(message));

    /// <summary>
    ///     Records that a limit cut the reading short.
    /// </summary>
    /// <param name="message">The description; a message already recorded is not recorded again.</param>
    /// <param name="limitName">The name of the limit.</param>
    /// <param name="limitValue">The value of the limit.</param>
    private void AddLimitIssue(string message, string limitName, long limitValue)
    {
        IsTruncated = true;
        Record(IssueFactory.CreateLimitReached(message, limitName, limitValue, null, null));
    }

    /// <summary>
    ///     Adds an issue to the list, once per message and within the budget.
    /// </summary>
    /// <remarks>
    ///     The budget applies to defects. An issue that reports a limit is always kept (there is a fixed, small number of
    ///     distinct limit messages), so that a truncated form always says why, however many defects came first.
    /// </remarks>
    /// <param name="issue">The issue.</param>
    private void Record(PdfIssue issue)
    {
        lock (_issueLock)
        {
            var isLimit = issue.Kind == PdfIssueKind.LimitReached;
            if ((_issuesFull && !isLimit) || !_issueMessages.Add(issue.Message))
            {
                return;
            }

            if (_issues.Count >= MaxIssues && !isLimit)
            {
                _issuesFull = true;
                _issues.Add(IssueFactory.CreateFormDefect($"More than {MaxIssues} form issues were found; later ones are not recorded."));
                return;
            }

            _issues.Add(issue);
        }
    }
}
