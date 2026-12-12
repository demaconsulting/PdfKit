using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One open marked-content sequence (<c>BMC</c> or <c>BDC</c> … <c>EMC</c>, ISO 32000-2 §14.6), linked to the
///     sequence that encloses it.
/// </summary>
/// <remarks>
///     <para>
///         Every event of content interpretation carries the innermost open sequence; following <see cref="Parent"/>
///         gives the whole stack. Text extraction uses it to find the marked-content identifier (MCID) that links
///         content to the structure tree (<see cref="NearestMcid"/>) and replacement text such as
///         <c>/ActualText</c> in <see cref="Properties"/>; a renderer uses it for optional content (<c>/OC</c>).
///     </para>
///     <para>
///         A node is created when a sequence begins and never changes, so it is safe to keep and compare by identity:
///         two events inside the same sequence carry the same node.
///     </para>
/// </remarks>
public sealed class PdfMarkedContent
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfMarkedContent"/> class.
    /// </summary>
    /// <param name="tag">The tag operand.</param>
    /// <param name="properties">The resolved property list, or null.</param>
    /// <param name="propertiesName">The resource name of the property list, or null.</param>
    /// <param name="parent">The enclosing sequence, or null.</param>
    /// <param name="location">Where the sequence begins.</param>
    /// <param name="optionalContentHidden">Whether the sequence is optional content that is off (<c>/OC</c>).</param>
    internal PdfMarkedContent(
        PdfName tag,
        PdfDictionary? properties,
        PdfName? propertiesName,
        PdfMarkedContent? parent,
        PdfContentLocation location,
        bool optionalContentHidden = false)
    {
        Tag = tag;
        Properties = properties;
        PropertiesName = propertiesName;
        Parent = parent;
        Location = location;
        Depth = parent is null ? 1 : parent.Depth + 1;
        Mcid = ReadMcid(properties);
        NearestMcid = Mcid ?? parent?.NearestMcid;

        // Hidden optional content hides everything inside it, however deep, so the flag is inherited
        IsOptionalContentHidden = optionalContentHidden || (parent?.IsOptionalContentHidden ?? false);
    }

    /// <summary>
    ///     Gets the tag: the first operand of <c>BMC</c> or <c>BDC</c>, such as <c>/Span</c> or <c>/P</c>.
    /// </summary>
    public PdfName Tag { get; }

    /// <summary>
    ///     Gets the property list: the dictionary operand of <c>BDC</c>, or the entry of the resources'
    ///     <c>/Properties</c> dictionary that a name operand selects; null for <c>BMC</c> and for names that the
    ///     resources do not define.
    /// </summary>
    public PdfDictionary? Properties { get; }

    /// <summary>
    ///     Gets the resource name of the property list when <c>BDC</c> names it instead of writing it inline;
    ///     otherwise null.
    /// </summary>
    public PdfName? PropertiesName { get; }

    /// <summary>
    ///     Gets the marked-content identifier: the integer <c>/MCID</c> of the property list, or null.
    /// </summary>
    public int? Mcid { get; }

    /// <summary>
    ///     Gets the identifier of the innermost sequence, this one or an enclosing one, that has an <c>/MCID</c>; null
    ///     when none has.
    /// </summary>
    public int? NearestMcid { get; }

    /// <summary>
    ///     Gets the enclosing sequence, or null for the outermost one.
    /// </summary>
    public PdfMarkedContent? Parent { get; }

    /// <summary>
    ///     Gets the number of open sequences from the outermost down to this one (1 for the outermost).
    /// </summary>
    public int Depth { get; }

    /// <summary>
    ///     Gets a value indicating whether this sequence or any enclosing one is optional content that is off: a
    ///     <c>BDC /OC</c> whose property list is a group (or membership dictionary) that is hidden in the interpreter's
    ///     <see cref="PdfInterpreterOptions.OptionalContent"/> context. Content inside such a sequence is not visible to
    ///     a reader. False for every sequence of a document without optional content, and for tags other than
    ///     <c>/OC</c>.
    /// </summary>
    public bool IsOptionalContentHidden { get; }

    /// <summary>
    ///     Gets where the sequence begins: the location of its <c>BMC</c> or <c>BDC</c>.
    /// </summary>
    public PdfContentLocation Location { get; }

    /// <summary>
    ///     Describes the sequence and its enclosing sequences, for diagnostics.
    /// </summary>
    /// <returns>The tags from the outermost sequence, for example <c>/Document /P /Span</c>.</returns>
    public override string ToString() => Parent is null ? Tag.ToString() : $"{Parent} {Tag}";

    /// <summary>
    ///     Reads the <c>/MCID</c> entry of a property list.
    /// </summary>
    /// <param name="properties">The property list, or null.</param>
    /// <returns>The identifier when it is an integer in the range of <see cref="int"/>; otherwise null.</returns>
    private static int? ReadMcid(PdfDictionary? properties) =>
        properties?.Get("MCID") is PdfInteger { Value: >= int.MinValue and <= int.MaxValue } mcid ? (int)mcid.Value : null;
}
