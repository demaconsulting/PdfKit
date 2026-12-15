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
    ///     The action types that PDF/A forbids.
    /// </summary>
    private static readonly HashSet<string> ForbiddenActions = new(StringComparer.Ordinal)
    {
        "JavaScript", "Launch", "Sound", "Movie", "ResetForm", "ImportData", "Hide", "SetOCGState", "Rendition", "Trans", "GoTo3DView",
    };

    /// <summary>
    ///     The named actions that PDF/A allows.
    /// </summary>
    private static readonly HashSet<string> AllowedNamedActions = new(StringComparer.Ordinal)
    {
        "NextPage", "PrevPage", "FirstPage", "LastPage",
    };

    /// <summary>
    ///     The annotation types that PDF/A forbids.
    /// </summary>
    private static readonly HashSet<string> ForbiddenAnnotations = new(StringComparer.Ordinal)
    {
        "Sound", "Movie", "Screen", "3D", "RichMedia",
    };

    /// <summary>
    ///     The document.
    /// </summary>
    private readonly PdfDocument _document;

    /// <summary>
    ///     Whether the fonts need a Unicode mapping (levels A and U).
    /// </summary>
    private readonly bool _requiresUnicode;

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
    ///     The names of the forbidden actions found.
    /// </summary>
    private readonly SortedSet<string> _actions = new(StringComparer.Ordinal);

    /// <summary>
    ///     The types of the forbidden annotations found.
    /// </summary>
    private readonly SortedSet<string> _annotations = new(StringComparer.Ordinal);

    /// <summary>
    ///     The number of streams with a forbidden filter.
    /// </summary>
    private int _forbiddenFilters;

    /// <summary>
    ///     The number of streams with external content.
    /// </summary>
    private int _externalStreams;

    /// <summary>
    ///     The number of graphics states with a transfer function.
    /// </summary>
    private int _transferFunctions;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfAObjectScan"/> class.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="requiresUnicode">Whether the fonts need a Unicode mapping.</param>
    /// <param name="issues">Receives the problems.</param>
    internal PdfAObjectScan(PdfDocument document, bool requiresUnicode, List<PdfAIssue> issues)
    {
        _document = document;
        _requiresUnicode = requiresUnicode;
        _issues = issues;
    }

    /// <summary>
    ///     Scans the document and adds the problems found to the issue list.
    /// </summary>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    internal void Run()
    {
        _pending.Push(_document.Catalog);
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

        CheckAction(dictionary);
        if (type is null or "ExtGState")
        {
            CheckTransfer(dictionary);
        }

        if (subtype is not null && ForbiddenAnnotations.Contains(subtype) && (type is null or "Annot"))
        {
            _annotations.Add(subtype);
        }

        foreach (var (_, value) in dictionary)
        {
            _pending.Push(value);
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
    }

    /// <summary>
    ///     Checks whether a dictionary is an action that PDF/A forbids, or holds JavaScript.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    private void CheckAction(PdfDictionary dictionary)
    {
        if (dictionary.ContainsKey("JS"))
        {
            _actions.Add("JavaScript");
        }

        var actionType = NameOf(dictionary, "S");
        if (actionType is null)
        {
            return;
        }

        if (ForbiddenActions.Contains(actionType))
        {
            _actions.Add(actionType);
        }
        else if (actionType == "Named" && NameOf(dictionary, "N") is { } named && !AllowedNamedActions.Contains(named))
        {
            _actions.Add($"Named {named}");
        }
    }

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

        if (_requiresUnicode && !dictionary.ContainsKey("ToUnicode") && NeedsUnicodeMapping(font, dictionary))
        {
            _issues.Add(new PdfAIssue(
                PdfAIssueKind.MissingUnicodeMapping,
                $"The font {font.BaseFontName} has no /ToUnicode map and no standard encoding; PDF/A levels A and U require a Unicode mapping for all text."));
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
    ///     Adds the problems counted during the scan.
    /// </summary>
    private void Report()
    {
        foreach (var action in _actions)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenAction, $"The document uses the {action} action, which PDF/A forbids."));
        }

        foreach (var annotation in _annotations)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, $"The document has {annotation} annotations, which PDF/A forbids."));
        }

        if (_forbiddenFilters > 0)
        {
            _issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFilter, $"{_forbiddenFilters} stream(s) use the LZWDecode or Crypt filter, which PDF/A forbids."));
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
    ///     Resolves a reference, treating one that cannot be loaded as missing.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <returns>The object, or null when it cannot be loaded.</returns>
    private PdfObject? TryResolve(PdfReference reference)
    {
        try
        {
            return _document.Resolve(reference);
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
