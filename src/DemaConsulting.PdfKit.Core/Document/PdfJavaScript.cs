using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One script of a document's <see cref="PdfJavaScriptInventory"/>: where it is stored, what triggers it, and its
///     source text.
/// </summary>
/// <remarks>
///     <para>
///         The item describes one JavaScript action at one location. An action that two annotations share is listed
///         once for each of them, because each is a place where the script runs. An action reached through the
///         <c>/Next</c> entry of another action has <see cref="IsChained"/> true and the location of the action that
///         starts the chain.
///     </para>
///     <para>
///         The script is never run and its source is only text: it is not parsed or checked. Thread-safe snapshot of the
///         action when the inventory was read. Instances are created only by the library.
///     </para>
/// </remarks>
public sealed class PdfJavaScript
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfJavaScript"/> class.
    /// </summary>
    internal PdfJavaScript()
    {
    }

    /// <summary>
    ///     Gets where the script is stored.
    /// </summary>
    public PdfJavaScriptLocation Location { get; internal init; }

    /// <summary>
    ///     Gets the key of the additional-actions dictionary (<c>/AA</c>) that triggers the script, without the slash,
    ///     for example <c>O</c> (page opened), <c>C</c> (page closed), <c>K</c> (keystroke), <c>F</c> (format), <c>V</c>
    ///     (validate), <c>C</c> (calculate, for a field), or <c>WC</c> (document closing); null for a script that is not
    ///     in an additional-actions dictionary: those of the name tree, the open action, and the <c>/A</c> action of an
    ///     annotation.
    /// </summary>
    /// <remarks>
    ///     The key is reported as stored, so a key this library does not know is reported too. The meaning of the same
    ///     key differs between a page, an annotation, and a field; use <see cref="Location"/> to tell them apart.
    /// </remarks>
    public string? Trigger { get; internal init; }

    /// <summary>
    ///     Gets the script's name in the <c>/Names</c> <c>/JavaScript</c> name tree; null for any other location.
    /// </summary>
    public string? Name { get; internal init; }

    /// <summary>
    ///     Gets the zero-based index of the page of the annotation or additional action that carries the script; null for
    ///     a script of the document and for a script of a form field that is not an annotation of a page.
    /// </summary>
    public int? PageIndex { get; internal init; }

    /// <summary>
    ///     Gets the fully qualified name of the form field the script belongs to: the field of a widget annotation, and
    ///     the field of a <see cref="PdfJavaScriptLocation.FormFieldAdditionalAction"/>; null for any other script.
    /// </summary>
    public string? FieldName { get; internal init; }

    /// <summary>
    ///     Gets the script's source text: the action's <c>/JS</c> text string, or the decoded text of its stream, cut at
    ///     <see cref="PdfJavaScriptInventoryOptions.MaxSourceLength"/> characters; empty when the action has no readable
    ///     source.
    /// </summary>
    /// <remarks>
    ///     Decoded as a PDF text string (the text string rules: UTF-16BE or UTF-8 with a byte order mark, otherwise
    ///     PDFDocEncoding). A script that is listed with an empty source because it has none, or because it cannot be
    ///     read, has a <see cref="PdfIssueKind.JavaScriptDefect"/> issue in <see cref="PdfJavaScriptInventory.Issues"/>.
    /// </remarks>
    public string Source { get; internal init; } = string.Empty;

    /// <summary>
    ///     Gets whether <see cref="Source"/> is shorter than the script, because it was cut at
    ///     <see cref="PdfJavaScriptInventoryOptions.MaxSourceLength"/> or the script is too long to decode.
    /// </summary>
    public bool IsSourceTruncated { get; internal init; }

    /// <summary>
    ///     Gets whether the script was reached through the <c>/Next</c> entry of another action, rather than being the
    ///     action the location names.
    /// </summary>
    public bool IsChained { get; internal init; }

    /// <summary>
    ///     Gets the identifier of the action's indirect object; null when the action dictionary is direct.
    /// </summary>
    public PdfObjectId? ObjectId { get; internal init; }

    /// <summary>
    ///     Returns the location and the trigger of the script, for diagnostics.
    /// </summary>
    /// <returns>For example <c>PageAdditionalAction O (page 1)</c>.</returns>
    public override string ToString()
    {
        var trigger = Trigger is null ? string.Empty : $" {Trigger}";
        var page = PageIndex is { } index ? $" (page {index + 1})" : string.Empty;
        return $"{Location}{trigger}{page}";
    }
}
