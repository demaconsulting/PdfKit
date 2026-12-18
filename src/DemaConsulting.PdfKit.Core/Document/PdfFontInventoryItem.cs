using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One font of a document's <see cref="PdfFontInventory"/>: what it is called, what kind of font it is, whether its
///     font program is embedded, and the pages that use it.
/// </summary>
/// <remarks>
///     <para>
///         The item describes one font dictionary, however many pages, forms, or annotations use it. Two resource entries
///         that refer to the same indirect font object are one item; a direct font dictionary that two pages share is one
///         item too.
///     </para>
///     <para>
///         <b>Embedded.</b> <see cref="IsEmbedded"/> is true when the font's descriptor has a <c>/FontFile</c>,
///         <c>/FontFile2</c>, or <c>/FontFile3</c> that is a stream (for a composite font, the descriptor of its
///         descendant CIDFont), and for a Type 3 font, whose glyphs are content streams inside the font dictionary
///         itself. Only the presence of the stream is tested; its data is never decoded or checked. A standard 14 font
///         without a font file is <b>not</b> embedded (the rule of PDF/A and PDF/UA); <see cref="IsStandard14"/> says
///         that the font is one of them, so a caller can apply its own policy.
///     </para>
///     <para>
///         Thread-safe snapshot of the font when the inventory was read; <see cref="Dictionary"/> is the document's own
///         font dictionary, which is not thread-safe and which a later edit of the document can change. Instances are
///         created only by the library.
///     </para>
/// </remarks>
public sealed class PdfFontInventoryItem
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFontInventoryItem"/> class.
    /// </summary>
    internal PdfFontInventoryItem()
    {
    }

    /// <summary>
    ///     Gets the font's name, its <c>/BaseFont</c> without the slash and as stored: a subset tag
    ///     (<c>ABCDEF+</c>) is part of the name.
    /// </summary>
    /// <remarks>
    ///     Empty when the font has no <c>/BaseFont</c>, as most Type 3 fonts. A composite font without its own
    ///     <c>/BaseFont</c> takes the name of its descendant CIDFont.
    /// </remarks>
    public string Name { get; internal init; } = string.Empty;

    /// <summary>
    ///     Gets the kind of font, from its <c>/Subtype</c> and, for a composite font, the subtype of its descendant
    ///     CIDFont.
    /// </summary>
    /// <remarks>
    ///     <see cref="PdfDocumentFontKind.Unknown"/> when the subtype is missing or not known, or a composite font has no
    ///     usable descendant; the inventory reports one <see cref="PdfIssueKind.FontDefect"/> for it.
    /// </remarks>
    public PdfDocumentFontKind Kind { get; internal init; }

    /// <summary>
    ///     Gets whether the font program is embedded in the document, or the font is a Type 3 font.
    /// </summary>
    /// <remarks>
    ///     See the remarks of <see cref="PdfFontInventoryItem"/> for the rule. A standard 14 font that has no font file is
    ///     not embedded.
    /// </remarks>
    public bool IsEmbedded { get; internal init; }

    /// <summary>
    ///     Gets whether the font's name has a subset tag: six uppercase letters and a plus sign, as in
    ///     <c>ABCDEF+Arial</c>.
    /// </summary>
    public bool IsSubset { get; internal init; }

    /// <summary>
    ///     Gets whether the font is one of the 14 standard fonts a viewer must provide: a Type 1, MMType1, or TrueType
    ///     simple font whose name (without a subset tag) is one of their names or common aliases.
    /// </summary>
    /// <remarks>
    ///     The same test as <see cref="PdfDocumentFont.StandardFont"/>. A standard font can still be embedded; this
    ///     property does not say whether it is.
    /// </remarks>
    public bool IsStandard14 { get; internal init; }

    /// <summary>
    ///     Gets the identifier of the font's indirect object; null when the font dictionary is direct, a value of a
    ///     resource dictionary.
    /// </summary>
    public PdfObjectId? ObjectId { get; internal init; }

    /// <summary>
    ///     Gets the font dictionary, the document's own object.
    /// </summary>
    /// <remarks>
    ///     Use it to read what the inventory does not report, for example with
    ///     <see cref="PdfDocumentFont.Load(PdfDictionary, IPdfObjectResolver)"/>. It is not a copy: a change to it changes
    ///     the document.
    /// </remarks>
    public PdfDictionary Dictionary { get; internal init; } = new();

    /// <summary>
    ///     Gets the zero-based indexes of the pages that use the font, in ascending order, each once.
    /// </summary>
    /// <remarks>
    ///     A page uses a font when the font is reachable from its resources (also through form XObjects, patterns, Type 3
    ///     fonts, and graphics states) or from the appearance streams of its annotations. A page whose use of the font is
    ///     not found because the inventory is truncated is missing here.
    /// </remarks>
    public IReadOnlyList<int> PageIndexes { get; internal init; } = [];

    /// <summary>
    ///     Returns the font's kind, name, and embedding, for diagnostics.
    /// </summary>
    /// <returns>For example <c>TrueType ABCDEF+Arial (embedded)</c>.</returns>
    public override string ToString() => $"{Kind} {Name} ({(IsEmbedded ? "embedded" : "not embedded")})";
}
