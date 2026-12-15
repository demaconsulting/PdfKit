using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A node of the interactive form's field tree (ISO 32000-2 §12.7.4): a terminal field that holds a value and is
///     shown by widgets, or a non-terminal field that groups child fields and lets them inherit its attributes.
/// </summary>
/// <remarks>
///     <para>
///         <b>Names.</b> <see cref="PartialName"/> is the field's own name (<c>/T</c>); <see cref="FullName"/> joins the
///         partial names from the root with periods, which is how a form identifies a field. The tree is the one the
///         reader walked, so <see cref="Parent"/> and <see cref="Children"/> are consistent even when a damaged file's
///         <c>/Parent</c> entries are not.
///     </para>
///     <para>
///         <b>Inheritance.</b> The type (<c>/FT</c>), flags (<c>/Ff</c>), value (<c>/V</c>), default value
///         (<c>/DV</c>), default appearance (<c>/DA</c>), quadding (<c>/Q</c>), options (<c>/Opt</c>), and maximum length
///         (<c>/MaxLen</c>) are inherited from the nearest ancestor that has them; <see cref="DefaultAppearance"/> and
///         <see cref="Quadding"/> finally fall back to the form's. The properties return the effective values.
///     </para>
///     <para>
///         <b>Values.</b> <see cref="Value"/> is the field's value as text: the text of a text field; the first selected
///         export value of a choice field (all of them are in <see cref="SelectedValues"/>, so a multiple-selection list
///         box is complete); the <see cref="ExportValue"/> of a checked check box or radio button; null for push buttons,
///         signature fields, and fields without a value. A value that is a rich text stream is decoded to its text.
///         <see cref="RawValue"/> and <see cref="RawDefaultValue"/> give the resolved objects as stored. Values are
///         bounded to 1 MiB of text (see <see cref="PdfForm.Issues"/>).
///     </para>
///     <para>
///         <b>Not covered.</b> The selection indexes (<c>/I</c>) are ignored, because the value (<c>/V</c>) takes
///         precedence; XFA forms are not read. An instance is an immutable snapshot taken when the form was read,
///         thread-safe, and created only by the library. <see cref="Dictionary"/> is the document's own mutable
///         dictionary.
///     </para>
/// </remarks>
public sealed class PdfFormField
{
    /// <summary>
    ///     The child fields, filled while the form is read.
    /// </summary>
    private readonly List<PdfFormField> _children = [];

    /// <summary>
    ///     The widgets, filled while the form is read.
    /// </summary>
    private readonly List<PdfFormWidget> _widgets = [];

    /// <summary>
    ///     The full name, built on first use.
    /// </summary>
    private string? _fullName;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFormField"/> class from what the reader found.
    /// </summary>
    /// <param name="parent">The parent field, or null for a field of the form's <c>/Fields</c> array.</param>
    /// <param name="dictionary">The field dictionary.</param>
    /// <param name="objectId">The identifier of the field object, or null when it is direct.</param>
    /// <param name="data">The effective attributes.</param>
    internal PdfFormField(PdfFormField? parent, PdfDictionary dictionary, PdfObjectId? objectId, FieldData data)
    {
        Parent = parent;
        Dictionary = dictionary;
        ObjectId = objectId;
        PartialName = data.PartialName;
        RawFieldType = data.RawFieldType;
        FieldType = data.FieldType;
        Flags = data.Flags;
        RawValue = data.RawValue;
        RawDefaultValue = data.RawDefaultValue;
        DefaultValue = data.DefaultValue;
        AlternateName = data.AlternateName;
        MappingName = data.MappingName;
        MaxLength = data.MaxLength;
        DefaultAppearance = data.DefaultAppearance;
        Quadding = data.Quadding;
        Options = data.Options;
        SelectedValues = data.SelectedValues;
        SelectedDisplayValues = data.SelectedDisplayValues;
        ButtonState = data.ButtonState;
        Value = data.Text;
    }

    /// <summary>
    ///     Gets the full name: the partial names of the field and its ancestors joined with periods; the empty string
    ///     for a field none of whose ancestors has a name.
    /// </summary>
    /// <remarks>
    ///     A partial name is cut to 1,024 characters and the full name to 4,096, which hostile files could otherwise
    ///     multiply across a deep tree (the cut is reported in <see cref="PdfForm.Issues"/>).
    /// </remarks>
    public string FullName => _fullName ??= BuildFullName();

    /// <summary>
    ///     Gets the field's own name (<c>/T</c>); null when it has none.
    /// </summary>
    public string? PartialName { get; }

    /// <summary>
    ///     Gets the kind of field (from the inherited <c>/FT</c> and the flags).
    /// </summary>
    public PdfFormFieldType FieldType { get; }

    /// <summary>
    ///     Gets the effective field type name (<c>/FT</c>), for example <c>Tx</c>; null when the field has none.
    /// </summary>
    public PdfName? RawFieldType { get; }

    /// <summary>
    ///     Gets the effective field flags (<c>/Ff</c>); <see cref="PdfFormFieldFlags.None"/> when there are none.
    /// </summary>
    public PdfFormFieldFlags Flags { get; }

    /// <summary>
    ///     Gets the parent field in the tree; null for a field of the form's <c>/Fields</c> array.
    /// </summary>
    public PdfFormField? Parent { get; }

    /// <summary>
    ///     Gets the child fields in tree order; empty for a terminal field.
    /// </summary>
    public IReadOnlyList<PdfFormField> Children => _children;

    /// <summary>
    ///     Gets whether the field is terminal: it has no child fields (its kids, if any, are widgets).
    /// </summary>
    public bool IsTerminal => _children.Count == 0;

    /// <summary>
    ///     Gets the identifier of the field object, or null when it is written directly.
    /// </summary>
    public PdfObjectId? ObjectId { get; }

    /// <summary>
    ///     Gets the field dictionary as stored in the document.
    /// </summary>
    /// <remarks>
    ///     The document's live dictionary: a direct edit is saved, and the properties of this field, a snapshot read
    ///     once, do not change with it.
    /// </remarks>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets the effective value (<c>/V</c>) as stored, resolved; null when there is none.
    /// </summary>
    public PdfObject? RawValue { get; }

    /// <summary>
    ///     Gets the value as text (see the type's remarks); null when the field has no value of a kind that reads as text.
    /// </summary>
    public string? Value { get; private set; }

    /// <summary>
    ///     Gets the selected export values of a choice field, in the order written: one for a combo box or a single
    ///     selection list, several for a multiple selection list; empty for other field types and for no selection.
    /// </summary>
    public IReadOnlyList<string> SelectedValues { get; }

    /// <summary>
    ///     Gets the display texts of <see cref="SelectedValues"/>, in the same order: an export value that
    ///     <see cref="Options"/> lists is replaced by its display text, one it does not list (an edited combo box) is
    ///     kept as it is.
    /// </summary>
    public IReadOnlyList<string> SelectedDisplayValues { get; }

    /// <summary>
    ///     Gets the options (<c>/Opt</c>) of a choice field, or the export values of a check box or radio button; empty
    ///     for other field types and when there are none.
    /// </summary>
    public IReadOnlyList<PdfFormChoiceOption> Options { get; }

    /// <summary>
    ///     Gets whether the field has a value: non-empty text, a selected option, a checked button, or (for a
    ///     signature field) a signature dictionary.
    /// </summary>
    public bool HasValue { get; private set; }

    /// <summary>
    ///     Gets whether a check box or radio button is on: its value is a state other than <c>Off</c> or, when it has no
    ///     value, one of its widgets is checked; false for other field types.
    /// </summary>
    public bool IsChecked { get; private set; }

    /// <summary>
    ///     Gets the export value of a checked check box or radio button: the state name, or the <c>/Opt</c> entry it
    ///     indexes; null when the field is not checked or not a button.
    /// </summary>
    public string? ExportValue { get; private set; }

    /// <summary>
    ///     Gets the effective default value (<c>/DV</c>) as stored, resolved; null when there is none.
    /// </summary>
    public PdfObject? RawDefaultValue { get; }

    /// <summary>
    ///     Gets the default value as text (the first string of an array); null when there is none.
    /// </summary>
    public string? DefaultValue { get; }

    /// <summary>
    ///     Gets the alternate field name (<c>/TU</c>), the tooltip or label a person sees; null when there is none.
    /// </summary>
    public string? AlternateName { get; }

    /// <summary>
    ///     Gets the mapping name (<c>/TM</c>), the name used when the field's data is exported; null when there is none.
    /// </summary>
    public string? MappingName { get; }

    /// <summary>
    ///     Gets the effective maximum length (<c>/MaxLen</c>) of a text field; null when there is none.
    /// </summary>
    public int? MaxLength { get; }

    /// <summary>
    ///     Gets the effective default appearance (<c>/DA</c>), the font and color operators for the text, from the field,
    ///     its ancestors, or the form; null when none has one.
    /// </summary>
    public string? DefaultAppearance { get; }

    /// <summary>
    ///     Gets the effective quadding (<c>/Q</c>): 0 for left-aligned, 1 for centered, 2 for right-aligned text, from
    ///     the field, its ancestors, or the form; 0 when none has one or the value is out of range.
    /// </summary>
    public int Quadding { get; }

    /// <summary>
    ///     Gets the widgets that show the field; empty for a non-terminal field and for a field that is not shown.
    /// </summary>
    public IReadOnlyList<PdfFormWidget> Widgets => _widgets;

    /// <summary>
    ///     Gets the button state the field's value names (<c>Off</c> included); null when the value is not a name or
    ///     string.
    /// </summary>
    internal string? ButtonState { get; }

    /// <summary>
    ///     Gets whether the field is a signature field holding a signature dictionary.
    /// </summary>
    internal bool IsSigned => FieldType == PdfFormFieldType.Signature && RawValue is PdfDictionary;

    /// <summary>
    ///     Adds a child field while the form is read.
    /// </summary>
    /// <param name="child">The child.</param>
    internal void AddChild(PdfFormField child) => _children.Add(child);

    /// <summary>
    ///     Adds a widget while the form is read.
    /// </summary>
    /// <param name="widget">The widget.</param>
    internal void AddWidget(PdfFormWidget widget) => _widgets.Add(widget);

    /// <summary>
    ///     Maps a button state name to its export value: a name that is a decimal index into <see cref="Options"/> reads
    ///     as that entry (ISO 32000-2 §12.7.5.2.4), any other name stands for itself.
    /// </summary>
    /// <param name="state">The state name.</param>
    /// <returns>The export value.</returns>
    internal string MapExportValue(string state) =>
        state.Length is > 0 and <= 9 && state.All(char.IsAsciiDigit) && int.Parse(state, System.Globalization.CultureInfo.InvariantCulture) is var index && index < Options.Count
            ? Options[index].ExportValue
            : state;

    /// <summary>
    ///     Derives the checked state, export value, and value summary once the widgets are known.
    /// </summary>
    internal void Complete()
    {
        foreach (var widget in _widgets)
        {
            widget.Complete(_widgets.Count);
        }

        switch (FieldType)
        {
            case PdfFormFieldType.CheckBox or PdfFormFieldType.RadioButton:
                // The value decides; a field without one is on when a widget is
                IsChecked = ButtonState is not null ? ButtonState != PdfFormWidget.OffState : _widgets.Any(widget => widget.IsChecked);
                if (IsChecked)
                {
                    ExportValue = ButtonState is { } state && state != PdfFormWidget.OffState
                        ? MapExportValue(state)
                        : _widgets.FirstOrDefault(widget => widget.IsChecked)?.ExportValue;
                }

                Value = ExportValue;
                HasValue = IsChecked;
                break;

            case PdfFormFieldType.ComboBox or PdfFormFieldType.ListBox:
                Value = SelectedValues.Count > 0 ? SelectedValues[0] : null;
                HasValue = SelectedValues.Count > 0;
                break;

            case PdfFormFieldType.Signature:
                Value = null;
                HasValue = IsSigned;
                break;

            case PdfFormFieldType.PushButton:
                Value = null;
                break;

            default:
                HasValue = !string.IsNullOrEmpty(Value);
                break;
        }
    }

    /// <summary>
    ///     Gets a value that tells whether the full name is longer than the limit, so that <see cref="FullName"/> is cut.
    /// </summary>
    internal bool IsFullNameTruncated
    {
        get
        {
            // The joined length, without building the string: the partial names and one period between each two
            long length = -1;
            for (var current = this; current is not null; current = current.Parent)
            {
                if (current.PartialName is { } name)
                {
                    length += name.Length + 1;
                }
            }

            return length > PdfForm.MaxFullNameLength;
        }
    }

    /// <summary>
    ///     Builds the full name from the partial names of the field and its ancestors.
    /// </summary>
    /// <returns>The names joined with periods, cut to the limit.</returns>
    private string BuildFullName()
    {
        // Collect from the field upwards; the depth is bounded by the reader
        var names = new List<string>();
        for (var field = this; field is not null; field = field.Parent)
        {
            if (field.PartialName is { } name)
            {
                names.Add(name);
            }
        }

        names.Reverse();
        var full = string.Join('.', names);
        return full.Length > PdfForm.MaxFullNameLength ? full[..PdfForm.MaxFullNameLength] : full;
    }

    /// <summary>
    ///     Describes the field for diagnostics.
    /// </summary>
    /// <returns>The full name and type.</returns>
    public override string ToString() => $"{FieldType} '{FullName}'";

    /// <summary>
    ///     The effective attributes the reader found for a field.
    /// </summary>
    internal sealed record FieldData
    {
        /// <summary>
        ///     Gets the partial name.
        /// </summary>
        public string? PartialName { get; init; }

        /// <summary>
        ///     Gets the field type name.
        /// </summary>
        public PdfName? RawFieldType { get; init; }

        /// <summary>
        ///     Gets the kind of field.
        /// </summary>
        public PdfFormFieldType FieldType { get; init; }

        /// <summary>
        ///     Gets the flags.
        /// </summary>
        public PdfFormFieldFlags Flags { get; init; }

        /// <summary>
        ///     Gets the resolved value.
        /// </summary>
        public PdfObject? RawValue { get; init; }

        /// <summary>
        ///     Gets the value as text, for fields whose value is text.
        /// </summary>
        public string? Text { get; init; }

        /// <summary>
        ///     Gets the selected export values.
        /// </summary>
        public IReadOnlyList<string> SelectedValues { get; init; } = [];

        /// <summary>
        ///     Gets the display texts of the selected values.
        /// </summary>
        public IReadOnlyList<string> SelectedDisplayValues { get; init; } = [];

        /// <summary>
        ///     Gets the options.
        /// </summary>
        public IReadOnlyList<PdfFormChoiceOption> Options { get; init; } = [];

        /// <summary>
        ///     Gets the button state name of the value.
        /// </summary>
        public string? ButtonState { get; init; }

        /// <summary>
        ///     Gets the resolved default value.
        /// </summary>
        public PdfObject? RawDefaultValue { get; init; }

        /// <summary>
        ///     Gets the default value as text.
        /// </summary>
        public string? DefaultValue { get; init; }

        /// <summary>
        ///     Gets the alternate name.
        /// </summary>
        public string? AlternateName { get; init; }

        /// <summary>
        ///     Gets the mapping name.
        /// </summary>
        public string? MappingName { get; init; }

        /// <summary>
        ///     Gets the maximum length.
        /// </summary>
        public int? MaxLength { get; init; }

        /// <summary>
        ///     Gets the default appearance.
        /// </summary>
        public string? DefaultAppearance { get; init; }

        /// <summary>
        ///     Gets the quadding.
        /// </summary>
        public int Quadding { get; init; }
    }
}
