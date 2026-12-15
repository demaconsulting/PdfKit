namespace DemaConsulting.PdfKit;

/// <summary>
///     The kind of an interactive form field (ISO 32000-2 §12.7.4), derived from its field type (<c>/FT</c>) and its
///     field flags.
/// </summary>
/// <remarks>
///     The kind is what a consumer needs to decide how to read a field's value: text is a string, buttons are states,
///     choices are one or more selected options, and signatures hold a signature dictionary. A field whose type is
///     missing or unknown is <see cref="Unknown"/>; its raw type name stays available in
///     <see cref="PdfFormField.RawFieldType"/>.
/// </remarks>
public enum PdfFormFieldType
{
    /// <summary>
    ///     The field type is missing or not one the standard defines.
    /// </summary>
    Unknown = 0,

    /// <summary>
    ///     A push button (<c>/Btn</c> with the <see cref="PdfFormFieldFlags.PushButton"/> flag): an action trigger that
    ///     holds no value.
    /// </summary>
    PushButton = 1,

    /// <summary>
    ///     A check box (<c>/Btn</c> with neither the <see cref="PdfFormFieldFlags.PushButton"/> nor the
    ///     <see cref="PdfFormFieldFlags.Radio"/> flag): a button that is on or off.
    /// </summary>
    CheckBox = 2,

    /// <summary>
    ///     A radio button (<c>/Btn</c> with the <see cref="PdfFormFieldFlags.Radio"/> flag): one of a group of buttons
    ///     of which at most one is on.
    /// </summary>
    RadioButton = 3,

    /// <summary>
    ///     A text field (<c>/Tx</c>): a string that a person types.
    /// </summary>
    Text = 4,

    /// <summary>
    ///     A combo box (<c>/Ch</c> with the <see cref="PdfFormFieldFlags.Combo"/> flag): a drop-down list, optionally
    ///     editable.
    /// </summary>
    ComboBox = 5,

    /// <summary>
    ///     A list box (<c>/Ch</c> without the <see cref="PdfFormFieldFlags.Combo"/> flag): a scrollable list of
    ///     options of which one or, with <see cref="PdfFormFieldFlags.MultiSelect"/>, several are selected.
    /// </summary>
    ListBox = 6,

    /// <summary>
    ///     A signature field (<c>/Sig</c>): holds a digital signature once signed.
    /// </summary>
    Signature = 7,
}
