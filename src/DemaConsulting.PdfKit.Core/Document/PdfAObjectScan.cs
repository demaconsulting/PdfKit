using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Scans the objects reachable from the catalog and the document information for content that PDF/A forbids and for
///     fonts that do not meet its requirements; used by <see cref="PdfAChecker"/>.
/// </summary>
/// <remarks>
///     <para>
///         The scan walks every dictionary, stream dictionary, and array once (a stack, not recursion, so nesting depth
///         is not limited), up to a fixed number of objects. Streams are not decoded. It reports each font once with the
///         problem found, and each other kind of problem once per document with a count or a name, so that a document
///         with thousands of affected streams gives one issue. Objects that cannot be loaded are skipped. Single use,
///         not thread-safe.
///     </para>
/// </remarks>
internal sealed class PdfAObjectScan
{
    /// <summary>
    ///     The most objects the scan visits.
    /// </summary>
    private const int MaxObjects = 2_000_000;

    /// <summary>
    ///     The named actions that PDF/A allows.
    /// </summary>
    private static readonly HashSet<string> AllowedNamedActions = new(StringComparer.Ordinal)
    {
        "NextPage", "PrevPage", "FirstPage", "LastPage",
    };

    /// <summary>
    ///     The annotation types that are recognized as annotations even in a dictionary without <c>/Type /Annot</c>,
    ///     because no other kind of dictionary has such a subtype.
    /// </summary>
    private static readonly HashSet<string> UntypedAnnotations = new(StringComparer.Ordinal)
    {
        "Sound", "Movie", "Screen", "3D", "RichMedia",
    };

    /// <summary>
    ///     The document.
    /// </summary>
    private readonly PdfDocument _document;

    /// <summary>
    ///     The profile of the level that is checked.
    /// </summary>
    private readonly PdfAProfile _profile;

    /// <summary>
    ///     Receives the problems.
    /// </summary>
    private readonly List<PdfAIssue> _issues;

    /// <summary>
    ///     The objects visited.
    /// </summary>
    private readonly HashSet<PdfObjectId> _seen = [];

    /// <summary>
    ///     The objects still to visit.
    /// </summary>
    private readonly Stack<PdfObject> _pending = new();

    /// <summary>
    ///     The names of the actions found that PDF/A names as forbidden for the level, or a named action other than page navigation.
    /// </summary>
    private readonly SortedSet<string> _actions = new(StringComparer.Ordinal);

    /// <summary>
    ///     The action types found that ISO 32000 does not define (the level allows only the types of its allow-list).
    /// </summary>
    private readonly SortedSet<string> _unknownActions = new(StringComparer.Ordinal);

    /// <summary>
    ///     The objects whose action has been checked, so that a chain of actions that loops ends.
    /// </summary>
    private readonly HashSet<PdfObjectId> _actionIds = [];

    /// <summary>
    ///     The action dictionaries that have been checked (compared by reference), so that an action that is found by its
    ///     place and by its type is counted once.
    /// </summary>

    private readonly HashSet<PdfDictionary> _checkedActions = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The number of action dictionaries that have no action type (<c>/S</c>).
    /// </summary>
    private int _actionsWithoutType;

    /// <summary>
    ///     The types of the forbidden annotations found.
    /// </summary>
    private readonly SortedSet<string> _annotations = new(StringComparer.Ordinal);

    /// <summary>
    ///     The names of the additional-actions keys found that the level does not allow, such as <c>O</c> or <c>C</c>.
    /// </summary>
    private readonly SortedSet<string> _additionalActionKeys = new(StringComparer.Ordinal);

    /// <summary>
    ///     The number of pages with additional actions.
    /// </summary>
    private int _pageActions;

    /// <summary>
    ///     The number of streams with a forbidden filter.
    /// </summary>
    private int _forbiddenFilters;

    /// <summary>
    ///     The number of streams that use the <c>BrotliDecode</c> filter, which no PDF/A level allows.
    /// </summary>
    private int _brotliStreams;

    /// <summary>
    ///     The number of streams with external content.
    /// </summary>
    private int _externalStreams;

    /// <summary>
    ///     The number of graphics states with a transfer function.
    /// </summary>
    private int _transferFunctions;

    /// <summary>
    ///     The number of streams with the JPXDecode filter, counted only for a level that forbids it.
    /// </summary>
    private int _jpxStreams;

    /// <summary>
    ///     The number of file specifications with an embedded file stream (<c>/EF</c>), counted only for a level that forbids them.
    /// </summary>
    private int _embeddedFileSpecifications;

    /// <summary>
    ///     A value indicating whether a name dictionary has an <c>/EmbeddedFiles</c> entry.
    /// </summary>
    private bool _hasEmbeddedFilesTree;

    /// <summary>
    ///     The number of widget annotations and form fields with actions, counted only for a level that forbids them.
    /// </summary>
    private int _formFieldActions;

    /// <summary>
    ///     The kinds of transparency found, such as <c>a soft mask</c>, counted only for a level that forbids transparency.
    /// </summary>
    private readonly SortedSet<string> _transparency = new(StringComparer.Ordinal);

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfAObjectScan"/> class.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="profile">The profile of the level that is checked.</param>
    /// <param name="issues">Receives the problems.</param>
    internal PdfAObjectScan(PdfDocument document, PdfAProfile profile, List<PdfAIssue> issues)
    {
        _document = document;
        _profile = profile;
        _issues = issues;
    }

    /// <summary>
    ///     Scans the document and adds the problems found to the issue list.
    /// </summary>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    internal void Run()
    {
        _pending.Push(_document.Catalog);
        CheckAdditionalActionKeys(_document.Catalog);
        if (_document.Trailer.Get(PdfNames.Info) is { } info)
        {
            _pending.Push(info);
        }

        while (_pending.Count > 0 && _seen.Count <= MaxObjects)
        {
            Visit(_pending.Pop());
        }

        Report();
    }

    /// <summary>
    ///     Visits one object: checks it and queues what it contains.
    /// </summary>
    /// <param name="value">The object.</param>
    private void Visit(PdfObject value)
    {
        if (value is PdfReference reference)
        {
            if (!_seen.Add(reference.Id) || TryResolve(reference) is not { } resolved)
            {
                return;
            }

            value = resolved;
        }

        switch (value)
        {
            case PdfStream stream:
                CheckStream(stream.Dictionary);
                VisitDictionary(stream.Dictionary);
                break;
            case PdfDictionary dictionary:
                VisitDictionary(dictionary);
                break;
            case PdfArray array:
                foreach (var item in array)
                {
                    _pending.Push(item);
                }

                break;
            default:
                break;
        }
    }

    /// <summary>
    ///     Checks a dictionary and queues its values.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    private void VisitDictionary(PdfDictionary dictionary)
    {
        var type = NameOf(dictionary, "Type");
        var subtype = NameOf(dictionary, "Subtype");
        if (type == "Font" && subtype is "Type0" or "Type1" or "TrueType" or "MMType1")
        {
            CheckFont(dictionary);
        }

        CheckActions(dictionary, type);
        if (type is null or "ExtGState")
        {
            CheckTransfer(dictionary);
        }

        if (type == "Page" && _profile.ForbidsPageAdditionalActions && dictionary.ContainsKey("AA"))
        {
            _pageActions++;
        }

        if (type == "Page")
        {
            CheckAdditionalActionKeys(dictionary);
        }

        if (_profile.ForbidsTransparency)
        {
            CheckTransparency(dictionary, type, subtype);
        }

        if (_profile.ForbidsEmbeddedFiles)
        {
            CheckEmbeddedFiles(dictionary, type);
        }

        if (_profile.ForbidsFormFieldActions && IsFormFieldWithActions(dictionary, subtype))
        {
            _formFieldActions++;
        }

        CheckAnnotations(dictionary, type, subtype);
        foreach (var (_, value) in dictionary)
        {
            _pending.Push(value);
        }
    }

    /// <summary>
    ///     Records the transparency a dictionary uses: an image soft mask, a graphics state with a soft mask, a blend
    ///     mode other than Normal or Compatible, or a constant alpha other than 1.0 (also of an annotation), and a page
    ///     or a form with a transparency group.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="type">The <c>/Type</c> name of the dictionary, or null.</param>
    /// <param name="subtype">The <c>/Subtype</c> name of the dictionary, or null.</param>
    private void CheckTransparency(PdfDictionary dictionary, string? type, string? subtype)
    {
        if (subtype == "Image" && TryResolve(dictionary.Get("SMask")) is not (null or PdfNull))
        {
            _transparency.Add("an image soft mask (/SMask)");
        }

        if ((type is null or "ExtGState") && subtype is null)
        {
            if (TryResolve(dictionary.Get("SMask")) is { } mask && mask is not (PdfNull or PdfName { Value: "None" }))
            {
                _transparency.Add("a graphics state soft mask (/SMask)");
            }

            if (FirstName(TryResolve(dictionary.Get("BM"))) is { } blend && blend is not ("Normal" or "Compatible"))
            {
                _transparency.Add($"the blend mode {blend} (/BM)");
            }

            if (HasAlpha(dictionary, "ca"))
            {
                _transparency.Add("a nonstroking alpha other than 1.0 (/ca)");
            }
        }

        // The stroking alpha of a graphics state and the opacity of an annotation (6.4-5 and 6.5.3-1)
        if ((type is null or "ExtGState" or "Annot") && HasAlpha(dictionary, "CA"))
        {
            _transparency.Add("a stroking alpha or annotation opacity other than 1.0 (/CA)");
        }

        if (TryResolve(dictionary.Get("Group")) is PdfDictionary group && NameOf(group, "S") == "Transparency")
        {
            _transparency.Add("a transparency group (/Group)");
        }
    }

    /// <summary>
    ///     Gets the name that a blend mode value is: the name itself, or the first name of an array.
    /// </summary>
    /// <param name="value">The resolved value of <c>/BM</c>, or null.</param>
    /// <returns>The name's text, or null when the value is not a name or an array that starts with one.</returns>
    private string? FirstName(PdfObject? value) => value switch
    {
        PdfName name => name.Value,
        PdfArray { Count: > 0 } array => TryResolve(array[0]) is PdfName first ? first.Value : null,
        _ => null,
    };

    /// <summary>
    ///     Determines whether a dictionary has a constant alpha entry with a value other than 1.0.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The key: <c>CA</c> or <c>ca</c>.</param>
    /// <returns><see langword="true"/> when the entry is a number other than 1.0.</returns>
    private bool HasAlpha(PdfDictionary dictionary, string key) =>
        TryResolve(dictionary.Get(key)) is PdfNumber number && Math.Abs(number.ToDouble() - 1.0) > 1e-9;

    /// <summary>
    ///     Records an embedded file: a file specification with <c>/EF</c>, or a name dictionary with <c>/EmbeddedFiles</c>.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="type">The <c>/Type</c> name of the dictionary, or null.</param>
    private void CheckEmbeddedFiles(PdfDictionary dictionary, string? type)
    {
        if ((type is null or "Filespec") && TryResolve(dictionary.Get("EF")) is PdfDictionary)
        {
            _embeddedFileSpecifications++;
        }

        if (dictionary.ContainsKey("EmbeddedFiles"))
        {
            _hasEmbeddedFilesTree = true;
        }
    }

    /// <summary>
    ///     Determines whether a dictionary is a widget annotation or a form field that has actions.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="subtype">The <c>/Subtype</c> name of the dictionary, or null.</param>
    /// <returns><see langword="true"/> when the dictionary has <c>/AA</c> and is a field or widget, or is a widget with <c>/A</c>.</returns>
    private static bool IsFormFieldWithActions(PdfDictionary dictionary, string? subtype) =>
        (subtype == "Widget" && (dictionary.ContainsKey("A") || dictionary.ContainsKey("AA")))
        || (dictionary.ContainsKey("FT") && dictionary.ContainsKey("AA"));

    /// <summary>
    ///     Checks whether a dictionary is an annotation of a type that the level does not allow, and the annotations a
    ///     dictionary lists in <c>/Annots</c> (a page).
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="type">The <c>/Type</c> name of the dictionary, or null.</param>
    /// <param name="subtype">The <c>/Subtype</c> name of the dictionary, or null.</param>
    private void CheckAnnotations(PdfDictionary dictionary, string? type, string? subtype)
    {
        if (subtype is not null && (type == "Annot" || (type is null && UntypedAnnotations.Contains(subtype))))
        {
            CheckAnnotationType(subtype);
            if (subtype != "Widget")
            {
                CheckAdditionalActionKeys(dictionary);
            }
        }

        if (TryResolve(dictionary.Get("Annots")) is not PdfArray annotations)
        {
            return;
        }

        foreach (var item in annotations)
        {
            if (TryResolve(item) is PdfDictionary annotation && NameOf(annotation, "Subtype") is { } annotationSubtype)
            {
                CheckAnnotationType(annotationSubtype);
                if (annotationSubtype != "Widget")
                {
                    CheckAdditionalActionKeys(annotation);
                }
            }
        }
    }

    /// <summary>
    ///     Records the keys of the additional-actions dictionary (<c>/AA</c>) of the catalog, a page, or an annotation
    ///     other than a widget that the level does not allow; does nothing for a level that does not limit the keys.
    /// </summary>
    /// <param name="owner">The catalog, page, or annotation dictionary.</param>
    private void CheckAdditionalActionKeys(PdfDictionary owner)
    {
        if (_profile.AllowedAdditionalActionKeys is not { } allowed || TryResolve(owner.Get("AA")) is not PdfDictionary actions)
        {
            return;
        }

        foreach (var key in actions.Keys.Where(key => !allowed.Contains(key.Value)))
        {
            _additionalActionKeys.Add(key.Value);
        }
    }

    /// <summary>
    ///     Records an annotation subtype that the level does not allow.
    /// </summary>
    /// <param name="subtype">The annotation subtype.</param>
    private void CheckAnnotationType(string subtype)
    {
        if (!_profile.AllowedAnnotations.Contains(subtype))
        {
            _annotations.Add(subtype);
        }
    }

    /// <summary>
    ///     Checks the filters and the external references of a stream dictionary.
    /// </summary>
    /// <param name="dictionary">The stream dictionary.</param>
    private void CheckStream(PdfDictionary dictionary)
    {
        if (dictionary.ContainsKey("F") || dictionary.ContainsKey("FFilter") || dictionary.ContainsKey("FDecodeParms"))
        {
            _externalStreams++;
        }

        var filters = _document.Resolve(dictionary.Get(PdfNames.Filter));
        var names = filters switch
        {
            PdfName single => [single.Value],
            PdfArray array => array.Select(item => (_document.Resolve(item) as PdfName)?.Value).OfType<string>().ToList(),
            _ => new List<string>(),
        };
        if (names.Contains("LZWDecode") || names.Contains("Crypt"))
        {
            _forbiddenFilters++;
        }

        if (names.Contains("BrotliDecode"))
        {
            _brotliStreams++;
        }

        if (_profile.ForbidsJpx && names.Contains("JPXDecode"))
        {
            _jpxStreams++;
        }
    }

    /// <summary>
    ///     Checks the actions a dictionary is, and the actions it holds: its <c>/JS</c> entry, the dictionary itself when it
    ///     is an action, and the actions in its <c>/A</c>, <c>/AA</c>, and <c>/OpenAction</c> entries.
    /// </summary>
    /// <remarks>
    ///     The action types of a level are an allow-list (as in veraPDF), so an action must be found where veraPDF finds
    ///     it: a dictionary with <c>/Type /Action</c> or with a known action type in <c>/S</c> anywhere, and the value
    ///     of <c>/A</c> of an annotation, an outline item, or a form field (not of a structure element, whose
    ///     <c>/A</c> holds attributes), of each entry of an additional-actions dictionary (<c>/AA</c>), of
    ///     <c>/OpenAction</c>, and of <c>/Next</c> of an action. Any other dictionary that has an <c>/S</c> entry (a
    ///     structure element, a transparency group) is not an action.
    /// </remarks>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="type">The <c>/Type</c> name of the dictionary, or null.</param>
    private void CheckActions(PdfDictionary dictionary, string? type)
    {
        if (dictionary.ContainsKey("JS") && !_profile.AllowedActions.Contains("JavaScript"))
        {
            _actions.Add("JavaScript");
        }

        if (type == "Action" || (ActionTypeOf(dictionary) is { } actionType && PdfAProfile.KnownActions.Contains(actionType)))
        {
            CheckActionValue(dictionary, true);
        }

        // The /A entry of a structure element holds attributes, and that of a movie annotation an activation dictionary
        var isActionOwner = !dictionary.ContainsKey("S") && NameOf(dictionary, "Subtype") != "Movie"
            && (dictionary.ContainsKey("Subtype") || dictionary.ContainsKey("Title") || dictionary.ContainsKey("FT") || dictionary.ContainsKey("T"));
        if (isActionOwner)
        {
            CheckActionValue(dictionary.Get("A"), false);
        }

        if (TryResolve(dictionary.Get("AA")) is PdfDictionary triggers)
        {
            foreach (var (_, trigger) in triggers)
            {
                CheckActionValue(trigger, false);
            }
        }

        CheckActionValue(dictionary.Get("OpenAction"), false);
    }

    /// <summary>
    ///     Checks the action a value is, and the actions that follow it (<c>/Next</c>, a dictionary or an array of them).
    /// </summary>
    /// <param name="value">The object or reference of the action, or null.</param>
    /// <param name="allowArray"><see langword="true"/> when an array is a list of actions (the value of <c>/Next</c>); an array in <c>/OpenAction</c> is a destination.</param>
    private void CheckActionValue(PdfObject? value, bool allowArray)
    {
        if (value is null)
        {
            return;
        }

        // A stack, not recursion: a chain of actions can be as long as the file
        var pending = new Stack<(PdfObject Value, bool Arrays)>();
        pending.Push((value, allowArray));
        while (pending.Count > 0)
        {
            var (current, arrays) = pending.Pop();
            if (current is PdfReference reference && !_actionIds.Add(reference.Id))
            {
                continue;
            }

            switch (TryResolve(current))
            {
                case PdfDictionary action:
                    CheckAction(action);
                    if (action.Get("Next") is { } next)
                    {
                        pending.Push((next, true));
                    }

                    break;
                case PdfArray list when arrays:
                    foreach (var item in list)
                    {
                        pending.Push((item, false));
                    }

                    break;
                default:
                    break;
            }
        }
    }

    /// <summary>
    ///     Checks one action dictionary against the action types the level allows.
    /// </summary>
    /// <param name="action">The action dictionary.</param>
    private void CheckAction(PdfDictionary action)
    {
        // An action is found by its place and by its type, and counts once
        if (!_checkedActions.Add(action))
        {
            return;
        }

        var actionType = ActionTypeOf(action);
        if (actionType is null)
        {
            _actionsWithoutType++;
            return;
        }

        if (!_profile.AllowedActions.Contains(actionType))
        {
            (PdfAProfile.KnownActions.Contains(actionType) ? _actions : _unknownActions).Add(actionType);
        }
        else if (actionType == "Named" && NameOf(action, "N") is { } named && !AllowedNamedActions.Contains(named))
        {
            _actions.Add($"Named {named}");
        }
    }

    /// <summary>
    ///     Gets the action type (<c>/S</c>) of a dictionary.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <returns>The name of the action type, or null when <c>/S</c> is missing or not a name.</returns>
    private string? ActionTypeOf(PdfDictionary dictionary) => TryResolve(dictionary.Get("S")) is PdfName name ? name.Value : null;

    /// <summary>
    ///     Counts a graphics state dictionary with a transfer function other than the default.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    private void CheckTransfer(PdfDictionary dictionary)
    {
        var transfer = _document.Resolve(dictionary.Get("TR"));
        var transfer2 = _document.Resolve(dictionary.Get("TR2"));
        var hasTransfer = transfer is not (null or PdfNull) && transfer is not PdfName { Value: "Identity" or "Default" };
        var hasTransfer2 = transfer2 is not (null or PdfNull) && transfer2 is not PdfName { Value: "Default" };
        if (hasTransfer || hasTransfer2)
        {
            _transferFunctions++;
        }
    }

    /// <summary>
    ///     Checks a font dictionary: the font program must be embedded and, for levels A and U, the text must map to
    ///     Unicode.
    /// </summary>
    /// <param name="dictionary">The font dictionary.</param>
    private void CheckFont(PdfDictionary dictionary)
    {
        PdfDocumentFont font;
        try
        {
            font = PdfDocumentFont.Load(dictionary, _document);
        }
        catch (PdfException)
        {
            return;
        }

        if (font.Program is null)
        {
            _issues.Add(new PdfAIssue(
                PdfAIssueKind.FontNotEmbedded,
                $"The font {font.BaseFontName} is not embedded; PDF/A requires every font program to be embedded (use PdfEmbeddedFont, not a standard font)."));
        }

        if (_profile.RequiresUnicode && !font.HasToUnicode && NeedsUnicodeMapping(font, dictionary))
        {
            _issues.Add(new PdfAIssue(
                PdfAIssueKind.MissingUnicodeMapping,
                $"The font {font.BaseFontName} has no usable /ToUnicode map and no standard encoding; PDF/A levels A and U require a Unicode mapping for all text."));
        }
    }

    /// <summary>
    ///     Determines whether a font without a ToUnicode map lacks another Unicode mapping: a composite font needs a map
    ///     unless it uses a predefined CMap other than the identity ones, and a simple font needs one unless it is not
    ///     symbolic and names a standard encoding.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="dictionary">The font dictionary.</param>
    /// <returns><see langword="true"/> when the font has no Unicode mapping.</returns>
    private bool NeedsUnicodeMapping(PdfDocumentFont font, PdfDictionary dictionary)
    {
        var encoding = _document.Resolve(dictionary.Get("Encoding"));
        if (font.IsComposite)
        {
            return encoding is not PdfName { Value: { } cmap } || cmap.StartsWith("Identity", StringComparison.Ordinal);
        }

        var standard = encoding switch
        {
            PdfName { Value: "WinAnsiEncoding" or "MacRomanEncoding" or "MacExpertEncoding" or "StandardEncoding" } => true,
            PdfDictionary details => NameOf(details, "BaseEncoding") is not null,
            _ => false,
        };
        return font.IsSymbolic || !standard;
    }

    /// <summary>
    ///     Adds the problem for the transparency found, one issue per kind of transparency.
    /// </summary>
    private void ReportTransparency()
    {
        foreach (var kind in _transparency)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, $"The document uses transparency ({kind}), which {_profile.PartName} forbids."));
        }
    }

    /// <summary>
    ///     Adds the problem for embedded files, one issue however many files there are.
    /// </summary>
    private void ReportEmbeddedFiles()
    {
        if (!_profile.ForbidsEmbeddedFiles)
        {
            return;
        }

        // Files that the embedded file builder has not written into the name tree yet are embedded files as well
        if (_embeddedFileSpecifications > 0 || _hasEmbeddedFilesTree || _document.EmbeddedFiles.Count > 0)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, $"The document has embedded files (an /EmbeddedFiles name tree or a file specification with /EF), which {_profile.PartName} forbids."));
        }
    }

    /// <summary>
    ///     Adds the problems counted during the scan.
    /// </summary>
    private void Report()
    {
        foreach (var action in _actions)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenAction, $"The document uses the {action} action, which PDF/A forbids."));
        }

        var allowedActions = string.Join(", ", _profile.AllowedActions.Order(StringComparer.Ordinal));
        foreach (var action in _unknownActions)
        {
            _issues.Add(new PdfAIssue(
                PdfAIssueKind.ForbiddenAction,
                $"The document uses an action of the unknown type {PdfEmbeddedFiles.Shorten(action)}; {_profile.PartName} allows only the action types {allowedActions} ({_profile.ActionClause})."));
        }

        if (_actionsWithoutType > 0)
        {
            _issues.Add(new PdfAIssue(
                PdfAIssueKind.ForbiddenAction,
                $"{_actionsWithoutType} action dictionary(ies) have no action type (/S); {_profile.PartName} allows only the action types {allowedActions} ({_profile.ActionClause})."));
        }

        foreach (var annotation in _annotations)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, $"The document has {annotation} annotations, which {_profile.PartName} does not allow."));
        }

        if (_pageActions > 0)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, $"{_pageActions} page(s) have additional actions (/AA), which {_profile.PartName} forbids."));
        }

        if (_additionalActionKeys.Count > 0 && _profile.AllowedAdditionalActionKeys is { } allowedKeys)
        {
            var found = string.Join(", ", _additionalActionKeys);
            var allowed = string.Join(", ", allowedKeys);
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, $"The additional actions (/AA) of the catalog, a page, or an annotation have the keys {found}; {_profile.PartName} allows only {allowed}."));
        }

        if (_forbiddenFilters > 0)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFilter, $"{_forbiddenFilters} stream(s) use the LZWDecode or Crypt filter, which PDF/A forbids."));
        }

        if (_brotliStreams > 0)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFilter, $"{_brotliStreams} stream(s) use the BrotliDecode filter, which is not part of ISO 32000 and which {_profile.PartName} forbids."));
        }

        if (_jpxStreams > 0)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFilter, $"{_jpxStreams} stream(s) use the JPXDecode filter, which {_profile.PartName} forbids because PDF 1.4 has no JPEG 2000 compression."));
        }

        ReportTransparency();
        ReportEmbeddedFiles();
        if (_formFieldActions > 0)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, $"{_formFieldActions} widget annotation(s) or form field(s) have actions (/A or /AA), which {_profile.PartName} forbids."));
        }

        if (_externalStreams > 0)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ExternalContent, $"{_externalStreams} stream(s) refer to external content (/F, /FFilter, or /FDecodeParms), which PDF/A forbids."));
        }

        if (_transferFunctions > 0)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, $"{_transferFunctions} graphics state(s) set a transfer function (/TR or /TR2 other than Default), which PDF/A forbids."));
        }
    }

    /// <summary>
    ///     Resolves an object, treating one that cannot be loaded as missing.
    /// </summary>
    /// <param name="value">The object or reference, or null.</param>
    /// <returns>The object, or null when there is none or it cannot be loaded.</returns>
    private PdfObject? TryResolve(PdfObject? value)
    {
        if (value is null)
        {
            return null;
        }

        try
        {
            return _document.Resolve(value);
        }
        catch (PdfException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Gets the value of a name entry.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The key.</param>
    /// <returns>The name's text, or null when the entry is missing or not a name.</returns>
    private static string? NameOf(PdfDictionary dictionary, string key) =>
        dictionary.Get(key) is PdfName name ? name.Value : null;
}
