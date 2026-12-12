namespace DemaConsulting.PdfKit;

/// <summary>
///     One option of a choice field or one export value of a button field (an entry of <c>/Opt</c>, ISO 32000-2
///     §12.7.4.4): the value that is stored and the text that is shown.
/// </summary>
/// <remarks>
///     <c>/Opt</c> lists each option either as a string, which is both stored and shown, or as a two-element array of
///     an export value and a display text. A choice field's value (<see cref="PdfFormField.SelectedValues"/>) holds
///     export values; <see cref="DisplayValue"/> is what a person sees in the list. An immutable value, thread-safe.
/// </remarks>
/// <param name="ExportValue">The value that is stored in the field and exported by a submit action.</param>
/// <param name="DisplayValue">The text shown to the user; equal to <paramref name="ExportValue"/> for a plain string.</param>
public readonly record struct PdfFormChoiceOption(string ExportValue, string DisplayValue);
