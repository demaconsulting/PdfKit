using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The reading half of <see cref="PdfForm"/>: the bounded, cycle-safe walk of the field tree, the inheritance of
///     field attributes, and the decoding of values, options, and button states.
/// </summary>
public sealed partial class PdfForm
{
    /// <summary>
    ///     The decoded text of strings and streams, by the instance of the value, so that fields that inherit a large
    ///     value share one decoding.
    /// </summary>
    private readonly Dictionary<PdfObject, string?> _textCache = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The decoded string lists, by the instance of the array.
    /// </summary>
    private readonly Dictionary<PdfObject, IReadOnlyList<string>> _listCache = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The decoded option lists, by the instance of the <c>/Opt</c> array.
    /// </summary>
    private readonly Dictionary<PdfObject, OptionSet> _optionCache = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The parent of the field being read, for naming it in issues.
    /// </summary>
    private PdfFormField? _contextParent;

    /// <summary>
    ///     The partial name of the field being read, for naming it in issues.
    /// </summary>
    private string? _contextName;

    /// <summary>
    ///     Walks the field tree of the form dictionary.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The walk is iterative: a stack of frames, each holding a <c>/Kids</c> (or <c>/Fields</c>) array and the
    ///         position in it, so that depth costs no call stack and a huge array is never copied or queued whole. Each
    ///         node dictionary is entered once (a set of dictionary instances; the document yields one instance per
    ///         object), so a cycle, or a node listed under two parents, ends at the second visit. The number of entries
    ///         examined, the number of fields, the depth, and the widgets per field are bounded.
    ///     </para>
    ///     <para>
    ///         A kid with a name (<c>/T</c>) or with kids of its own is a field; a kid without either is a widget of the
    ///         field that lists it. A field that has no kids but is itself a widget annotation (<c>/Subtype /Widget</c>
    ///         or a <c>/Rect</c>) is a merged field and widget, whose widget is the field dictionary.
    ///     </para>
    /// </remarks>
    /// <param name="form">The <c>/AcroForm</c> dictionary.</param>
    /// <returns>Every field in tree order, and the root fields.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private (IReadOnlyList<PdfFormField> All, IReadOnlyList<PdfFormField> Roots) ReadFieldTree(PdfDictionary form)
    {
        var all = new List<PdfFormField>();
        var roots = new List<PdfFormField>();

        // The roots come from /Fields
        var fieldsEntry = ReadEntry(form, "Fields", _document);
        if (fieldsEntry is not PdfArray rootArray)
        {
            AddIssue(fieldsEntry is null
                ? "The form has no /Fields array; it has no fields."
                : "The form's /Fields entry is not an array; it has no fields.");
            return (all.AsReadOnly(), roots.AsReadOnly());
        }

        var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<Frame>();
        stack.Push(new Frame(null, rootArray, 0, default));
        var examined = 0;
        while (stack.Count > 0)
        {
            var frame = stack.Peek();
            if (frame.Next >= frame.Kids.Count)
            {
                stack.Pop();
                frame.Field?.Complete();
                continue;
            }

            // The bound counts every entry, so a huge array of junk costs a bounded amount of work
            var index = frame.Next++;
            if (++examined > MaxEntries)
            {
                AddLimitIssue($"The form's field arrays have more than {MaxEntries} entries; the rest are not read.", "FormEntries", MaxEntries);
                break;
            }

            if (!TryReadFieldEntry(frame, index, visited, out var dictionary, out var id))
            {
                continue;
            }

            if (!TryAddField(frame, dictionary, id, all, roots, stack))
            {
                break;
            }
        }

        // Fields still open when the walk stopped early are completed with what they have
        while (stack.Count > 0)
        {
            stack.Pop().Field?.Complete();
        }

        return (all.AsReadOnly(), roots.AsReadOnly());
    }

    /// <summary>
    ///     Reads one entry of a frame's array and decides whether it is a field.
    /// </summary>
    /// <remarks>
    ///     An entry that is not a dictionary, or that was already entered, is reported and skipped. A kid without a
    ///     name and without kids is a widget of its parent and is added to it here.
    /// </remarks>
    /// <param name="frame">The frame that lists the entry.</param>
    /// <param name="index">The position of the entry in the frame's array.</param>
    /// <param name="visited">The node dictionaries entered so far; the entry's dictionary is added.</param>
    /// <param name="dictionary">Receives the entry's dictionary when it is a field.</param>
    /// <param name="id">Receives the identifier of the entry's object, or null.</param>
    /// <returns><see langword="true"/> when the entry is a field to create; <see langword="false"/> when it is skipped or was added as a widget.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private bool TryReadFieldEntry(Frame frame, int index, HashSet<PdfDictionary> visited, out PdfDictionary dictionary, out PdfObjectId? id)
    {
        id = null;
        var entry = frame.Kids[index];
        if (NameTreeReader.TryResolve(entry, _document) is not PdfDictionary resolved)
        {
            AddIssue($"Entry {index} of {Describe(frame)} is not a field dictionary; it is skipped.");
            dictionary = null!;
            return false;
        }

        dictionary = resolved;
        if (!visited.Add(dictionary))
        {
            AddIssue($"Entry {index} of {Describe(frame)} lists a field or widget that is already listed (a cycle or a shared kid); it is skipped.");
            return false;
        }

        id = (entry as PdfReference)?.Id;

        // A kid without a name and without kids is a widget of its parent
        if (frame.Field is { } owner && !dictionary.ContainsKey("T") && !dictionary.ContainsKey("Kids"))
        {
            AddWidget(owner, dictionary, id);
            return false;
        }

        return true;
    }

    /// <summary>
    ///     Creates a field from an entry, within the depth and count bounds, and links it into the tree.
    /// </summary>
    /// <remarks>
    ///     A field with a <c>/Kids</c> array is walked next (a frame is pushed); a field without one is a widget
    ///     itself when its dictionary says so, and is completed.
    /// </remarks>
    /// <param name="frame">The frame that lists the entry.</param>
    /// <param name="dictionary">The field dictionary.</param>
    /// <param name="id">The identifier of the field object, or null.</param>
    /// <param name="all">Every field made so far; the new field is added.</param>
    /// <param name="roots">The root fields made so far; the new field is added when it has no parent.</param>
    /// <param name="stack">The frames of the walk; a frame is pushed for a field with kids.</param>
    /// <returns><see langword="false"/> when the field count bound is reached and the walk must stop.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private bool TryAddField(Frame frame, PdfDictionary dictionary, PdfObjectId? id, List<PdfFormField> all, List<PdfFormField> roots, Stack<Frame> stack)
    {
        // A field is within the depth and count bounds
        if (frame.Depth + 1 > MaxDepth)
        {
            AddLimitIssue($"The form's fields are nested deeper than {MaxDepth} levels; deeper fields are not read.", "FormFieldDepth", MaxDepth);
            return true;
        }

        if (all.Count >= MaxFields)
        {
            AddLimitIssue($"The form has more than {MaxFields} fields; the rest are not read.", "FormFields", MaxFields);
            return false;
        }

        var field = CreateField(frame.Field, dictionary, id, frame.Attributes, out var attributes);
        all.Add(field);
        if (field.IsFullNameTruncated)
        {
            AddLimitIssue($"A full field name is longer than {MaxFullNameLength} characters; it is cut, and fields that share the cut name are found as the first of them.", "FormFullNameLength", MaxFullNameLength);
        }

        if (frame.Field is null)
        {
            roots.Add(field);
        }
        else
        {
            frame.Field.AddChild(field);
        }

        // Descend into the kids, or finish a field that has none
        var kids = ReadEntry(dictionary, "Kids", _document);
        if (kids is PdfArray kidArray)
        {
            stack.Push(new Frame(field, kidArray, frame.Depth + 1, attributes));
            return true;
        }

        if (kids is not null)
        {
            AddIssue($"The /Kids entry of field '{field.FullName}' is not an array; it has no kids.");
        }

        if (IsWidgetDictionary(dictionary))
        {
            AddWidget(field, dictionary, id);
        }

        field.Complete();
        return true;
    }

    /// <summary>
    ///     Describes the array a frame walks, for issues.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <returns>The description.</returns>
    private static string Describe(Frame frame) =>
        frame.Field is null ? "/Fields" : $"the /Kids of field '{frame.Field.FullName}'";

    /// <summary>
    ///     Determines whether a field dictionary is also a widget annotation (a merged field and widget).
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <returns><see langword="true"/> when it has the widget subtype or a rectangle.</returns>
    private bool IsWidgetDictionary(PdfDictionary dictionary) =>
        (ReadEntry(dictionary, "Subtype", _document) as PdfName)?.Value == "Widget" || dictionary.ContainsKey("Rect");

    /// <summary>
    ///     Adds a widget to a field, within the per-field bound.
    /// </summary>
    /// <param name="field">The field.</param>
    /// <param name="dictionary">The widget dictionary.</param>
    /// <param name="id">The identifier of the widget object, or null.</param>
    private void AddWidget(PdfFormField field, PdfDictionary dictionary, PdfObjectId? id)
    {
        if (field.Widgets.Count >= MaxWidgetsPerField)
        {
            AddLimitIssue($"A field has more than {MaxWidgetsPerField} widgets; the rest are not read.", "FormWidgets", MaxWidgetsPerField);
            return;
        }

        var widget = new PdfFormWidget(this, field, dictionary, id);
        field.AddWidget(widget);
        if (id is { } widgetId)
        {
            _widgetsById.TryAdd(widgetId, widget);
        }
    }

    /// <summary>
    ///     Creates a field from its dictionary, resolving the attributes it inherits.
    /// </summary>
    /// <param name="parent">The parent field, or null for a root.</param>
    /// <param name="dictionary">The field dictionary.</param>
    /// <param name="id">The identifier of the field object, or null.</param>
    /// <param name="inherited">The attributes the parent passes down.</param>
    /// <param name="attributes">Receives the attributes the field passes to its kids.</param>
    /// <returns>The field, without widgets and children.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfFormField CreateField(PdfFormField? parent, PdfDictionary dictionary, PdfObjectId? id, Inherited inherited, out Inherited attributes)
    {
        // The nearest ancestor's raw entry applies when the field has none (a null object counts as none)
        attributes = new Inherited(
            Pick(dictionary, "FT", inherited.Type),
            Pick(dictionary, "Ff", inherited.Flags),
            Pick(dictionary, "V", inherited.Value),
            Pick(dictionary, "DV", inherited.DefaultValue),
            Pick(dictionary, "DA", inherited.DefaultAppearance),
            Pick(dictionary, "Q", inherited.Quadding),
            Pick(dictionary, "Opt", inherited.Options),
            Pick(dictionary, "MaxLen", inherited.MaxLength));
        var partialName = ReadPartialName(dictionary);
        _contextParent = parent;
        _contextName = partialName;

        // The type decides how the value reads
        var rawType = Resolve(attributes.Type) as PdfName;
        var flags = Resolve(attributes.Flags) is PdfInteger { Value: >= int.MinValue and <= uint.MaxValue } flagValue
            ? (PdfFormFieldFlags)unchecked((uint)flagValue.Value)
            : PdfFormFieldFlags.None;
        var type = Classify(rawType?.Value, flags);
        var value = Resolve(attributes.Value);
        var options = type is PdfFormFieldType.ComboBox or PdfFormFieldType.ListBox or PdfFormFieldType.CheckBox or PdfFormFieldType.RadioButton
            ? ReadOptions(Resolve(attributes.Options))
            : OptionSet.Empty;
        var (text, buttonState, selected, selectedDisplay) = ReadFieldValue(type, value, options);

        var defaultValue = Resolve(attributes.DefaultValue);
        var data = new PdfFormField.FieldData
        {
            PartialName = partialName,
            RawFieldType = rawType,
            FieldType = type,
            Flags = flags,
            RawValue = value,
            Text = text,
            SelectedValues = selected,
            SelectedDisplayValues = selectedDisplay,
            Options = options.Options,
            ButtonState = buttonState,
            RawDefaultValue = defaultValue,
            DefaultValue = ReadDefaultValue(defaultValue),
            AlternateName = (ReadEntry(dictionary, "TU", _document) as PdfString)?.ToText(),
            MappingName = (ReadEntry(dictionary, "TM", _document) as PdfString)?.ToText(),
            MaxLength = Resolve(attributes.MaxLength) is PdfInteger { Value: >= 0 and <= int.MaxValue } maxLength ? (int)maxLength.Value : null,
            DefaultAppearance = (Resolve(attributes.DefaultAppearance) as PdfString)?.ToText() ?? DefaultAppearance,
            Quadding = ReadQuadding(Resolve(attributes.Quadding)) ?? Quadding,
        };
        return new PdfFormField(parent, dictionary, id, data);
    }

    /// <summary>
    ///     Reads the value of a field the way its type reads it.
    /// </summary>
    /// <param name="type">The type of the field.</param>
    /// <param name="value">The resolved value, or null.</param>
    /// <param name="options">The options of the field.</param>
    /// <returns>
    ///     The text (text fields), the button state (check boxes and radio buttons), and the selected export and
    ///     display values (combo and list boxes); those the type does not use are null or empty.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private (string? Text, string? ButtonState, IReadOnlyList<string> Selected, IReadOnlyList<string> SelectedDisplay) ReadFieldValue(
        PdfFormFieldType type,
        PdfObject? value,
        OptionSet options)
    {
        switch (type)
        {
            case PdfFormFieldType.Text or PdfFormFieldType.Unknown:
                return (ReadText(value), null, [], []);

            case PdfFormFieldType.ComboBox or PdfFormFieldType.ListBox:
                var selected = ReadList(value);
                var selectedDisplay = selected.Count == 0 || options.Options.Count == 0
                    ? selected
                    : selected.Select(export => options.DisplayByExport.GetValueOrDefault(export) ?? export).ToArray();
                return (null, null, selected, selectedDisplay);

            case PdfFormFieldType.CheckBox or PdfFormFieldType.RadioButton:
                var buttonState = value switch
                {
                    PdfName name => Truncate(name.Value),
                    PdfString state => Truncate(state.ToText()),
                    _ => null,
                };
                return (null, buttonState, [], []);

            default:
                return (null, null, [], []);
        }
    }

    /// <summary>
    ///     Reads the default value of a field: the first text of an array, otherwise the value as text.
    /// </summary>
    /// <param name="defaultValue">The resolved default value, or null.</param>
    /// <returns>The text, or null when there is none.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private string? ReadDefaultValue(PdfObject? defaultValue)
    {
        if (defaultValue is not PdfArray)
        {
            return ReadText(defaultValue);
        }

        var texts = ReadList(defaultValue);
        return texts.Count > 0 ? texts[0] : null;
    }

    /// <summary>
    ///     Chooses the raw entry of a field or, when it has none, the inherited one.
    /// </summary>
    /// <param name="dictionary">The field dictionary.</param>
    /// <param name="key">The entry name.</param>
    /// <param name="inherited">The inherited raw value, or null.</param>
    /// <returns>The field's own entry, or <paramref name="inherited"/>.</returns>
    private static PdfObject? Pick(PdfDictionary dictionary, string key, PdfObject? inherited) =>
        dictionary.Get(key) is { } own and not PdfNull ? own : inherited;

    /// <summary>
    ///     Resolves a raw entry, treating the null object and an unreadable object as absent.
    /// </summary>
    /// <param name="value">The raw entry, or null.</param>
    /// <returns>The resolved value, or null.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfObject? Resolve(PdfObject? value) =>
        NameTreeReader.TryResolve(value, _document) is { } resolved and not PdfNull ? resolved : null;

    /// <summary>
    ///     Classifies a field from its type name and flags.
    /// </summary>
    /// <param name="type">The type name, or null.</param>
    /// <param name="flags">The flags.</param>
    /// <returns>The kind of field.</returns>
    private static PdfFormFieldType Classify(string? type, PdfFormFieldFlags flags) => type switch
    {
        "Btn" when flags.HasFlag(PdfFormFieldFlags.PushButton) => PdfFormFieldType.PushButton,
        "Btn" when flags.HasFlag(PdfFormFieldFlags.Radio) => PdfFormFieldType.RadioButton,
        "Btn" => PdfFormFieldType.CheckBox,
        "Tx" => PdfFormFieldType.Text,
        "Ch" when flags.HasFlag(PdfFormFieldFlags.Combo) => PdfFormFieldType.ComboBox,
        "Ch" => PdfFormFieldType.ListBox,
        "Sig" => PdfFormFieldType.Signature,
        _ => PdfFormFieldType.Unknown,
    };

    /// <summary>
    ///     Reads the partial name of a field, cut to the limit.
    /// </summary>
    /// <param name="dictionary">The field dictionary.</param>
    /// <returns>The name, or null when the field has none.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private string? ReadPartialName(PdfDictionary dictionary)
    {
        if (ReadEntry(dictionary, "T", _document) is not PdfString name)
        {
            return null;
        }

        var text = name.ToText();
        if (text.Length <= MaxPartialNameLength)
        {
            return text;
        }

        AddLimitIssue($"A field name is longer than {MaxPartialNameLength} characters; it is cut.", "FormNameLength", MaxPartialNameLength);
        return text[..MaxPartialNameLength];
    }

    /// <summary>
    ///     Names the field being read, for issues.
    /// </summary>
    /// <returns>The full name so far, quoted.</returns>
    private string CurrentName()
    {
        var parent = _contextParent?.FullName;
        var name = string.IsNullOrEmpty(parent) ? _contextName : $"{parent}.{_contextName}";
        return $"'{name}'";
    }

    /// <summary>
    ///     Reads a value as text.
    /// </summary>
    /// <remarks>
    ///     A string is decoded as a text string; a name is its text (button states); a stream (rich text, or a value too
    ///     large for a string) is decoded within 1 MiB. The text is cut to 1 MiB of characters. Another type is not
    ///     text and is reported. The result is cached by the instance of the value, so fields that inherit one large
    ///     value share one decoding.
    /// </remarks>
    /// <param name="value">The resolved value, or null.</param>
    /// <returns>The text, or null when there is none.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private string? ReadText(PdfObject? value)
    {
        switch (value)
        {
            case null:
                return null;

            case PdfName name:
                return Truncate(name.Value);

            case PdfString or PdfStream:
                if (_textCache.TryGetValue(value, out var cached))
                {
                    return cached;
                }

                var text = DecodeText(value);
                _textCache[value] = text;
                return text;

            default:
                AddIssue($"The value of field {CurrentName()} is a {value.GetType().Name}, which does not read as text; it is ignored.");
                return null;
        }
    }

    /// <summary>
    ///     Decodes a string or stream value to text, within the value limit.
    /// </summary>
    /// <param name="value">The string or stream.</param>
    /// <returns>The text, or null when a stream cannot be decoded.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private string? DecodeText(PdfObject value)
    {
        string text;
        if (value is PdfStream stream)
        {
            try
            {
                text = new PdfString(stream.DecodeToArray(_document, MaxValueLength)).ToText();
            }
            catch (PdfException exception)
            {
                AddIssue($"The value stream of field {CurrentName()} cannot be decoded ({exception.Message}); it is ignored.");
                return null;
            }
        }
        else
        {
            text = ((PdfString)value).ToText();
        }

        if (text.Length <= MaxValueLength)
        {
            return text;
        }

        AddLimitIssue($"A field value is longer than {MaxValueLength} characters; it is cut.", "FormValueLength", MaxValueLength);
        return text[..MaxValueLength];
    }

    /// <summary>
    ///     Reads a value as a list of texts: one text for a string, name, or stream, the readable elements of an array.
    /// </summary>
    /// <param name="value">The resolved value, or null.</param>
    /// <returns>The texts in order; empty when there are none. At most 10,000 elements are read.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private IReadOnlyList<string> ReadList(PdfObject? value)
    {
        if (value is not PdfArray array)
        {
            return ReadText(value) is { } single ? [single] : [];
        }

        if (_listCache.TryGetValue(array, out var cached))
        {
            return cached;
        }

        var list = new List<string>();
        var count = Math.Min(array.Count, MaxOptions);
        if (array.Count > MaxOptions)
        {
            AddLimitIssue($"The value of field {CurrentName()} lists more than {MaxOptions} entries; the rest are not read.", "FormOptions", MaxOptions);
        }

        for (var index = 0; index < count; index++)
        {
            var element = Resolve(array[index]);
            if (element is PdfString or PdfName or PdfStream)
            {
                if (ReadText(element) is { } text)
                {
                    list.Add(text);
                }
            }
            else
            {
                AddIssue($"Entry {index} of the value of field {CurrentName()} is not a string; it is skipped.");
            }
        }

        IReadOnlyList<string> result = list.AsReadOnly();
        _listCache[array] = result;
        return result;
    }

    /// <summary>
    ///     Reads the options (<c>/Opt</c>) of a field.
    /// </summary>
    /// <remarks>
    ///     An entry is a string (export value and display text) or an array of the export value and the display text;
    ///     anything else is skipped and reported. The result is cached by the instance of the array, so fields that
    ///     inherit one list share it.
    /// </remarks>
    /// <param name="value">The resolved <c>/Opt</c> value, or null.</param>
    /// <returns>The options; empty when there are none. At most 10,000 entries are read.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private OptionSet ReadOptions(PdfObject? value)
    {
        if (value is not PdfArray array)
        {
            if (value is not null)
            {
                AddIssue($"The /Opt entry of field {CurrentName()} is not an array; it has no options.");
            }

            return OptionSet.Empty;
        }

        if (_optionCache.TryGetValue(array, out var cached))
        {
            return cached;
        }

        var options = new List<PdfFormChoiceOption>();
        var displayByExport = new Dictionary<string, string>(StringComparer.Ordinal);
        var count = Math.Min(array.Count, MaxOptions);
        if (array.Count > MaxOptions)
        {
            AddLimitIssue($"The /Opt entry of field {CurrentName()} lists more than {MaxOptions} options; the rest are not read.", "FormOptions", MaxOptions);
        }

        for (var index = 0; index < count; index++)
        {
            var option = ReadOption(Resolve(array[index]));
            if (option is null)
            {
                AddIssue($"Entry {index} of the /Opt entry of field {CurrentName()} is not an option; it is skipped.");
                continue;
            }

            options.Add(option.Value);
            displayByExport.TryAdd(option.Value.ExportValue, option.Value.DisplayValue);
        }

        var set = new OptionSet(options.AsReadOnly(), displayByExport);
        _optionCache[array] = set;
        return set;
    }

    /// <summary>
    ///     Reads one option: a string, or a two-element array of export value and display text.
    /// </summary>
    /// <param name="entry">The resolved entry.</param>
    /// <returns>The option, or null when the entry is neither.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfFormChoiceOption? ReadOption(PdfObject? entry)
    {
        switch (entry)
        {
            case PdfString text:
                var plain = Truncate(text.ToText());
                return new PdfFormChoiceOption(plain, plain);

            case PdfArray { Count: >= 1 } pair when Resolve(pair[0]) is PdfString export:
                var exported = Truncate(export.ToText());
                var display = pair.Count >= 2 && Resolve(pair[1]) is PdfString shown ? Truncate(shown.ToText()) : exported;
                return new PdfFormChoiceOption(exported, display);

            default:
                return null;
        }
    }

    /// <summary>
    ///     Cuts a text to the value limit.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text, or its first 1 MiB of characters (reported).</returns>
    private string Truncate(string text)
    {
        if (text.Length <= MaxValueLength)
        {
            return text;
        }

        AddLimitIssue($"A field value or option is longer than {MaxValueLength} characters; it is cut.", "FormValueLength", MaxValueLength);
        return text[..MaxValueLength];
    }

    /// <summary>
    ///     The attributes a field inherits from its ancestors, as the nearest ancestor wrote them.
    /// </summary>
    /// <param name="Type">The raw <c>/FT</c>.</param>
    /// <param name="Flags">The raw <c>/Ff</c>.</param>
    /// <param name="Value">The raw <c>/V</c>.</param>
    /// <param name="DefaultValue">The raw <c>/DV</c>.</param>
    /// <param name="DefaultAppearance">The raw <c>/DA</c>.</param>
    /// <param name="Quadding">The raw <c>/Q</c>.</param>
    /// <param name="Options">The raw <c>/Opt</c>.</param>
    /// <param name="MaxLength">The raw <c>/MaxLen</c>.</param>
    private readonly record struct Inherited(
        PdfObject? Type,
        PdfObject? Flags,
        PdfObject? Value,
        PdfObject? DefaultValue,
        PdfObject? DefaultAppearance,
        PdfObject? Quadding,
        PdfObject? Options,
        PdfObject? MaxLength);

    /// <summary>
    ///     The options of a field with the lookup from export value to display text.
    /// </summary>
    /// <param name="Options">The options in order.</param>
    /// <param name="DisplayByExport">The display text by export value; the first option with a value wins.</param>
    private sealed record OptionSet(IReadOnlyList<PdfFormChoiceOption> Options, Dictionary<string, string> DisplayByExport)
    {
        /// <summary>
        ///     Gets the set without options.
        /// </summary>
        public static OptionSet Empty { get; } = new([], []);
    }

    /// <summary>
    ///     One level of the walk: the array being read and the position in it.
    /// </summary>
    private sealed class Frame
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="Frame"/> class.
        /// </summary>
        /// <param name="field">The field whose kids are read, or null for the form's <c>/Fields</c>.</param>
        /// <param name="kids">The array.</param>
        /// <param name="depth">The depth of the field (0 for the root level).</param>
        /// <param name="attributes">The attributes the kids inherit.</param>
        public Frame(PdfFormField? field, PdfArray kids, int depth, Inherited attributes)
        {
            Field = field;
            Kids = kids;
            Depth = depth;
            Attributes = attributes;
        }

        /// <summary>
        ///     Gets the field whose kids are read, or null for the root level.
        /// </summary>
        public PdfFormField? Field { get; }

        /// <summary>
        ///     Gets the array being read.
        /// </summary>
        public PdfArray Kids { get; }

        /// <summary>
        ///     Gets the depth of the field.
        /// </summary>
        public int Depth { get; }

        /// <summary>
        ///     Gets the attributes the kids inherit.
        /// </summary>
        public Inherited Attributes { get; }

        /// <summary>
        ///     Gets or sets the index of the next entry to read.
        /// </summary>
        public int Next { get; set; }
    }
}
