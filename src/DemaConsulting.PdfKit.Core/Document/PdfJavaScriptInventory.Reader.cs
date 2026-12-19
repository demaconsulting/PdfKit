using System.Globalization;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <content>
///     The read that finds the scripts of a document.
/// </content>
public sealed partial class PdfJavaScriptInventory
{
    /// <summary>
    ///     The longest script name or trigger kept, in characters.
    /// </summary>
    private const int MaxNameLength = 1_024;

    /// <summary>
    ///     Where an action was found, shared by every script of one action chain.
    /// </summary>
    /// <param name="Location">The location kind.</param>
    /// <param name="Name">The name-tree key, or null.</param>
    /// <param name="PageIndex">The zero-based index of the page, or null.</param>
    /// <param name="FieldName">The fully qualified field name, or null when it is not known yet or not a field.</param>
    /// <param name="Annotation">The annotation dictionary whose widget names the field, or null.</param>
    private sealed record Place(
        PdfJavaScriptLocation Location,
        string? Name = null,
        int? PageIndex = null,
        string? FieldName = null,
        PdfDictionary? Annotation = null);

    /// <summary>
    ///     Reads the places of one document that can hold a script, once for each call of
    ///     <see cref="Read(PdfDocument, PdfJavaScriptInventoryOptions, CancellationToken)"/>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The read visits the name tree, the open action, the catalog's additional actions, then each page (its
    ///         additional actions and its annotations), then the form fields that no page annotation represents. Each
    ///         action is followed along <c>/Next</c> with an explicit stack and a set of the objects of the chain, so
    ///         neither a cycle nor deep nesting can loop or overflow the caller's stack. Every step spends the node
    ///         budget, and the read ends when the budget or the script limit is spent.
    ///     </para>
    ///     <para>
    ///         Not thread-safe; one instance serves one call.
    ///     </para>
    /// </remarks>
    /// <param name="document">The document; resolves every reference.</param>
    /// <param name="options">The limits.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    private sealed class Walker(PdfDocument document, PdfJavaScriptInventoryOptions options, CancellationToken cancellationToken)
    {
        /// <summary>
        ///     The mask of the node count at which the cancellation token is polled: every 256 nodes.
        /// </summary>
        private const long PollMask = 255;

        /// <summary>
        ///     The issues found, bounded and de-duplicated.
        /// </summary>
        private readonly IssueLog _log = new(IssueFactory.CreateJavaScriptDefect, "JavaScript");

        /// <summary>
        ///     The scripts, in the order found.
        /// </summary>
        private readonly List<PdfJavaScript> _scripts = [];

        /// <summary>
        ///     The annotation dictionaries read, compared by identity (the document caches its objects), so that an
        ///     annotation listed twice, and a field that is also a widget, are read once.
        /// </summary>
        private readonly HashSet<PdfDictionary> _annotations = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        ///     The nodes spent so far.
        /// </summary>
        private long _spent;

        /// <summary>
        ///     Whether the read is over: the node budget or the script limit is spent, and the limit was reported.
        /// </summary>
        private bool _stopped;

        /// <summary>
        ///     Reads every place and builds the snapshot.
        /// </summary>
        /// <param name="pages">The pages of the document.</param>
        /// <returns>The inventory.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
        public PdfJavaScriptInventory Run(IReadOnlyList<PdfPage> pages)
        {
            ReadCatalog();
            for (var index = 0; index < pages.Count && !_stopped; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ReadPage(index, pages[index]);
            }

            if (!_stopped)
            {
                ReadFormFields();
            }

            return new PdfJavaScriptInventory(_scripts.ToArray(), _log.IsTruncated, _log.Snapshot());
        }

        /// <summary>
        ///     Spends one node of the budget.
        /// </summary>
        /// <returns><see langword="false"/> when the read is over.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
        private bool Spend()
        {
            if (_stopped)
            {
                return false;
            }

            if (++_spent > options.MaxNodes)
            {
                _stopped = true;
                _log.AddLimit(
                    $"The read spent its budget of {options.MaxNodes.ToString(CultureInfo.InvariantCulture)} nodes; the scripts after it are not listed.",
                    nameof(PdfJavaScriptInventoryOptions.MaxNodes),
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
        ///     Reads the places of the catalog: the name tree, the open action, and the additional actions.
        /// </summary>
        private void ReadCatalog()
        {
            PdfDictionary catalog;
            try
            {
                catalog = document.Catalog;
            }
            catch (PdfException)
            {
                // A catalog that cannot be loaded holds no script that can be found
                _log.AddDefect("The document catalog cannot be read; the scripts of the document are not listed.");
                return;
            }

            ReadNameTree(catalog);
            if (!_stopped && catalog.Get("OpenAction") is { } openAction)
            {
                // A destination array is not an action
                ReadAction(openAction, new Place(PdfJavaScriptLocation.DocumentOpenAction), null, destinationAllowed: true);
            }

            if (!_stopped)
            {
                ReadAdditional(catalog.Get("AA"), new Place(PdfJavaScriptLocation.DocumentAdditionalAction));
            }
        }

        /// <summary>
        ///     Reads the scripts of the catalog's <c>/Names</c> <c>/JavaScript</c> name tree.
        /// </summary>
        /// <param name="catalog">The catalog.</param>
        private void ReadNameTree(PdfDictionary catalog)
        {
            if (Try(catalog.Get("Names")) is not PdfDictionary names || names.Get("JavaScript") is not { } root)
            {
                return;
            }

            // The tree read honors the caller's work bound and token: it may not read more entries than the node
            // budget allows (and never more than the shared name-tree limit), and it polls the token as it goes
            var treeBudget = (int)Math.Min(NameTreeReader.MaxNodes, Math.Max(1, options.MaxNodes - _spent));
            var pairs = NameTreeReader.ReadAll(root, document, treeBudget, out var cutoff, cancellationToken);
            if (cutoff.HasFlag(NameTreeReader.Cutoffs.Entries))
            {
                if (treeBudget < NameTreeReader.MaxNodes)
                {
                    // The caller's budget ended the read; nothing after the tree is read either
                    _stopped = true;
                    _log.AddLimit(
                        $"The read spent its budget of {options.MaxNodes.ToString(CultureInfo.InvariantCulture)} nodes; the scripts after it are not listed.",
                        nameof(PdfJavaScriptInventoryOptions.MaxNodes),
                        options.MaxNodes);
                }
                else
                {
                    _log.AddLimit(
                        $"The JavaScript name tree has more than {NameTreeReader.MaxNodes.ToString(CultureInfo.InvariantCulture)} entries; later scripts are not listed.",
                        "JavaScriptNameTreeEntries",
                        NameTreeReader.MaxNodes);
                }
            }

            if (cutoff.HasFlag(NameTreeReader.Cutoffs.Depth))
            {
                _log.AddLimit(
                    $"The JavaScript name tree is nested deeper than {NameTreeReader.MaxDepth.ToString(CultureInfo.InvariantCulture)} levels; the scripts below that depth are not listed.",
                    "JavaScriptNameTreeDepth",
                    NameTreeReader.MaxDepth);
            }

            foreach (var (key, value) in pairs)
            {
                if (_stopped)
                {
                    return;
                }

                var name = key is PdfString text ? text.ToText() : ((PdfName)key).Value;
                ReadAction(value, new Place(PdfJavaScriptLocation.DocumentNameTree, CutName(name)), null, destinationAllowed: false);
            }
        }

        /// <summary>
        ///     Reads one page: its additional actions and its annotations.
        /// </summary>
        /// <param name="pageIndex">The zero-based page index.</param>
        /// <param name="page">The page.</param>
        private void ReadPage(int pageIndex, PdfPage page)
        {
            ReadAdditional(page.Dictionary.Get("AA"), new Place(PdfJavaScriptLocation.PageAdditionalAction, PageIndex: pageIndex));
            if (_stopped)
            {
                return;
            }

            var entry = Try(page.Dictionary.Get("Annots"));
            if (entry is null or PdfNull)
            {
                return;
            }

            if (entry is not PdfArray annotations)
            {
                _log.AddDefect("The /Annots entry of a page is not an array; its annotations are not read.");
                return;
            }

            foreach (var item in annotations)
            {
                // Spending first keeps a page full of annotations bounded
                if (!Spend())
                {
                    return;
                }

                var resolved = Try(item);
                if (resolved is null or PdfNull)
                {
                    continue;
                }

                if (resolved is not PdfDictionary annotation)
                {
                    _log.AddDefect("An entry of the /Annots array of a page is not a dictionary; it is ignored.");
                    continue;
                }

                // An annotation that is listed twice is read once
                if (!_annotations.Add(annotation))
                {
                    continue;
                }

                var place = new Place(PdfJavaScriptLocation.AnnotationAction, PageIndex: pageIndex, Annotation: annotation);
                ReadAction(annotation.Get("A"), place, null, destinationAllowed: false);
                ReadAdditional(annotation.Get("AA"), place with { Location = PdfJavaScriptLocation.AnnotationAdditionalAction });
                if (_stopped)
                {
                    return;
                }
            }
        }

        /// <summary>
        ///     Reads the additional actions of the form fields that no page annotation represents.
        /// </summary>
        private void ReadFormFields()
        {
            var form = document.Form;

            // A form that was read in part may have fields that were not examined
            if (form.IsTruncated)
            {
                var reason = form.Issues.FirstOrDefault(issue => issue.Kind == PdfIssueKind.LimitReached);
                _log.AddLimit(
                    "The interactive form was read only in part; the fields beyond its limit are not examined for scripts.",
                    reason?.LimitName ?? "FormFields",
                    reason?.LimitValue ?? PdfForm.MaxFields);
            }

            foreach (var field in form.Fields)
            {
                if (!Spend())
                {
                    return;
                }

                // A field that is also a widget on a page was read with the page's annotations
                if (_annotations.Contains(field.Dictionary))
                {
                    continue;
                }

                ReadAdditional(field.Dictionary.Get("AA"), new Place(PdfJavaScriptLocation.FormFieldAdditionalAction, FieldName: field.FullName));
            }
        }

        /// <summary>
        ///     Reads an additional-actions dictionary: each of its entries is an action that starts a chain.
        /// </summary>
        /// <param name="entry">The <c>/AA</c> entry: a dictionary or a reference to it; may be null.</param>
        /// <param name="place">Where the dictionary was found.</param>
        private void ReadAdditional(PdfObject? entry, Place place)
        {
            var resolved = Try(entry);
            if (resolved is null or PdfNull)
            {
                return;
            }

            if (resolved is not PdfDictionary additional)
            {
                _log.AddDefect("An /AA additional-actions entry is not a dictionary; it is ignored.");
                return;
            }

            foreach (var (key, value) in additional)
            {
                if (!Spend())
                {
                    return;
                }

                ReadAction(value, place, CutName(key.Value), destinationAllowed: false);
            }
        }

        /// <summary>
        ///     Reads an action and the actions that follow it along <c>/Next</c>, and lists the JavaScript ones.
        /// </summary>
        /// <param name="entry">The action: a dictionary or a reference to it.</param>
        /// <param name="place">Where the action was found.</param>
        /// <param name="trigger">The key of the additional-actions dictionary that holds it, or null.</param>
        /// <param name="destinationAllowed">Whether an array is a destination (the open action) rather than a defect.</param>
        private void ReadAction(PdfObject? entry, Place place, string? trigger, bool destinationAllowed)
        {
            // The objects of this chain: an action or array met twice ends that branch
            var visited = new HashSet<PdfObject>(ReferenceEqualityComparer.Instance);
            var stack = new Stack<(PdfObject? Value, bool Chained)>();
            stack.Push((entry, false));
            while (stack.Count > 0 && !_stopped)
            {
                var (value, chained) = stack.Pop();
                var resolved = Try(value);
                if (resolved is null or PdfNull)
                {
                    continue;
                }

                // A /Next array lists several actions; an array as the open action is a destination
                if (resolved is PdfArray array)
                {
                    if (chained)
                    {
                        // An array met twice ends that branch; the first element is pushed last so that it is read first
                        if (visited.Add(array))
                        {
                            for (var index = array.Count - 1; index >= 0; index--)
                            {
                                stack.Push((array[index], true));
                            }
                        }
                    }
                    else if (!destinationAllowed)
                    {
                        _log.AddDefect("An action entry is an array, not a dictionary; it is ignored.");
                    }

                    continue;
                }

                if (resolved is not PdfDictionary action)
                {
                    _log.AddDefect("An action entry is not a dictionary; it is ignored.");
                    continue;
                }

                if (!visited.Add(action))
                {
                    _log.AddDefect("A /Next chain of actions returns to an action it already visited; the chain is not followed again.");
                    continue;
                }

                if (!Spend())
                {
                    return;
                }

                if (IsJavaScript(action))
                {
                    AddScript(action, (value as PdfReference)?.Id, place, trigger, chained);
                }

                if (action.Get("Next") is { } next)
                {
                    stack.Push((next, true));
                }
            }
        }

        /// <summary>
        ///     Determines whether an action is JavaScript: its type is <c>/JavaScript</c> or it has a <c>/JS</c> entry.
        /// </summary>
        /// <param name="action">The action dictionary.</param>
        /// <returns><see langword="true"/> for a JavaScript action.</returns>
        private bool IsJavaScript(PdfDictionary action) =>
            action.ContainsKey("JS") || (Try(action.Get("S")) as PdfName)?.Value == "JavaScript";

        /// <summary>
        ///     Lists a JavaScript action, unless the limit of scripts is reached.
        /// </summary>
        /// <param name="action">The action dictionary.</param>
        /// <param name="id">The identifier of the action object, or null when it is direct.</param>
        /// <param name="place">Where the action was found.</param>
        /// <param name="trigger">The additional-actions key, or null.</param>
        /// <param name="chained">Whether the action was reached through <c>/Next</c>.</param>
        private void AddScript(PdfDictionary action, PdfObjectId? id, Place place, string? trigger, bool chained)
        {
            // The first script beyond the limit ends the read; the scripts listed are complete
            if (_scripts.Count >= options.MaxScripts)
            {
                _stopped = true;
                _log.AddLimit(
                    $"The document has more than {options.MaxScripts.ToString(CultureInfo.InvariantCulture)} scripts; the rest are not listed.",
                    nameof(PdfJavaScriptInventoryOptions.MaxScripts),
                    options.MaxScripts);
                return;
            }

            var (source, isTruncated) = ReadSource(action);
            _scripts.Add(new PdfJavaScript
            {
                Location = place.Location,
                Trigger = trigger,
                Name = place.Name,
                PageIndex = place.PageIndex,
                FieldName = place.FieldName ?? FindFieldName(place.Annotation),
                Source = source,
                IsSourceTruncated = isTruncated,
                IsChained = chained,
                ObjectId = id,
            });
        }

        /// <summary>
        ///     Finds the fully qualified name of the form field whose widget is an annotation.
        /// </summary>
        /// <param name="annotation">The annotation dictionary, or null.</param>
        /// <returns>The field name; null when the annotation is not a widget of the form.</returns>
        private string? FindFieldName(PdfDictionary? annotation) =>
            annotation is null ? null : document.Form.FindWidgetByDictionary(annotation)?.Field.FullName;

        /// <summary>
        ///     Reads the source text of a JavaScript action.
        /// </summary>
        /// <param name="action">The action dictionary.</param>
        /// <returns>The text, cut at the limit, and whether it was cut or could not be decoded within the limit.</returns>
        private (string Source, bool IsTruncated) ReadSource(PdfDictionary action)
        {
            switch (Try(action.Get("JS")))
            {
                case PdfString text:
                    return Cut(text.ToText());
                case PdfStream stream:
                    return DecodeStream(stream);
                case null or PdfNull:
                    _log.AddDefect("A JavaScript action has no /JS source; it is listed with an empty source.");
                    return (string.Empty, false);
                default:
                    _log.AddDefect("The /JS entry of a JavaScript action is neither a string nor a stream; the action is listed with an empty source.");
                    return (string.Empty, false);
            }
        }

        /// <summary>
        ///     Decodes the stream of a script into text.
        /// </summary>
        /// <param name="stream">The <c>/JS</c> stream.</param>
        /// <returns>The text, cut at the limit; empty and truncated when the stream is too large to decode.</returns>
        private (string Source, bool IsTruncated) DecodeStream(PdfStream stream)
        {
            try
            {
                // Four bytes cover the longest encoding of a character (UTF-8), three the byte order mark
                var bytes = stream.GetDecodedData(document, (4L * options.MaxSourceLength) + 3);
                return Cut(new PdfString(bytes).ToText());
            }
            catch (PdfFormatException exception) when (exception.Code == PdfErrorCodes.LimitDecodedSize)
            {
                AddSourceLimit();
                return (string.Empty, true);
            }
            catch (PdfException)
            {
                // A stream that cannot be decoded has no source to list; the action still is
                _log.AddDefect("The /JS stream of a JavaScript action cannot be decoded; the action is listed with an empty source.");
                return (string.Empty, false);
            }
        }

        /// <summary>
        ///     Cuts a source text at the limit, never inside a surrogate pair.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The text kept, and whether it was cut.</returns>
        private (string Source, bool IsTruncated) Cut(string text)
        {
            if (text.Length <= options.MaxSourceLength)
            {
                return (text, false);
            }

            var length = options.MaxSourceLength;
            if (length > 0 && char.IsHighSurrogate(text[length - 1]))
            {
                length--;
            }

            AddSourceLimit();
            return (text[..length], true);
        }

        /// <summary>
        ///     Reports that the source of a script is not complete.
        /// </summary>
        private void AddSourceLimit() =>
            _log.AddLimit(
                $"The source of a script is longer than the limit of {options.MaxSourceLength.ToString(CultureInfo.InvariantCulture)} characters; the rest of it is not listed.",
                nameof(PdfJavaScriptInventoryOptions.MaxSourceLength),
                options.MaxSourceLength);

        /// <summary>
        ///     Cuts a name or trigger that is longer than the limit on names, and reports it.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns>The name, at most 1,024 characters.</returns>
        private string CutName(string name)
        {
            if (name.Length <= MaxNameLength)
            {
                return name;
            }

            _log.AddDefect($"A script name or trigger is longer than {MaxNameLength.ToString(CultureInfo.InvariantCulture)} characters; it is cut.");
            return name[..MaxNameLength];
        }

        /// <summary>
        ///     Resolves a value, treating a value that cannot be loaded as absent.
        /// </summary>
        /// <param name="value">The value; may be null.</param>
        /// <returns>The resolved value, or null when it cannot be loaded.</returns>
        private PdfObject? Try(PdfObject? value) => NameTreeReader.TryResolve(value, document);
    }
}
