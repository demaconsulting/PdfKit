using System.Diagnostics.CodeAnalysis;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The field flags (<c>/Ff</c>) of an interactive form field (ISO 32000-2 §12.7.4.2, Tables 226, 228, 230, 232, 234).
/// </summary>
/// <remarks>
///     <para>
///         The type is named in the singular (like <see cref="PdfAnnotationFlag"/>); a field's combined flags are in
///         <see cref="PdfFormField.Flags"/>.
///     </para>
///     <para>
///         The flags of all field types share one bit space; most bits mean something for one field type only, so
///         several names can have the same value (<see cref="RichText"/> of text fields and
///         <see cref="RadiosInUnison"/> of radio buttons). Bits the standard does not define are kept as they are
///         written. A negative signed 32-bit value, which some producers write for a set high bit, is read as the
///         unsigned value of the same bits. The flags are inherited from the parent field when the field has none.
///     </para>
/// </remarks>
[Flags]
[SuppressMessage("Major Code Smell", "S2342:Enumeration types should comply with a naming convention",
    Justification = "A published public type name; renaming it to the plural would be a breaking API change.")]
public enum PdfFormFieldFlag : uint
{
    /// <summary>
    ///     No flag is set (also the value when <c>/Ff</c> is missing or not an integer).
    /// </summary>
    None = 0,

    /// <summary>
    ///     Bit 1 (all fields): the user may not change the value.
    /// </summary>
    ReadOnly = 1u << 0,

    /// <summary>
    ///     Bit 2 (all fields): the field must have a value when the form is submitted.
    /// </summary>
    Required = 1u << 1,

    /// <summary>
    ///     Bit 3 (all fields): the field is not exported by a submit action.
    /// </summary>
    NoExport = 1u << 2,

    /// <summary>
    ///     Bit 13 (text fields): the text may span several lines.
    /// </summary>
    Multiline = 1u << 12,

    /// <summary>
    ///     Bit 14 (text fields): the text is a password and must not be shown or exported.
    /// </summary>
    Password = 1u << 13,

    /// <summary>
    ///     Bit 15 (radio buttons): exactly one button is always on; the selected one cannot be switched off.
    /// </summary>
    NoToggleToOff = 1u << 14,

    /// <summary>
    ///     Bit 16 (buttons): the button is a radio button.
    /// </summary>
    Radio = 1u << 15,

    /// <summary>
    ///     Bit 17 (buttons): the button is a push button.
    /// </summary>
    PushButton = 1u << 16,

    /// <summary>
    ///     Bit 18 (choice fields): the field is a combo box rather than a list box.
    /// </summary>
    Combo = 1u << 17,

    /// <summary>
    ///     Bit 19 (combo boxes): the user may type a value that is not in the options.
    /// </summary>
    Edit = 1u << 18,

    /// <summary>
    ///     Bit 20 (choice fields): the options are sorted alphabetically.
    /// </summary>
    Sort = 1u << 19,

    /// <summary>
    ///     Bit 21 (text fields): the text is the pathname of a file to submit.
    /// </summary>
    FileSelect = 1u << 20,

    /// <summary>
    ///     Bit 22 (list boxes): more than one option may be selected.
    /// </summary>
    MultiSelect = 1u << 21,

    /// <summary>
    ///     Bit 23 (text fields and editable combo boxes): the text is not spell-checked.
    /// </summary>
    DoNotSpellCheck = 1u << 22,

    /// <summary>
    ///     Bit 24 (text fields): the text does not scroll beyond the field.
    /// </summary>
    DoNotScroll = 1u << 23,

    /// <summary>
    ///     Bit 25 (text fields): the text is divided into equal cells, one character per cell (needs a maximum length).
    /// </summary>
    Comb = 1u << 24,

    /// <summary>
    ///     Bit 26 (text fields): the value is rich text.
    /// </summary>
    RichText = 1u << 25,

    /// <summary>
    ///     Bit 26 (radio buttons): buttons with the same on-state value turn on and off together. The same bit as
    ///     <see cref="RichText"/>.
    /// </summary>
    [SuppressMessage("Design", "CA1069:Enums values should not be duplicated",
        Justification = "ISO 32000-2 defines bit 26 for rich text in text fields and for radios in unison in radio buttons; the flags of all field types share one bit space.")]
    RadiosInUnison = 1u << 25,

    /// <summary>
    ///     Bit 27 (choice fields): a selection is committed as soon as it changes.
    /// </summary>
    CommitOnSelChange = 1u << 26,
}
